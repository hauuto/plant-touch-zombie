# Bằng chứng AG-35 — Triển khai `backend/dashboard.html` (CX-23) lên Azure VM

- **Nhánh bằng chứng**: `antigravity/ag35-deploy-dashboard`
- **`origin/main` gốc**: `e87cc22fe466a7462eb977c3f9debb1109b8e336` (`tree`: `74cbc48d46bd27581e0d1495261a9bdaafac4624`)
- **Thời điểm triển khai**: `2026-12-14 20:44–20:45 UTC` (`2026-12-15 03:44–03:45 UTC+7`)
- **Hoàn tác (Phần 3)**: Không cần (triển khai thành công ngay lần đầu).

## SHA-256 `backend/dashboard.html`

- **Trước (bản cũ trên VM)**: `2d4f71f7c1062b25ef378383cd1744f86151135db45529a509bee395dbca4c20`
- **Sau (bản CX-23 trên main & VM)**: `5c4cde9f5000949e6be90497a874b1a34b6e4f4a7d58b3c7e2b62af20699239f` (khớp 100% giá trị Codex báo)

## Kết quả từng bước

| Mục | Nội dung | Kết quả |
|---|---|---|
| 0.1 | Kiểm tra `origin/main` & SHA-256 `backend/dashboard.html` | **PASS** — `origin/main = e87cc22fe466a7462eb977c3f9debb1109b8e336`, `dashboard.html` khớp `5c4cde9f...` |
| 0.2 | Thử Docker cục bộ (`ptz-backend-ag35:local`, khóa giả `test-key-not-real`, cổng `18080`, volume tạm `ag35_tmp_sqlite_data`) | **PASS** — build `4.73s` (`EXIT=0`), `/health` `200 OK`, `/dashboard` `200 OK`, có `LANE_COMMAND_SYMBOLS`, không lộ khóa trong HTML; đã dọn sạch container/volume/ảnh `ag35` (không chụp ảnh trình duyệt cục bộ — không bắt buộc) |
| 1.1 | Trạng thái trước triển khai trên VM | **PASS** — `infra-backend-1` `Up 2 hours (healthy)`, `infra-caddy-1` `Up 3 days`; HTTPS `/health` `200 OK` `{"status":"ok"}`; `/stats/overview`: `players=14, runs=165, wins=69, accuracy=0.8248282630029441, symbols=19` |
| 1.2 | Thư mục repo trên VM (`/home/hau/plant-touch-zombie`) | **PASS** — `HEAD = 8e86ebdc0f413b61c598652f6ddcd2d6cd55aff2`, `git status --short` sạch |
| 1.3 | Đối chiếu SHA-256 5 tệp `backend/` trên VM vs `origin/main` | **PASS** — 4 tệp đầu (`main.py` `8d2c47af...`, `dashboard_metrics.py` `95ba4100...`, `Dockerfile` `69e382b4...`, `requirements.txt` `c51e124d...`) **GIỐNG HỆT** `origin/main`; chỉ `dashboard.html` khác (`2d4f71f7...` vs `5c4cde9f...`) |
| 1.4 | Sao lưu trước khi ghi đè | **PASS** — đã sao lưu `backend/dashboard.html.bak-ag35` và gắn tag ảnh cũ `ptz-backend:pre-ag35` (`f925d1b0d754`) |
| 2.1 | Cập nhật đúng 1 tệp `backend/dashboard.html` qua `scp` & kiểm SHA-256 trên VM | **PASS** — SHA-256 trên VM = `5c4cde9f5000949e6be90497a874b1a34b6e4f4a7d58b3c7e2b62af20699239f` (khớp 100%) |
| 2.2 | `cd infra && sudo -n docker compose up -d --build backend` | **PASS** — `DEPLOY_EXIT=0`, tổng thời gian build + recreate `4.9s` (chỉ dựng lại `infra-backend-1`) |
| 2.3 | Chờ `(healthy)` & kiểm HTTPS `/health`, `/dashboard`, `docker compose ps` | **PASS** — đạt `(healthy)` sau `6.07s` (thời gian gián đoạn chuyển container ~`1–6s`); HTTPS `/health` `200 OK` `{"status":"ok"}`; HTTPS `/dashboard` `200 OK` và có chuỗi `LANE_COMMAND_SYMBOLS`; `infra-caddy-1` giữ nguyên `Up 3 days` (không bị tạo lại) |
| 2.4 | Đối chiếu `/stats/overview` sau triển khai | **PASS** — `players=14, runs=165, wins=69, accuracy=0.8248282630029441, symbols=19` (giữ nguyên 100%, không giảm) |

## Trạng thái `docker compose ps` sau triển khai (đã lược)

```text
NAME              IMAGE           SERVICE   CREATED         STATUS                   PORTS
infra-backend-1   infra-backend   backend   8 seconds ago   Up 7 seconds (healthy)   8000/tcp
infra-caddy-1     caddy:2         caddy     3 days ago      Up 3 days                80/tcp, 443/tcp, 443/udp
```
