# Phiếu thử nhận dạng chữ số trên Android

Mô hình hiện có 19 lớp `2,3,4,5,E,I,L,M,N,V,gach,gon_song,hexagon,sam,sao,tam_giac,tim,tron,vuong`. Nét số 1 được kỳ vọng nhận thành lớp `I`. Mô hình không có lớp 6. Chỉ `I` và các số 2–5 là lệnh chuyển làn trên màn có nấm. Các nút 1–5 gửi cùng lệnh với thao tác vẽ.

AiStrokeGameplayCheck chỉ đạt 0/4 với các nét mô phỏng cho số 2–5. Kết quả đó chưa đo khả năng nhận dạng nét vẽ của người chơi.

## Cách đo

1. Cài Development Build trên điện thoại và mở màn có nấm. Ghi mẫu máy, Android, mã bản build và màn đang thử.
2. Vẽ riêng từng ký hiệu 10 lần. Lấy dự đoán top-1 từ ứng viên đầu của `top3` trong log, kể cả khi `accepted=reject`. Ghi `reject` khi không có ứng viên và lưu dòng log tương ứng.
3. Số 1 và chữ I đối chiếu với lớp `I`. Số 6 dùng để quan sát nhầm lớp hoặc từ chối. Mô hình không thể trả top-1 đúng lớp 6.

```powershell
adb logcat -s Unity | findstr /L /C:"[AI]"
```

| Nét vẽ | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | Tổng đúng / 10 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | | | | | | | | | | | |
| 2 | | | | | | | | | | | |
| 3 | | | | | | | | | | | |
| 4 | | | | | | | | | | | |
| 5 | | | | | | | | | | | |
| 6 | | | | | | | | | | | |
| I | | | | | | | | | | | |

| Mẫu máy | Android | Commit APK | Màn thử | Tệp log |
|---|---|---|---|---|
| | | | | |
