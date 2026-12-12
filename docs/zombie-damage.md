# Hiệu ứng rơi bộ phận theo sát thương · 12/12/2026

[So sánh trước và sau](evidence/zombie-damage/drop-comparison.mp4) · [Video Gameplay](evidence/zombie-damage/gameplay.mp4) · [Nhật ký từng đòn](evidence/zombie-damage/hits.csv) · [Kết quả Unity](evidence/zombie-damage/result.json) · [Trúng khi đang ăn](evidence/zombie-damage/eating-hit.jpg)

## Kiểm tra rơi tay và tiếp đất

[Ảnh bốn thời điểm](evidence/zombie-damage/arm-check.png) so sánh Thường, Nón cam và Nón sắt. Bài thử gây một đòn đưa zombie về 1 HP để kiểm tra nhiều mốc cùng lúc, rồi đổi dấu khi mảnh đang bay. Video dùng từng đòn của Đậu thường.

- Cẳng tay và bàn tay phía trước đi chung một cụm. Các lớp tay phía sau vẫn cử động. Bài thử kiểm tra từng khung tới sau khi mảnh tan và kiểm tra thêm zombie Thường đang ăn. Nhật ký Editor ghi sự kiện `part_detached` kèm ID zombie và lớp đã tách. Một số phụ kiện dùng ảnh rời thay cho lớp trên thân, khi đó danh sách lớp có thể trống.
- Đầu và mảnh rắn rơi theo độ cao thực tế. Hệ số `FlightDurationScale` trong `DropMotion.cs` là 1,25 để kéo dài thời gian từ lúc tách đến lần chạm đất đầu tiên thêm 25%. Độ cao, quãng văng và thời gian nảy giữ nguyên. Sau cú nảy, mảnh nằm lại 0,68 giây rồi mờ trong 0,42 giây. Quỹ đạo dùng hướng và góc xoay của dữ liệu gốc, sau đó điều chỉnh theo va chạm đất. Bóng nổ, bọt nước và vật chìm dùng chuyển động riêng.
- Thân phản ứng nhanh rồi hồi lại. Đầu cũ và tay văng về hai phía. Va chạm hiển thị không tạo thêm sát thương.

## AN-10 và AN-11 · Đối chiếu tạo hình

Bấm vào tên để xem ảnh Unity. Ảnh đầu là lúc đầy máu. Các ảnh sau ghi tổng số HP đã mất, chụp khoảng 0,4 giây sau đòn kích hoạt. Hai cột 1 và 2 là số đòn trực tiếp tới khi chết. Mỗi đòn gây sát thương rơi một đầu, kể cả khi cùng lúc qua nhiều mốc.

