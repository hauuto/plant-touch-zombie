# Bằng chứng AG-24 (2026-12-14 — Làm lại giao diện màn Thống kê dễ đọc trên điện thoại)

- **Nền gốc**: `origin/main` = `f06dbcd0b5475ac4df5720cc6c35286b6025f1f8`, cây `0ae8d22b85d2d4f86255da625f5acb1a157ac0a8` (cây con `unity/` = `674eb5861cd3a3acf6c0fc157030aecea3e1989c`).
- **Phạm vi sửa**: chỉ sửa giao diện `unity/Assets/Scripts/UI/PlayerStatsPopup.cs`, test `AudioSettingsSelfTest.cs` (thêm `C8`), thêm `Ag24StatsUiVerify.cs` và docs. Không sửa scene, `ApiClient.cs`, âm thanh, gameplay hay art của Vỹ.

## Kết quả kiểm chứng

| Mục | Kết quả | Số liệu / Ảnh | ĐÃ NHÌN ẢNH |
|---|---|---|---|
| Biên dịch & 21 bộ self-test | **PASS** | `0` lỗi CS, **151/151 PASS** (`AudioSettingsSelfTest 8/8` + 20 suite cũ `143/143`, C5 `694/694`), `AUDIT_FAILURES=0` | — |
| `Ag23SettingsStatsVerify` (hồi quy AG-23) | **PASS** | Đồng bộ tắt tiếng Menu↔Gameplay, tạm dừng & bắn tiếp (`hp=2->1, pending=1, shotAfterClose=True`) | — |
| 1. Online 16:9 (dữ liệu Azure thật) | **PASS** | 4 ô số lớn (`16`, `5 / 31.3%`, `73.9% / 224/303`, `140`), dải cục bộ `6/30` + `15/90`, 4 dòng điểm cao giảm dần, 5 dòng ký hiệu có thanh màu (`stats_online_16x9.jpg`) | **ĐÃ NHÌN** |
| 2. Online 2200×1000 | **PASS** | Cân đối, không tràn biên (`stats_online_2200x1000.jpg`) | **ĐÃ NHÌN** |
| 3. Offline (`127.0.0.1:1`) | **PASS** | Trạng thái cam `"Offline: hiển thị dữ liệu trên máy"`, 4 ô máy chủ hiện `"--"`, dải tiến độ và điểm cục bộ vẫn hiển thị (`stats_offline.jpg`) | **ĐÃ NHÌN** |
| 4. Người chơi mới (0 lượt) | **PASS** | Không chia 0 / không `NaN` (`0`, `0 / --`, `--`, `0`), khối ký hiệu hiện `"Chưa có dữ liệu ký hiệu"` (`stats_empty.jpg`) | **ĐÃ NHÌN** |
| 5. Tên ký hiệu dài & 5 thanh đủ màu | **PASS** | Cắt gọn `<= 12` ký tự không đè thanh tiến độ, đủ 3 mức màu đỏ cam (`<50%`) / vàng (`50–80%`) / xanh lá (`>80%`) (`stats_long_names.jpg`) | **ĐÃ NHÌN** |
