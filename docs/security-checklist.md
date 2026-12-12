# Kiểm tra bí mật và tệp sinh ra — CX-4

- Gitleaks quét diff lịch sử bằng `--all --full-history -m` và che toàn bộ giá trị. Báo cáo có 17 cảnh báo, gồm 14 header curl mẫu trong `docs/api.md` và 3 lần lặp định danh zombie trong `unity/Assets/PvZSymbolZombies/Data/Layout.json`. Đã đối chiếu ngữ cảnh, không xác nhận bí mật thật. CX-5 giữ nguyên bộ dò: chỉ xem là cảnh báo giả khi khớp đúng header mẫu hoặc định danh zombie đã đối chiếu; mọi giá trị mới cần kiểm tra riêng. Phạm vi là các ref có trong clone; binary, ref đã xóa và bản sao ngoài repo chưa được kiểm chứng.
- Truy vấn đường dẫn lịch sử không tìm thấy file `.env`, `api_config.json` hoặc `PerformanceTestRun*.json` từng commit trong các ref đã quét.
- `git check-ignore --no-index -v` xác nhận ignore chặn `unity/Assets/Resources/api_config.json`, `infra/.env`, `*.onnx`, `*.apk`, `Builds/` và `Library/`.
- CX-4 ghi nhận thiếu quy tắc ignore cho `PerformanceTestRun*.json`. CX-5 đã thêm quy tắc đó và quy tắc `.meta` tương ứng, cả hai đã được kiểm tra bằng `git check-ignore`.
- Dùng biến môi trường khi thử API Azure và che header, URL chứa tham số riêng và định danh trước khi lưu log hoặc quay demo.
