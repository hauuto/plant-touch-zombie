# Nhận dạng hai tầng: CNN tí hon + mô hình lớn (AG-32a / AG-33a)

Tóm tắt thí nghiệm so sánh mô hình lớn với CNN tí hon cho bài toán nhận dạng ký hiệu vẽ tay, và cách đưa vào game.

- Ngày chạy: 15/12/2026, trên máy a6000 (NVIDIA RTX A6000).
- Script: [`tiny_exp.py`](tiny_exp.py).
- Kết quả thô:
  - [`tiny_cnn_results.json`](tiny_cnn_results.json): 19 lớp.
  - [`tiny_cnn_results_20class.json`](tiny_cnn_results_20class.json): 20 lớp, là bản đang dùng.

## 1. Vì sao cần hai tầng

- DINOv2-small (22M tham số, 96–106 MB) chính xác nhưng nặng: mỗi nét vẽ mất cỡ trăm ms, gây trễ và khựng khi bắn.
- Một CNN rất nhỏ (~123k tham số, 495 KB) chạy trên CPU mỗi nét vẽ khoảng 6 ms (đo 1 luồng trên a6000), nhưng kém chính xác hơn một chút.
- **Hai tầng:**
  - CNN tí hon trả lời trước; đủ chắc thì bắn ngay.
  - Không đủ chắc thì mới chuyển cho mô hình lớn.
- **Lọc theo màn hình:** cả hai tầng chỉ chọn trong các ký hiệu đang có trên sân, tức có zombie đang mang ký hiệu đó ở đầu chuỗi. Đây là mẹo giúp tăng độ chính xác nhiều nhất.

## 2. Dữ liệu và cách đánh giá

**Dữ liệu** (trên a6000):

| Nguồn | Nội dung |
|---|---|
| `~/ptz-mnist/real/{dai,hau,khoi,vy}/<lớp>/` | 4 người × 19 lớp × 7 ảnh = 532 ảnh |
| `~/ptz-mnist/cx19-data/hau/6/` | Lớp `6`: 61 ảnh, chỉ của 1 người (hau) |

**Tiền xử lý** (giống hệt `onnx_predict.preprocess` của model DINOv2):
- Chuyển ảnh xám, tăng tương phản tự động, đưa về nền trắng nét đen.
- Cắt sát vùng nét theo ngưỡng Otsu, đặt giữa một ảnh vuông có lề 12%, resize về 224×224.

**Cách đánh giá:**
- **LOPO (leave-one-person-out):** train trên 3 người, test trên người còn lại, lặp 4 lần.
- Ảnh số 6 chia đều vào 4 fold, nên mỗi fold test 1/4 số ảnh số 6.

**Tăng cường dữ liệu khi train:**
- Xoay ±15°, co giãn 0.85–1.05, dịch ±5%, nghiêng ±8°.
- Biến dạng phối cảnh (xác suất 30%), làm dày hoặc mỏng nét (xác suất 50%).
- Bộ phân loại LR của DINOv2 thì dùng thêm 5 bản tăng cường cho mỗi ảnh.

**Các độ đo:**
- **LOPO:** độ chính xác trung bình ± độ lệch chuẩn giữa 4 người.
- **Trên màn hình có k ký hiệu:** giả lập trên sân có đúng ký hiệu cần vẽ cộng thêm (k−1) ký hiệu khác chọn ngẫu nhiên, lặp 20 lần cho mỗi ảnh, rồi chỉ chọn trong k ký hiệu đó.
  - Đây chỉ là kịch bản giả lập để chấm điểm, vì bộ ảnh không có thông tin game.
  - **Trong game, bộ lọc dùng tất cả ký hiệu đang có trên sân**, bao nhiêu cũng được.
  - Trường hợp xấu nhất, trên sân có đủ 20 ký hiệu, kết quả bằng cột "LOPO".

## 3. Các mô hình

| Tên | Mô tả |
|---|---|
| `dino_s_lr` | DINOv2-small đóng băng (CLS + trung bình patch, chuẩn hoá L2) + StandardScaler + Logistic Regression |
| `dino_b_lr` | Như trên nhưng dùng DINOv2-base |
| `resnet18_ft` | ResNet18 ImageNet, fine-tune toàn bộ, ảnh 128 px, 30 epoch, AdamW + OneCycle |
| `tiny_scratch` | CNN tí hon ảnh xám 64×64 (khối depthwise-separable 24→48→96→160→160, GAP), train từ đầu 150 epoch |
| `tiny_kd` | CNN tí hon như trên, chưng cất từ mô hình lớn tốt nhất. Loss = 0.3·CE + 0.7·KL, T = 4. Nhãn mềm lấy từ thầy của từng fold (thầy không thấy người bị giữ lại để test) |

