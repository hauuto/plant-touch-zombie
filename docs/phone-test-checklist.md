# Checklist kiểm thử trên điện thoại Android (dành cho Khôi)

Dùng checklist này cho bản APK sẽ build ở lượt sau (sau khi Hậu kiểm tra bản `antigravity/final-verify-and-fixes` trong Unity Editor).

## 0. Chuẩn bị trước khi test
- [ ] Cài đặt APK lên điện thoại Android (ghi lại: Mẫu máy, phiên bản Android, RAM, tần số quét màn hình).
- [ ] Đảm bảo điện thoại có kết nối mạng (để kiểm tra đồng bộ thống kê lên Azure backend).
- [ ] (Tuỳ chọn nếu có cáp USB) Bật USB Debugging và nối Unity Profiler autoconnect để ghi **FPS trung bình** và **1% thấp (1% low)**.

## 1. Các màn bắt buộc chơi thử

| Màn | Hạng mục kiểm tra | Điều kiện đạt | Cảm nhận / FPS (avg & 1% low) | Lỗi phát hiện |
|---|---|---|---|---|
| **3-2** | Leo tường hồ + cây ở làn nước | Zombie leo từ hàng rào gỗ bên phải xuống sân; 2 lá sen đứng yên trong hồ; cây ở làn nước không đè nhau quá mức | | |
| **3-3** | Tải nhiều zombie (~25 con) | Game mượt / ít khựng khi đông zombie rig trên sân | | |
| **3-5** | Tải cao (~26 con, đất + nước + lặn) | Không giật lag nặng, không văng ứng dụng; đạn thẳng ưu tiên đất, đạn cầu xử lý nước | | |
| **4-4** | Sương mù gameplay + chặn bắn ẩn | Lớp sương trắng-xanh phủ rõ 40% bên phải; vẽ đúng ký hiệu của zombie đang trong sương **không** bắn trúng; zombie đi ra khỏi sương mới bắn được | | |
| **5-5** | Mái nhà + chọn 1 trong 8 cây | Bảng chọn cây hiện đủ thông số rõ ràng; zombie bám theo độ dốc mái ngói đỏ (không đi xuyên mái hay bay vào trời) | | |
| **1-2** (hoặc màn có Conehead) | Giáp rớt trên rig | Khi bắn đủ ngưỡng, nón cam tháo/rớt ra, thân không còn nón, ký hiệu vẫn giữ và nhận diện đúng | | |

## 2. Kiểm tra nhận dạng 19 lớp bằng cảm ứng thật

Vẽ từng ký hiệu 3 lần trên màn có **Nấm thẳng / Nấm cầu** (ví dụ `2-2` hoặc `4-2`) để kiểm tra 4 chữ số + `I` (chuyển làn) và 15 ký hiệu chuẩn:

| Nhóm | Ký hiệu | Số lần nhận đúng / 3 | Hay bị nhầm thành | Ghi chú |
|---|---|---|---|---|
| **Lệnh làn** | `I` (làn 1), `2`, `3`, `4`, `5` | | | `I` chỉ làm lệnh làn 1 ở màn có nấm |
| **15 ký hiệu chuẩn** | `dash`, `circle`, `wave`, `V`, `L`, `heart`, `triangle`, `N`, `lightning`, `M`, `square`, `E`, `star`, `hexagon`, `I` (màn thường) | | | Chú ý các cặp dễ nhầm: `L/I`, `M/V`, `3/E`, `5/lightning`, `4/triangle`, `2/wave` |

## 3. Kiểm tra đồng bộ server Azure
- [ ] Chơi xong ít nhất 1 lượt thắng và 1 lượt thua.
- [ ] Nhờ Hậu chạy kiểm tra `/stats/overview` trên Azure VM để xác nhận `runs`, `wins`, và thống kê ký hiệu (`symbols`) đã tăng đúng số lượt vừa chơi.
- [ ] *(Lưu ý bảo mật)*: Bản APK thử nghiệm có nhúng `api_config.json`, **chỉ chia sẻ nội bộ trong nhóm**, không đăng công khai.
