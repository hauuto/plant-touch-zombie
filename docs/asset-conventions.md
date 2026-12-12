# Quy ước asset Unity

| Nhóm | Pivot khi nhập |
|---|---|
| Sprite đơn của cây và zombie đứng trên mặt đất | `(0.5, 0.08)`, Alignment Custom (`9`). |
| Sprite sheet đã cắt khung | Đặt pivot chân trên từng frame trong Sprite Editor. Cây và zombie cũ dùng `(0.5, 0.10)` trên các frame đang sử dụng. |
| UI, đạn và particle | Pivot giữa `(0.5, 0.5)`. |
| Zombie baked | Dùng pivot chân và PPU riêng theo từng ảnh. Giữ cách căn riêng cho các trạng thái bay của Balloon và Bungee. |

Trong `Assets/Art/`, dùng 100 PPU theo mặc định để khớp lưới 80×100 px. Giữ PPU riêng trên các placeholder cây đã hiệu chỉnh kích thước.

Rà soát pivot thấy các sheet gameplay có pivot riêng theo frame. Bốn sprite đơn pivot giữa trong `PvZSymbolZombies/Art/Plants/` không có tham chiếu GUID trong gameplay. Các thân zombie của gói đã có pivot tùy chỉnh theo điểm chân và vị trí vùng mặt.
