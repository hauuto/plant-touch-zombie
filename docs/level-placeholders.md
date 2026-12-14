# Ghi chú Placeholder và Quy tắc chia đợt cho 30 màn (`levels.json`)

Tài liệu này ghi lại mọi sprite/prefab thay thế tạm thời, quy tắc chia đợt và các hành vi đặc biệt chưa cài khi tạo 5 asset cây mới, 11 asset zombie/boss mới và 30 asset `unity/Assets/Data/Levels/Map{m}/M{m}S{s}.asset` theo thiết kế 11/12/2026.

## 1. Asset dữ liệu 5 cây mới (`unity/Assets/Data/Plants/`)

Tất cả 5 cây mới đã có **asset dữ liệu `PlantData` riêng** (đúng sát thương, kiểu đạn `Straight`/`Lob`, `projectileFlightTime`, `laneBound`, splash); hình ảnh/âm thanh tạm dùng lại từ cây gần nhất:

| Asset `PlantData` | Thông số chính | Sprite/Animator tạm dùng từ |
|---|---|---|
| `Repeater.asset` (Đậu đôi) | Straight, dmg 2, 1 mục tiêu | Đã gắn `Repeater_placeholder.png` (PPU 200, 1.00× Peashooter, AG-13) |
| `CabbagePult.asset` (Bắp cải) | 1 HP khi chạm đích, bay 0,7 giây sau khi rời giỏ | `CabbageThrow` dùng ảnh cây 175 × 144 px, PPU 237. Giữ kích thước và pivot nếu thay ảnh hoặc cập nhật các điểm cắt trong `Bind`. [Video màn 3-3](evidence/cabbage/throw.mp4) · [Tốc độ 0,5×](evidence/cabbage/throw-half-speed.mp4) |
| `MelonPult.asset` (Dưa hấu) | Lob, dmg 2, splash 2 (dmg 1), flight 1.2s | Đã gắn `MelonPult_placeholder.png` (PPU 258, 1.15× Peashooter, AG-13) + `Projectile_Melon.png` + `throw`/`melonimpact` |
| `StraightShroom.asset` (Nấm thẳng) | Straight, dmg 2, `laneBound=true` | Đã gắn `StraightShroom_placeholder.png` (PPU 270, 1.00× Peashooter, AG-13) + `fume.ogg` |
| `LobShroom.asset` (Nấm cầu) | Lob, dmg 2, flight 1.2s, `adjacentLaneSplash=1`, `laneBound=true` | Đã gắn `LobShroom_placeholder.png` (PPU 233, 1.00× Peashooter, AG-13) + `puff.ogg`/`splat.ogg` |

Với các màn `playerPicksPlants = true` (`1-6`, `3-5`, `3-6`, `5-5`, `5-6`), `heroPlants` gán sẵn cây mặc định để màn luôn có ≥1 cây hợp lệ trước khi có UI chọn cây.

## 2. Asset dữ liệu 7 zombie thường mới + 4 boss mới (`unity/Assets/Data/Zombies/`)

**Cập nhật tích hợp trên `vyx`:** cả 11 loại dưới đây đã dùng ảnh thật từ gói `PvZ_All_18_Zombies_15Symbols_PNG.zip`, gồm các trạng thái đặc biệt. `bakedVisuals` được ưu tiên khi sinh zombie; sprite/animator/prefab tham chiếu cũ trong bảng chỉ còn là nguồn kích thước/âm thanh hoặc fallback, không phải hình hiển thị của 11 loại mới. Xem [tích hợp zombie](zombie-gameplay-integration.md).

Tất cả 11 zombie/boss mới đã có **asset dữ liệu `ZombieData` riêng** (đúng máu, tốc độ nền, `movementTerrain`, `smashPhases`); hình ảnh tạm dùng lại từ zombie gần nhất (chỉ cần đổi `defaultSprite` / `faceVisualPrefab` / `animatorController` trên `.asset`, không cứng trong code):

