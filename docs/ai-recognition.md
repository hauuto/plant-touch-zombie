# Nhận dạng nét vẽ trong Gameplay

**Model hiện tại đã nâng cấp lên bản 20 lớp CX-19 (AG-32)**: 15 ký hiệu zombie + 5 chữ số lệnh làn `2–6` (cộng bộ phát hiện hình học `FlaggedOneDetector` cho số `1 có cờ`), bổ sung mẫu vòng tròn & vòng tròn hở vẽ bằng ngón tay (PASS 7/7 tiêu chí). Xem chi tiết huấn luyện và đánh giá tại [model-20-update.md](model-20-update.md).

## Mô hình 20 lớp hiện tại (CX-19 / tích hợp AG-32)

- **Checkpoint**: `ml/best_dinov2s_lr/final20_v5_dinov2s_lr.joblib` (SHA-256 `733c647322ec0659be3771ac499bc1a30e02f0f6c62c03ab23424ef3741e39b4`).
- **ONNX xuất trên máy build AG-32** (`unity/Assets/Models/symbol_dinov2s.onnx`, ngoài Git): `108.634.943` byte, SHA-256 `2d717edf680248d73073eaee6e2e5966ce30faa8eed9eba58300a9d83e72130e` (opset 15, `0` node `Resize`, input `"image"` `[1,3,224,224]` trong `[0,1]`, output `"probs"` `[1,20]`, `"knn_dist"` `[1]`, `"feats"` `[1,768]`; tham chiếu Codex A6000 CX-19: `0a471cdabecd8a4f7a46aa66eb15b6cebbb9846443d7c95cebb49edee3f70217`).
- **Kiểm chứng parity (`audit_unity_recognition.py` — Unity Sentis GPUCompute vs ONNX Runtime)**: `passed=true`, `input_pixels_exact=true`, `all_top1_match=true`, `max_probability_diff = 9.239e-6` (`< 1e-4`), `max_distance_diff = 5.215e-7` (`< 1e-4`).
- **Thứ tự 20 lớp (ASCII, chữ số đứng đầu)**: `2, 3, 4, 5, 6, E, I, L, M, N, V, gach, gon_song, hexagon, sam, sao, tam_giac, tim, tron, vuong`.
  - Ánh xạ chữ số sang ID chữ cái (`^[A-Za-z]{1,16}$`): `2 → two`, `3 → three`, `4 → four`, `5 → five`, `6 → six`.
  - **Chữ số chỉ là lệnh chuyển làn** (`LaneCommandInput` ở các màn có nấm), **không** đưa vào pool ký hiệu zombie hay `shared/symbols.json`; trên map 5 làn, lệnh `six` bị bỏ qua hoàn toàn.
- **Thông số hiệu chuẩn CX-19 (`symbol_dinov2s.meta.json`)**: `img_size = 224`, `temperature = 0.78847035`, `prob_thr = 0.97034341`, `dist_thr = 0.20629497`, `knn = 5`, `min_ink_pixels = 40`.
- **Kết quả `AiStrokeGameplayCheck` (20 lớp CX-19, 24 ca mô phỏng)**: `PASSED`, `canonicalCases=15`, `correctTop1=13/15`, `acceptedCanonical=13` (`accepted_and_correct=13`, `accepted_wrong=[]`), `digitCorrectTop1=2/4`, `digitAccepted=2/4`, `laneCommandsVerified=5`.

---

## Lịch sử: Mô hình 19 lớp trước đó (AG-8)

- **Checkpoint mặc định**: `ml/best_dinov2s_lr/final19_dinov2s_lr.joblib` (`9.943.474` byte, SHA-256 `03f883492571ca54f361101f6ba8e9a123e0a772f5e789014b82905af0216934`).
- **ONNX đang dùng** (`unity/Assets/Models/symbol_dinov2s.onnx`, nằm ngoài Git): `96.492.175` byte, SHA-256 `7c1ddf3cc85a7fad034fa3c25b6fdd425c23165823ec973fb1fd37e5660d1675` (opset 17, không có node `Resize`, input `"image"` `[1,3,224,224]` trong `[0,1]`, output `"probs"` `[1,19]`, `"knn_dist"` `[1]`, `"feats"` `[1,768]`; đã kiểm chứng tương đương số học với `final19_dinov2s_lr.joblib` trên 6 đầu vào: `max_prob_diff = 3.129e-6`, `max_dist_diff = 6.557e-7`).
- **Thứ tự 19 lớp (ASCII, chữ số đứng đầu)**: `2, 3, 4, 5, E, I, L, M, N, V, gach, gon_song, hexagon, sam, sao, tam_giac, tim, tron, vuong`.
  - Ánh xạ chữ số sang ID chữ cái (`^[A-Za-z]{1,16}$`): `2 → two`, `3 → three`, `4 → four`, `5 → five`.
  - **Chữ số chỉ là lệnh chuyển làn** (`LaneCommandInput` ở các màn có nấm), **không** đưa vào pool ký hiệu zombie hay `shared/symbols.json`.
