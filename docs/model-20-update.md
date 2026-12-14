# CX-16 · Ứng viên nhận dạng 20 lớp

**FAIL tiêu chí mục 9.** `gon_song` và `tron` mỗi lớp giảm từ 28/28 xuống 27/28, tương đương 3,57 điểm recall. Số 6 đạt 923/958 trên MNIST giữ lại và 80/80 trên ảnh tổng hợp giữ lại, nhưng sai cả 9 ca polyline số 6. Khuyến nghị giữ checkpoint hiện hành khi triển khai. Ứng viên lưu để tiếp tục kiểm tra và đối chiếu.

| Hạng mục | Kết quả |
|---|---|
| Thứ tự lớp | 2, 3, 4, 5, 6, E, I, L, M, N, V, gach, gon_song, hexagon, sam, sao, tam_giac, tim, tron, vuong |
| SHA-256 joblib | e7f1f04026d1592238fb5102fd7473b7f894c3ca115bbe3164366e800f9ac0fa |
| GPU / thời gian | RTX A6000 / 104,1 giây trong script, 107,9 giây tính cả khởi động Python |
| VRAM trước và sau | 47.828 / 49.140 MiB ở cả hai thời điểm, 21:06:42 và 21:08:30 UTC+7 |
| Python / PyTorch / scikit-learn | 3.10.12 / 2.6.0+cu124 / 1.7.2 |
| Dữ liệu và giao thức | `/home/thanhkhoi/ptz-mnist/real`; 532 PNG, 4 người × 19 lớp × 7 ảnh, mỗi người một fold |
| Mẫu bổ sung cho ứng viên | MNIST 400 mẫu mỗi lớp 2–6, cộng 320 mẫu tổng hợp lớp 6, 0 mẫu số 1 |
| Tệp joblib | 15.922.356 byte, 5.512 vector float32 L2-normalized kích thước 768 |
| Nhiệt độ baseline / ứng viên | 0.7927273 / 0.7898620 |
| Ngưỡng xác suất baseline / ứng viên | 0.9815055 / 0.9661745 |
| Ngưỡng khoảng cách baseline / ứng viên | 0.2189963 / 0.2189962 |
| kNN / mực tối thiểu | 5 / 40 pixel |
| L2 của 3.192 vector checkpoint cũ | 0.99999994 đến 1.00000000 |
| Bề rộng nét / cạnh dài bbox mục tiêu | 5.78 px / 110 px |
| Cỡ lớp 1 MNIST theo luật hình học, có cờ / không cờ | 733 / 6009 |
| ONNX | PASS; 200/200 top-1 khớp; sai lệch xác suất lớn nhất 1.78e-07; 103,719,176 byte |
| SHA-256 ONNX | a4530125e5f93f952163e10b86a0cb2d5dbe34e204c1c10f9c0984cd6de145ab |

## So sánh và tiêu chí

