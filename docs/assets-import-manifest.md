
# Manifest ảnh placeholder

Nguồn trực tiếp của sáu PNG là `pvz-placeholders.zip` do Hậu cung cấp. Cột PvZ_Assets ghi nhóm nguồn tham chiếu từ khảo sát trước. THIẾU xác nhận nguồn gốc từng byte của PNG trong ZIP.

| Hạng mục | Nguồn tham chiếu trong PvZ_Assets | Tệp đích trong repo | Trạng thái | Ghi chú |
|---|---|---|---|---|
| Đậu đôi | `PvZ_Complete_Assets_v3.zip`, `PeaShooter.reanim` và các PNG đi kèm | `unity/Assets/Art/Plants/Repeater/Frames/` | Đã tích hợp | 24 khung chờ, 2 nhịp bắn cách nhau 0,15 giây. Mỗi viên trúng gây 1 sát thương. |
| Dưa hấu | `reanim/Melonpult.reanim` và nhóm PNG Melonpult | `unity/Assets/Art/Plants/MelonPult/PvZPlaceholder/MelonPult_placeholder.png` | BẢN TẠM (đã gắn) | Đã gắn vào `MelonPult.asset` (AG-11). |
| Nấm thẳng | `reanim/FumeShroom.reanim` và nhóm PNG FumeShroom | `unity/Assets/Art/Plants/StraightShroom/PvZPlaceholder/StraightShroom_placeholder.png` | BẢN TẠM (đã gắn) | Đã gắn vào `StraightShroom.asset` (AG-11). |
| Nấm cầu | `reanim/PuffShroom.reanim` và nhóm PNG PuffShroom | `unity/Assets/Art/Plants/LobShroom/PvZPlaceholder/LobShroom_placeholder.png` | BẢN TẠM (đã gắn) | Đã gắn vào `LobShroom.asset` (AG-11); chờ Vỹ thiết kế lại. |
| Cây Bắp cải | `reanim/Cabbagepult.reanim` và nhóm PNG Cabbagepult | `unity/Assets/Art/Plants/CabbagePult/PvZPlaceholder/CabbagePult_placeholder.png` | BẢN TẠM (đã gắn) | Đã gắn vào `CabbagePult.asset` và hiệu chỉnh PPU=237 (AG-13). |
| Đạn bắp cải | `reanim/Cabbagepult_cabbage.png` | `unity/Assets/Art/Projectiles/PvZPlaceholder/Projectile_Cabbage.png` | BẢN TẠM (đã gắn) | Đã gắn vào `CabbagePult.asset` (AG-11). |
| Đạn dưa hấu | `reanim/Melonpult_melon.png` | `unity/Assets/Art/Projectiles/PvZPlaceholder/Projectile_Melon.png` | BẢN TẠM (đã gắn) | Đã gắn vào `MelonPult.asset` (AG-11). |
| Đạn bào tử Nấm cầu | `particles/PuffShroom_puff1.png` | `unity/Assets/Art/Projectiles/PvZPlaceholder/Projectile_Spore.png` | OK | Nhập từ `PvZ_Assets@8ba94e9` và gắn vào `LobShroom.asset` thay `FirePea` (AG-15). |
| Lá sen, bọt nước, bóng cây | `reanim/LilyPad_body.png`, `splash1..6.png`, `splash_1..4.png`, `images/whitewater*.png`, `images/plantshadow.png` | `unity/Assets/Art/Water/PvZ/` | OK | Nhập từ `PvZ_Assets@8ba94e9` và gắn vào `PvZWaterAssets.asset` (AG-13). |
| Hiệu ứng âm thanh | `sounds/plant.ogg`, `throw.ogg`, `melonimpact.ogg`, `splat.ogg`, `puff.ogg`, `fume.ogg`, `plant_water.ogg`, `zombie_entering_water.ogg`, `zombiesplash.ogg` | `unity/Assets/Audio/SFX/` | OK | Đã nhập đủ SFX bắn/trúng lob, nấm (AG-11) và nước (AG-13); `DecompressOnLoad`. |
| Nhạc nền | `sounds/mainmusic.mo3` | — | THIẾU | Chưa chuyển đổi. |

Đã hoàn tất gắn trong Unity ở vòng AG-11 (Import Settings Sprite 2D Single PPU 100, pivot `(0.5, 0.1)` cho cây / `(0.5, 0.5)` cho đạn, Max Size 512, không Read/Write; SFX DecompressOnLoad).
