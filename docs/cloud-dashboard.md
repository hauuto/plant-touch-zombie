# Cloud Console trên Azure

Cloud Console là trang theo dõi chỉ đọc để kiểm tra API, máy ảo Azure và số liệu game trong SQLite từ cùng một tên miền.

| Điểm cuối | Dữ liệu | Bảo vệ |
| --- | --- | --- |
| `GET /dashboard` | Giao diện tiếng Việt | Công khai, không lưu cache và không lập chỉ mục |
| `GET /health` | Trạng thái API và độ trễ đo ở trình duyệt | Công khai |
| `GET /admin/system` | Máy chủ, Azure IMDS, tài nguyên và lưu lượng API | `X-API-Key` |
| `GET /admin/levels` | Số lượt, số lượt thắng và thời lượng trung bình theo map và màn | `X-API-Key` |
| `GET /admin/runs/recent` | Lượt chơi mới nhất, mặc định 15, giới hạn 1–50 | `X-API-Key` |
| `GET /stats/overview` | Tổng quan game và độ chính xác theo ký hiệu | `X-API-Key` |

## Cách dùng

Mở `https://<tên-miền-Azure>/dashboard`, nhập khóa API của backend và chọn **Kết nối**. Khóa lưu trong `sessionStorage` của tab. Trang tự cập nhật mỗi 5 giây. Chọn **Đổi khóa** để nhập lại. Mã 401 cũng yêu cầu nhập lại khóa.

## Triển khai trên VM

Sau khi thay đổi được hợp nhất, chạy `git pull` trong thư mục repo trên VM, rồi vào `infra/` và chạy `sudo docker compose up -d --build backend`. Container mới tiếp tục dùng volume SQLite hiện có nên dữ liệu game được giữ nguyên.

## Giới hạn

- Dashboard chỉ đọc. Bộ đếm theo tiến trình, lưu trong RAM và bắt đầu lại khi container khởi động lại.
- CPU, RAM và ổ đĩa phản ánh tài nguyên máy chủ mà container nhìn thấy. Số liệu không biểu thị giới hạn cgroup.
- Azure IMDS có thể không truy cập được từ container. Dashboard hiển thị lý do và dữ liệu khác vẫn hoạt động. Backend lưu kết quả IMDS trong 300 giây. Có thể đặt `AZURE_IMDS=0` trong môi trường của backend để tắt truy vấn.
- Lịch sử request gần nhất chỉ lưu mẫu route, không kèm URL, mã người chơi, query hay khóa. Bảng lượt chơi chỉ hiển thị 8 ký tự đầu của mã người chơi.
