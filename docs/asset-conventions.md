# Quy ước asset Unity

| Nhóm | Pivot khi nhập |
|---|---|
| Sprite đơn của cây và zombie đứng trên mặt đất | `(0.5, 0.08)`, Alignment Custom (`9`). |
| Sprite sheet đã cắt khung | Đặt pivot chân trên từng frame trong Sprite Editor. Cây và zombie cũ dùng `(0.5, 0.10)` trên các frame đang sử dụng. |
| UI, đạn và particle | Pivot giữa `(0.5, 0.5)`. |
| Zombie baked | Dùng pivot chân và PPU riêng theo từng ảnh. Giữ cách căn riêng cho các trạng thái bay của Balloon và Bungee. |

Trong `Assets/Art/`, dùng 100 PPU theo mặc định để khớp lưới 80×100 px. Giữ PPU riêng trên các placeholder cây đã hiệu chỉnh kích thước.

Rà soát pivot thấy các sheet gameplay có pivot riêng theo frame. Bốn sprite đơn pivot giữa trong `PvZSymbolZombies/Art/Plants/` không có tham chiếu GUID trong gameplay. Các thân zombie của gói đã có pivot tùy chỉnh theo điểm chân và vị trí vùng mặt.

## Texture được cắt theo tọa độ pixel lúc chạy

Texture được cắt bằng `Sprite.Create(texture, Rect, …)` phải có cùng chiều rộng và chiều cao sau import trên mọi nền tảng. Quy tắc này áp dụng cho `ZombieHeadArt`, `ZombieBreakParts`, `ZombieFragment`, `RigZombieView.Slice` và `CabbageThrow`. Override Android chỉ được đổi định dạng nén. Giữ `maxTextureSize` và các thiết lập ảnh hưởng kích thước theo cấu hình mặc định để `Rect` tiếp tục cắt đúng vùng pixel.

## Tạo ba Sprite Atlas V2 trong Unity 6000.5.8f1

1. Mở **Edit → Project Settings → Editor**. Trong **Sprite Atlas → Mode**, chọn **Sprite Atlas V2 – Enabled**.
2. Trong Project, chọn **Assets → Create → 2D → Sprite Atlas** ba lần. Unity tạo tệp `.spriteatlasv2`. Đặt tên và kéo thư mục tương ứng vào **Objects for Packing** của từng atlas.

   | Atlas | Thư mục |
   |---|---|
   | `UI` | `Assets/Art/UI/` |
   | `Projectiles` | `Assets/Art/Projectiles/`, gồm `Particles/` |
   | `Symbols` | `Assets/Art/Symbols/` |

3. Chọn **Type → Master**, bật **Include in Build**, tắt **Allow Rotation** và **Tight Packing**, đặt **Padding → 4**.
4. Trong phần cấu hình nền tảng, chọn **Android**, bật **Override for Android** và chọn **RGBA Compressed ETC2 8 bits** (`ETC2_RGBA8`). Nhấn **Apply**, rồi **Pack Preview** để xem sprite được đóng gói.
5. Lưu ba tệp atlas và các tệp `.meta` do Unity tạo. Kiểm tra hiển thị menu, HUD, ký hiệu và đạn trên Android.

[Tài liệu Sprite Atlas của Unity 6000.5](https://docs.unity.com/en-us/engine/6000.5/manual/unity2d/sprite/atlas) · [Thiết lập Inspector](https://docs.unity.com/en-us/engine/6000.0/manual/unity2d/sprite/atlas/sprite-atlas-reference).