| Asset `ZombieData` | Máu / Tốc độ / Địa hình | Visual tạm dùng từ | Hành vi đặc biệt CHƯA cài (làm vòng sau) |
|---|---|---|---|
| `Newspaper.asset` (Đọc báo) | 3 / 0.7 / Land | `Conehead.asset` | Đã cài: phá báo ở nét đầu → tốc độ 1.8 |
| `DuckyTube.asset` (Phao) | 2 / 0.7 / Water | `Basic.asset` | Đã cài: chỉ sinh ở làn Water |
| `Snorkel.asset` (Ống thở) | 2 / 0.4 / Water | `Conehead.asset` | Đi bộ trên bờ, xuống hồ lặn 3 giây, nổi 3 giây với ký hiệu mới. |
| `Balloon.asset` (Bong bóng) | 2 / 0.9 / Flying | `Pogo.asset` (`hops=false`) | Đã cài: nét đầu chọc bóng → đi bộ Land hoặc Water |
| `ScreenDoor.asset` (Cửa chắn) | 4 / 0.6 / Land | `Buckethead.asset` | Đã cài: miễn sát thương lan và mục tiêu phụ đa mục tiêu |
| `Bungee.asset` (Nhảy dù) | 2 / 0.7 (tạm) / Land | `Imp.asset` | Đã cài: rơi giữa sân 0.5s rồi thả 1 Imp (`M5S2` MidField) |
| `BombCart.asset` (Xe mìn) | 5 / 0.5 / Land | `Buckethead.asset` | Đã cài: nổ khi chết, diệt zombie thường trong 1 ô (không diệt boss) |
| `BossShroomGargantuar.asset` | 14 / 0.2 / Land, `[0.75, 0.4]` | `Gargantuar.asset` | Đã cài: phun bào tử ẩn ký hiệu 2.5s mỗi pha đập |
| `BossShark.asset` | 20 / 0.2 / Water, `[0.6]` | `Gargantuar.asset` | Đã cài: `SubmergeCycle` 3s lặn mỗi 6s, nổi sinh 2 Phao |
| `BossFogGargantuar.asset` | 16 / 0.2 / Land, `[0.8, 0.55, 0.3]` | `Gargantuar.asset` | Đã cài: phủ sương kín sân 3s mỗi pha đập |
| `BossZomboss.asset` | 26 / 0.2 / Land, `[0.5]` | `Gargantuar.asset` | Đã cài: 2 pha 13+13, bất động 2s, cầu băng 4s (chu kỳ 10s), thả Imp nhảy dù mỗi 8s |

## 3. Placeholder nền map (`mapTheme`)

| Map | Asset đang dùng | Ghi chú |
|---|---|---|
| Map 1 (Vườn ngày) | `Assets/PvZSymbolZombies/Art/Maps/01_Lawn_Day.jpg` | Nền thật |
| Map 2 (Vườn đêm) | `Assets/PvZSymbolZombies/Art/Maps/02_Lawn_Night.jpg` | Nền thật |
| Map 3 (Sông) | `Assets/Art/Backgrounds/map3_pool_day.jpg` | Nền dẫn xuất từ `background3.jpg` và `pool.jpg`. Từ CD-01: nền 1560×650, lưới sáu làn (xem mục "Hồ bơi 6 làn"). Mép nước tại y=300 và 464 px. [Ảnh đối chiếu](evidence/map3-pool-lanes.jpg). |
| Map 4 (Sông tối) | `Assets/Art/Backgrounds/map4_pool_night.jpg` | Nền dẫn xuất từ `background4.jpg` và `pool_night.jpg`, cùng ranh giới nước với Map 3. [Ảnh đối chiếu](evidence/map4-pool-lanes.jpg). |
| Map 5 (Nóc nhà) | `Assets/PvZSymbolZombies/Art/Maps/03_Roof_Day.jpg` | Nền thật |

## 4. Quy tắc chia đợt (từ mục 8 & mục 9)

