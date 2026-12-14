# Bằng chứng AG-25 (2026-12-14 — Sửa 3 lỗi điện thoại thật: Cloud Offline, Mép trái ultrawide, Độ trễ bắn)

- **Nền gốc**: `origin/main` = `6e63adc98f9d5441d584a14987e48971eda6926f`, cây `07d0fb043c55dd3af3422b68d3ab23b8b1439ec4` (`unity/` = `6aef48e9cfd0f39c55f8fc0409be64fff69f9c2f`).
- **3 commit độc lập theo thứ tự B → A → C** trên nhánh `antigravity/ag25-phone-fixes`:
  1. **Việc B** (`38cfbd9`): sửa race condition `Cloud: Chế độ Offline` khi đã lưu `PlayerId` (`ApiClient.cs`, `MainMenuController.cs`, `AudioSettingsSelfTest.cs` `C9`).
  2. **Việc A** (`7a86ca8`): sửa lộ mép trái world border trên màn hình dài `>= 20:9` (`CameraFitter2D.cs`, `Ag25PhoneFixesVerify.cs`).
  3. **Việc C** (`e21f443`): áp dụng nhận dạng dự đoán trước (speculative recognition) từ thiết kế của Khôi (`TouchDrawCanvas.cs`, `GameManager.HasTargetFor`, `SpeculativeRecognitionSelfTest.cs`).

## 1. Việc B · Trạng thái Cloud (3 kịch bản liên tiếp trong 1 phiên Play Mode)
- Kịch bản 1 (`PlayerId` đã lưu + Azure thật online): `"Cloud: Đang kết nối..."` → `"Cloud Azure: Kết nối (c8570fd4)"` sau `0.31s`, `sawFalseOffline=False`.
- Kịch bản 2 (`127.0.0.1:1`): chuyển sang `"Cloud: Chế độ Offline (lưu trên máy)"` sau `2.25s`.
- Kịch bản 3 (khôi phục URL online): tự động chuyển lại `"Cloud Azure: Kết nối (c8570fd4)"` sau `14.98s` mà không cần thoát menu.
- Ảnh (`ĐÃ NHÌN ẢNH`): `cloud_connecting.jpg`, `cloud_online.jpg`, `cloud_offline.jpg`.

## 2. Việc A · Độ phủ khung nhìn trước và sau sửa (`CameraFitter2D.cs`)

| Tỉ lệ | Trước sửa (`expL / expR`, mọi map 1–5) | Sau sửa (`expL / expR / expB / expT`, mọi map 1–5) | `ortho` / `camX` sau sửa | Ảnh (`ĐÃ NHÌN`) |
|---|---|---|---|---|
| `4:3` (1600×1200) | `0.000 / 0.000` | `0.000 / 0.000 / 0.000 / 0.000` | `2.950 / -0.55` | — |
| `16:10` (1920×1200) | `0.000 / 0.000` | `0.000 / 0.000 / 0.000 / 0.000` | `2.950 / -0.55` | — |
| `16:9` (1920×1080) | `0.000 / 0.000` | `0.000 / 0.000 / 0.000 / 0.000` | `2.950 / -0.55` | `guide_1_1_16x9.jpg` |
| `2:1` (2160×1080) | `0.000 / 0.000` | `0.000 / 0.000 / 0.000 / 0.000` | `2.950 / -0.55` | — |
| `20:9` (2400×1080) | **`0.106 / 0.000`** | `0.000 / 0.000 / 0.000 / 0.000` | `2.950 / -0.44` | `border_before_m1_20x9.jpg` → `border_after_m1_20x9.jpg` |
| `21:9` (2520×1080) | **`0.433 / 0.000`** | `0.000 / 0.000 / 0.000 / 0.000` | `2.950 / -0.12` | — |
| `22:9` (2640×1080) | **`0.761 / 0.000`** | `0.000 / 0.000 / 0.000 / 0.000` | `2.864 / 0.00` | `border_before_m1_22x9.jpg` → `border_after_m1_22x9.jpg`, `border_after_m5_22x9.jpg`, `guide_1_1_22x9.jpg` |
| `2800×1080` (2.59:1) | **`1.198 / 0.098`** | `0.000 / 0.000 / 0.000 / 0.000` | `2.700 / 0.00` | `border_before_m1_2800x1080.jpg` → `border_after_m1_2800x1080.jpg` |

## 3. Việc C · Nhận dạng dự đoán trước (Speculative Recognition)
- `SpeculativeRecognitionSelfTest`: **5/5 PASS** (bắn ngay không double-fire, hủy dự đoán khi vẽ nét 2, tin cậy thấp chờ đủ `0.35s`, không bắn sớm zombie ẩn sương & cờ tắt `instantFireConfidence=1.0`, đủ 5/5 lệnh làn `I/2–5`).
- `AiStrokeGameplayCheck`: **PASS** (`13/15` top-1, `laneCommandsVerified=5`, ONNX SHA-256 `7c1ddf...1675`).
- Đo độ trễ trong Editor (từ nhấc tay đến `OnRecognitionCompleted`, đơn nét trúng mục tiêu): giảm từ `~524 ms` (AG-22) xuống **`119.6–161.3 ms`** (`V: 120.7 ms`, `heart: 119.6 ms`, `triangle: 120.9 ms`, `lightning: 121.1 ms`, `star: 126.7 ms`, `hexagon: 123.4 ms`, `wave: 161.3 ms`). Số đo trên điện thoại thật: `NOT RUN` (nhờ Khôi lấy từ `adb logcat` dòng `[Sentis]`).