| Loại | HP | 1 | 2 | Mốc mất HP và lớp xử lý | Cách xử lý phần phía sau |
|---|---:|---:|---:|---|---|
| [Imp](evidence/zombie-damage/Imp.jpg) | 1 | 1 | 1 | Chỉ rơi đầu | Giữ thân gốc |
| [Thường](evidence/zombie-damage/Basic.jpg) | 2 | 2 | 1 | 1 cẳng tay và bàn tay | Thân dùng khớp Nón cam đã bỏ nón |
| [Nón cam](evidence/zombie-damage/Conehead.jpg) | 3 | 3 | 2 | 1 nón, 2 cẳng tay | Đầu và tay trên có sẵn |
| [Pogo](evidence/zombie-damage/Pogo.jpg) | 2 | 2 | 1 | 1 vải khuỷu tay, 2 gậy nếu còn | Vải phủ lên tay cũ |
| [Nón sắt](evidence/zombie-damage/Buckethead.jpg) | 5 | 5 | 3 | 1 móp, 2 quai, 3 xô, 4 tay | Giới hạn vùng ảnh xô móp sau khi rơi quai |
| [Bầu dục](evidence/zombie-damage/Football.jpg) | 6 | 6 | 3 | 2 giáp trước, 4 mũ, 5 găng, 6 giáp sau | Giáp vai đặt trên tay áo |
| [Khổng lồ](evidence/zombie-damage/Gargantuar.jpg) | 16 | 16 | 8 | 4 áo, 8 đai, 12 tay tự do, 16 vật cầm | Áo và đai phủ lên thân |
| [Đọc báo](evidence/zombie-damage/Newspaper.jpg) | 3 | 3 | 2 | 1 báo rách, trực tiếp làm bung báo, 2 tay áo | Tay cầm có sẵn, thu giấy còn lại khi chết |
| [Phao](evidence/zombie-damage/DuckyTube.jpg) | 2 | 2 | 1 | Mất 1 HP rụng cả tay trước, bong miếng vá và xẹp nhẹ. Hết HP phao rời thân. | [Trên bờ và trong hồ](evidence/zombie-damage/duck-damage.mp4) |
| [Ống thở](evidence/zombie-damage/Snorkel.jpg) | 2 | 2 | 1 | 1 chân vịt, 2 kính và ống thở | Lớp phụ gắn trên chân và đầu |
| [Bóng](evidence/zombie-damage/Balloon.jpg) | 2 | 2 | 1 | 1 tay áo, đòn trực tiếp đầu nổ bóng và tuột dây | Đổi tư thế theo tiếp đất |
| [Cửa chắn](evidence/zombie-damage/ScreenDoor.jpg) | 4 | 4 | 2 | 1 góc lưới, 2 mảng lưới, 3 tay nắm, 4 khung | Lưới hỏng có hai mức, khung riêng |
| [Nhảy dù](evidence/zombie-damage/Bungee.jpg) | 2 | 2 | 1 | 1 túi, 2 dây đai | Thân và dù riêng |
| [Xe mìn](evidence/zombie-damage/BombCart.jpg) | 5 | 5 | 3 | 1 móp, 2 ốp trước, 3 nắp bánh, 4 ốp sau, 5 bánh | Ốp và nắp phủ trên vỏ xe |
| [Nấm](evidence/zombie-damage/BossShroomGargantuar.jpg) | 14 | 14 | 7 | 3 nấm, 7 vành, 11 áo, 13 tay, 14 tán | Dùng các lớp rời của gói bổ sung |
| [Cá mập](evidence/zombie-damage/BossShark.jpg) | 20 | 20 | 10 | 5 vây lưng, 10 vây bên, 15 đuôi, 18 răng | Bọt nước thuộc clip chìm |
| [Sương](evidence/zombie-damage/BossFogGargantuar.jpg) | 16 | 16 | 8 | 4 vai, 8 đai, 12 tay, 15 áo sau, 16 vật cầm | Dùng các lớp rời của gói bổ sung |
| [Zomboss](evidence/zombie-damage/BossZomboss.jpg) | 26 | 26 | 13 | 5 bu lông, 10 giáp tay, 13 ngực, 16 khớp, 20 kính, 24 giáp chân, 26 vỏ | Giữ khung máy, dùng hai trạng thái hư hại |

Các chi tiết phủ lên ảnh cũ dùng lại phần nền bên dưới. Để có vết rách riêng ở từng tư thế, cần vẽ bù tay áo, vai áo, đai và vỏ xe sau khi mất ốp. Bộ hiện tại chưa có các lớp vết rách đó. Đầu và dấu tiếp tục dùng hệ thống hiện tại.

## AN-12 đến AN-15 · Tích hợp

