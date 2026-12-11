
# Manifest ảnh placeholder

Nguồn trực tiếp của sáu PNG là `pvz-placeholders.zip` do Hậu cung cấp. Cột PvZ_Assets ghi nhóm nguồn tham chiếu từ khảo sát trước. THIẾU xác nhận nguồn gốc từng byte của PNG trong ZIP.

| Hạng mục | Nguồn tham chiếu trong PvZ_Assets | Tệp đích trong repo | Trạng thái | Ghi chú |
|---|---|---|---|---|
| Đậu đôi | `reanim/PeaShooter.reanim` và nhóm PNG PeaShooter | `unity/Assets/Art/Plants/Repeater/PvZPlaceholder/Repeater_placeholder.png` | BẢN TẠM | Chờ Vỹ thay. |
| Dưa hấu | `reanim/Melonpult.reanim` và nhóm PNG Melonpult | `unity/Assets/Art/Plants/MelonPult/PvZPlaceholder/MelonPult_placeholder.png` | BẢN TẠM | Chờ gắn trong Unity. |
| Nấm thẳng | `reanim/FumeShroom.reanim` và nhóm PNG FumeShroom | `unity/Assets/Art/Plants/StraightShroom/PvZPlaceholder/StraightShroom_placeholder.png` | BẢN TẠM | Chờ gắn trong Unity. |
| Nấm cầu | `reanim/PuffShroom.reanim` và nhóm PNG PuffShroom | `unity/Assets/Art/Plants/LobShroom/PvZPlaceholder/LobShroom_placeholder.png` | BẢN TẠM | Chờ Vỹ thiết kế lại. |
| Cây Bắp cải | `reanim/Cabbagepult.reanim` và nhóm PNG Cabbagepult | — | THIẾU | ZIP không có sprite cây. |
| Đạn bắp cải | `reanim/Cabbagepult_cabbage.png` | `unity/Assets/Art/Projectiles/PvZPlaceholder/Projectile_Cabbage.png` | BẢN TẠM | Lấy từ ZIP, chờ gắn trong Unity. |
| Đạn dưa hấu | `reanim/Melonpult_melon.png` | `unity/Assets/Art/Projectiles/PvZPlaceholder/Projectile_Melon.png` | BẢN TẠM | Lấy từ ZIP, chờ gắn trong Unity. |
| Hiệu ứng âm thanh | `sounds/*.ogg` | `unity/Assets/Audio/` | THIẾU | Gói cung cấp chỉ có PNG. |
| Nhạc nền | `sounds/mainmusic.mo3` | — | THIẾU | Chưa chuyển đổi. |

Việc cần làm bằng Unity (AG-11): gắn sprite vào PlantData/prefab, đặt Import Settings, commit .meta