- **Ngưỡng từ chối của checkpoint** (`symbol_dinov2s.meta.json`): `prob_thr = 0.9223`, `dist_thr = 0.1437`, `temperature = 0.9815`, `knn = 5`, `min_ink_pixels = 40`.
- **Kết quả LOPO 4 người** *(theo báo cáo của Khôi trong `ml/best_dinov2s_lr/lopo_summary_19.json`, chưa được kiểm chứng độc lập trong repo)*: **97,7% ± 1,1%**; bật từ chối nhận **94,5%** ảnh và đúng **100%** (chặn 12/12 dự đoán sai, từ chối nhầm 17 ảnh đúng).
- **Lý do KHÔNG dùng `onnx/model.onnx` trong gói zip gốc của Khôi**: file đó dùng hợp đồng đầu vào/đầu ra khác với Unity Sentis của game (chuẩn hoá ImageNet nằm ngoài đồ thị, chỉ có output `"probs"` và `"feats"`, thiếu `"knn_dist"`, và chưa đóng băng position embeddings). File ONNX dùng cho game phải tuân theo hợp đồng `export_onnx.py` (chuẩn hoá trong đồ thị, có `"knn_dist"`, 0 node `Resize`), có thể tái xuất bất kỳ lúc nào bằng `.\ml\best_dinov2s_lr\prepare_unity_model.ps1`.

---

## Chạy trên máy hiện tại

1. Mở thư mục `unity` trong repository bằng Unity **6000.5.8f1**.
2. Dừng Play Mode đang mở và chờ Unity biên dịch/import model xong.
3. Mở `Assets/Scenes/Gameplay.unity` rồi bấm Play. Scene đã gán `symbol_dinov2s.onnx` và metadata, chế độ `SentisOnDevice`.
4. Chờ zombie đầu đợt, giữ chuột trái để vẽ ký hiệu đang nằm trên mặt rồi thả chuột. Trên Android dùng một ngón tay; thiết bị thật chưa được kiểm tra ở bước này.
5. Với hình nhiều nét như E, bắt đầu nét tiếp theo trong **0,35 giây** sau khi thả nét trước. Game giữ các nét riêng để tạo một ảnh nhận dạng chung.

Nét được model chấp nhận và khớp zombie: cây bắn, đường vẽ chuyển xanh; ký hiệu trên mặt cập nhật khi đạn chạm. Ký hiệu được chấp nhận nhưng không có mục tiêu khớp sẽ gây choáng theo luật cũ. Mẫu bị bộ nhận dạng từ chối chuyển đỏ và không được đưa vào xử lý chiến đấu.

Kết quả bị từ chối không làm cây choáng và không tăng số lần sai. Nếu cây đang choáng, kết quả nhận dạng đến trong khoảng đó bị bỏ qua. Hiện chưa có thông báo chữ riêng cho nét bị từ chối; đường vẽ đỏ mờ đi trong khoảng 0,28 giây. Model 19 lớp dùng ngưỡng metadata mới, xem tài liệu ở trên; ngưỡng gameplay 70% được nhắc trong các kết quả cũ không còn là cấu hình đang bật.

Nếu cần gán lại asset, chọn **PlantTouchZombie → Prepare AI Recognition** khi đang dừng Play Mode. Menu kiểm tra SHA-256 model với metadata, gán model/metadata vào Gameplay và lưu các trường cấu hình liên quan.

## Bản ONNX cấp riêng và bản xuất lại

Bản cấp riêng dùng opset 17 với SHA-256 nêu trên và ba đầu ra `probs`, `knn_dist`, `feats`. Chạy `prepare_unity_model.ps1` để xuất lại ONNX opset 15. Tệp xuất lại có SHA khác; dùng metadata được tạo cùng bản export. AG-8 ghi nhận sai khác xác suất tối đa khoảng 3,1e-6 trong kiểm tra parity đã báo cáo. CX-4 chưa lặp phép đo. Dùng `Get-FileHash` để xác nhận đúng artifact trước khi quay bằng chứng.

