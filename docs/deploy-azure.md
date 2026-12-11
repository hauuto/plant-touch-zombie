# Azure Ubuntu VM Deployment Runbook (`plant-touch-zombie`)

Hướng dẫn triển khai backend FastAPI + SQLite + Caddy (HTTPS tự động với Let's Encrypt) trên một Ubuntu VM của Azure.

## 1. Cấu hình mạng & DNS trên Azure

### 1.1. Mở cổng trong Network Security Group (NSG)
Trong Azure Portal (hoặc Azure CLI), cấu hình Inbound security rules cho NSG gắn với VM:
- **TCP 80 (HTTP)**: Source `Any` — bắt buộc cho Let's Encrypt HTTP-01 challenge và chuyển hướng HTTP → HTTPS.
- **TCP 443 (HTTPS)**: Source `Any` — lưu lượng API từ Unity Android client và trình duyệt/curl.
- **TCP 22 (SSH)**: Source **chỉ giới hạn theo địa chỉ IP của bạn** (`My IP`), không mở `Any`.
- Không mở cổng `8000` ra ngoài; backend chỉ chạy trong mạng nội bộ Docker sau Caddy.

### 1.2. Đặt DNS label miễn phí của Azure
Vào tài nguyên **Public IP address** của VM → **Configuration** → điền **DNS name label** (ví dụ `ptz-api`), sau đó nhấn **Save**.
- Tên miền nhận được có dạng: `<label>.<region>.cloudapp.azure.com` (ví dụ `ptz-api.southeastasia.cloudapp.azure.com`).
- Tên miền này miễn phí và giúp Caddy tự động xin/gia hạn chứng chỉ TLS từ Let's Encrypt (Android yêu cầu HTTPS hợp lệ, không chấp nhận IP thuần hoặc chứng chỉ tự ký).

---

## 2. Cài đặt Docker trên Ubuntu VM

SSH vào VM và cài Docker Engine cùng Docker Compose plugin theo kho chính thức:

```bash
sudo apt-get update
sudo apt-get install -y ca-certificates curl gnupg

sudo install -m 0755 -d /etc/apt/keyrings
curl -fsSL https://download.docker.com/linux/ubuntu/gpg | sudo gpg --dearmor -o /etc/apt/keyrings/docker.gpg
sudo chmod a+r /etc/apt/keyrings/docker.gpg

echo \
  "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.gpg] https://download.docker.com/linux/ubuntu \
  $(. /etc/os-release && echo "$VERSION_CODENAME") stable" | \
  sudo tee /etc/apt/sources.list.d/docker.list > /dev/null

sudo apt-get update
sudo apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin

sudo usermod -aG docker "$USER"
newgrp docker
docker --version
docker compose version
```

---

## 3. Clone repo và cấu hình `infra/.env`

```bash
git clone https://github.com/hauuto/plant-touch-zombie.git
cd plant-touch-zombie/infra
cp .env.example .env
```

Tạo một `API_KEY` ngẫu nhiên đủ mạnh:

```bash
openssl rand -hex 32
```

Mở `infra/.env` và điền giá trị thực (file `.env` đã nằm trong `.gitignore`, **không** commit lên Git):

```env
API_KEY=<chuoi-hex-64-ky-tu-vua-tao>
DOMAIN=<label>.<region>.cloudapp.azure.com
SQLITE_DATA_DIR=/app/data
```

Khuyến nghị giới hạn quyền đọc file `.env`:

```bash
chmod 600 .env
```

---

## 4. Khởi chạy và kiểm tra

Từ thư mục `plant-touch-zombie/infra`:

```bash
docker compose up -d --build
docker compose ps
```

Đợi `backend` chuyển sang trạng thái `healthy` và Caddy lấy xong chứng chỉ Let's Encrypt (thường mất 10–30 giây; có thể xem bằng `docker compose logs -f caddy`).

Kiểm tra qua HTTPS:

```bash
# 1. Health check (không cần API key)
curl -fsS https://<label>.<region>.cloudapp.azure.com/health
# Kỳ vọng: {"status":"ok"}

# 2. Kiểm tra endpoint có xác thực
curl -fsS \
  -H "X-API-Key: <API_KEY>" \
  https://<label>.<region>.cloudapp.azure.com/stats/overview

# 3. Kiểm tra từ chối khi thiếu key (phải trả 401)
curl -i https://<label>.<region>.cloudapp.azure.com/stats/overview
```

---

## 5. Cập nhật phiên bản mới

```bash
cd ~/plant-touch-zombie
git pull origin main
cd infra
docker compose up -d --build
docker compose ps
```

Dữ liệu SQLite nằm trong Docker named volume `sqlite_data` nên được giữ nguyên qua các lần rebuild container.

---

## 6. Sao lưu dữ liệu SQLite

Không copy trực tiếp file `.sqlite3` khi database đang ghi mà chưa dùng cơ chế backup của SQLite. Tạo bản sao nhất quán từ bên trong container `backend` rồi copy ra host:

```bash
cd ~/plant-touch-zombie/infra
mkdir -p ~/backups
TS=$(date +%Y%m%d-%H%M%S)

# Dùng SQLite Online Backup API (tương đương lệnh `sqlite3 .backup`) ngay trong container Python
docker compose exec -T backend python -c "
import sqlite3
src = sqlite3.connect('/app/data/game.sqlite3')
dst = sqlite3.connect('/tmp/game-backup.sqlite3')
src.backup(dst)
dst.close()
src.close()
"

# Copy file backup ra máy chủ và dọn file tạm trong container
docker compose cp backend:/tmp/game-backup.sqlite3 "$HOME/backups/game-$TS.sqlite3"
docker compose exec -T backend rm -f /tmp/game-backup.sqlite3
ls -lh "$HOME/backups/game-$TS.sqlite3"
```

*(Nếu container có cài tiện ích CLI `sqlite3`, có thể thay bước Python bằng `docker compose exec -T backend sqlite3 /app/data/game.sqlite3 ".backup '/tmp/game-backup.sqlite3'"`.)*

---

## 7. Quay lại phiên bản cũ (Rollback)

### Rollback mã nguồn
```bash
cd ~/plant-touch-zombie
git log --oneline -10
git checkout <commit-hash-cu>
cd infra
docker compose up -d --build
```

### Khôi phục database từ bản sao lưu (chỉ khi cần)
```bash
cd ~/plant-touch-zombie/infra
docker compose stop backend
docker compose cp "$HOME/backups/game-<timestamp>.sqlite3" backend:/app/data/game.sqlite3
docker compose start backend
```

---

## 8. Tiết kiệm Azure credit

Khi không demo hoặc không cần chạy backend liên tục, **deallocate** VM để dừng tính phí compute (ổ đĩa và Public IP tĩnh vẫn được giữ lại, chi phí rất thấp):

```bash
# Chạy từ máy cá nhân đã cài Azure CLI
az vm deallocate --resource-group <resource-group> --name <vm-name>
```

Khi cần bật lại trước buổi demo/test:

```bash
az vm start --resource-group <resource-group> --name <vm-name>
```

Do `infra/docker-compose.yml` đã đặt `restart: unless-stopped`, cả `backend` và `caddy` sẽ tự động khởi động lại cùng Docker khi VM boot lên.
