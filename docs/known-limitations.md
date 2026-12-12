# Giới hạn hiện tại

| Hạng mục | Giới hạn và căn cứ |
|---|---|
| Hình cây mới | Năm cây dùng hình tạm theo [manifest](assets-import-manifest.md). Đậu đôi và Nấm cầu vẫn cần tạo hình cuối. |
| Zombie baked | Hình toàn thân baked là ảnh tĩnh theo trạng thái. Chuyển động thủ tục tạm thời dùng nhún dọc, dịch ngang, xoay và nhịp theo tốc độ chạy. Clip bước đầy đủ cần ảnh thân sạch, vùng mặt và các lớp thân, đầu, tay để chuyển sang kiến trúc decal. Tách và tái xuất ảnh thân với ký hiệu riêng là hướng chưa triển khai. [Tài liệu import](pvz-symbols-import.md) và [tích hợp zombie](zombie-gameplay-integration.md). |
| Lệnh làn | Khi có cây laneBound, I và chữ số 2–5 là lệnh đổi làn và bị loại khỏi bể ký hiệu zombie. I vẫn là ký hiệu nhận dạng dùng ngoài ngữ cảnh đổi làn. Nhận dạng 2–5 bằng nét vẽ thật trên điện thoại chưa được kiểm chứng. [Tài liệu AI](ai-recognition.md), [test plan](test-plan.md). |
| Nền hồ | Nền Map 3–4 đã chỉnh vùng nước theo tọa độ chân năm làn của AG-18 (1,35 / 0,46 / −0,42 / −1,22 / −2,05). Chờ kiểm tra trong Unity. [Map 3](evidence/map3-pool-lanes.jpg) · [Map 4](evidence/map4-pool-lanes.jpg). |
| Sương map 4 | Gameplay fog áp dụng ở 4-4 và 4-6. Các màn map 4 còn lại chỉ có lớp sương trang trí; lớp đó không đổi điều kiện hiển thị ký hiệu. [Test plan](test-plan.md). |
| APK release có ký | THIẾU quy trình APK production đã ký. [Checklist release](release-checklist.md). |
| Font | Lilita One và Bangers đã có tệp OFL trong repo. Chưa tìm thấy tham chiếu tên font trong script hoặc scene. [Giấy phép font](fonts-license.md). |
| Nhạc nền | Hai bản nền menu và gameplay được xuất từ cùng nguồn mainmusic.mo3 của PvZ_Assets. Chưa có biến thể nguồn được ghi nhận. OST chính thức có bản quyền và không đưa vào Git. [Nguồn asset](licenses.md). |
| Phạm vi asset PvZ | Repo công khai có art/audio PvZ dùng trong phạm vi đồ án phi thương mại theo cho phép của giảng viên. Cần thay art/audio trước khi phát hành công khai hoặc thương mại ngoài phạm vi đó. [Giấy phép](licenses.md). |
| FPS Android | THIẾU phép đo trên thiết bị thật với khoảng 26 zombie đồng thời. CX-6: NOT RUN. [Test plan](test-plan.md). |

Ước tính VRAM cho toàn bộ 272 texture baked được tham chiếu là khoảng 52 MB (272 × khoảng 0,19 MB mỗi texture), tính từ kích thước sau giới hạn 512 px và định dạng ETC2_RGBA8. Chưa đo bằng Memory Profiler trên thiết bị.

Catalog tải dữ liệu từng map khi vào màn chọn hoặc gameplay. Năm map vẫn được đóng gói vì nằm trong `Resources`. Giảm dung lượng APK bằng cách phân phối map riêng cần Addressables và chưa triển khai.

Hệ mặt trời và trồng cây phụ đang tắt theo mục 1 của tài liệu thiết kế. Mã, sprite và clip vẫn có trong repo. Đã gỡ `Sun_Idle`, `SunFlower_Idle`, `WallNut_Stage0` và `CherryBomb_Explode` khỏi `PvZUiAssets` cùng các tham chiếu art trồng cây tắt trong scene Gameplay. `PvZ_Tombstone` vẫn dùng cho nút chọn màn.

Scene phát hành tắt trồng cây phụ. Khi bật và zombie gặp cây chắn, nhánh cắn vẫn phát âm thanh. Các animator zombie hiện thiếu state Eat nên zombie dùng Walk tại chỗ.

Ba atlas UI, đạn và ký hiệu cần được tạo trong Unity theo [quy ước asset](asset-conventions.md). Atlas thân zombie phụ thuộc kiến trúc decal để các biến thể ký hiệu dùng chung texture thân. Chuyển đổi cần 18 ảnh thân sạch theo trạng thái và 11 bộ tọa độ vùng mặt. Clip bước đi cho 11 zombie mới còn cần lớp thân, tay và đầu.
