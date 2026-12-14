# Checklist kiểm thử trên điện thoại Android (dành cho Khôi)

Dùng checklist này cho bản APK build từ vòng **AG-32** (`plant-touch-zombie-2026-12-15-ag32.apk`, nhánh `antigravity/ag32-model-swap-apk`, nền `main` `604bad4e` + mô hình 20 lớp **CX-19** cải thiện vòng tròn vẽ bằng ngón tay).

## 0. Chuẩn bị trước khi test
- [ ] Cài đặt APK lên điện thoại Android (ghi lại: Mẫu máy, phiên bản Android, RAM, tần số quét màn hình).
- [ ] Đảm bảo điện thoại có kết nối mạng (để kiểm tra đồng bộ thống kê lên Azure backend `https://memory-sweeper-iuh.eastasia.cloudapp.azure.com`).
- [ ] (Tuỳ chọn nếu có cáp USB) Bật USB Debugging và nối Unity Profiler autoconnect để ghi **FPS trung bình** và **1% thấp (1% low)**.

## 1. Các màn bắt buộc chơi thử

| Màn | Hạng mục kiểm tra | Điều kiện đạt | Cảm nhận / FPS (avg & 1% low) | Lỗi phát hiện |
|---|---|---|---|---|
| **1-1** | Hướng dẫn màn đầu (`FirstLevelGuide`) + vẽ cơ bản | Màn hướng dẫn 3 trang hiện khi vào 1-1, bấm **Tiếp theo / Bắt đầu chơi** đóng gọn, không kẹt cảm ứng, vẽ ký hiệu bắn ngay sau khi đóng | | |
| **1-2** (hoặc màn có Conehead/Buckethead) | Giáp rớt trên rig | Không hiện lại hướng dẫn 1-1; khi bắn đủ ngưỡng, nón cam / xô sắt tháo và văng ra, ký hiệu vẫn giữ và nhận diện đúng | | |
| **2-6** | Boss Nấm (`BossShroomGargantuar`) | Đòn đập, hiệu ứng bào tử độc, thả Imp chạy mượt không văng lỗi; thắng/thua kết thúc đúng | | |
| **3-2** | Leo tường hồ + cây ở làn nước | Zombie leo từ hàng rào gỗ bên phải xuống sân (`~1.2s`); 2 lá sen đứng yên trong hồ; cây ở làn nước không đè nhau quá mức | | |
| **3-3** | Tải nhiều zombie (~25 con) | Game mượt / ít khựng khi đông zombie rig trên sân | | |
| **3-5** | Chọn cặp cây + tải cao (~26 con, đất + nước + lặn) | Bảng chọn cây không tràn chữ, thông số rõ, bấm **BẮT ĐẦU** vào màn mượt; không giật lag nặng hay văng app; đạn thẳng ưu tiên đất, đạn cầu xử lý nước | | |
| **4-4** | Sương mù gameplay + chặn bắn ẩn | Lớp sương trắng-xanh phủ rõ 40% bên phải; vẽ đúng ký hiệu của zombie đang trong sương **không** bắn trúng; zombie đi ra khỏi sương mới bắn được | | |
| **5-5** | Mái nhà + chọn 1 trong 8 cây | Bảng chọn cây hiện đủ thông số rõ ràng; zombie bám theo độ dốc mái ngói đỏ (không đi xuyên mái hay bay vào trời) | | |
| **Thua & chơi lại** | Hoạt ảnh vào nhà (`HouseEntry`) | Để 1 zombie đi qua vạch thua: zombie đi vào cửa nhà (~5s), hiện màn GameOver, bấm chơi lại vào ván mới sạch (không treo) | | |

## 2. Kiểm tra nhận dạng 19 lớp bằng cảm ứng thật

Vẽ từng ký hiệu 3 lần trên màn có **Nấm thẳng / Nấm cầu** (ví dụ `2-1`, `2-2` hoặc `4-2`) để kiểm tra 4 chữ số + `I` (chuyển làn) và 15 ký hiệu chuẩn:

| Nhóm | Ký hiệu | Số lần nhận đúng / 3 | Hay bị nhầm thành | Ghi chú |
|---|---|---|---|---|
| **Lệnh làn** | `I` (làn 1), `2`, `3`, `4`, `5` | | | `I` chỉ làm lệnh làn 1 ở màn có nấm; nấm đổi làn không bị kẹt va chạm |
| **15 ký hiệu chuẩn** | `dash`, `circle`, `wave`, `V`, `L`, `heart`, `triangle`, `N`, `lightning`, `M`, `square`, `E`, `star`, `hexagon`, `I` (màn thường) | | | Chú ý các cặp dễ nhầm: `L/I`, `M/V`, `3/E`, `5/lightning`, `4/triangle`, `2/wave` |

