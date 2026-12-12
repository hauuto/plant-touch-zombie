# Animation zombie trong Gameplay

Nguồn bàn giao là gói AN-01 đến AN-04 trong thư mục Downloads/plants-and_xombie. Nhập thư mục Assets/ZombieAnimation, giữ GUID và 170 frame thân đã tách đầu. Dữ liệu gốc được gói bàn giao ghi nhận từ commit 8ba94e95cfe7d0de5682f8258d3b932dbdac885c. Không chép Packages hoặc ProjectSettings của gói vào dự án.

## Đầu xanh ô liu · Thường, Nón cam và Nón sắt

[So sánh cùng tư thế](evidence/zombie-heads/olive.png) · [Đi, ăn và trúng đạn](evidence/zombie-heads/olive-basic.png)

Mẫu Olive dùng ảnh đầu trống được tạo theo biểu tượng thanh tiến độ và sprite đầu lớn trong dự án. Tệp nguồn nằm ở `Assets/ZombieAnimation/Rigs/HeadArt/Classic/olive.png`. Giữ tệp này khi nhập lại gói đợt 1. Unity điều chỉnh sắc độ da theo màu trung gian của `Assets/Art/UI/PvZ_FlagHead.png` rồi vẽ ký hiệu đen trực tiếp trên da. Mũ, xô và dấu được đặt lại theo dáng đầu cao hơn. Hai mẫu xám vẫn có trong Classic.asset.

## Đợt 1 · Thường, Nón cam và Nón sắt

[So sánh A và B trong Gameplay](evidence/zombie-heads/classic-ab.png) · [Thường trước và sau](evidence/zombie-heads/classic-basic.png) · [Video đạn trúng](evidence/zombie-damage/gameplay.mp4)

Gói `zombie_heads_stage1.zip` dùng chung một cổ, hai ảnh đầu và bốn lớp xô. Mặc định hiện tại là **Olive**. Để thử lại A hoặc B, mở `Assets/ZombieAnimation/Rigs/HeadArt/Classic.asset`, đổi **Variant** sang **A** hoặc **B** trong Inspector rồi Play. Thay đổi áp dụng cùng lúc cho ba loại. Thử ở 1-1, 3-3 và 3-5.

- Thường dùng 92 điểm cổ khi đi và 78 điểm khi ăn. Đầu đi theo khung cũ, cổ gắn vào áo và không đi theo đầu rơi.
- Nón cam giữ ảnh nón gốc, đặt theo điểm gắn trong ZIP. Nón sắt có mặt trước và quai sau, gồm cả phiên bản móp. Sau khi mất lần lượt 1, 2 và 3 HP, xô móp, quai rời rồi thân xô rơi.
- Căn từng dấu theo bán kính nét mực và khoảng trống dưới mũ. Ảnh so sánh chụp cùng tư thế khi dừng thời gian trong bài kiểm tra. A/B là hai phương án tạo hình, không thay đổi sát thương hay số máu.

## Đầu và khớp cổ

[Zombie Thường trước và sau](evidence/zombie-heads/basic.png) · [So sánh trong Unity](evidence/zombie-heads/heads.png) · [Video kiểm tra trang bị và Imp](evidence/zombie-heads/heads.mp4)

Gói `zombie_heads_06_07_10.zip` cung cấp 11 lớp mới và một ống thở dùng lại. Ba bộ được lưu tại `Assets/ZombieAnimation/Rigs/HeadArt`. Trình nhập giữ nguyên PNG và chuyển thông số điểm gắn từ tọa độ ảnh sang tọa độ Unity. Các ảnh được dùng chung giữa các zombie cùng loại.

