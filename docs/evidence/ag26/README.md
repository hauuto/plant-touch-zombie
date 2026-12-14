# Bằng chứng kiểm chứng AG-26 (Gộp `origin/vyx` vào `AG-25`)

- **Ngày thực hiện**: 14/12/2026 (Unity `6000.5.8f1` URP, Windows)
- **Nhánh**: `antigravity/ag26-vyx-verify`
- **Gộp sạch (0 conflict)**:
  - Cơ sở: `origin/antigravity/ag25-phone-fixes` (`6a265f81dbedc138085c03c6c20507350345464e`)
  - Nhánh gộp: `origin/vyx` (`6a66bea9dba2f41538fb15cbf1a42a951b2c773f` — *"feat(unity): guide Melon-pult in 3-1, improve pool deaths, frost, fire splash and Football head alignment"*)
  - Commit merge: `dd9b6eb977bbd92f6285d3f09bcab1a5c434fbe5` (`MERGE_EXIT=0`, `GameManager.cs` auto-merge sạch)
- **Kết luận**: **ĐẠT** — không hồi quy, 0 lỗi biên dịch, 0 lỗi runtime/exception trong Play Mode, toàn bộ 5 tính năng mới của Vỹ hoạt động đúng và hiển thị tốt.

## 1. Kết quả kiểm thử tự động

| Phép thử | Kết quả | Chi tiết |
|---|---|---|
| Biên dịch Unity 6000.5.8f1 | **ĐẠT** | `ERROR_CS=0` |
| `SpeculativeRecognitionSelfTest.Run` | **ĐẠT** | `5/5 PASS` |
| `AudioSettingsSelfTest.Run` | **ĐẠT** | `9/9 PASS` |
| `Ag20DiagnosticsAndCapture.RunAllSelfTestsAndInspect` | **ĐẠT** | `20/20 suites` (`143/143`, tổng `157/157`), `C5_ZombieTextureAndroidOverrides: 694/694`, `AUDIT_FAILURES=0` |
| `AiStrokeGameplayCheck.Run` | **ĐẠT** | `PASSED`, `13/15` top-1, `laneCommandsVerified=5`, ONNX SHA-256 `7c1ddf3cc85a7fad034fa3c25b6fdd425c23165823ec973fb1fd37e5660d1675` |
| `AnimatedZombieGameplayCheck.Run` | **ĐẠT** | `EXIT=0` (gồm cả ca thứ 3 Vỹ bổ sung cho DuckyTube chết sát mép hồ nước) |
| `Ag23SettingsStatsVerify.Run` | **ĐẠT** | `EXIT=0` (đồng bộ tắt tiếng, `Time.timeScale=0/1`, thống kê online/offline) |
| `Ag26VyxVerify.Run` | **ĐẠT** | `EXIT=0`, `consoleErrors=0`, `consoleExceptions=0` |

## 2. Ảnh bằng chứng Play Mode (`docs/evidence/ag26/`)

| Tệp ảnh | Nội dung đã kiểm chứng trực quan |
|---|---|
| `guide_3_1_16x9.jpg` | Hướng dẫn `FirstLevelGuide` màn 3-1 (Dưa Hấu) ở 16:9: chữ Việt sắc nét, hình `MelonPult.png` + quỹ đạo đạn vòng cầu rõ ràng, đóng gọn và bắn tiếp bình thường. |
| `guide_3_1_22x9.jpg` | Hướng dẫn màn 3-1 ở màn hình dài 22:9: không cắt chữ, không lộ viền thế giới bên trái/phải (`CameraFitter2D` AG-25 tương thích tốt). |
| `pool_death_3_2.jpg` | Màn 3-2: `DuckyTube` chết trong hồ nước bắn tóe nước xanh, chìm qua waterline mask, đầu rơi kèm bọt khí và dọn sạch sau hoạt ảnh (`diedInPool=True, cleanedUp=True`). |
| `frost_active.jpg` | Đậu băng hạ `Basic` làm đóng băng `Buckethead`: hiện popup `"LÀM CHẬM!"`, phủ xanh + 8 bông tuyết + sương lạnh dưới chân (`frostActive=True, basicDiedCleanly=True`). |
| `frost_thawed.jpg` | Sau khi hết thời gian làm chậm, `Buckethead` tan băng trở lại màu da thường, không còn hạt/tuyết sót lại (`thawed=True`). |
| `fire_splash.jpg` | Màn 5-5 (Đậu lửa trên mái nhà): vụ nổ lửa cam/vàng `JuiceManager.SpawnFireBlast` hiển thị rõ và gây sát thương lan sang zombie kế bên (`hp1: 3->1, hp2: 3->2`). |
| `football_head_normal.jpg` | Zombie Football di chuyển bình thường: mặt xanh và ký hiệu nằm chính giữa khung mũ bảo hiểm đỏ. |
| `football_head_hit.jpg` | Zombie Football khi trúng đạn: đầu cũ tách rơi sạch phía sau mũ, ký hiệu mới hiện đúng tâm mũ (`hp: 6->5`). |