## 3. Kiểm tra cài đặt âm thanh & màn Thống kê (mới ở AG-23)
- [ ] **Đồng bộ nút tắt tiếng**: Tắt tiếng ở Menu (`ÂM THANH: TẮT`) → vào màn `1-2`, nút góc phải trên phải hiện ngay `Tắt loa` và game im tiếng → bật lại trong màn chơi (`Loa: Bật`) → quay về Menu phải hiện ngay `ÂM THANH: BẬT`.
- [ ] **Thanh trượt & lưu trạng thái**: Mở `CÀI ĐẶT` (cả ở Menu và trong màn `1-2`), kéo `Nhạc nền` và `Hiệu ứng`, nghe thấy âm lượng đổi ngay; tắt hẳn app rồi mở lại, xác nhận mức âm lượng và trạng thái tắt tiếng vẫn giữ nguyên; đóng `CÀI ĐẶT` trong màn chơi phải tiếp tục chơi & vẽ bắn được ngay.
- [ ] **Màn Thống kê (Online / Offline)**: Bấm `THỐNG KÊ` ở Menu khi có mạng → thấy số lượt, tỉ lệ thắng, độ chính xác nét, zombie đã hạ, điểm cao nhất và 5 ký hiệu thấp nhất; tắt mạng mở lại `THỐNG KÊ` → thấy thông báo offline + dữ liệu sao/màn trên máy, nút `ĐÓNG` hoạt động bình thường.

## 4. Kiểm tra 3 bản sửa lỗi điện thoại thật (AG-25)
- [ ] **Trạng thái Cloud khi mở app lần 2**: Tắt hẳn app rồi mở lại khi có mạng → dòng góc trái dưới chuyển từ `Cloud: Đang kết nối...` sang `Cloud Azure: Kết nối (...)`, KHÔNG bị kẹt `Offline`. Tắt mạng → hiện `Offline`; bật mạng lại và đứng yên ở Menu ~15 giây → tự chuyển lại `Kết nối`.
- [ ] **Mép trái màn hình trên máy màn hình dài**: Mở Menu chính, màn `1-1` và `5-1` → kiểm tra 4 cạnh (đặc biệt mép trái) phủ kín nền, không lộ dải tối/skybox; cây, 5 làn và nút trên cùng không bị cắt.
- [ ] **Độ trễ bắn sau khi nhấc tay**: Vẽ ký hiệu 1 nét (như `circle`, `V`, `triangle`) trúng zombie đang hiện → cây bắn gần như ngay sau khi nhấc tay; vẽ ký hiệu 2 nét (`E`, `star`, số `4`/`5`) → nét 1 không làm bắn sớm hoặc hỏng nét 2; (tùy chọn) ghi dòng `[Sentis] ...ms over N frames` và `backend=...` từ `adb logcat`.

## 5. Kiểm tra 5 tính năng mới từ nhánh `vyx` (mới ở AG-26)
- [ ] **Hướng dẫn Dưa Hấu màn 3-1**: Vào màn `3-1`, xác nhận hiện bảng hướng dẫn **Dưa Hấu** (không bị cắt chữ trên màn hình dài), bấm **Bắt đầu chơi** đóng gọn và vẽ ký hiệu bắn bình thường.
- [ ] **Chết trong hồ nước (màn 3-2)**: Hạ `DuckyTube` khi đang bơi trong hồ nước → có hiệu ứng bắn nước, chìm gọn xuống mặt nước, không kẹt sprite trên sân.
- [ ] **Hiệu ứng đóng băng Đậu băng (`ZombieFrost`)**: Dùng Đậu băng hạ 1 zombie khi có zombie khác đứng gần → zombie kế bên phủ xanh, có tuyết rơi & sương dưới chân, sau vài giây tan băng trở lại bình thường; hạ zombie khi đang đóng băng không văng lỗi hay sót tuyết.
- [ ] **Đạn lửa lan (`FirePeashooter`)**: Chơi màn có Đậu lửa (ví dụ `5-5`) khi zombie đi gần nhau → nổ lửa cam/vàng rõ và gây sát thương lan cho zombie kế bên.
- [ ] **Căn đầu Zombie Football**: Quan sát Zombie Football khi chạy và khi trúng đạn → ký hiệu nằm gọn trong khung mũ đỏ, khi bị bắn đầu tách rơi đúng vị trí.