## Máy khác hoặc clone mới

ONNX được `.gitignore` bỏ qua. File trên máy này đã xuất và kiểm tra; Git chỉ mang mã nguồn, checkpoint LR, metadata và hướng dẫn tái tạo.

Đây là ONNX xuất lại từ `final19_dinov2s_lr.joblib` có sẵn trong repository, kết hợp backbone đóng băng `facebook/dinov2-small` mà code gốc yêu cầu. Không tải một model ONNX nhận dạng 15 ký hiệu có sẵn từ bên ngoài và không huấn luyện lại classifier trong thay đổi này. Chưa đối chiếu từng byte với một bản ONNX do tác giả checkpoint trực tiếp xuất.

Tại gốc repository, với Python 3.12 x64 và kết nối mạng cho lần đầu:

```powershell
.\ml\best_dinov2s_lr\prepare_unity_model.ps1
```

Script tạo `.venv` riêng, cài phiên bản từ `requirements-unity-export.lock.txt`, tải backbone công khai tại revision cố định, xuất/kiểm chứng vào `.utmp/ai/model/`, rồi đưa model hoàn chỉnh vào `unity/Assets/Models/`. Cache tải model và pip nằm trong `.utmp/`, không cần cache cá nhân. Môi trường Python toàn hệ thống không bị cài thêm thư viện bởi script.

Đầu vào: `ml/best_dinov2s_lr/final19_dinov2s_lr.joblib` và backbone `facebook/dinov2-small`, revision `ed25f3a31f01632728cabb09d1542f84ab7b0056`. Đầu ra: `unity/Assets/Models/symbol_dinov2s.onnx` và `symbol_dinov2s.meta.json`. Sau đó mở Unity, chạy menu Prepare ở trên. Script đã được chạy lại thành công trên môi trường của tác vụ; kết quả này không phải một lần cài mới trên máy thứ hai.

## Phần đã sửa và xác minh

- Kiểm tra đúng ảnh đầu vào 224×224, 19 lớp và ánh xạ slug sang ID của game.
- Khắc phục ONNX DINOv2 có `Resize(mode=cubic)` cho positional embeddings: Inference Engine 2.6.1 cảnh báo và thay phép này bằng nearest. Exporter hiện tính sẵn positional embeddings cho kích thước cố định 224 trước khi export; graph cuối không còn Resize.
- Kiểm chứng việc tính sẵn giữ nguyên đầu ra PyTorch trên ba tensor trắng/đen/ngẫu nhiên cố định, rồi kiểm chứng PyTorch so với ONNX Runtime. Không huấn luyện lại hoặc sửa trọng số classifier/backbone.
- Chuyển khoảng ghép nét từ 0,03 sang 0,35 giây; giữ đường hiển thị của từng nét, xếp hàng từng hình riêng và gắn hiệu ứng màu với đúng hình đã nhận dạng. Đổi màn/retry dọn dữ liệu nhập đang chờ.
- Đọc model bằng GPUCompute khi hỗ trợ, giữ ngân sách dispatch đã khai báo 2,5 ms/frame; giải phóng tensor và trả lỗi qua callback khi inference gặp lỗi. Số này là ngân sách kiểm tra giữa các lớp, không bảo đảm mọi lớp hoặc frame luôn dưới 2,5 ms.

## Ngưỡng và phạm vi chất lượng

Cấu hình gameplay gốc được giữ: `probThreshold=0.7`, `distThreshold=0.35`, `minInkPixels=35`. Tùy chọn Inspector **Use Model Rejection Thresholds** dùng ngưỡng checkpoint (`prob≈0.9223`, `dist≈0.1437`, `minInkPixels=40`). Ngưỡng checkpoint chặt hơn và từ chối một số nét mô phỏng đúng tên hình; preset này chưa được xác nhận phù hợp với nét vẽ trong game trên điện thoại.

Metadata giữ kết quả LOPO của checkpoint. Các số dưới là kết quả riêng trên bộ nét mô phỏng của tác vụ, chưa phải đánh giá nét viết tay của người dùng.

