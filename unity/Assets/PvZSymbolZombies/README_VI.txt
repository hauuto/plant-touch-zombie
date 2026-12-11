BẢN DÀNH CHO UNITY 6000.5.8f1

CÁCH 1 — NHẬP VÀO DỰ ÁN BẠN ĐANG LÀM
1. Mở dự án hiện tại bằng Unity 6000.5.8f1.
2. Assets > Import Package > Custom Package, chọn PvZSymbols_Unity_6000_5_8f1.unitypackage đi kèm ZIP này; Import toàn bộ.
3. Chờ Unity biên dịch xong, chọn Tools > PvZ Symbols > 0. Prepare for Unity 6000.5.8f1.
4. Lệnh này dựng lại prefab, scene, material bằng chính Editor 6000.5.8f1 đang chạy và mở demo mới. Nhấn Play, thử Next/Previous, Random và Move left.
Lệnh chỉ xử lý asset trong Assets/PvZSymbolZombies. Nếu bạn đã tùy biến 7 prefab của gói trước, hãy duplicate prefab tùy biến ra thư mục khác trước khi import hoặc chạy Setup.

CÁCH 2 — MỞ PROJECT MẪU RIÊNG
1. Giải nén ZIP này ra ổ đĩa.
2. Unity Hub > Projects > Add > Add project from disk, chọn thư mục PvZSymbols_Project_6000_5_8f1 có Assets, Packages, ProjectSettings.
3. Mở bằng Editor 6000.5.8f1. ProjectVersion.txt đã khai báo đúng phiên bản này; không cần đổi phiên bản Unity của dự án bạn đang làm.
4. Chờ Unity import, chọn Tools > PvZ Symbols > 0. Prepare for Unity 6000.5.8f1, sau đó Play.
Project mẫu dùng pipeline Built-in và các module tích hợp. Không có Library/Temp/cache; Unity sẽ tạo chúng ở lần mở đầu.

THAY ĐỔI SO VỚI GÓI TRƯỚC
- Thêm project mẫu với ProjectSettings/ProjectVersion.txt: m_EditorVersion: 6000.5.8f1.
- Thêm menu Prepare riêng cho đúng Editor, cho phép Unity dựng và ghi lại dữ liệu prefab/scene/material theo serializer của phiên bản đang dùng.
- Chuyển cập nhật ký hiệu trong Inspector sang CustomEditor, tránh thay đổi Transform/SpriteRenderer ngay trong OnValidate lúc Unity đang tải hierarchy.
- Giữ nguyên byte ảnh, 7 loại zombie, 15 ký hiệu và các tọa độ căn mặt.
- Không giả lập bằng cách đổi số version trong file YAML; bước Prepare chạy thật trong Unity của bạn.

XÁC MINH
Đã kiểm tra cú pháp 8 file C#, cấu trúc dữ liệu và tham chiếu; kiểm tra ProjectVersion, đủ asset và file đóng gói.
Chưa biên dịch hoặc chạy Play Mode/GPU trong Unity 6000.5.8f1 ở môi trường tạo gói vì không có Unity Editor.
Prepare tạo Assets/PvZSymbolZombies/Generated/UnityEditorPreparation.json ghi phiên bản Editor thực sự và kết quả ghi lại asset. Báo cáo này chỉ xuất hiện sau khi bạn chạy menu, không phải chứng nhận Play Mode đã được thử.

BỘ UNITY: ZOMBIE VÀ KÝ HIỆU LÀ HAI LỚP RIÊNG

