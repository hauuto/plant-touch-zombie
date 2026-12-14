# CX-16 · Huấn luyện nhận dạng 20 lớp

Ứng viên bổ sung lớp `6` cho lệnh làn 6. Thứ tự ASCII là `2,3,4,5,6,E,I,L,M,N,V,gach,gon_song,hexagon,sam,sao,tam_giac,tim,tron,vuong`. Mặc định giữ nguyên nguồn ảnh của lớp `I`. Hậu có thể dùng luật hình học nhận số 1 có cờ ở phía Unity.

## Chạy lại

Cần Python, PyTorch và torchvision CUDA tương thích, transformers, NumPy, scikit-learn, joblib, Pillow, OpenCV headless, PyYAML, ONNX và ONNX Runtime. Lần đầu cần truy cập MNIST và Hugging Face. Backbone là DINOv2-small phiên bản `ed25f3a31f01632728cabb09d1542f84ab7b0056`. Chạy với một venv riêng. Ghi lại phiên bản trong báo cáo và ưu tiên dùng đúng phiên bản scikit-learn của lượt huấn luyện khi mở checkpoint.

```bash
python ml/best_dinov2s_lr/train_mnist_augmented.py --dry-run --out runs/dry
nvidia-smi
PYTORCH_CUDA_ALLOC_CONF=expandable_segments:True OPENBLAS_NUM_THREADS=4 OMP_NUM_THREADS=4 \
  python -u ml/best_dinov2s_lr/train_mnist_augmented.py \
  --data ~/ptz-mnist/real --synthetic ~/ptz-mnist/synth --mnist-root ~/ptz-mnist/mnist \
  --out ~/ptz-mnist/runs/cx16 --device cuda --batch-size 16 --sweep --export-onnx
nvidia-smi
```

Ảnh thật dùng `<người>/<lớp>/NN.png`. Tự dò thêm dạng `<lớp>/<người>/ảnh.png` hoặc `<lớp>/<người>_NN.png`. Có thể đặt `--layout person_class` hoặc `--layout class_person` để xử lý trường hợp tên thư mục mơ hồ. Tự ánh xạ `e/i/l/m/n/v` thành chữ hoa và dấu gạch nối trong `gon-song/tam-giac` thành gạch dưới. Nếu thiếu ID người vẽ thì chạy 4 fold phân tầng và ghi rõ trong báo cáo. Ảnh bổ sung qua `--extra-real-one` và `--extra-real-six` có dạng `<người>/ảnh.png` cùng ID người vẽ. Ảnh thật số 6 nếu có được dùng theo nhóm huấn luyện của mỗi fold. Bảng LOPO chính dùng tập 19 lớp gốc để so với baseline.

`--synthetic` trỏ đến thư mục chứa `6/` và tùy chọn `1_flag/`. 80% ảnh tổng hợp lớp 6 dùng để học và 20% giữ riêng. Tập kiểm MNIST lấy từ split test chính thức. Lượt chỉ MNIST, chỉ tổng hợp và cả hai thay đổi nguồn của lớp 6. Các lượt cùng mức giữ cùng nguồn MNIST 2–5. `--sweep` chạy 0/50/150/400 mẫu mỗi chữ số 2–5 và vẫn giữ tối thiểu số mẫu MNIST lớp 6 do `--mnist-per-class` chỉ định trong các lượt có MNIST lớp 6. Có thể dùng `--one-sweep` để thử thêm số 1 có cờ vào `I`. Điều kiện hình học dùng chênh lệch hoành độ phần đầu với thân giữa nét, nên chỉ là cách tách gần đúng. Mẫu thêm từ MNIST và nguồn tổng hợp có trọng số mặc định 0,5.

Thời gian phụ thuộc vào tải thư viện, dung lượng GPU còn trống và số lượt sweep. Lần đầu nên dành ít nhất vài chục phút. Nếu gặp CUDA OOM, dừng lượt đang chạy và báo điều kiện lúc lỗi để tránh ảnh hưởng tiến trình dùng chung.

## Đọc kết quả

- `report_mnist.md` có bảng so sánh theo nguồn và số mẫu. `report_mnist.json` giữ thứ tự hàng/cột của từng ma trận nhầm lẫn, số dự đoán từng mẫu thăm dò và cấu hình từ chối.
- LOPO giữ riêng toàn bộ người trong fold kiểm tra, kể cả khi họ có bản tăng cường. Dùng nhiệt độ OOF rồi chọn cặp ngưỡng xác suất và khoảng cách cosine kNN có độ phủ lớn nhất với 0 ảnh sai được nhận trên cùng OOF. Quy tắc gốc chưa có mã để đối chiếu. Độ phủ này là số đo trên tập hiệu chuẩn.
- `audit_I.png` và `audit_gach.png` có 8 mẫu/lớp, góc trục PCA đo từ phương ngang. Nét mô phỏng dùng raster OpenCV và có thêm các mức 3 px, 9 px. Các phép đo lớp 6 trên MNIST và nét tổng hợp chưa kiểm chứng bằng nét ngón tay thật.
- Script xuất `final20_dinov2s_lr.joblib` trong thư mục kết quả và thử mở lại để kiểm tra dự đoán. `--export-onnx` kiểm tra 200 ảnh và ghi SHA-256, kích thước, số top-1 trùng và sai lệch xác suất lớn nhất.

## Tích hợp sau khi được duyệt

Antigravity cần cập nhật các điểm Unity trong [báo cáo mô hình](../../docs/model-20-update.md), chạy `.\ml\best_dinov2s_lr\prepare_unity_model.ps1 -Model <tệp_candidate>`, cập nhật cặp ONNX/metadata, chạy menu Prepare AI Recognition và AiStrokeGameplayCheck, rồi build APK. Dữ liệu thật chỉ có 28 ảnh/lớp và nét MNIST có miền khác nét ngón tay. Kiểm tra APK trên điện thoại thật theo [bảng kiểm chữ số](../../docs/digit-test-sheet.md), bổ sung số 6 tại map 3 và 4.

## Kết quả lượt CX-16

**FAIL.** Lượt `both:2-5=400:I=0` đạt LOPO 98,87% so với baseline 99,06%. `gon_song` và `tron` giảm 3,57 điểm recall mỗi lớp. Số 6 đúng 923/958 trên MNIST giữ lại và 0/9 trên polyline mô phỏng. ONNX khớp top-1 trên 200/200 ảnh. Khuyến nghị giữ checkpoint hiện hành khi triển khai.