| Tạo hình | Cách ghép |
|---|---|
| Bầu dục | Cổ đi theo áo giáp. Mũ sau và mũ trước tách thành một cụm khi mất 4 HP. |
| Khổng lồ | Đầu theo khớp đầu, cổ và mép áo theo thân. Imp đi theo lưng và ẩn khi ném. |
| Ống thở | [Video hai chu kỳ](evidence/snorkel/cycle.mp4) · [Các lần chuyển trạng thái](evidence/snorkel/snorkel.csv). Đi bằng chân vịt trên bờ. Xuống hồ chỉ lộ ống thở trong 3 giây, sau đó nổi 3 giây. Mỗi lần nổi chọn lại ký hiệu trong tập của màn. Mất 1 HP thì rơi chân vịt. Mất đủ 2 HP thì rơi kính và ống thở. |
| Phao vịt | [Đầu cũ bên trái, đầu mới bên phải](evidence/zombie-heads/duck-head.png). Dùng sprite riêng `HeadArt/DuckyTube.png` và chuyển động cổ gốc của Phao vịt. [Tư thế ăn cây](evidence/zombie-heads/duck-bite.png). |
| Nhảy gậy, Báo, Cửa chắn, Nhảy dù | Tận dụng đầu và cổ của Ống thở, bỏ kính và ống. |
| Imp, Xe mìn | Dùng đầu Bầu dục không đội mũ đỏ. Giữ phụ kiện riêng của từng loại. |
| Bóng Bay | [Đầu riêng khi bay và tiếp đất](evidence/zombie-heads/balloon.png). Mặt trống xanh ô-liu tạo từ `Parts/zombie_balloon_head.png`, bám khớp đầu. Mũ, dây và bóng có lớp riêng. Có 2 HP, đòn trực tiếp 1 sát thương làm nổ bóng và còn 1 HP. |
| Bốn boss cuối map 2–5 | Giữ các tạo hình riêng đã có. |

Video dùng bốn mục tiêu trong cảnh Gameplay, cố định vị trí để quan sát và gọi sát thương kiểm thử trực tiếp. Xem video ở trang [rơi bộ phận](zombie-damage.md) để kiểm tra va chạm với đạn thật.

## Phần đã tích hợp

Zombie Thường dùng prefab Basic_Animated_AN04 qua trường animatedVisualPrefab của Basic.asset. WaveSpawner và ZombieController ưu tiên trường này. AnimatedZombieView chuyển ID ký hiệu, trạng thái ăn cây, tốc độ bước và sự kiện rơi đầu sang phần hiển thị.

- Đi bằng 92 frame ở nhịp gốc 24 FPS, điều chỉnh nhịp theo vận tốc và tỷ lệ hiển thị. Random pha khi sinh để các zombie không bước đồng loạt.
- Ăn cây dùng 78 frame riêng. Ngừng xoay cả thân khi đang ăn bằng animation này.
- Đầu và dấu dùng cùng một neo theo từng frame. Giữ 15 ID ký hiệu hiện tại.
- Cả 15 dấu giữ hướng thẳng khi đầu nghiêng. Căn theo tâm và bán kính vùng mặt của đầu mới, làm nét đậm hơn bằng shader trên sprite trong suốt.
- Khi trúng đạn, đầu rơi mang dấu cũ. Zombie sống tiếp nếu còn HP. Khi hết HP, thân khuỵu xuống trong 1,05 giây, nằm lại 0,3 giây rồi mờ dần trong 0,7 giây. PlayDeath không tạo thêm đầu thứ hai.
- Bộ BodyCollapse gồm 33 khung hình từ anim_death2 của Zombie.reanim trong gói bàn giao, khung 217–249. Dùng 15 lớp thân, không ghép đầu. Pivot chân ở (260, 26) tính từ góc dưới trái trên ảnh 416 × 280, 96 PPU.
- Đầu rơi chạm nền của làn rồi mờ đi. Không có collider hay logic gây sát thương.
- Giữ HP 2, tốc độ và luật chiến đấu hiện tại của zombie Thường.

## 17 loại còn lại trong Gameplay

WaveSpawner tạo đối tượng theo ZombieData của từng màn. Với 17 loại mới tích hợp, ZombieController dựng các lớp ảnh bằng RigZombieView và trường motionRig. Mỗi loại dùng một asset dữ liệu thay cho prefab Animator riêng. Basic vẫn dùng prefab như trên. Bỏ tham chiếu motionRig trên bản sao dữ liệu khi cần so với hình cũ.