CÀI VÀ CHẠY NHANH
1. Giải nén file ZIP này. Mở dự án Unity 2D của bạn.
2. Nhấp đúp PvZSymbols_Unity_6000_5_8f1.unitypackage, hoặc vào Assets > Import Package > Custom Package, chọn file đó và Import tất cả.
3. Trong Project, mở Assets/PvZSymbolZombies/Generated/Scenes/SymbolsDemo.unity. Nhấn Play.
4. Bấm Next/Previous để đổi cả nhóm qua đủ 15 ký hiệu; Random for each zombie để mỗi con nhận ký hiệu riêng; bật Move left and sway để xem ký hiệu đi cùng zombie.
5. Để dùng trong game của bạn, kéo một trong 7 prefab ở Assets/PvZSymbolZombies/Generated/Prefabs vào Scene.
6. Trong Inspector của zombie, ở component Zombie Symbol, đổi Selected Symbol. Khi chơi, dùng SetSymbol(...) như ví dụ bên dưới. Bật Walking trong Zombie Mover nếu muốn nó tự tiến sang trái.

NẾU PREFAB/ẢNH CHƯA HIỂN THỊ ĐÚNG SAU KHI IMPORT
Chờ Unity biên dịch xong rồi chạy Tools > PvZ Symbols > 1. Setup or Repair Kit.
Menu này đặt lại chế độ Sprite, pivot, kích thước, material; dựng lại 7 prefab và thư viện ký hiệu bằng chính Unity Editor của bạn.
Lưu ý: Setup ghi lại 7 prefab và thư viện của bộ này. Nếu đã tùy biến prefab, hãy duplicate prefab của bạn ra thư mục khác trước khi chạy lại Setup.
Có thể chạy Tools > PvZ Symbols > 2. Create and Open Demo Scene để tạo thêm demo; thao tác này hỏi lưu Scene hiện tại và không ghi đè Scene cũ.
Tools > PvZ Symbols > 3. Validate Kit kiểm tra liên kết prefab và đủ 15 ký hiệu ngay trong Unity.
Không cần cài package ngoài, TextMeshPro hay đổi Input System. Không tự đổi Project Settings.

BÊN TRONG MỖI PREFAB
Zombie root có ZombieSymbol, ZombieMover và SortingGroup.
Visual là phần hình zombie. Face_Main nằm dưới Visual, và Symbol nằm dưới Face_Main.
Gargantuar có thêm Face_ImpPassenger và Symbol thứ hai; hai mặt dùng chung ký hiệu.
Thay đổi vị trí/góc xoay/tỉ lệ của root hoặc Visual thì ký hiệu tự đi cùng. SortingGroup giữ hình và ký hiệu của mỗi con cùng một nhóm hiển thị; trong nhóm, hình ở Order 0, ký hiệu ở Order 10.
Muốn đổi hướng, xoay/phản chiếu cả Visual bằng localScale.x, không chỉ bật Flip X trên SpriteRenderer thân, vì Flip X riêng thân không phản chiếu tọa độ các đối tượng con.
Muốn chỉnh vị trí ký hiệu: di chuyển Face_Main hoặc Face_ImpPassenger. Muốn chỉnh kích thước tối đa: đổi Canvas Size trong mảng Faces của ZombieSymbol.

VÍ DỤ CODE TRONG GAME
using PvZSymbolZombies;

GameObject zombie = Instantiate(zombiePrefab, spawnPosition, Quaternion.identity);
ZombieSymbol face = zombie.GetComponent<ZombieSymbol>();
face.SetSymbol(SymbolId.Heart);             // Gán hình tim cho zombie này.
zombie.GetComponent<ZombieMover>().walking = true;

face.SetRandomSymbol();                    // Chọn ngẫu nhiên 1 trong 15 mẫu.
bool same = face.CurrentSymbol == otherZombie.CurrentSymbol;
// Dùng CurrentSymbol để chọn 1-3 zombie cùng ký hiệu cho Đậu 3 tia.

MÃ KÝ HIỆU THEO THỨ TỰ MẪU
0 Dash: Gạch, Lv1
1 I: I dọc, Lv1
2 Circle: Tròn, Lv1
3 Wave: Gợn sóng, Lv1
4 V: V, Lv2
5 L: L, Lv2
6 Heart: Tim, Lv2
7 Triangle: Tam giác, Lv3
8 N: N, Lv3
9 Lightning: Sấm gấp khúc liên tục, Lv3
10 M: M, Lv4
11 Square: Vuông, Lv4
12 E: E, Lv4
13 Star: Sao, Lv5
14 Hexagon: Lục giác, Lv6