## 6. Kiểm tra hiệu chỉnh AG-27 + gộp Codex (mới ở AG-27)
- [ ] **Viền trái trên điện thoại màn hình dài (2.222:1 / ~20:9)**: Vào màn `1-1`, `3-1`, `4-1`, `5-1` (kể cả lúc intro pan) → kiểm tra cực trái không còn dải 15–20 px bị kéo giãn hay hở viền; (tùy chọn) lấy dòng log `[Camera]` từ `adb logcat -s Unity` để gửi lại.
- [ ] **Hồ bơi (màn 3-1, 3-2, 4-1)**: Vịt (`DuckyTube`) bơi trọn trong băng nước (không đè viền đá trên); **Dưa Hấu (`3-1`, `3-2`) và Nấm Cầu (`4-1`) nằm gọn hoàn toàn trong đúng 1 lá sen** (không trông như 2 cây, không đè ra ngoài viền đá trái của hồ); **zombie làn 4** đứng trọn trên hàng cỏ dưới hồ, thân không đè sâu lên nước và chân không bị cắt ở đáy màn hình.
- [ ] **Nóc nhà (màn 5-1, 5-5)**: Cả 5 hàng ngói đều có làn zombie đi bám sát đáy ngói (hàng ngói dưới cùng không còn bỏ trống).
- [ ] **Hiệu ứng băng trên Rig zombie**: Dùng Đậu băng ở màn hồ (`3-2`) → `DuckyTube` / `Football` (dạng Rig) phủ xanh rõ kèm bông tuyết và sương dưới chân.
- [ ] **5 nút chọn làn ở màn có nấm (`2-1`, `4-1`)**: Hiện đủ 5 nút `1..5` dọc mép trái khi đang chơi (ẩn khi tạm dừng hoặc màn không có nấm); bấm từng nút di chuyển cây Nấm sang đúng làn tương ứng.

## 7. Kiểm tra gộp Vỹ + 6 làn + mô hình 20 lớp (mới ở AG-31)
- [ ] **Nút Next/Tiếp**: Thắng màn `1-5` rồi bấm **Tiếp/Next** → phải mở màn **chọn cây** cho màn `1-6` (tương tự trước `3-5`, `3-6`, `5-5`, `5-6`); bấm **Tiếp/Next** sang màn không chọn cây (ví dụ `1-1` → `1-2`) thì vào thẳng gameplay.
- [ ] **Hồ bơi 6 làn (Map 3 & Map 4)**: Màn `3-1` và `4-1` đủ 6 làn (2 cỏ trên, 2 nước, 2 cỏ dưới); màn `4-1` hiện đủ **6 nút chọn làn `1..6`** dọc mép trái.
- [ ] **Vòng tròn nhanh / hở / méo (CX-19 / AG-32)**: Trên màn có zombie mang ký hiệu tròn (`circle`), vẽ vòng tròn thật nhanh, hở nhẹ, hơi méo theo **cả hai chiều** (thuận & ngược chiều kim đồng hồ) → phải nhận là **tròn** và bắn trúng, KHÔNG bị nhầm sang số `6`.
- [ ] **Lệnh làn bằng nét vẽ (20 lớp CX-19 + 1 có cờ)**: Ở màn nấm `4-1`, thử vẽ **`1` có cờ, `2`, `3`, `4`, `5`, `6`** để đổi làn (đặc biệt vẽ `6` chọn làn 6; 6 nút làn làm phương án dự phòng); ở màn nấm 5 làn `2-1`, vẽ **`6`** phải **không làm gì** (không đổi điểm, combo, lỗi hay di chuyển nấm).
- [ ] **Zombie vịt & ống thở trên lá sen / dưới nước**: Quan sát `DuckyTube` và `Snorkel` bơi giữa hồ (làn 3–4) và leo lên lá sen (`OnLilyPad`) không bị lệch độ cao hay chìm bất thường.
- [ ] **Màn Boss Cá Mập (`3-6`)**: Quan sát `BossShark` bơi, lặn và nổi đúng băng nước hồ.

## 8. Kiểm tra đồng bộ server Azure
- [ ] Chơi xong ít nhất 1 lượt thắng và 1 lượt thua.
- [ ] Nhờ Hậu chạy kiểm tra `/stats/overview` trên Azure VM để xác nhận `runs`, `wins`, và thống kê ký hiệu (`symbols`) đã tăng đúng số lượt vừa chơi.
- [ ] *(Lưu ý bảo mật)*: Bản APK thử nghiệm có nhúng `api_config.json`, **chỉ chia sẻ nội bộ trong nhóm (gửi riêng cho Khôi)**, tuyệt đối không đăng lên GitHub hay nhóm chung.

## 9. Cách báo kết quả

Khi gặp lỗi hoặc sau khi test xong từng phần, gửi lại theo mẫu ngắn sau:

```text
- Máy & Android: <Mẫu máy / phiên bản Android / RAM>
- Màn: <ví dụ 1-1, 2-6, 3-2, 4-4, 5-5>
- Ký hiệu / thao tác: <ký hiệu đã vẽ hoặc thao tác đang làm>
- Kết quả: <Đạt / Lỗi — mô tả ngắn thực tế thấy gì>
- Ảnh / video: <đính kèm ảnh chụp màn hình hoặc clip ngắn>
```

## CD-01 — kiểm tra trên điện thoại (chưa thực hiện)

1. Map 3 và 4: đủ 6 làn trong khung hình, không có viền đen.
2. Map 4: đủ 6 nút làn, bấm được, không che HUD.
3. Map 2 và 4: vẽ số 1 có cờ, nấm chuyển về làn 1.
4. Cây trên lá sen: kích thước như màn thường, gốc cây nằm trên lá.
