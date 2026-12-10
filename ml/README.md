# Nhận dạng ký hiệu

Mô hình có 15 lớp. Đọc nhãn và thứ tự lớp từ `shared/symbols.json`.

- Dataset đặt tại `ml/data/`.
- Script huấn luyện đặt tại `ml/`.
- Mô hình đã xuất sang ONNX đặt tại `ml/`.

Tiền xử lý nét vẽ khi train và khi chạy trong game phải dùng cùng một quy trình.
Chuẩn hoá nét vẽ theo bounding box rồi render ảnh nhị phân 64x64.
