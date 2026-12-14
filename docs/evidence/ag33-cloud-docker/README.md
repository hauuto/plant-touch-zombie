# Bằng chứng AG-33 — Cloud & Docker

- **Nhánh**: `antigravity/ag33-cloud-docker-evidence`
- **Nền `origin/main`**: `604bad4e3ca5d7e62db8da8261c29a44fe3cf92b` (`tree`: `999cde9db560d9a7ea3eabe1e15f56efaa9ddfdd`)
- **Trạng thái tổng quan**:
  - **Phần A (VM Azure `memory-sweeper-iuh.eastasia.cloudapp.azure.com`)**: **ĐÃ CHẠY — PASS** (theo quyền SSH Hậu cấp ở mục 0: chỉ chạy lệnh đọc và đúng 1 lần `docker compose restart backend`).
  - **Phần B (Docker cục bộ)**: **ĐÃ CHẠY — PASS**.

## Bảng kết quả từng mục

| Mục | Nội dung | Tệp bằng chứng | Kết quả | Giờ chạy |
|---|---|---|---|---|
| Phần A.a | `docker compose ps` trong `/home/hau/plant-touch-zombie/infra` trên VM | [part-a-docker-compose-ps.txt](part-a-docker-compose-ps.txt) | **ĐÃ CHẠY — PASS** (`infra-backend-1` `Up 15 hours (healthy)`, `infra-caddy-1` `Up 3 days`, ports `80/443`) | `2026-12-14 19:13:11 UTC` (`2026-12-15 02:13:11 UTC+7`) |
| Phần A.b | `curl -sS -i https://memory-sweeper-iuh.eastasia.cloudapp.azure.com/health` | [part-a-health.txt](part-a-health.txt) | **ĐÃ CHẠY — PASS** (`HTTP/1.1 200 OK`, `Via: 1.1 Caddy`, `{"status":"ok"}`) | `2026-12-14 19:13:11 UTC` (`2026-12-15 02:13:11 UTC+7`) |
| Phần A.c | `docker compose logs --tail=40 backend` (đã rà & ẩn IP công khai nếu có) | [part-a-backend-logs.txt](part-a-backend-logs.txt) | **ĐÃ CHẠY — PASS** (40 dòng log uvicorn gần nhất toàn `200 OK`, chỉ chứa IP nội bộ Docker `172.19.0.2` / `127.0.0.1`) | `2026-12-14 19:13:11 UTC` (`2026-12-15 02:13:11 UTC+7`) |
| Phần A.d | `docker stats --no-stream`, `df -h /`, `uname -a`, `docker --version`, `docker compose version`, `docker volume ls` (chỉ tên) | [part-a-vm-system-docker.txt](part-a-vm-system-docker.txt) | **ĐÃ CHẠY — PASS** (`infra-backend-1` `34.17MiB / 3.766GiB`, `infra-caddy-1` `65.54MiB`, `/` dùng `13G/61G (21%)`, `Docker 29.10.1`, `Compose v5.8.1`, volume `infra_sqlite_data` + `infra_caddy_*`) | `2026-12-14 19:13:27 UTC` (`2026-12-15 02:13:27 UTC+7`) |
| Phần A.e | Kiểm dữ liệu `/stats/overview` trước & sau đúng 1 lần `docker compose restart backend` | [part-a-restart-persistence.txt](part-a-restart-persistence.txt) | **ĐÃ CHẠY — PASS** (Trước: `players=11, runs=147, wins=56, accuracy=0.8344146685472497`; `/health` 200 sau `2s`; Sau: `players=11, runs=147, wins=56, accuracy=0.8344146685472497` — giữ nguyên 100%; `infra-backend-1` trở lại `(healthy)`) | `2026-12-14 19:13:48 UTC` -> `19:13:50 UTC` (`2026-12-15 02:13:48` -> `02:13:50 UTC+7`) |
| Phần A.f | Ảnh chụp trang `/dashboard` (không nhập khóa API) | [part-a-dashboard.png](part-a-dashboard.png) | **ĐÃ CHẠY — PASS** (`Online · 45 ms`, giao diện Cloud Console hiển thị sạch, ô `Khóa API` trống) | `2026-12-14 18:54:45 UTC` (`2026-12-15 01:54:45 UTC+7`) |
| Phần B.1 | `docker build` ảnh backend từ `backend/Dockerfile` (ngữ cảnh `backend`) | [local-docker-part-b.txt](local-docker-part-b.txt) | **ĐÃ CHẠY — PASS** (`ExitCode=0`, `1.91s`, ảnh `ptz-backend-ag33:local`, ID `2e46df28da8f`, Disk Usage `221MB`, Content Size `53.8MB`) | `2026-12-14 18:50:10 UTC` (`2026-12-15 01:50:10 UTC+7`) |
| Phần B.2 | Chạy container cục bộ với khóa giả `test-key-not-real`, kiểm `GET /health`, `POST /players`, `GET /stats/overview` | [local-docker-part-b.txt](local-docker-part-b.txt) | **ĐÃ CHẠY — PASS** (`/health` 200 `{"status":"ok"}`, `POST /players` 201, `/stats/overview` 200 `{"players":1,"runs":0,"wins":0,"accuracy":null,"symbols":[]}`) | `2026-12-14 18:50:16 UTC` (`2026-12-15 01:50:16 UTC+7`) |
| Phần B.3 | Kiểm tra `pytest` bên trong ảnh Docker | [local-docker-part-b.txt](local-docker-part-b.txt) | **ĐÃ CHẠY** — `pytest 8.3.5` có cài qua `requirements.txt`, nhưng `backend/Dockerfile` chỉ copy `main.py`, `dashboard_metrics.py`, `dashboard.html` (không copy `test_*.py` vào `/app`), nên không chạy pytest trong ảnh (không sửa Dockerfile) | `2026-12-14 18:50:17 UTC` (`2026-12-15 01:50:17 UTC+7`) |
| Phần B.4 | Dọn container & volume tạm (`ptz-backend-ag33-tmp`, `ag33_tmp_sqlite_data`) | [local-docker-part-b.txt](local-docker-part-b.txt) | **ĐÃ CHẠY — PASS** (đã xóa đúng container và volume tạm vừa tạo, không chạm volume khác) | `2026-12-14 18:50:17 UTC` (`2026-12-15 01:50:17 UTC+7`) |

## Còn THIẾU và việc của Hậu

- **Việc của Hậu**:
  - Chụp màn hình Azure Portal cho VM `vm-memory-sweeper` (ẩn subscription ID và credit).
  - Chụp màn hình trang GitHub Actions của workflow `backend-tests.yml`.
- **Các mục THIẾU khác của dự án** (ngoài phạm vi AG-33): ảnh/video chạy trên điện thoại thật + FPS, video demo, đổi khóa API sau khi chấm.
