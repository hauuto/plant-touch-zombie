# AG-17 Visual Evidence Screenshots (1920×1080 / 2400×1080 Play Mode)

Ảnh chụp thực tế từ Camera chính (`JPG` chất lượng 85, mọi ảnh `< 350 KB`) trên nhánh `fix/fog-visible-roof-lanes` bằng `unity/Assets/Editor/EvidenceCapture.cs`.

## Số đo độ sáng sương Map 4 (thang 0–255, bật vs tắt trên cùng 1 frame đóng băng)

| Màn | Trước sửa (AG-16) | Vòng 1 (`0.48/0.24`, `0.14/0.07`) | Vòng 2 — Chốt (`0.48/0.24`, `0.08/0.04`) | Tiêu chí |
|---|---|---|---|---|
| **4-4 (Gameplay fog)** — Vùng phải 40% | `+11.34` | `+84.22` | **`+84.23`** | `>= 25` (**ĐẠT**) |
| **4-4 (Gameplay fog)** — Vùng trái 60% | `+0.09` | `+2.10` | **`+2.10`** | `< 3` (**ĐẠT**) |
| **4-2 (Decorative mist)** — Vùng phải 40% | `+4.15` | `+25.89` | **`+14.34`** | `8..18` (**ĐẠT**) |
| **4-2 (Decorative mist)** — Vùng trái 60% | `+0.03` | `+0.64` | **`+0.36`** | Sạch (**ĐẠT**) |

## Danh sách ảnh

| Tệp ảnh | Kích thước | Màn | Cây đã đặt | Điều cần kiểm tra |
|---|---|---|---|---|
| `stage_4-4_fog_on.jpg` | 1920×1080 (221 KB) | 4-4 (Sông tối — sương BẬT) | Nấm thẳng (làn 2 & 3), Nấm cầu (làn 4) | Màn sương trắng-xanh phủ rõ 40% bên phải từ trên xuống dưới, mép trái mờ gợn sóng; zombie bên trái hiện rõ ký hiệu; zombie trong sương thấy mờ thân/chân và đã ẩn ký hiệu. |
| `stage_4-4_fog_off.jpg` | 1920×1080 (250 KB) | 4-4 (Sông tối — sương TẮT) | Giống hệt `stage_4-4_fog_on.jpg` (cùng 1 frame đóng băng) | Ảnh đối chứng để đo chênh độ sáng (`+84.23` vùng phải, `+2.10` vùng trái). |
| `stage_4-2_decorative_mist.jpg` | 1920×1080 (248 KB) | 4-2 (Sông tối — sương trang trí) | Nấm thẳng (làn 2 & 3), Nấm cầu (làn 4) | Lớp sương nhẹ (`+14.34`) nằm DƯỚI thân/ký hiệu zombie (`sortingOrder 15..16 < 20..106`); ký hiệu các zombie đứng trong vùng sương đọc sắc nét 100%. |
| `stage_5-5_roof_5lanes.jpg` | 1920×1080 (247 KB) | 5-5 (Mái nhà) | Peashooter (làn 1 & 5), Repeater (làn 2), CabbagePult (làn 3), MelonPult (làn 4) | `RoofMapLaneFeetY = { 0.75, -0.05, -0.85, -1.65, -2.45 }`: cả 5 cây đứng gọn trên mái ngói đỏ (không còn nổi trên trời xanh), 45/45 ô nằm trên ngói. |
| `stage_1-3_map1_5lanes.jpg` | 1920×1080 (340 KB) | 1-3 (Vườn ngày) | Peashooter (1 & 5), SnowPea (2), Threepeater (3), Repeater (4) | Kiểm hồi quy: Map 1 giữ nguyên `StandardLaneFeetY`, không đổi. |
| `stage_3-2_map3_5lanes.jpg` | 1920×1080 (342 KB) | 3-2 (Hồ ngày) | Peashooter (1 & 5), Repeater (2), CabbagePult (3), MelonPult (4) | Kiểm hồi quy: Map 3 giữ nguyên `PoolMapLaneFeetY` và 2 lá sen cố định trong hồ. |
| `menu_picker_5-5_16x9.jpg` | 1920×1080 (226 KB) | Menu chọn cây 5-5 (16:9) | Chọn `Nấm thẳng` (cây `laneBound`) | Bảng 8 thẻ cây sạch, không chồng lấn; thanh thông số phía dưới hiện đủ Sát thương, Đạn, Bám làn + mô tả 1 dòng tiếng Việt. |
| `menu_picker_5-5_20x9.jpg` | 2400×1080 (258 KB) | Menu chọn cây 5-5 (20:9) | Chọn `Nấm thẳng` (cây `laneBound`) | Xác nhận bố cục 20:9 không tràn, không chồng lấn, đọc rõ thông số. |