- Mở `unity` trong Unity 6000.5.8f1. Kéo `Assets/ZombieAnimation/Prefabs/BucketDropSample.prefab` vào vùng nhìn của camera rồi Play để xem riêng quỹ đạo. Mở `Assets/Scenes/Gameplay.unity` để chơi.
- Dữ liệu từng loại nằm trong `Assets/Data/Zombies`. Các PNG lẻ ở `Assets/ZombieAnimation/Rigs/Supplement/Fragments`. `DropMotions.json` lưu đường chuyển động lấy từ ZIP. Khi cần dựng lại, dùng [hướng dẫn nhập gói](zombie-frame-animation.md).
- Controller chụp đầu cũ, tính mốc trước khi cập nhật máu. Mỗi zombie giữ danh sách lớp đã mất. Ảnh toàn thân cũ chuyển sang thân có khớp khi nhận sát thương nếu có `damagedBody`. Góc tư thế có thể thay đổi lúc chuyển. Các màn hiện tại dùng trực tiếp thân có animation.
- Các mảnh độc lập theo thứ tự làn. Khuỷu tay và đáy khung cửa làm tâm xoay. Mảnh giấy tản ra, kim loại nảy, phao chìm. Chơi lại sẽ thu dọn cả đầu và mảnh. Giữ động tác gục rồi mờ đã chọn cho gameplay, riêng nhân vật có clip chìm hoặc tắt máy dùng clip tương ứng.
- Giữ nguyên chỉ số và điều kiện gây sát thương. Đòn lan giữ dấu, Cửa chắn miễn lan. Báo và Bóng có sự kiện đầu tiên riêng cho đòn trực tiếp. Không tạo thêm sự kiện nổ xe, ném Imp hoặc chuyển pha.

### Zombie phao vịt

Mọi lần sinh từ `DuckyTube.asset` đều dùng chung các mốc, kể cả khi boss gọi thêm. Tay trước gồm bắp tay, cẳng tay và bàn tay, rời thành một cụm. Tay còn lại tiếp tục cử động. Khi bị hạ bằng một đòn 2 HP, mỗi bộ phận chỉ rơi một lần.

Vị trí lúc trúng đòn quyết định hiệu ứng. Trên bờ, thân gục xuống và phao xẹp rơi trên đất. Trong hồ, đầu và tay chìm sau khi chạm nước, thân chìm dần và xuất hiện bong bóng. [Ảnh theo từng giai đoạn](evidence/zombie-damage/duck-stages.png).

[Bảng kiểm tra từng màn](evidence/zombie-damage/duck-checks.csv) ghi nhận đòn đầu ở làn nước cho cả hai cách sinh zombie. Bài kiểm thử gọi trực tiếp hàm sinh thêm mà boss sử dụng. Video ở màn 3-1 và [ảnh màn 4-1](evidence/zombie-damage/duck-night.png) dùng sát thương mô phỏng để so sánh cùng lúc trên bờ và dưới nước.

## AN-16 · Kiểm thử

Dùng menu **PlantTouchZombie → Check Animated Zombie Gameplay** sau khi lưu scene. Đặt biến môi trường `PTZ_ANIMATION_OUTPUT` để chọn thư mục xuất. Đặt thêm `PTZ_RECORD_DAMAGE=1` trước khi mở Unity để ghi khung JPG 15 fps vào `damage-frames`. Số khung hợp lệ ghi tại `frame-count.txt`.

- 36 chuỗi trực tiếp gọi `TakeDamage`, gồm 199 đòn. CSV ghi loại, mức sát thương, số thứ tự, HP trước và sau (tối thiểu 0), ký hiệu cũ và mới, quy tắc đã qua, nhóm mảnh thực phát và số đầu. Dấu `-` là đã chết. Dấu liên tiếp có thể giống nhau. Một nhóm giấy gồm nhiều mảnh. Quy tắc thu dọn có thể không phát mảnh nếu vật đã rơi.
- Ca riêng gồm Nón sắt 1+2+2, Cửa chắn nhận 2 và miễn lan, Báo và Bóng nhận lan trước trực tiếp, mục tiêu lặn, chết chờ đạn và đòn sau chết, mốc ném Imp, nổ xe, Zomboss, dọn cảnh và hai loại prefab cũ.
- Video dùng Đậu thường với năm mục tiêu sinh riêng trong Gameplay. Bài thử truyền ID ký hiệu vào `OnSymbolRecognized`, kiểm tra HP lúc bắn và khi đạn chạm. Video không kiểm tra mô hình nhận dạng hay việc chơi hết 30 màn.
- Chưa đo trên Android. Cần đo thời gian mỗi khung hình và cấp phát bộ nhớ trên thiết bị khi nhiều mục tiêu cùng trúng, rồi kiểm tra lại sau khi chơi lại.