## 4. Kết quả 20 lớp (đang dùng trong game, AG-33a)

593 ảnh, 20 lớp.

| Mô hình | LOPO | Trên màn hình có 3 | Có 5 | Ghi chú |
|---|---|---|---|---|
| **ResNet18 fine-tune** | **99.8% ± 0.3** | 99.98% | 99.96% | Mô hình lớn tốt nhất → làm thầy cho bản chưng cất |
| CNN tí hon, train từ đầu | 97.6% ± 2.0 | 99.5% | 99.2% | Hay nhầm tim → 6 (6 lần) |
| **CNN tí hon, chưng cất** | **97.8% ± 1.5** | 99.4% | 98.95% | Bản đưa vào game |

Theo từng người (CNN tí hon chưng cất): dai 98.0%, hau 95.9%, khoi 97.3%, vy 100%.

**Mô phỏng hai tầng** (CNN tí hon chưng cất trước, ResNet18 dự phòng):

| Ngưỡng tin cậy | LOPO | CNN tí hon tự xử lý | Có 5 ký hiệu trên màn hình |
|---|---|---|---|
| 0.6 | 99.7% | 96% | 99.87% |
| 0.7 | 99.7% | 95% | 99.87% |
| **0.8 (mặc định game)** | **99.7%** | **93%** | **99.87%** |
| 0.9 | 99.8% | 83% | 99.96% |

**Nhầm lẫn đáng chú ý:**
- Gợn sóng → N: 0 lần. N → gợn sóng: 2 lần trên 28 ảnh N, ở cả hai bản CNN tí hon.
- Bản chưng cất hay nhầm nhất: tim → M (3 lần), 3 → 5 (3 lần).
- Lớp `6` đạt 100% ở cả hai bản, nhưng **đây là con số lạc quan** vì toàn bộ ảnh số 6 do một người vẽ.

## 5. Kết quả 19 lớp (lần chạy trước, AG-32a)

532 ảnh, 19 lớp, chưa có số 6.

| Mô hình | LOPO | Trên màn hình có 3 | Có 5 |
|---|---|---|---|
| ResNet18 fine-tune | **99.8% ± 0.3** | 100% | — |
| DINOv2-small + LR | 98.5% ± 1.4 | 99.8% | — |
| DINOv2-base + LR | 97.2% ± 1.9 | 99.5% | — |
| CNN tí hon, train từ đầu | 97.4% ± 2.0 | 99.6% | 99.1% |
| CNN tí hon, chưng cất | 97.0% ± 2.4 | 99.4% | 98.9% |
| Hai tầng @0.8 | 99.6% | 99.9% | — |

Nhận xét:
- DINOv2-base to gấp 4 lần DINOv2-small nhưng lại kém hơn trên bộ dữ liệu nhỏ này.
- Ở bản 19 lớp, chưng cất chưa có lợi. Ở bản 20 lớp thì chưng cất tốt hơn và ổn định hơn giữa các người.

## 6. Kết luận

1. **ResNet18 fine-tune là mô hình lớn tốt nhất** (99.8%). Nó nhỏ hơn DINOv2-small một nửa và chạy ảnh 128 px thay vì 224 px.
2. **CNN tí hon + lọc theo màn hình đủ để tự xử lý khoảng 93% số nét vẽ** với độ chính xác khoảng 99.8% trên phần nó tự quyết. Chỉ khoảng 7% số nét phải chờ mô hình lớn.
3. Phần lớn lỗi gợn sóng/N gặp trong game không đến từ model, vì trên dữ liệu thu sẵn hai lớp này gần như không nhầm. Nhiều khả năng do khác biệt giữa nét vẽ trên màn hình và ảnh lúc thu dữ liệu. Nên thu thêm ảnh vẽ trực tiếp trong game.

## 7. Trong game