## 3. Đánh giá rủi ro mã nguồn (`6a66bea`)

| Tệp / Dòng | Hạng mục rủi ro | Mức độ | Nhận xét |
|---|---|---|---|
| `ZombieFrost.cs` (L41, L52, L11, L84-101) | (a) `timeScale=0`, (b) rò rỉ, (c) GC | Thấp | Dùng `Time.deltaTime` (tạm dừng đúng khi `Time.timeScale=0`); gắn làm child của zombie và `Die()`/`EndCombat()` gọi `ClearSlow()` nên không rò rỉ khi chết hay vào nhà (`HouseEntry`); mảng cố định `SpriteRenderer[11]` không cấp phát mỗi khung hình; sprite static đặt `HideAndDontSave`. |
| `PoolLilyPad.cs` (L14, L20-26, L45-57) | (a) `timeScale=0`, (b) rò rỉ, (c) GC | Thấp | Dùng `Time.time` (dừng khi `timeScale=0`), không cấp phát trong `Update()`, hủy cùng `_poolLilyPads` khi dọn màn. Ghi chú nhỏ: `softShadow` (L23) không đặt `HideAndDontSave` như `ripple` (L63, L76) nhưng chỉ tạo 1 lần tĩnh. |
| `JuiceManager.cs` (L146, L185-204) | (a) `timeScale=0`, (b) coroutine | Thấp | `SpreadFlame` chờ theo `Time.time` (dừng khi `timeScale=0`), tối đa `0,16s` / 28 bước, tái sử dụng 1 `_firePs` (`maxParticles=192`). Nếu đổi màn trong đúng `0,16s` khi `JuiceManager` chưa bị hủy có thể phát vài hạt ngắn ở tọa độ cũ (không lỗi). |
| `RigZombieView.cs` (L199-243, L267-398) | (a) `timeScale=0`, (b) rò rỉ, (c) GC | Thấp | `BeginSinking()` tạo `Waterline` `SpriteMask` dưới `root` (hủy cùng zombie) và chỉ gọi `GetComponentsInChildren<SpriteRenderer>` 1 lần lúc chết; `Sink()` dùng `age` tích lũy từ `Time.deltaTime`. |
| `PlantController.cs` (L157, L285-302) | (a) `timeScale=0`, (c) GC | Thấp | `GetComponent<SpriteRenderer>()` chỉ gọi khi đổi làn (`UpdateSurface`), không gọi trong `Update`; `PoolLilyPad.Lift` dùng `Time.time`. |
| `FirstLevelGuide.cs` (L29-32, L162-180) | (d) Độ phân giải / aspect, (e) `CameraFitter2D` | Thấp | Dùng `Resources.Load<Texture2D>("FirstLevelGuide/MelonPult")` (`592.588` byte), định vị theo `RectTransform` trong `CanvasScaler`, không phụ thuộc pixel màn hình; tương thích `CameraFitter2D` AG-25 (đã chụp 16:9 và 22:9). |
| `Football.asset` & `RigZombieView.Head.cs` (L235-263) | Ảnh hưởng Android texture / Rect | Thấp | Chỉ gắn `faceStyle` (`Classic.asset`), không đổi kích thước texture hay Rect nguồn (`C5_ZombieTextureAndroidOverrides` giữ nguyên `694/694`). |
| `AnimatedZombieGameplayCheck.cs` (L452-468) | Chất lượng kiểm thử | Không | Vỹ **tăng cường** (không làm yếu) kiểm thử bằng ca thứ 3 kiểm tra `DuckyTube` đi bộ tới mép hồ, chết sát mép nước vẫn tạo `SpriteMask` waterline và trượt vào hồ (`Ground shadow` tắt). |

## 4. Bản build APK AG-26

- **Tên tệp**: `unity/Builds/plant-touch-zombie-2026-12-14-ag26.apk` (nằm ngoài Git)
- **Loại**: Development Build ARM64 (`PTZ_ANDROID_BUDGET=1`), package `com.hauuto.planttouchzombie`
- **Dung lượng**: `202.959.859` byte
- **SHA-256**: `4B5142338069F0C3D6891DDB3C0B69A7C8411A7D7CE32BD09352653305073B03`
- **Commit build**: `042f6eec0eeb384c282f5f980876472104e8a9cb`
- **Tree**: `62f0c74817dca66c190bd2e8de50f999f277701a`
- **Cây `unity/`**: `7c407de950d61b0a042c28817258ccacec932165`
- **Cấu hình cục bộ lúc build**: `api_config.json` có sẵn (`https://memory-sweeper-iuh.eastasia.cloudapp.azure.com`), `symbol_dinov2s.onnx` SHA-256 `7C1DDF3CC85A7FAD034FA3C25B6FDD425C23165823EC973FB1FD37E5660D1675`.
- **4 APK dự phòng (AG-22, AG-23, AG-24, AG-25)**: đã xác minh SHA-256 nguyên vẹn sau khi build.
