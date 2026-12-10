# plant-touch-zombie

Game 2D Android gồm 6 level với zombie di chuyển trên 5 làn. Mỗi zombie mang một ký hiệu trên đầu. Người chơi dùng ngón tay vẽ trực tiếp lên màn hình cảm ứng. CNN chạy trên điện thoại để nhận dạng nét vẽ. Backend trên Azure lưu hồ sơ người chơi, điểm và tiến độ màn.

## Cấu trúc

- `shared/` chứa danh sách ký hiệu dùng chung.
- `unity/` là nơi tạo project game bằng Unity Hub.
- `backend/` chứa API FastAPI, SQLite và kiểm thử.
- `ml/` là nơi đặt dataset, script huấn luyện và mô hình ONNX.
- `infra/` chứa cấu hình triển khai backend và Caddy trên Azure.
- `docs/` chứa tài liệu đồ án và thông tin giấy phép.

## Chạy backend

Từ thư mục gốc trên PowerShell với Python 3.12:

```powershell
py -3.12 -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r backend/requirements.txt
$env:API_KEY = 'replace-with-local-api-key'
Set-Location backend
..\.venv\Scripts\python.exe -m uvicorn main:app
```

API mặc định chạy tại `http://127.0.0.1:8000`. Gửi header `X-API-Key` với giá trị `API_KEY` cho các endpoint ngoài `GET /health`. SQLite lưu trong `./data` theo thư mục chạy, có thể đổi bằng `SQLITE_DATA_DIR`. Từ thư mục `backend/`, chạy kiểm thử với `..\.venv\Scripts\python.exe -m pytest`.

Trên Azure, sao chép `infra/.env.example` thành `infra/.env`, điền API key và tên miền đã trỏ về máy chủ. Từ `infra/`, chạy `docker compose up -d --build`. Giữ `SQLITE_DATA_DIR=/app/data` để dùng thư mục có quyền ghi của user trong container.

## Phân công

- Hậu phụ trách hạ tầng và gameplay.
- Khôi phụ trách dataset và mô hình.
- Vỹ phụ trách thiết kế màn và asset.