| Lượt | LOPO | I | 2 | 3 | 4 | 5 | gach | Recall 6 MNIST | Recall 6 tổng hợp | Ảnh thật → 6 | Nét số đúng | Độ phủ | Duyệt |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| baseline19 | 99.06% | 100.00% | 100.00% | 96.43% | 96.43% | 100.00% | 100.00% | 0.00% | 0.00% | 0 | 10 | 93.05% | — |
| both:2-5=150:I=0 | 98.87% | 100.00% | 100.00% | 100.00% | 96.43% | 100.00% | 100.00% | 93.74% | 100.00% | 2 | 9 | 93.42% | FAIL |
| synth:2-5=150:I=0 | 98.68% | 100.00% | 100.00% | 100.00% | 96.43% | 100.00% | 100.00% | 0.00% | 100.00% | 2 | 9 | 92.11% | FAIL |
| mnist:2-5=150:I=0 | 98.87% | 100.00% | 100.00% | 96.43% | 96.43% | 100.00% | 100.00% | 94.99% | 8.75% | 1 | 9 | 94.55% | FAIL |
| mnist:2-5=0:I=0 | 98.87% | 100.00% | 100.00% | 100.00% | 96.43% | 96.43% | 100.00% | 99.27% | 6.25% | 0 | 10 | 93.23% | FAIL |
| synth:2-5=0:I=0 | 98.50% | 100.00% | 100.00% | 96.43% | 96.43% | 100.00% | 100.00% | 3.55% | 100.00% | 2 | 10 | 93.23% | FAIL |
| both:2-5=0:I=0 | 98.50% | 100.00% | 100.00% | 96.43% | 96.43% | 100.00% | 100.00% | 98.96% | 100.00% | 1 | 10 | 93.80% | FAIL |
| mnist:2-5=50:I=0 | 98.68% | 100.00% | 100.00% | 92.86% | 96.43% | 100.00% | 100.00% | 96.24% | 18.75% | 1 | 11 | 94.17% | FAIL |
| synth:2-5=50:I=0 | 98.31% | 100.00% | 100.00% | 96.43% | 96.43% | 100.00% | 100.00% | 0.10% | 100.00% | 2 | 8 | 92.29% | FAIL |
| both:2-5=50:I=0 | 98.31% | 100.00% | 100.00% | 92.86% | 96.43% | 100.00% | 100.00% | 95.30% | 100.00% | 2 | 9 | 93.80% | FAIL |
| mnist:2-5=400:I=0 | 99.06% | 100.00% | 100.00% | 100.00% | 96.43% | 100.00% | 100.00% | 97.08% | 1.25% | 1 | 10 | 93.23% | FAIL |
| synth:2-5=400:I=0 | 98.68% | 100.00% | 100.00% | 100.00% | 96.43% | 100.00% | 100.00% | 0.00% | 100.00% | 2 | 10 | 93.98% | FAIL |
| both:2-5=400:I=0 | 98.87% | 100.00% | 100.00% | 100.00% | 96.43% | 100.00% | 100.00% | 96.35% | 100.00% | 1 | 11 | 94.36% | FAIL |

| Chỉ số | Baseline 19 lớp | Ứng viên |
|---|---:|---:|
| Ca mô phỏng 2–5 | 10/19 | 11/19 |
| Ca mô phỏng số 1 có cờ → I | 0/4 | 0/4 |
| Ca mô phỏng số 6 | 0/9 | 0/9 |
| Ca LOPO sai được chấp nhận | 0 | 0 |
| I → gach / gach → I | 0 / 0 | 0 / 0 |
| 5 → 6 trên LOPO | 0 | 0 |
| tron → 6 trên LOPO | 0 | 1 |
| tim → 6 trên LOPO | 0 | 0 |
| sam → 6 trên LOPO | 0 | 0 |
| E → 6 trên LOPO | 0 | 0 |
| Tập kiểm mnist6 (958 mẫu) | 0.00% | 96.35% (2=13, 4=10, 5=5, 6=923, I=2, N=1, hexagon=2, sao=1, tron=1) |
| Tập kiểm synthetic6 (80 mẫu) | 0.00% | 100.00% (6=80) |
| Tập kiểm flag (121 mẫu) | 94.21% | 92.56% (2=5, 3=1, 4=3, I=112) |
| Tập kiểm plain (1014 mẫu) | 97.24% | 88.86% (2=3, 4=28, 6=82, I=901) |

- **PASS** · LOPO -0,5 điểm.
- **PASS** · Recall 2,3,4,5,I.
- **FAIL** · Recall từng lớp thật -3 điểm.
- **PASS** · Thăm dò 2–5 tốt hơn.
- **PASS** · Từ chối LOPO.
- **PASS** · Tối đa hai ảnh thật bị đoán thành 6.
- **PASS** · MNIST giữ lại recall 6 ≥90%.
- **PASS** · Không tăng nhầm lớp thật khác sang I.

### Recall trên ảnh thật

| Lớp | Baseline | Ứng viên | Ảnh thật nhầm sang I trước → sau |
|---|---:|---:|---:|
| 2 | 100.00% | 100.00% | 0 → 0 |
| 3 | 96.43% | 100.00% | 0 → 0 |
| 4 | 96.43% | 96.43% | 0 → 0 |
| 5 | 100.00% | 100.00% | 0 → 0 |
| E | 100.00% | 100.00% | 0 → 0 |
| I | 100.00% | 100.00% | 28 → 28 |
| L | 100.00% | 100.00% | 0 → 0 |
| M | 96.43% | 96.43% | 0 → 0 |
| N | 100.00% | 100.00% | 0 → 0 |
| V | 100.00% | 100.00% | 0 → 0 |
| gach | 100.00% | 100.00% | 0 → 0 |
| gon_song | 100.00% | 96.43% | 0 → 0 |
| hexagon | 100.00% | 100.00% | 0 → 0 |
| sam | 100.00% | 100.00% | 0 → 0 |
| sao | 100.00% | 100.00% | 0 → 0 |
| tam_giac | 100.00% | 100.00% | 0 → 0 |
| tim | 92.86% | 92.86% | 0 → 0 |
| tron | 100.00% | 96.43% | 0 → 0 |
| vuong | 100.00% | 100.00% | 0 → 0 |

