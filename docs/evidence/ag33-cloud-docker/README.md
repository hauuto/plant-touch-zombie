# Bằng chứng AG-33 — Cloud & Docker

- **Nhánh**: `antigravity/ag33-cloud-docker-evidence`
- **Nền `origin/main`**: `604bad4e3ca5d7e62db8da8261c29a44fe3cf92b` (`tree`: `999cde9db560d9a7ea3eabe1e15f56efaa9ddfdd`)
- **Trạng thái tổng quan**:
  - **Phần B (Docker cục bộ)**: **ĐÃ CHẠY — PASS** (`2026-12-14 18:50:10 UTC` / `2026-12-15 01:50:10 UTC+7`).
  - **Phần A (VM Azure qua SSH)**: **NOT RUN — chờ Hậu cấp quyền SSH** (theo mục 0 của prompt AG-33).

## Bảng kết quả từng mục

| Mục | Nội dung | Tệp bằng chứng | Kết quả | Giờ chạy |
|---|---|---|---|---|
| Phần A.a | `docker compose ps` trong `infra/` trên VM | *(chưa có)* | **NOT RUN** (chờ Hậu cấp quyền SSH) | — |
| Phần A.b | `curl -sS -i https://memory-sweeper-iuh.eastasia.cloudapp.azure.com/health` | *(chưa có)* | **NOT RUN** (chờ Hậu cấp quyền SSH) | — |
| Phần A.c | `docker compose logs --tail=40` cho backend | *(chưa có)* | **NOT RUN** (chờ Hậu cấp quyền SSH) | — |
| Phần A.d | `docker stats --no-stream`, `df -h /`, `uname -a`, `docker --version`, `docker compose version`, `docker volume ls` | *(chưa có)* | **NOT RUN** (chờ Hậu cấp quyền SSH) | — |
| Phần A.e | Kiểm dữ liệu `/stats/overview` trước & sau 1 lần `docker compose restart` backend | *(chưa có)* | **NOT RUN** (chờ Hậu cấp quyền SSH) | — |
| Phần A.f | Chụp màn hình `/dashboard` trên VM | *(chưa có)* | **NOT RUN** (chờ Hậu cấp quyền SSH) | — |
| Phần B.1 | `docker build` ảnh backend từ `backend/Dockerfile` (ngữ cảnh `backend`) | [local-docker-part-b.txt](local-docker-part-b.txt) | **ĐÃ CHẠY — PASS** (`ExitCode=0`, `1.91s`, ảnh `ptz-backend-ag33:local`, ID `2e46df28da8f`, Disk Usage `221MB`, Content Size `53.8MB`) | `2026-12-14 18:50:10 UTC` (`2026-12-15 01:50:10 UTC+7`) |
| Phần B.2 | Chạy container với khóa giả `test-key-not-real`, kiểm `GET /health`, `POST /players`, `GET /stats/overview` | [local-docker-part-b.txt](local-docker-part-b.txt) | **ĐÃ CHẠY — PASS** (`/health` 200 `{"status":"ok"}`, `POST /players` 201, `/stats/overview` 200 `{"players":1,"runs":0,"wins":0,"accuracy":null,"symbols":[]}`) | `2026-12-14 18:50:16 UTC` (`2026-12-15 01:50:16 UTC+7`) |
| Phần B.3 | Kiểm tra `pytest` bên trong ảnh Docker | [local-docker-part-b.txt](local-docker-part-b.txt) | **ĐÃ CHẠY** — `pytest 8.3.5` có cài qua `requirements.txt`, nhưng `backend/Dockerfile` chỉ `COPY main.py dashboard_metrics.py dashboard.html` (không copy `test_*.py` vào `/app`), nên không chạy pytest trong ảnh (không sửa Dockerfile) | `2026-12-14 18:50:17 UTC` (`2026-12-15 01:50:17 UTC+7`) |
| Phần B.4 | Dọn container & volume tạm (`ptz-backend-ag33-tmp`, `ag33_tmp_sqlite_data`) | [local-docker-part-b.txt](local-docker-part-b.txt) | **ĐÃ CHẠY — PASS** (đã xóa đúng container và volume tạm vừa tạo, không chạm volume khác) | `2026-12-14 18:50:17 UTC` (`2026-12-15 01:50:17 UTC+7`) |

## Còn THIẾU và việc của Hậu

- **Chờ Hậu cấp quyền SSH** để chạy Phần A (a–f) trên VM Azure (`docker compose ps`, `/health`, `logs`, `stats`/`volume ls`, kiểm dữ liệu bền vững qua 1 lần `docker compose restart`, ảnh `/dashboard`).
- **Việc của Hậu**:
  - Chụp màn hình Azure Portal cho VM `vm-memory-sweeper` (ẩn subscription ID và credit).
  - Chụp màn hình trang GitHub Actions của workflow `backend-tests.yml`.
