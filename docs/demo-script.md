# Kịch bản demo đồ án (6 phút 30 giây)

Tổng thời lượng 6 phút 30 giây, gồm câu hỏi về model. Hậu điều phối, Vỹ demo gameplay, Khôi trả lời về model. Đây là phân vai dự kiến. Chuẩn bị các màn đã mở khóa trên hồ sơ thử và thiết bị đã cài APK. Các bằng chứng dưới đây cần ghi trong buổi chạy, trạng thái hiện tại: **NOT RUN**.

| Thời lượng | Mục tiêu | Thao tác | Ai làm | Bằng chứng cần chụp |
|---|---|---|---|---|
| 0:40 | Mở game và chọn cây | Mở menu, vào màn có chọn cây (ví dụ 1-6), xem thông số và xác nhận đội hình. | Vỹ | Video từ menu đến màn chọn, thấy thẻ cây và thông số. |
| 0:45 | Giới thiệu vòng chơi ban ngày | Vào 1-1, chỉ vị trí cây, ký hiệu trên zombie và tiến độ đợt. | Vỹ | Video một đoạn đợt zombie trên nền ngày. |
| 0:50 | Nhận diện trên điện thoại | Vẽ ký hiệu khớp bằng ngón tay, quay từ lúc vẽ tới khi đạn chạm, máu giảm và ký hiệu đổi. | Vỹ | Video cảm ứng trên thiết bị, ghi mẫu máy và build SHA. |
| 0:50 | Nước và chuyển làn | Vào 4-1, thử lệnh `I` và `two`–`five` bằng nét vẽ tương ứng; quan sát nấm di chuyển và lá sen ở làn nước. Báo thẳng nếu nhận dạng từ chối. | Vỹ | Video lệnh, làn trước/sau và lá sen. |
| 0:55 | Sương mù và boss | Mở 4-4, chỉ vùng ký hiệu hiện/ẩn. Chuyển sang cảnh 4-6 đã chuẩn bị hoặc clip đã ghi của pha sương boss. Nếu thiếu clip hoặc chưa tới boss, ghi THIẾU. | Vỹ | Ảnh 4-4 và video pha sương của boss 4-6. |
| 0:55 | Tích hợp cloud | Hoàn tất một lượt thử, mở thống kê `/stats/overview` và đối chiếu trước/sau trong khoảng thử cô lập. | Hậu | Hai snapshot đã che header và dữ liệu riêng, kèm mốc thời gian lượt. |
| 0:45 | Docker và HTTPS | Trong `infra/`, chạy `docker compose ps`, rồi gọi HTTPS `/health` theo lệnh bên dưới. | Hậu | Một ảnh trạng thái container và phản hồi health. |
| 0:50 | Giải thích model | Trình bày DINOv2-small trích đặc trưng, LR phân loại 19 lớp, ONNX chạy bằng Sentis. Giải thích 2–5 là lệnh làn và giới hạn đánh giá nét viết thật. | Khôi | Ảnh metadata model và nguồn kết quả LOPO. |

Dùng các lệnh trong [rubric evidence](rubric-evidence.md). Cấu hình biến môi trường trước khi bật chia sẻ màn hình.

```powershell
docker compose ps
Invoke-RestMethod "$env:PTZ_BASE_URL/health"
Invoke-RestMethod "$env:PTZ_BASE_URL/stats/overview" -Headers @{ 'X-API-Key' = $env:API_KEY }
```

Lưu video, ảnh và log theo mẫu [test plan](test-plan.md).
