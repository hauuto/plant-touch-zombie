# Nguồn và giấy phép

- **Đồ họa & âm thanh gốc (PvZ):** Lấy từ [PvZ_Assets](https://github.com/FregD156/PvZ_Assets/tree/8ba94e95cfe7d0de5682f8258d3b932dbdac885c), dùng cho đồ án học phần, không thương mại (giảng viên đã cho phép sử dụng).
  - Nhạc nền (`in-game-grasswalk.ogg`, `menu-crazy-dave.ogg`): xuất stereo Ogg Vorbis từ `mainmusic.mo3`, vị trí bắt đầu đối chiếu theo [PlantsVsZombies-decompilation/Lawn/System/Music.cpp](https://github.com/ruslan831/PlantsVsZombies-decompilation/blob/master/Lawn/System/Music.cpp).
- **Font chữ (Nunito Regular & Bold):** Lấy từ [Google Fonts — Nunito](https://github.com/google/fonts/tree/main/ofl/nunito), giấy phép SIL Open Font License 1.1 (`unity/Assets/Fonts/OFL.txt`).
- **15 biểu tượng ký hiệu (`unity/Assets/Art/Symbols/`):** Nhóm tự tạo nền trong suốt 224×224 theo `shared/symbols.json`.
- **Mô hình chính cho Mobile (`ml/best_dinov2s_lr/`):** Backbone `facebook/dinov2-small` (~88 MB, Meta AI — Apache-2.0) đóng băng + `StandardScaler` + `LogisticRegression` (`scikit-learn` — BSD-3-Clause), LOPO 4 người đạt 98.8% ± 1.2% (99.75% khi bật ngưỡng từ chối kNN OOD). Export ONNX cho Unity Sentis qua `ml/best_dinov2s_lr/export_onnx.py`.
- **Mô hình dự phòng (`ml/best_vit_b16_lr/`):** Backbone `ViT-B/16` (ImageNet pretrained, `torchvision` — BSD-3-Clause) + `LogisticRegression`, LOPO 99.5% ± 0.8%.
- **Dataset:** Nhóm tự vẽ tay (4 thành viên: Đại, Hậu, Khôi, Vỹ; 15 lớp ký hiệu).
