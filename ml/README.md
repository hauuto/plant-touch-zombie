# Nhận dạng ký hiệu

Mô hình mặc định hiện tại là **19 lớp** (`ml/best_dinov2s_lr/final19_dinov2s_lr.joblib`): 15 ký hiệu zombie (định nghĩa trong `shared/symbols.json`) cộng 4 chữ số lệnh làn (`2`, `3`, `4`, `5`; chỉ dùng làm lệnh chuyển làn ở màn có nấm, không đưa vào `shared/symbols.json` hay pool ký hiệu zombie). Thứ tự lớp theo ASCII: `2, 3, 4, 5, E, I, L, M, N, V, gach, gon_song, hexagon, sam, sao, tam_giac, tim, tron, vuong`.

- Checkpoint 19 lớp mặc định: `ml/best_dinov2s_lr/final19_dinov2s_lr.joblib` (giữ `final_dinov2s_lr.joblib` 15 lớp cũ để dự phòng).
- Kết quả LOPO 4 người của model 19 lớp (theo báo cáo của Khôi trong `ml/best_dinov2s_lr/lopo_summary_19.json`, chưa kiểm chứng độc lập trong repo): **97,7% ± 1,1%**; bật từ chối (`prob_thr = 0.9223`, `dist_thr = 0.1437`, `temperature = 0.9815`, `knn = 5`): nhận 94,5% ảnh và đúng 100% (chặn 12/12 dự đoán sai, từ chối nhầm 17 ảnh đúng).
- Script xuất ONNX cho Unity Sentis: `ml/best_dinov2s_lr/prepare_unity_model.ps1` (mặc định dùng `final19_dinov2s_lr.joblib`, có tham số `-Model`).
- File ONNX cho Unity được đặt tại `unity/Assets/Models/symbol_dinov2s.onnx` (**nằm ngoài Git**, bị `.gitignore` chặn); metadata đi kèm nằm tại `unity/Assets/Models/symbol_dinov2s.meta.json`.

Tiền xử lý nét vẽ khi train và khi chạy trong game phải dùng cùng một quy trình (chuẩn hoá bounding box + pad lên ảnh 224×224 nền trắng, nét đen; chuẩn hoá ImageNet nằm bên trong đồ thị ONNX).
