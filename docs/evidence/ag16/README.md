# AG-16 Visual Evidence Screenshots (1920×1080 Play Mode)

Ảnh chụp thực tế từ Camera chính (`1920×1080`, JPG chất lượng 85, mọi ảnh `< 350 KB`) bằng script `unity/Assets/Editor/EvidenceCapture.cs` trên bản `main` đã gộp 3 PR của AG-15 (`168c49e`).

| Tệp ảnh | Màn | Cây đã đặt | Điều cần kiểm tra |
|---|---|---|---|
| `stage_2-2_night_shroom.jpg` | 2-2 (Vườn đêm, nấm) | Nấm thẳng (mặc định của màn 2-2) | Nền vườn đêm 5 làn cỏ, chân nấm nằm giữa làn, ký hiệu zombie rõ ràng và không có chữ `I`. |
| `stage_3-2_pool_alignment_scale.jpg` | 3-2 (Hồ ngày) | Peashooter (làn 1 & 5), Repeater (làn 2), CabbagePult (làn 3 - nước), MelonPult (làn 4 - nước) | Chân 5 cây khớp 5 dải nền (2 cỏ trên, 2 nước trong hồ, 1 cỏ dưới); 2 lá sen cố định nằm gọn trong hồ; Dưa hấu & Bắp cải lớn hơn Đậu thường rõ rệt. |
| `stage_3-2_lilypad_stays_in_pool.jpg` | 3-2 (sau khi chuyển làn) | SnowPea chuyển lên làn cỏ 1; MelonPult ở làn nước 4 | Cả 2 lá sen ở làn nước 3 & 4 đứng yên trong hồ, không đi theo cây lên bờ cỏ. |
| `stage_4-2_decorative_mist.jpg` | 4-2 (Sông tối — sương trang trí) | Nấm thẳng (làn 2 & 3), Nấm cầu (làn 4) | 2 lá sen cố định trong hồ tối; ký hiệu trên zombie (♡) hiện rõ phía trên lớp sương trang trí. |
| `stage_4-4_gameplay_fog.jpg` | 4-4 (Sông tối — sương gameplay) | Nấm thẳng (làn 2 & 3), Nấm cầu (làn 4) + 2 zombie đặt hai bên ranh giới 60%/40% | Zombie ở 60% bên trái (`x=-0.6`) hiện rõ ký hiệu `L`; zombie ở 40% bên phải (`x=+2.5` và góc phải) đã bị ẩn ký hiệu. *(Ghi chú: lớp đám mây trắng `MapFogOverlay` rất mờ trong bản dựng hiện tại — xem báo cáo AG-16 mục 6 & 8.)* |
| `stage_5-5_roof_plant_scale.jpg` | 5-5 (Mái nhà) | Peashooter (làn 1), Repeater (làn 2), CabbagePult (làn 3), MelonPult (làn 4) | So sánh trực tiếp kích thước theo bậc 4 cây từ trên xuống; ghi nhận làn 1 (`y=+1.35`) trên mái dốc hơi nhô lên vùng nền trời góc trái. |