| Kiểm tra ngày 11/12/2026 | Kết quả |
|---|---|
| Unity / GPU | 6000.5.8f1 / RTX 3050 Laptop / Direct3D 12, GPUCompute |
| Model xuất | 94.488.363 byte, SHA-256 `fcaf59706b205088c721247f55c7026632e937e3f7dc5c2040595b967546d9a2` |
| So đầu vào Unity với PNG raster | Khớp từng pixel trên 18 lượt thật sự chạy model |
| Unity so ONNX Runtime | Cùng top-1 ở 18/18 lượt; sai lệch xác suất tối đa `1.99e-6`, khoảng cách OOD tối đa `5.66e-7` |
| 15 hình mô phỏng chuẩn | Đúng top-1 14/15; đúng và được chấp nhận 13/15 |
| Trường hợp cần cải thiện | M được đọc thành V; L đúng top-1 nhưng bị từ chối do xác suất thấp |
| Mẫu nguệch ngoạc | Được đọc thành sao và chấp nhận theo ngưỡng gameplay hiện có |
| Kiểm tra hành vi | E bốn nét tạo một kết quả; tap bị từ chối; hình hợp lệ khác mục tiêu gây choáng; kết quả khớp gây sát thương và đổi ký hiệu qua viên đạn thật |
| Thời gian inference trong lượt này | Trung vị khoảng 121 ms, khoảng 21–198 ms trên Windows Editor; có diagnostic input readback, chưa tính vào đây khoảng chờ ghép nét 350 ms |

Nhầm M/V và từ chối L cũng xuất hiện ở ONNX Runtime với cùng tensor đầu vào. Dữ liệu này chỉ ra giới hạn của checkpoint đối với các kiểu nét thử đó; cần thêm mẫu vẽ tay có nhãn để đánh giá/cải thiện. Tác vụ giữ nguyên các trường hợp thất bại trong báo cáo và không thêm quy tắc sửa nhãn sau dự đoán.

## Lặp lại kiểm tra

Menu **PlantTouchZombie → Check AI Stroke Gameplay** mở Gameplay và chạy tọa độ nét mô phỏng qua `BeginStroke / AppendStroke / EndStroke`, `StrokeRasterizer`, model Sentis thật, `GameManager`, đạn và ký hiệu trên mặt. Runner không gọi trực tiếp `OnSymbolRecognized` để giả lập kết quả AI.

Scene kiểm tra dùng pool ký hiệu Màn 6, Đậu lửa thật và một zombie Buckethead đứng yên để đo sát thương 5→3. Backend ghi điểm bị loại khỏi scene kiểm tra chưa lưu. Game View của batch Editor là 640×480; các ảnh camera xuất riêng ở 1920×1080. Đây là fixture có kiểm soát, chưa thay thế chơi toàn bộ 6 màn bằng chuột hoặc cảm ứng thật.

Kết quả chi tiết ở `.utmp/ai/unity/`. Đối chiếu lại tensor/xác suất bằng:

```powershell
.\.venv\Scripts\python.exe .\ml\best_dinov2s_lr\audit_unity_recognition.py
```

Minh chứng đã lưu:

- [E khi đang vẽ đủ bốn nét](evidence/ai-recognition/E-input.png) → [E sau nhận dạng, cây bắn đạn](evidence/ai-recognition/E-recognition.png).
- [Báo cáo luồng AI/gameplay](evidence/ai-recognition/ai-stroke-check.json), [bảng từng mẫu](evidence/ai-recognition/cases.csv) và [đối chiếu Unity/ONNX Runtime](evidence/ai-recognition/onnx-parity-audit.json).
- [Ảnh đầu vào M](evidence/ai-recognition/rasters/M.png), [L](evidence/ai-recognition/rasters/L.png) và [nét nguệch ngoạc](evidence/ai-recognition/rasters/unknown_scribble.png), giữ nguyên các trường hợp chưa đạt.
- [Kiểm tra lại gameplay sau thay đổi AI](evidence/ai-recognition/gameplay-regression.json): cả tám nhóm kiểm tra đạt; lượt riêng này cung cấp ID trực tiếp để kiểm tra chiến đấu.
- [Đối chiếu SHA-256 mã nguồn/model đã kiểm tra với workspace](evidence/ai-recognition/source-audit.json).

Cần kiểm tra tiếp bằng nét viết thật, nhiều kiểu M/L và nét ngoài 15 lớp, sau đó build Android để đo cảm ứng, độ rõ và hiệu năng trên thiết bị.