| Nhóm | Chuyển động và giới hạn |
|---|---|
| Imp, Nón cam, Nón sắt, Bầu dục | Nhịp bước dựa trên độ dài bước trong nguồn và vận tốc trong game. Mũ Bầu dục có hai lớp kẹp quanh đầu. Ký hiệu đặt trong khoảng trống của mặt. |
| Pogo | Nhịp nén dùng pha nhảy của controller. Sau khi vượt cây thì đi bộ. |
| Gargantuar | Mặt Imp đi theo lưng. Khi game phát sự kiện ném, ẩn Imp trên lưng và chạy động tác ném, bay, tiếp đất. Chỉ WaveSpawner sinh Imp. |
| Báo, Ống thở, Bóng | Chuyển tư thế sau khi mất báo, bơi, lặn, nổ bóng và đi bộ. |
| Phao vịt | [Hồ ban ngày và ban đêm](evidence/zombie-heads/duck-pool.png). Trên bờ dùng phao khô và bước chân. Khi tâm zombie vào đoạn nước trên làn hồ, phát tiếng nước và hiệu ứng bắn nước một lần, sau đó bơi. Tư thế ăn và chết cũng phụ thuộc vị trí. |
| Nhảy dù, Cửa chắn | Dùng bộ mới với khớp vai, cổ, bàn tay và chân. Dù có động tác đáp và thu. Cửa có ba hình lưới và tay nắm riêng. |
| Xe mìn | Chuyển động xe, bánh và người lái từ Zamboni. |
| Nấm và Sương | Mỗi boss có lớp cơ thể, mặt, phụ kiện, hiệu ứng và clip kỹ năng riêng. |
| Cá mập | Thân, đuôi, hàm, vây, người cưỡi và gợn nước tách lớp. Khi lặn ẩn đầu và dấu. |
| Zomboss | Khớp tay chân máy, vỏ máy ba mức, đầu máy và phi công tách riêng. |

Hai nền hồ của bản đồ 3 và 4 dùng chung giới hạn `LaneLayout.poolLeftX` và `poolRightX` từ −4,46 đến 2,58. Nếu thay nền, căn hai giá trị này theo mặt nước. Kiểm tra trong màn 3-1 và 4-1. Thay đổi này chỉ tác động đến hình ảnh và âm thanh của zombie Phao vịt.

## Bản bổ sung ngày 12/12/2026

[Video Unity](evidence/animation-supplement/gameplay.mp4) · [Ảnh trước ở trên, sau ở dưới](evidence/animation-supplement/comparison.jpg) · [Kết quả kiểm tra](evidence/animation-supplement/result.json)

Hai ZIP trong `Downloads/plants-and_xombie/animation_bosung` qua kiểm tra CRC và đọc được toàn bộ JSON, PNG. Đã xác minh SHA-256 của gói rời gốc trong Downloads theo dependencies.json. Phần mềm chuyển đổi đọc dữ liệu từ ZIP trực tiếp, không thực thi script đính kèm.

- Motion có 47 clip trên 6 bộ. Cửa chắn 5, Nhảy dù 8, Nấm 8, Cá mập 8, Sương 9 và Zomboss 9. Bộ chuyển đổi tính tư thế từ khớp cha, tâm xoay và kích thước từng ảnh. Dấu dùng tọa độ theo khung hình và giữ thẳng. Lớp đầu rời chụp đúng tư thế hiện tại.
- Điều chỉnh để phù hợp với làn gồm vị trí cổ, độ dài chi, kích thước cá mập và vùng hiển thị ký hiệu. Cắt đoạn mờ ở cuối clip gục để Unity giữ thân trên sân rồi tự giảm độ đậm. Khi game cho phép nhắm Cá mập trở lại, dùng tư thế đầu tiên đã lộ mặt trong clip nổi.
- Damage là bản vá dữ liệu của 18 loại. Có 63 quy tắc gồm các mốc mất HP, lần trúng trực tiếp đầu tiên và lúc chết. Imp chỉ rơi đầu. `ZombieBreakParts` chạy khi controller xác nhận đòn. Mảnh có khớp được tách theo tư thế thật. Vải, đai, giáp vai và ốp xe có lớp phủ đi theo khớp. Các mảnh dùng quỹ đạo riêng trong DropMotions.json. Xem [bảng sát thương và video](zombie-damage.md). Chỗ hỏng trên hình nền ở các trường hợp đó chưa được vẽ lại đầy đủ. Basic dùng các lớp cơ thể chung với Nón cam sau khi mất cẳng tay, giữ nguyên đầu và khung nhịp riêng của Basic.
- Chuyển động dùng dữ liệu trực tiếp trong `Assets/ZombieAnimation/Rigs/Supplement`. Không cần cài Blender hoặc thêm gói Unity. Một số clip là biến thể tham khảo. Ví dụ, cửa rơi dùng các lớp đang cầm thay cho phát thêm clip frame_fall, tránh hiện hai cửa.

## Dữ liệu và tái tạo

