# Bằng chứng AG-21 (2026-12-13, sau merge PR #50 `vyx`)

- **Nền gốc**: `origin/main` = `93efcae5f1531b8c888883d0be2656d39fb73581`, cây `73b21ea948c1fb92f578b08e0a51813c37be2982` (khớp tuyệt đối cây dự kiến sau khi gộp AG-20 `5bf87c3` và PR #50 `vyx` `f1a393e`).
- **Unity**: `6000.5.8f1` URP (Intel Iris Xe / Direct3D12, Windows 11 laptop).
- **Build APK**: `NOT RUN` (`HẬU_ĐÃ_TEST_EDITOR = KHÔNG`).

## 1. Lỗi phát hiện và đã sửa trong Editor test (3 sửa tối thiểu)
1. `unity/Assets/Editor/P0FeedbackAndBudgetSelfTest.cs` (dòng 189–191): `error CS8510` do gộp PR #50 + AG-20 tạo nhánh switch trùng cho `Classic/olive.png` và `DuckyTube.png`. Đã gỡ 3 dòng trùng, giữ nhánh động của Vỹ (`Balloon.png or DuckyTube.png or Classic/olive.png => default.maxTextureSize`). Sau sửa: `0` lỗi biên dịch, C5 `694/694` hợp lệ.
2. `unity/Assets/Editor/FogTargetingSelfTest.cs` (dòng 90): test lỗi thời sau khi PR #50 đổi `PlantController.CanShootNow` kiểm tra `!IsDazed`; fixture chỉ xóa `gm._stunUntil` mà chưa xóa `pc._dazeUntil` giữa C1 và C2. Đã xóa thêm `pc._dazeUntil` trong fixture → `4/4 PASS`.
3. `unity/Assets/Editor/AnimatedZombieGameplayCheck.cs` (dòng 251–255): test lỗi thời sau PR #47 lazy catalog (`game.levels[6..29]` là `null` khi chỉ nạp Map 1), gây `NullReferenceException` khi duyệt 30 màn. Đã bổ sung fallback `AssetDatabase.LoadAssetAtPath` khi `level == null` → `AnimatedZombieGameplayCheck.Run` đạt `EXIT_CODE=0`.

## 2. Danh sách ảnh và trạng thái kiểm tra bằng mắt

| Tệp ảnh | Nội dung | ĐÃ NHÌN ẢNH | Ghi chú thực tế |
|---|---|---|---|
| `heads_standalone_6types.jpg` | 6 zombie (`Basic`, `Conehead`, `Buckethead`, `DuckyTube`, `Balloon`, `Pogo`) trên Windows | **ĐÃ NHÌN** | Đầu tròn có viền, bóng đất gọn dưới chân |
| `heads_standalone_lineup18.jpg` | Đủ 18 zombie trên Windows | **ĐÃ NHÌN** | 18/18 đầu tròn bình thường + bóng đất |
| `heads_android_6types.jpg` | 6 zombie trên Android (`ETC2_RGBA8`) | **ĐÃ NHÌN** | Khớp 100% Windows (`olive/Balloon 512×512`, `DuckyTube 512×476`) |
| `heads_android_lineup18.jpg` | Đủ 18 zombie trên Android | **ĐÃ NHÌN** | 18/18 đầu tròn bình thường + bóng đất |
| `fog_4_4_16x9.jpg` | Sương vùng 4-4 (16:9) | **ĐÃ NHÌN** | Sương phủ 40% phải, ẩn ký hiệu zombie trong sương (`hp 2->2, pending 0, mistakes 0->1`) |
| `fog_4_4_2200x1000.jpg` | Sương vùng 4-4 (2200×1000) | **ĐÃ NHÌN** | Không hở biên, hiển thị khớp 16:9 |
| `fog_4_2_decorative.jpg` | Sương trang trí 4-2 | **ĐÃ NHÌN** | Sương nhẹ nền phải rõ (`DecorativeFogAlpha 0.21/0.11`) |
| `armor_drop_rig.jpg` | Rớt nón/xô trên rig | **ĐÃ NHÌN** | Nón Conehead và xô Buckethead văng giữa không trung; ScreenDoor giữ nguyên cửa |
| `roof_5_5_16x9.jpg` | Mái nhà 5-5 (16:9) | **ĐÃ NHÌN** | 5/5 zombie bám đúng mái (`diff=0.0000`) |
| `roof_5_5_2200x1000.jpg` | Mái nhà 5-5 (2200×1000) | **ĐÃ NHÌN** | Bám mái ổn định trên khung rộng |
| `pool_3_2_climb_start.jpg` | Leo tường 3-2 (`t=0.00s`) | **ĐÃ NHÌN** | Zombie trên hàng rào/thang (`dy=+0.950`), lá sen nằm gọn trong hồ |
| `pool_3_2_climb_end.jpg` | Leo tường 3-2 (`t=1.41s`) | **ĐÃ NHÌN** | Zombie đáp làn 4 (`dy=0.000, state=walk`) |
| `flag_1_start.jpg` .. `flag_4_end.jpg` | World-space lúc kiểm tra `WaveProgressTracker` | **ĐÃ NHÌN** (`f1`, `f3`) | `Camera.Render()` không vẽ ScreenSpace-Overlay HUD; thanh cờ kiểm chứng qua telemetry (`0.000 -> 0.875 -> 1.000 -> 0.000`) + `WaveGateSelfTest 16/16` |
| `house_entry_mid.jpg` | `HouseEntry` đang diễn ra | **ĐÃ NHÌN** | Camera lia về nhà, zombie tiến vào cửa |
| `house_entry_gameover.jpg` | Sau khi zombie vào nhà (`5.03s`) | **ĐÃ NHÌN** | Zombie đã vào cửa, `EnteringHouse=False`, retry `StartLevel(0)` sạch (có dải skybox nhỏ bên mép trái ảnh nền khi camera lia) |
| `gargantuar_throw.jpg` | `GargantuarThrow` sau `Smash()` | **ĐÃ NHÌN** | Gargantuar vung cột điện tư thế ném (`ActiveThrow=True`) |
