# Model DINOv2-small 19 lớp đang dùng

Ngày 11/12/2026, cài ONNX và metadata do người dùng cung cấp, thay cho bản 15 lớp tự xuất trước đó. Không tải model khác, không xuất lại hoặc huấn luyện model trong đợt này.

## File và nguồn

- Model: `unity/Assets/Models/symbol_dinov2s.onnx`, **96.492.175 byte**, SHA-256 **`7c1ddf3cc85a7fad034fa3c25b6fdd425c23165823ec973fb1fd37e5660d1675`**.
- Metadata: `unity/Assets/Models/symbol_dinov2s.meta.json`.
- Giữ nguyên cả hai `.meta` của Unity; model GUID `aa52848f7bf4db94c8d8fe884483e55b`, nên tham chiếu scene không đổi.
- Bản cũ và metadata gốc được gửi nằm tại `.utmp/model-replacement/incoming-7c1ddf3cc85a/`. Hash model cũ là `fcaf59706b205088c721247f55c7026632e937e3f7dc5c2040595b967546d9a2`.

JSON được gửi vẫn khai báo hash model cũ. Cấu hình cài đặt đã dùng hash tính trực tiếp từ ONNX mới, lưu hash được gửi trong `installation.supplied_onnx_sha256`. Thông tin checkpoint, phiên bản export và số liệu huấn luyện được giữ trong `supplied_export_metadata` dưới dạng khai báo của bên gửi, không phải nguồn đã được xác minh của ONNX mới.

## Đầu vào, nhãn và ngưỡng

Đầu vào `image[1,3,224,224]`, float32 RGB 0..1. Đầu ra `probs[1,19]`, `knn_dist[1]`, `feats[1,768]`; game chỉ đọc hai đầu ra đầu. Normalization nằm trong graph; raster nền trắng/nét đen với padding 0.12, không normalize lần hai ngoài model.

| Index | Nhãn model | ID game |
|---|---|---|
| 0–3 | `2`, `3`, `4`, `5` | `two`, `three`, `four`, `five` |
| 4–9 | `E`, `I`, `L`, `M`, `N`, `V` | giữ nguyên |
| 10–14 | `gach`, `gon_song`, `hexagon`, `sam`, `sao` | `dash`, `wave`, `hexagon`, `lightning`, `star` |
| 15–18 | `tam_giac`, `tim`, `tron`, `vuong` | `triangle`, `heart`, `circle`, `square` |

Recognizer dùng thứ tự metadata theo từng instance và kiểm tra kích thước đầu ra; vẫn hỗ trợ model 15 lớp cũ. Không thêm số vào 15 ký hiệu trên mặt zombie hoặc thay `shared/symbols.json`. Các ID số đi vào `LaneCommandInput` ở màn có nấm để chọn làn 2–5; `I` chọn làn 1 ở màn nấm và vẫn là ký hiệu I ở màn thường.

Gameplay bật ngưỡng từ metadata mới: xác suất tối thiểu **0.9222879808603249**, khoảng cách OOD tối đa **0.14374169734108366**, ít nhất **40 pixel mực**. Ngưỡng này chặt hơn cấu hình gameplay 0.70 / 0.35 trước đó. Không tinh chỉnh ngưỡng theo mẫu thử để làm đẹp kết quả; nét bị từ chối vẫn không làm cây choáng.

## Mở và cài trên máy khác

Dừng Play Mode, chờ Unity import/compile, mở `Assets/Scenes/Gameplay.unity`, bấm Play và chờ model khởi tạo. Model/metadata vẫn ở đường dẫn cũ.

ONNX bị `.gitignore` bỏ qua. Máy khác cần nhận đúng ONNX từ bên bàn giao, kiểm tra hash ở trên rồi đặt vào `unity/Assets/Models/symbol_dinov2s.onnx`, giữ `.meta` của repo và dùng metadata đã điều chỉnh checksum trong đợt cài này. Menu **PlantTouchZombie → Prepare AI Recognition** kiểm tra cặp model/metadata rồi gán vào scene.

Lệnh `prepare_unity_model.ps1` / `export_onnx.py` gắn với checkpoint 15 lớp trong repo chỉ tái tạo model cũ; không chạy chúng để cài bản 19 lớp vừa nhận.

## Kiểm tra thực tế và giới hạn

- ONNX checker, ONNX Runtime CPU và Unity 6000.5.8f1 GPUCompute đều nạp/chạy được model mới.
- Replay 15 ký hiệu, mẫu sai mục tiêu/tap/nguệch ngoạc và 4 số mô phỏng: **22 lượt inference** (tap bị chặn trước model). Unity và ONNX Runtime cùng top-1 ở cả 22 lượt; sai lệch xác suất tối đa **8.17e-6**, khoảng cách tối đa **3.13e-7**; đầu vào khớp pixel raster.
- 15 ký hiệu mô phỏng: đúng top-1 **13/15**, được chấp nhận **7/15** với ngưỡng mới.
- 4 số mô phỏng: đúng top-1 **0/4**; một mẫu được chấp nhận sai thành lục giác. Đây là kết quả của đường nét thử được khai báo, không phải đánh giá nét tay thật hoặc toàn bộ dữ liệu model. Giữ nguyên nhãn kỳ vọng và mọi kết quả thất bại.
- Kiểm tra riêng 5 ID `I`, `two`, `three`, `four`, `five` qua GameManager xác nhận đúng làn, không đổi điểm/combo/số lần sai. Phần này cấp ID trực tiếp để kiểm tra routing, tách với 4 mẫu số thực sự chạy AI.
- Kiểm tra đủ 19 ánh xạ, 15 ánh xạ cũ, thứ tự metadata sai và index ngoài phạm vi. Chưa kiểm tra Android hoặc tập kiểm thử đầy đủ.

[Báo cáo Unity](evidence/model-19/ai-stroke-check.json), [đối chiếu ONNX Runtime](evidence/model-19/onnx-parity-audit.json), [báo cáo cài đặt](evidence/model-19/installation.json).

Git bỏ qua tệp ONNX theo quy tắc `*.onnx`. Khi thiết lập máy mới, đặt bản 19 lớp vào đường dẫn ở trên và kiểm tra SHA-256 trước khi mở Unity.
