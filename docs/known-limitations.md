# Giới hạn hiện tại

| Hạng mục | Giới hạn và căn cứ |
|---|---|
| Hình cây mới | Nấm cầu vẫn cần tạo hình cuối. Xem [tình trạng tài nguyên từng cây](assets-import-manifest.md). |
| Hình ảnh zombie | Snorkel còn đọc một ảnh lặn qua `BakedZombieVisuals` trong `unity/Assets/ZombieAnimation/Special/`. `RigZombieView.StateName` phụ thuộc `BakedZombieView.SelectState`. Cần tách hàm chọn trạng thái và cập nhật các chỗ gọi trước khi xoá `BakedZombieView`. Hai texture đầu zombie cắt theo pixel-Rect (`Classic/olive.png` và `DuckyTube.png`) đã được PR #49 giữ `maxTextureSize=512` trên Android và xác nhận hiển thị đúng trên cả Windows lẫn Android ở AG-20 ([AG-20 evidence](evidence/ag20/README.md)); quét `693` texture không còn trường hợp lệch kích thước thực tế. |
| Vị trí hàng ký hiệu | QueueOffset của 17 rig được đặt cứng (0, 1.95) trong RigZombieView, của Basic (0, 1.9) trong AnimatedZombieView. ZombieData.symbolOffset không áp dụng cho chúng. symbolOffset cũ của Zomboss (0,2.05), Snorkel (0,1.48), Balloon (0,1.38), Bungee (0,1.05) được đặt cho sprite baked cũ nên không dùng lại khi chưa đo bằng mắt trong Unity. |
| Lệnh làn | Khi có cây laneBound, I và chữ số 2–6 (mô hình 20 lớp CX-19 `final20_v5_dinov2s_lr.joblib`) là lệnh đổi làn và bị loại khỏi bể ký hiệu zombie; số "1 có cờ" được nhận dạng hình học (`FlaggedOneDetector`). Lớp "6" và mẫu vòng tròn ngón tay mới chỉ có nét thật của một người vẽ (người ngoài: NOT RUN), nên 6 nút chọn làn là phương án dự phòng bắt buộc. [Tài liệu AI](ai-recognition.md), [model-20-update.md](model-20-update.md), [test plan](test-plan.md). |
| Nền hồ | Nền Map 3–4 đã kiểm chứng bằng mắt trong Unity 6000.5.8f1 với tọa độ chân năm làn AG-18 (`1,35 / 0,46 / −0,42 / −1,22 / −2,05`) và 2 lá sen cố định trong hồ. [AG-19 evidence](evidence/ag19/README.md). |
| Sương map 4 | Gameplay fog áp dụng ở 4-4 và 4-6 (`+80.2` chênh sáng vùng phải); các màn map 4 còn lại dùng sương trang trí (`+38.5`, nằm dưới zombie/ký hiệu). [AG-19 evidence](evidence/ag19/README.md). |
| APK release có ký | THIẾU quy trình APK production đã ký. [Checklist release](release-checklist.md). |
| Font | Lilita One và Bangers đã có tệp OFL trong repo. Chưa tìm thấy tham chiếu tên font trong script hoặc scene. [Giấy phép font](fonts-license.md). |
| Nhạc nền | Hai bản nền menu và gameplay được xuất từ cùng nguồn mainmusic.mo3 của PvZ_Assets. Chưa có biến thể nguồn được ghi nhận. OST chính thức có bản quyền và không đưa vào Git. [Nguồn asset](licenses.md). |
| Phạm vi asset PvZ | Repo công khai có art/audio PvZ dùng trong phạm vi đồ án phi thương mại theo cho phép của giảng viên. Cần thay art/audio trước khi phát hành công khai hoặc thương mại ngoài phạm vi đó. [Giấy phép](licenses.md). |
| FPS Android | THIẾU phép đo trên thiết bị Android thật với ~26 zombie đồng thời (xem [phone-test-checklist.md](phone-test-checklist.md)). Đo **thay thế trong Unity Editor** (AG-21, Intel Iris Xe / D3D12, bị khóa vsync 60 Hz nên `avg ≈ p99 ≈ 16.7 ms` KHÔNG chứng minh dư tài nguyên hay FPS điện thoại): màn 3-3 (26 zombie đồng thời) `texMem 112.2 MB`, `avg 16.67 ms / p99 16.92 ms`; màn 3-5 (26 zombie đồng thời) `texMem 113.1 MB`, `avg 16.67 ms / p99 17.57 ms`. |
| HouseEntry camera pan | Khi zombie vào nhà ở màn 1-1, camera lia sang trái vượt nhẹ mép ảnh nền 1400×600 làm lộ một dải hẹp nền skybox ở rìa trái màn hình ([AG-21 evidence](evidence/ag21/house_entry_gameover.jpg)). Không ảnh hưởng luồng GameOver hay nút chơi lại. |