| Thành phần | Vị trí |
|---|---|
| Bộ nhận dạng hai tầng | `unity/Assets/Scripts/Input/TwoTierSymbolRecognizer.cs` |
| Tầng mô hình lớn (DINOv2 cx17, 20 lớp) + lọc theo màn hình | `unity/Assets/Scripts/Input/SentisSymbolRecognizer.cs` (`CandidateFilter`) |
| Chọn chế độ | `TouchDrawCanvas.recognizerMode = TwoTier` (scene Gameplay) |
| CNN tí hon | `unity/Assets/Resources/Models/tiny_kd.onnx` và `tiny_kd_classes.json` |

**Luồng chạy** (không chặn khung hình):
1. Luồng chính chép mảng pixel một lần (`GetPixels32`).
2. Thu nhỏ ảnh 224 → 64 trên luồng nền.
3. CNN chạy bằng các job Burst trên luồng phụ; luồng chính chỉ kiểm tra kết quả mỗi khung hình (readback bất đồng bộ).
4. Kết quả thường có sau 1–2 khung hình.

**Điều kiện để bắn ngay ở tầng 1:**
- Bản thân CNN, chưa lọc, đã đoán ký hiệu đó là số 1, với xác suất ≥ `tinyRawMinProb` (0.5). Điều kiện này chặn nét vẽ bừa.
- Ký hiệu đó đang có trên màn hình.
- Xác suất sau khi lọc theo màn hình ≥ `tinyConfidence` (0.8).

Không thoả thì chuyển sang DINOv2. DINOv2 cũng chỉ chọn trong ký hiệu trên màn hình, và vẫn giữ bước kiểm tra kNN để từ chối nét vẽ lạ.

**Đã đối chiếu:** cách thu nhỏ ảnh trong Unity cho kết quả trùng 100% với pipeline train, trên toàn bộ ảnh. **Chưa đo trên điện thoại thật.**

**Log:**
- Khi vào màn: `[TwoTier] tiny CNN ready (20 classes)`.
- Mỗi nét CNN tí hon tự xử lý: `[TwoTier] tiny <ký hiệu> p=… …ms (async)`.

**Lưu ý:** `unity/Assets/Models/symbol_dinov2s.onnx` bị `.gitignore`. Mỗi máy build phải tự chép `~/ptz-mnist/runs/cx17/candidate.onnx` từ a6000 vào đó (khoảng 106 MB, có 20 lớp).

## 8. Chạy lại thí nghiệm

Trên a6000, dùng môi trường có torch + CUDA. Thư viện phụ cài vào thư mục riêng, không sửa môi trường gốc:

```bash
P=/mnt/thanhkhoi/catbreed-id/.venv/bin/python
$P -m pip install --target /dev/shm/ptzlib "transformers>=4.47,<5" scikit-learn opencv-python-headless pyyaml joblib onnx onnxruntime
HF_HOME=/dev/shm/hf PYTHONPATH=/dev/shm/ptzlib $P tiny_exp.py --aug_copies 5 --out /dev/shm/ptz-tiny20            # đầy đủ
HF_HOME=/dev/shm/hf PYTHONPATH=/dev/shm/ptzlib $P tiny_exp.py --aug_copies 5 --skip_dino --out /dev/shm/ptz-tiny20  # bỏ DINOv2, nhanh hơn
```

- Đầu ra gồm `results.json`, `probs_*.npy`, `tiny_kd.onnx` và `tiny_kd.meta.json` (danh sách lớp).
- Muốn thay model trong game: chép `tiny_kd.onnx` thành `Resources/Models/tiny_kd.onnx`, và `tiny_kd.meta.json` thành `Resources/Models/tiny_kd_classes.json`.
- Thời gian chạy bản 20 lớp không có DINOv2: khoảng 6–8 phút trên A6000. Phần tạo ảnh tăng cường chạy trên CPU là phần chậm nhất.

## 9. Việc nên làm tiếp

- Thu thêm ảnh số 6 của 3 người còn lại, và thu ảnh vẽ trực tiếp trong game (log nét vẽ từ `GameplayTrace`).
- Cân nhắc thay DINOv2 bằng ResNet18 ở tầng dự phòng: chính xác hơn và nhẹ hơn khoảng 50 MB. Khi đó cần thêm bước từ chối nét vẽ lạ cho ResNet18, ví dụ kNN trên đặc trưng của nó.
- Đo độ trễ thật trên điện thoại qua log `[TwoTier]`.
- Ghi log số ký hiệu có trên màn hình ở mỗi lần vẽ, để biết phân bố thực tế khi chơi.