- Mở dự án `unity`, chờ import, mở `Assets/Scenes/Gameplay.unity` và nhấn Play. Không cần ZIP khi chạy dự án.
- `Assets/ZombieAnimation/Rigs` chứa 17 bộ dữ liệu, 17 tệp chuyển động JSON và các ảnh PNG gốc trong Parts. Mỗi tệp lưu các lớp theo thứ tự vẽ, các tư thế theo từng khung và khoảng cách của một chu kỳ bước. Không cần cài phần mềm dựng xương.
- Chỉ khi cần xuất lại, chạy từ gốc kho mã bằng Python 3.10 trở lên. Giữ nguyên prefab Basic, tệp meta mẫu và các hình PvZBakedSymbols.

```powershell
python tools/build_zombie_rigs.py "C:\Users\vyx\Downloads\plants-and_xombie\PvZ_Animation_AN01_AN04_Unity6000_5_8f1.zip"
```

Sau khi tạo lại bộ nền, **chạy tiếp** lệnh sau để khôi phục sáu bộ bổ sung, hình đầu dùng chung dưới mũ và quy tắc rơi bộ phận trong ZombieData. Chạy bước nhập đầu sau cùng mỗi khi dựng lại dữ liệu. Cần Python có Pillow và năm ZIP nguồn.

```powershell
python tools/import_zombie_supplement.py "C:\Users\vyx\Downloads\plants-and_xombie\animation_bosung" "C:\Users\vyx\Downloads\plants-and_xombie\tach_bo_phan\PvZ_DetachableParts_Animation_Only_Unity6000_5_8f1.zip"
python tools/import_zombie_heads.py "C:\Users\vyx\Downloads\plants-and_xombie\animation_bosung\zombie_heads_06_07_10.zip"
python tools/import_classic_heads.py "C:\Users\vyx\Downloads\plants-and_xombie\animation_bosung\zombie_heads_stage1.zip"
```

## Kiểm thử và video

Lưu scene trước khi chạy menu **PlantTouchZombie → Check Animated Zombie Gameplay**. Công cụ mở Gameplay, tắt nhận dạng trong lượt thử và dùng ký hiệu định sẵn. Kiểm tra từng loại trong cấu hình 30 màn bằng WaveSpawner, 15 ID ký hiệu, ẩn dấu, sát thương, mất báo, nổ bóng, tiếp đất, ném Imp và chu kỳ lặn/nổi. Kiểm tra từng chuỗi đánh 1 và 2 sát thương cho 18 loại gồm cả Imp, đếm số mốc và kiểm tra dữ liệu 47 clip. Chưa kiểm chứng thủ công từng khung hoặc từng vị trí rơi. Đây là kiểm thử sinh và hiển thị, chưa chơi trọn 30 màn. Kết quả trong `.utmp/animation-gameplay` hoặc đường dẫn PTZ_ANIMATION_OUTPUT.

Đặt biến môi trường PTZ_RECORD_RIGS=1 trước khi khởi chạy Unity để ghi thêm ảnh 960 × 540 ở 15 khung hình/giây trong thư mục frames. Video dùng đội hình thử trên cùng sân để dễ so sánh. Tình huống trúng đòn do kiểm thử gọi trực tiếp, thời gian chờ kỹ năng được rút ngắn. Thứ tự từ trái sang phải theo mỗi đoạn khoảng 5 giây.

| Thời gian | Đội hình |
|---|---|
| 0–5 giây | Basic cũ ở trên và Basic mới ở dưới |
| 5–10 giây | Imp, Nón cam, Pogo, Nón sắt |
| 10–15 giây | Bầu dục, Gargantuar, Báo, Phao |
| 15–20 giây | Ống thở, Bóng, Cửa chắn, Nhảy dù |
| 20–25 giây | Xe mìn, Nấm, Cá mập, Sương |
| 25–30 giây | Zomboss |

[Video trước khi bổ sung](evidence/animated-roster/gameplay-18.mp4) gồm 444 khung hình. Đã kiểm tra ảnh Unity ở 1280 × 720, [1600 × 720](evidence/animated-roster/wide-12.png) và [640 × 360](evidence/animated-roster/small-8.png). [Kết quả kiểm thử](evidence/animated-roster/result.json).

Chưa nghiệm thu hiệu năng Android, tải đông zombie và mọi tổ hợp tư thế với ký hiệu. Tốc độ ghi hình thử không phải số đo hiệu năng.