### Kiểm tra đầu vào và cách đọc số đo

- Trên hai lưới 8 ảnh, I gồm nét dọc đơn, một số hơi cong ở thân hoặc đầu dưới. Gạch gồm nét ngang đơn, có mẫu võng nhẹ và một mẫu ngắn hơi nghiêng. Góc trung vị theo phương ngang lần lượt là 86,71° và 2,72°.
- Hình dạng số 6 được thử trên tập MNIST test, ảnh tổng hợp giữ lại và polyline OpenCV. Số 6 chưa kiểm chứng bằng nét ngón tay thật. Ma trận LOPO chứa đủ 20 cột nhưng tập ảnh thật gốc không có hàng số 6 để đo nhầm 6 sang lớp khác.
- Augmentation ảnh thật dùng config hiện có. Thông số bề rộng và bbox cho MNIST lấy từ dữ liệu thật gộp để chuẩn hóa raster. Ảnh của người kiểm tra và các bản tăng cường của họ được giữ khỏi dữ liệu fit trong từng fold.
- Ngưỡng từ chối tìm trên logits OOF với mục tiêu độ phủ tối đa và số sai được chấp nhận bằng 0. Đây là phép dựng lại từ mô tả. Độ phủ được đo trên cùng OOF dùng hiệu chuẩn.
- Baseline tái tạo 99,06%, vượt dải tham chiếu 97,7% ± 1,1 điểm. Không có script gốc để khớp chính xác bản tăng cường, seed và ngưỡng đã dùng. Mọi lượt ứng viên được so với baseline 99,06% đo trong cùng lần chạy.
- Checkpoint 19 lớp dùng scikit-learn 1.9.1; máy A6000 huấn luyện checkpoint mới với 1.7.2. Trên PC, bản 1.9.1 mở được ứng viên và chạy phép thử dự đoán, có cảnh báo chênh phiên bản. Kết quả kiểm ONNX ở trên dùng cùng venv 1.7.2 với lượt huấn luyện.
- Ca polyline được vẽ trên nền trắng bằng OpenCV. Kết quả không đi qua pipeline điện thoại và không đánh giá luật hình học số 1 của Unity.
- Dry-run PC đã chạy baseline, fit ứng viên và ghi báo cáo trên dữ liệu giả. Kết quả trong hai bảng trên chỉ lấy từ lần chạy dữ liệu thật.

## Hợp đồng xuất và Unity

- `prepare_unity_model.ps1:4` chọn checkpoint 19 lớp mặc định. Dòng 47 chuyển giá trị `-Model` được chỉ định sang exporter.
- `export_onnx.py:29` mô tả đầu ra 15 lớp trong docstring. Dòng 60 dựng đầu phân loại theo chiều của hệ số, dòng 187 ghi thứ tự lớp từ checkpoint. Chiều đầu ra theo checkpoint.
- `SymbolSlugMapper.cs:13–40` cần bảng 20 lớp theo thứ tự trên, xác thực đúng thứ tự metadata và ánh xạ `6 → six`. `SentisSymbolRecognizer.cs:52` kiểm tra thứ tự qua mapper.
- `LaneCommandInput.cs:26` cần ánh xạ `six` sang chỉ số làn 5. `SymbolDatabase.cs:56` cần nhận `six` là lệnh làn để loại khỏi nhóm ký hiệu zombie.
- `AiStrokeGameplayCheck.cs:101–112` và `SymbolSlugMapperSelfTest.cs:44–49` cần thêm kiểm tra thứ tự 20 lớp và replay số 6 ở map 3 và 4. CX-16 chỉ chuẩn bị mô hình và số đo.