Catalog tải dữ liệu từng map khi vào màn chọn hoặc gameplay. Năm map vẫn được đóng gói vì nằm trong `Resources`. Giảm dung lượng APK bằng cách phân phối map riêng cần Addressables và chưa triển khai.

Hệ mặt trời và trồng cây phụ đang tắt theo mục 1 của tài liệu thiết kế. Mã, sprite và clip vẫn có trong repo. Đã gỡ `Sun_Idle`, `SunFlower_Idle`, `WallNut_Stage0` và `CherryBomb_Explode` khỏi `PvZUiAssets` cùng các tham chiếu art trồng cây tắt trong scene Gameplay. `PvZ_Tombstone` vẫn dùng cho nút chọn màn.

Scene phát hành tắt trồng cây phụ. Khi bật và zombie gặp cây chắn, nhánh cắn vẫn phát âm thanh. Các animator zombie hiện thiếu state Eat nên zombie dùng Walk tại chỗ.

Ba atlas UI, đạn và ký hiệu cần được tạo trong Unity theo [quy ước asset](asset-conventions.md).

Mười một controller trong `unity/Assets/Animations/` hiện không có tham chiếu asset. Nhóm zombie gồm `Basic`, `Conehead`, `Buckethead`, `Football`, `Gargantuar`, `Imp` và `Pogo`, được giữ lại vì có thể cần cho video so sánh cũ và mới trong báo cáo đồ án. Nhóm cây gồm `Sun`, `SunFlower`, `WallNut` và `CherryBomb`, được giữ cùng asset của hệ trồng cây phụ đang tắt.

## Hồ bơi 6 làn (CD-01 / AG-31)

- Làn 6 chọn được bằng cả nút làn 6, phím `6` trong Editor và vẽ số `6` (mô hình 20 lớp CX-19); tuy nhiên lớp `6` hiện chỉ có nét ngón tay thật của một người nên nút 6 vẫn là phương án dự phòng.
- Nền hàng cỏ thứ hai phía dưới hồ bơi (cho 6 làn) là phần do nhóm tự dựng/mở rộng từ nền gốc.
- Kích thước và độ lệch thị giác của Melon-pult / Nấm trên lá sen ở chế độ 6 làn hiện giữ theo nền CD-01/Vỹ (đợi Hậu quyết định riêng).
- Zombie ở làn 5 đè lên mép hồ khoảng 0,5–0,65 đơn vị, vì hàng cỏ (0,82) thấp hơn thân zombie (khoảng 1,4). Mục tiêu ≤0,1 chưa đạt.
- Ở làn 1, đỉnh đầu zombie chạm sát mép trên khung hình.
- Thanh tiến độ ở góc dưới phải có thể che zombie làn 6 lúc mới xuất hiện.
- Nhận "1 có cờ" cần nét có ít nhất 12 điểm; nét vẽ quá nhanh có thể bị bỏ qua.
- Cân bằng gameplay với 6 làn chưa được chơi thử.