- **Map thường** (Map 1, Map 3, Map 5 trừ màn `5-4`): **8 đợt**, `delayBeforeWave = [9, 8, 7, 6, 5, 7, 6, 5]`. Đợt 5 đặt `isHugeWave = true`; đợt 8 đặt `isHugeWave = true, isFinalWave = true`.
- **Map có nấm** (Map 2, Map 4, và màn `5-4`): **6 đợt**, `delayBeforeWave = [8, 7, 6, 6, 5, 5]`. Đợt 3 đặt `isHugeWave = true`; đợt 6 đặt `isHugeWave = true, isFinalWave = true`.
- **Phân bổ số lượng**: Mỗi đợt có tối thiểu 1 zombie; phần dư chia theo trọng số tăng dần về đợt lớn và đợt cuối. Tổng số zombie của mỗi màn khớp chính xác cột **Con** trong bảng mục 8.
- **Boss**: Các màn 6 (`1-6`, `2-6`, `3-6`, `4-6`, `5-6`) đặt 1 Boss vào **đợt cuối**.

## 5. Điểm mơ hồ & danh sách ứng viên chọn cây (`PlantPickerRules`)

- **Danh sách ứng viên chọn cây (`playerPicksPlants = true`)** đặt tại một chỗ duy nhất `PlantPickerRules.cs`:
  - **Màn 1-6**: chọn 1 trong 3 cây (`Peashooter`, `SnowPea`, `Threepeater`).
  - **Màn 3-5, 3-6**: chọn cặp gồm 1 cây đạn thẳng (`SnowPea`, `Threepeater`, `FirePeashooter`, `Repeater`) và 1 cây đạn vòng cầu (`CabbagePult`, `MelonPult`).
  - **Màn 5-5, 5-6**: chọn 1 trong 8 cây (`Peashooter`, `SnowPea`, `Threepeater`, `FirePeashooter`, `Repeater`, `CabbagePult`, `MelonPult`, `StraightShroom` — tất cả trừ `LobShroom`).
- **Hai làn nước ở Map 3 & Map 4**: Lúc lập tài liệu, sân có 5 làn (từ CD-01 map 3 và 4 có 6 làn, `[Land, Land, Water, Water, Land, Land]`), tài liệu ghi "Hai làn giữa là nước" nhưng không chỉ rõ cặp làn nào. Mặc định đặt ở làn 3 và 4 tính từ trên xuống — chỉ số `2` và `3` (`[Land, Land, Water, Water, Land]`), định nghĩa tại hằng số `LevelData.DefaultWaterMapLaneTerrain`.
- **Tốc độ `Bungee` (Nhảy dù)**: Tài liệu ghi tốc độ `—` (vì rơi vào giữa sân); tạm đặt `speedMultiplier = 0.7` cho tới khi cài cơ chế rơi giữa sân.

## Ảnh thay thế đã có trong repo

Gói Hậu cung cấp có sprite tạm cho `Repeater`, `MelonPult`, `StraightShroom`, `LobShroom` và sprite đạn bắp cải, dưa hấu. Sprite cây Bắp cải: **THIẾU**. Đây là các tệp thay thế dự kiến cho tham chiếu Peashooter/FirePeashooter ở trên. Chúng chưa gắn vào game cho tới khi AG-11 chạy. Đường dẫn từng PNG nằm trong [manifest](assets-import-manifest.md).

## Hồ bơi 6 làn (CD-01, 2026-12-14)

Áp dụng cho map 3 và 4. Map 1, 2 và 5 giữ 5 làn. Số đo theo pixel của ảnh nền 1560×650, 100 pixel/đơn vị, mép trên ở world Y = 3.

| Làn | Loại | Dải ảnh (y, px) | Chân/tâm làn (world Y) |
| --- | --- | --- | --- |
| 1 | Cỏ | 66–170 | 1,42 |
| 2 | Cỏ | 170–263 | 0,50 |
| 3 | Nước | 300–381 | −0,70 |
| 4 | Nước | 381–463 | −1,50 |
| 5 | Cỏ | 466–547 | −2,35 |
| 6 | Cỏ | 547–636 | −3,15 |

Thành hồ: 264–299 px. Mép dưới: từ 637 px. Lá sen dùng scale 0,90 và lệch phải cây 0,13 đơn vị. Cây trên lá sen giữ kích thước như trên cạn, gốc cây đặt trên lá; lá và tay ném được phép chìa ra ngoài.
