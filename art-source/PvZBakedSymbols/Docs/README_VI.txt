ZOMBIE ĐÃ GẮN SẴN ĐỦ 15 KÝ HIỆU

NỘI DUNG
375 PNG đã ghép ký hiệu, nền trong suốt:
- 7 zombie cũ: 7 x 15 = 105 ảnh.
- 11 loại mới, gồm 18 trạng thái lộ mặt: 18 x 15 = 270 ảnh.
- Thêm 2 PNG trạng thái lặn không lộ mặt: giữ nguyên, không gắn ký hiệu.
Tổng cộng 377 PNG zombie, 18 loại nhân vật và 27 loại/trạng thái.

THƯ MỤC
Assets/PvZBakedSymbols/01_Old_7: 7 loại cũ.
Assets/PvZBakedSymbols/02_New_11: 11 loại mới.
Bên trong mỗi loại là thư mục trạng thái, mỗi trạng thái lộ mặt có 01_gach.png đến 15_hexagon.png.
Previews: bảng xem nhanh 15 ký hiệu cho từng loại/trạng thái lộ mặt.
Symbols_Original_224: đúng 15 PNG 224 x 224 bạn đã gửi, không thay đổi byte nguồn.
Manifest.json và Danh_sach_anh.csv: đối chiếu ảnh với ký hiệu, cấp độ, trạng thái và thông số nhập Unity.

CÁCH GHÉP
Dùng đúng 15 ảnh ký hiệu bạn cung cấp. Nền trắng của ký hiệu được chuyển thành độ che của nét đen khi ghép, không có ô trắng đè lên mặt.
Giữ nguyên kích thước ảnh, kênh alpha và phần hình hiển thị ngoài vùng mặt.
Gargantuar thường, Nấm, Sương: cả Gargantuar và Imp trên lưng mang cùng một ký hiệu.
Zomboss: mặt robot và người lái mang cùng một ký hiệu ở cả ba mức hư hỏng.
Ống thở/Cá Mập khi lặn không lộ mặt nên không có ký hiệu.
Mỗi PNG là một ảnh hoàn chỉnh đã có ký hiệu, không cần thêm lớp ký hiệu để nhìn thấy nó.

DÙNG TRONG UNITY 6000.5.8f1
Copy Assets/PvZBakedSymbols vào Assets của dự án, kèm các file .meta để giữ pivot/Pixels Per Unit đã căn sẵn.
Dùng PNG trực tiếp trong SpriteRenderer. Ảnh là sprite tĩnh; mã di chuyển vẫn hoạt động như trước.
Nếu thay hình trong prefab của bộ cũ, tắt các SpriteRenderer Symbol riêng để tránh hai lớp ký hiệu chồng lên nhau. ExpandedZombieState cũ có thể bật lớp Symbol lại khi đổi trạng thái; tắt component đó nếu đang chọn cố định một PNG ghép sẵn hoặc tích hợp danh sách PNG này vào mã đổi trạng thái của bạn.
Các ảnh không tự đổi ký hiệu hay trạng thái; game chọn đúng file theo Manifest. ID ký hiệu là 0-14; tên file đánh số 01-15.
Đây là bộ PNG ghép sẵn; bộ prefab dùng ký hiệu tách lớp đã gửi trước đó vẫn là một phương án riêng.

ĐỐI CHIẾU KÝ HIỆU
01 Gạch (Lv1), 02 I (Lv1), 03 Tròn (Lv1), 04 Gợn sóng (Lv1), 05 V (Lv2), 06 L (Lv2), 07 Tim (Lv2), 08 Tam giác (Lv3), 09 N (Lv3), 10 Sấm (Lv3), 11 M (Lv4), 12 Vuông (Lv4), 13 E (Lv4), 14 Sao (Lv5), 15 Hexagon (Lv6).
Sấm giữ nét gấp khúc liên tục từ PNG mẫu, không dùng ký tự emoji.

KIỂM TRA
Đã đối chiếu đủ 375 tổ hợp ảnh, 465 lượt đặt trên mặt, kích thước/alpha và hình ngoài mặt; kiểm tra CRC của ZIP.
Ảnh thân lấy từ hai bộ PvZSymbolZombies và PvZSymbolZombiesExpansion đã làm trong cuộc trò chuyện. Không thay thế các gói cũ.