NỘI DUNG
- 7 zombie mặt xám đã sửa quai xô/khung mũ, giữ nguyên PNG của bản v3.
- 15 ký hiệu 224 x 224 lấy nguyên byte từ ZIP bạn gửi.
- 7 prefab, thư viện SymbolLibrary, cảnh demo dựng sẵn.
- Mã đổi ký hiệu riêng từng zombie, di chuyển sang trái, lắc/nhún nhẹ và demo chọn ký hiệu.
- 5 map không nước, 4 cây và 3 ảnh đạn từ bản v3 để bạn tiếp tục sử dụng.
- Shader và material unlit để hiện ảnh không cần đèn. Material FaceInk chỉ làm nền trắng của ký hiệu trở nên trong suốt khi vẽ; không sửa ảnh gốc và không có ô trắng đè lên mặt.
- Docs/Preview_All_105_Combinations.jpg: hình xem nhanh 7 x 15 bố cục, được dựng bằng mã từ các lớp ảnh; không phải ảnh chụp Unity và không phải 105 sprite dùng trong game.

CHUYỂN ĐỘNG VÀ ANIMATION
Ảnh thân hiện vẫn là ảnh toàn thân tĩnh. Mover di chuyển cả đối tượng; Procedural Sway thêm nhún/lắc nhẹ. Chân/tay/miệng chưa có animation từng bộ phận.
Trong game thật, Demo Loop phải tắt (prefab mặc định đã tắt). Nó chỉ bật trong demo để các con không đi mất khỏi khung nhìn.
Nếu đã dùng mã di chuyển riêng, tắt hoặc bỏ ZombieMover. Nếu dùng Animator điều khiển Visual, tắt Procedural Sway để tránh hai hệ cùng ghi vào Transform.
Khi dựng rig đầu riêng về sau, đặt Face_Main làm con của đầu/bone đầu và căn lại vị trí; ký hiệu sẽ theo chuyển động đầu.
Đây là bộ hiển thị và di chuyển cơ bản, chưa phải game hoàn chỉnh: chưa có máu, va chạm, ăn cây, đạn, luật thắng/thua hay ném Imp.

KIỂM TRA VÀ GIỚI HẠN
Đã kiểm tra cú pháp C#, cấu trúc YAML, mọi GUID/fileID nội bộ, đủ 7 prefab/15 ký hiệu và 120 vị trí hiển thị (105 tổ hợp, thêm mặt Imp trên lưng Gargantuar).
Đã đối chiếu để bảo đảm byte ảnh zombie và 15 PNG ký hiệu gốc không thay đổi.
Môi trường tạo gói không có Unity Editor nên CHƯA chạy Play Mode, chưa biên dịch C# với thư viện Unity và chưa kiểm tra shader trên GPU trong Unity. Cần chạy demo/Validate Kit trong phiên bản Unity của bạn; Setup là cách dựng lại prefab theo Editor hiện tại nếu cần.
Phiên bản mục tiêu của bản này: Unity 6000.5.8f1. Project mẫu dùng Built-in, không tải thêm URP. Nếu nhập vào dự án URP có sẵn, vẫn cần kiểm tra shader khi chạy demo; HDRP chưa được kiểm tra.

NGUỒN
Ký hiệu: ky-hieu-le-224x224.zip do bạn cung cấp.
Zombie, cây, map, đạn: PvZ_Complete_Assets_v3 đã tạo trong cuộc trò chuyện.
Repo chính: https://github.com/FregD156/PvZ_Assets
Map tường thành tuyết: https://github.com/jiangnangame/New-Plants-vs-Zombies-JavaScript/blob/master/images/interface/backgroundwall.jpg
Tài liệu API tham khảo chính thức được ghi trong Docs/API_Sources.txt.
