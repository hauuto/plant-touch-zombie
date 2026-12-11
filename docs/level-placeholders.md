# Ghi chú Placeholder và Quy tắc chia đợt cho 30 màn (`levels.json`)

Tài liệu này ghi lại mọi asset thay thế tạm thời, quy tắc chia đợt và các điểm chưa chốt khi tạo bảng dữ liệu `unity/Assets/Data/LevelTable/levels.json` và 30 asset `unity/Assets/Data/Levels/Map{m}/M{m}S{s}.asset` theo thiết kế 11/12/2026.

## 1. Placeholder cây chính (`PlantData`)

Project hiện chỉ có 4 asset cây: `Peashooter`, `SnowPea`, `Threepeater`, `FirePeashooter`. Năm cây mới trong thiết kế tạm ánh xạ như sau trong `LevelTableGenerator`:

| Tên trong thiết kế (`levels.json`) | Asset thay thế tạm | Ghi chú |
|---|---|---|
| `Repeater` (Đậu đôi) | `FirePeashooter.asset` | Cùng đạn thẳng sát thương 2; chưa có asset Đậu đôi |
| `CabbagePult` (Bắp cải) | `Peashooter.asset` | Cùng sát thương 1 đơn mục tiêu; chưa có đường đạn vòng cầu |
| `MelonPult` (Dưa hấu) | `FirePeashooter.asset` | Cùng sát thương 2, splash 2 mục tiêu; chưa có đường đạn vòng cầu |
| `StraightShroom` (Nấm thẳng) | `Peashooter.asset` | Cùng đạn thẳng đơn mục tiêu; chưa có cơ chế theo làn & sát thương 2 |
| `LobShroom` (Nấm cầu) | `FirePeashooter.asset` | Cùng sát thương 2 & lan sang lân cận; chưa có đường đạn vòng cầu & theo làn |

Với các màn `playerPicksPlants = true` (`1-6`, `3-5`, `3-6`, `5-5`, `5-6`), `heroPlants` vẫn gán sẵn cây mặc định (1 cây cho `1-6`, `5-5`, `5-6`; cặp `Threepeater + MelonPult` cho `3-5`, `3-6`) để màn luôn có ít nhất 1 cây hợp lệ trước khi có UI chọn cây.

## 2. Placeholder zombie & boss (`ZombieData`)

Project hiện có 7 asset zombie: `Imp`, `Basic`, `Pogo`, `Conehead`, `Buckethead`, `Football`, `Gargantuar`. Các loại mới tạm ánh xạ như sau:

| Tên trong thiết kế (`levels.json`) | Asset thay thế tạm | Ghi chú |
|---|---|---|
| `Newspaper` (Đọc báo, 3 máu) | `Conehead.asset` | Cùng 3 máu, tốc độ nền 0.7 |
| `DuckyTube` (Phao, 2 máu, nước) | `Basic.asset` | Cùng 2 máu, tốc độ 0.7 |
| `Snorkel` (Ống thở, 3 máu, lặn) | `Conehead.asset` | Cùng 3 máu, tốc độ 0.7 |
| `Balloon` (Bong bóng, 2 máu, bay) | `Pogo.asset` | Cùng 2 máu, tốc độ nhanh |
| `ScreenDoor` (Cửa chắn, 4 máu) | `Buckethead.asset` | Zombie giáp gần nhất (5 máu) |
| `Bungee` (Nhảy dù, 2 máu) | `Imp.asset` | Vai trò thả quân nhanh |
| `BombCart` (Xe mìn, 5 máu) | `Buckethead.asset` | Cùng 5 máu |
| `BossShroomGargantuar` (Boss map 2) | `Gargantuar.asset` | Tạm dùng boss hiện có |
| `BossShark` (Boss map 3) | `Gargantuar.asset` | Tạm dùng boss hiện có |
| `BossFogGargantuar` (Boss map 4) | `Gargantuar.asset` | Tạm dùng boss hiện có |
| `BossZomboss` (Boss map 5) | `Gargantuar.asset` | Tạm dùng boss hiện có |

## 3. Placeholder nền map (`mapTheme`)

| Map | Asset đang dùng | Ghi chú |
|---|---|---|
| Map 1 (Vườn ngày) | `Assets/PvZSymbolZombies/Art/Maps/01_Lawn_Day.jpg` | Nền thật |
| Map 2 (Vườn đêm) | `Assets/PvZSymbolZombies/Art/Maps/02_Lawn_Night.jpg` | Nền thật |
| Map 3 (Sông) | `Assets/PvZSymbolZombies/Art/Maps/01_Lawn_Day.jpg` | **Placeholder** (chưa có nền Sông ngày) |
| Map 4 (Sông tối) | `Assets/PvZSymbolZombies/Art/Maps/02_Lawn_Night.jpg` | **Placeholder** (chưa có nền Sông tối) |
| Map 5 (Nóc nhà) | `Assets/PvZSymbolZombies/Art/Maps/03_Roof_Day.jpg` | Nền thật |

## 4. Quy tắc chia đợt (từ mục 8 & mục 9)

- **Map thường** (Map 1, Map 3, Map 5 trừ màn `5-4`): **8 đợt**, `delayBeforeWave = [9, 8, 7, 6, 5, 7, 6, 5]`. Đợt 5 đặt `isHugeWave = true`; đợt 8 đặt `isHugeWave = true, isFinalWave = true`.
- **Map có nấm** (Map 2, Map 4, và màn `5-4`): **6 đợt**, `delayBeforeWave = [8, 7, 6, 6, 5, 5]`. Đợt 3 đặt `isHugeWave = true`; đợt 6 đặt `isHugeWave = true, isFinalWave = true`.
- **Phân bổ số lượng**: Mỗi đợt có tối thiểu 1 zombie; phần dư chia theo trọng số tăng dần về đợt lớn và đợt cuối (`[0.07, 0.08, 0.10, 0.11, 0.18, 0.10, 0.11, 0.25]` cho 8 đợt; `[0.10, 0.12, 0.20, 0.14, 0.16, 0.28]` cho 6 đợt). Tổng số zombie của mỗi màn khớp chính xác cột **Con** trong bảng mục 8.
- **Boss**: Các màn 6 (`1-6`, `2-6`, `3-6`, `4-6`, `5-6`) đặt 1 Boss vào **đợt cuối**.
- **Interval**: `0.9s` cho đợt lớn/cuối, `2.2s` cho đợt thường (`0s` khi entry chỉ có 1 con).

## 5. Điểm mơ hồ trong tài liệu đã ghi nhận

- **Hai làn nước ở Map 3 & Map 4**: Sân có 5 làn (chỉ số 0..4), tài liệu ghi "Hai làn giữa là nước" nhưng không chỉ rõ cặp làn nào trong 5 làn. Mặc định đặt ở làn 3 và 4 tính từ trên xuống — chỉ số `2` và `3` (`[Land, Land, Water, Water, Land]`), định nghĩa tại hằng số `LevelData.DefaultWaterMapLaneTerrain`.
- **Tương thích `ApiClient` / Backend**: PR này không sửa `ApiClient.cs` hay `backend/`. `GameManager.BuildRunReport` tạm tính `level = (mapIndex - 1) * 6 + stageIndex`, trong khi `ApiClient` hiện kẹp `1..6` và backend hiện chỉ nhận `1..6`. Do đó **chưa build APK ra ngoài** từ PR này cho tới khi hợp nhất tách `(map, stage)` ở backend/client.
