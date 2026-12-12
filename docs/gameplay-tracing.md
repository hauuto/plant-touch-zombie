# Đọc luồng xử lý của chính lượt chơi

Log chẩn đoán tự hoạt động trong Unity Editor. Không cần quay video hoặc bật tính năng trong Inspector. Các lệnh ghi log/ảnh được loại khỏi bản player; không đổi máu, sát thương, ngưỡng AI hoặc quy tắc chọn mục tiêu.

## Đọc sát thương lan của Đậu Lửa

Sau `projectile_hit`, mục tiêu chính nhận 2 sát thương (`drawn_symbol`). Nếu có mục tiêu phụ hợp lệ trong bán kính 1,5 ô, con gần nhất nhận thêm một sự kiện `plain_damage` với 1 sát thương trước `projectile_resolved`. Hiệu ứng [nổ và vệt lửa](evidence/zombie-damage/fire-blast.png) chỉ nối đến con trúng lan. Zombie Cửa chắn miễn nhiễm với phần lan.

Khoảng cách tính theo số cột và số làn. Với hai zombie cách nhau một cột và một làn, khoảng cách là √2 ≈ 1,41 ô nên vẫn trúng. Cách hai làn thì luôn ngoài tầm. Điều chỉnh `fireRadiusTiles` trong `FirePeashooter.asset`.

## Cách tạo lượt kiểm tra

1. Dừng Play Mode, chờ Unity biên dịch các script mới.
2. Mở `unity/Assets/Scenes/Gameplay.unity` rồi Play.
3. Vẽ và chơi bình thường. Khi thấy trường hợp đáng ngờ, bấm nút Pause của Unity để giữ trạng thái. Có thể Stop sau khi đã xuất hiện vấn đề.
4. Báo lại trường hợp vừa gặp. Agent đọc file trên máy, không cần bạn tải log lên.

Từ gốc repository, log được lưu tương đối ở:

```text
.utmp\gameplay-traces\
  latest.txt
  <thời-gian-UTC>-<mã-lượt>\
    events.jsonl
    gesture-000001.png
    ...
```

`latest.txt` chứa đường dẫn thư mục của lần Play gần nhất đã phát sinh sự kiện. Retry trong cùng lần Play được ghi tiếp với sự kiện `level_start`; lần Play mới tạo thư mục mới và giữ các lần cũ. Tên thư mục dùng UTC, trường `utc` trong từng dòng cũng là UTC; `elapsed` và `frame` giúp đối chiếu thứ tự ngay trong lượt. Log/ảnh được ghi xuống đĩa từng sự kiện, có thể đọc khi game đang chạy.

## Những gì được theo dõi

| Sự kiện | Dữ liệu để kiểm tra |
|---|---|
| `level_start`, `zombie_spawn` | Màn, loại cây/sát thương; ID zombie, loại, làn (0–4), máu, chuỗi ký hiệu ban đầu |
| `gesture_submitted`, `raster_prepared` | ID hình vẽ, số nét/điểm, chế độ nhận dạng đã cấu hình, PNG 224×224 đưa vào AI |
| `recognition_result` | ID hình, ký hiệu AI đọc được, có chấp nhận không, xác suất, khoảng cách OOD, thời gian inference, lý do từ chối |
| `cast_received` | ID lần xử lý, liên kết về hình vẽ; nguồn là recognizer hay ID nhập trực tiếp bằng phím/test |
| `cast_matched` | Các zombie thực sự được chọn để bắn, máu và ký hiệu tại lúc chọn |
| `cast_mismatch`, `cast_ignored` | Không có zombie khớp nên choáng; hoặc bỏ qua vì cây đang choáng/game chưa sẵn sàng |
| `projectile_launch`, `projectile_hit`, `projectile_resolved` | ID viên đạn và lần xử lý; mục tiêu khi bắn; máu/ký hiệu ngay trước va chạm và ngay sau callback sát thương |
| `damage_applied` | Máu/chuỗi/ID mặt trước và sau mọi nguồn sát thương; phân biệt đòn do vẽ với đạn thường/bom/splash |
| `lose_line`, `game_over` | Zombie chạm vạch hoặc cây chính bị hủy |

`gestureId → castId → projectileId` nối các bước của cùng một lần vẽ. `before.id / after.id` là mã chẩn đoán riêng được gán cho zombie lúc khởi tạo, tránh nhầm hai con cùng loại/cùng ký hiệu. Các mã này chỉ có ý nghĩa trong một phiên log. `symbol` là ký hiệu gameplay, `faceSymbol` là ID đang được giao cho bộ hiển thị mặt. `chain` gồm ký hiệu hiện tại và các ký hiệu chờ.

Unity có thể ghi snapshot không có mục tiêu thành object mặc định với `id=0`; đây không phải một zombie thật. Công cụ đọc coi snapshot đó là trống.

Ví dụ kết luận phải dựa vào dữ liệu: cùng zombie `máu 2 → 1, còn sống, gạch → gạch` cho thấy đã nhận sát thương và hình mới trùng hình cũ. Nếu `2 → 2` sau va chạm, kiểm tra xem có `impact_ignored`, mục tiêu đã chết, hay callback sát thương không chạy. Nếu hình bạn vẽ bị AI đọc sai, đối chiếu PNG của đúng `gestureId` với `recognition_result`.

## Đọc báo cáo gọn

Tại gốc repository, dùng Python (chỉ thư viện chuẩn):

```powershell
.\.venv\Scripts\python.exe .\tools\inspect_gameplay_trace.py
```

Hoặc đọc một lần Play cụ thể:

```powershell
.\.venv\Scripts\python.exe .\tools\inspect_gameplay_trace.py '<đường-dẫn-thư-mục-lượt-chơi>'
```

Báo cáo liệt kê từng viên đạn, máu/ký hiệu trước/sau, hình được nhận dạng, các lần choáng/bỏ qua và những bất nhất kiểm tra được. `findings=[]` chỉ có nghĩa các bất biến đã kiểm tra không sai trong những sự kiện có mặt; không chứng minh AI đọc đúng ý định người vẽ hoặc bao phủ lỗi ngoài phạm vi log. Log của lượt mô phỏng dùng để kiểm tra bộ ghi được lưu riêng với log người chơi.

## Xác minh bộ ghi ngày 11/12/2026

Chạy trên bản sao Unity 6000.5.8f1, giữ mã nguồn/model trùng workspace; dữ liệu thử nằm riêng trong `.utmp/trace-verification/`, không cập nhật `latest.txt` của lượt người chơi.

- Luồng AI thật với 19 hình mô phỏng: 19 cặp submit/raster/kết quả, 17 kết quả được chấp nhận đi vào gameplay, 13 lần khớp tạo 13 viên đạn và 13 lần sát thương 5→3. Hai kết quả bị từ chối không đi vào xử lý bắn. Bộ ghi giữ cả các trường hợp AI nhận dạng sai đã biết; đây không phải tỷ lệ nhận dạng 19/19 đúng. [Báo cáo AI](evidence/gameplay-tracing/ai-summary.json).
- Luồng chiến đấu với ID trực tiếp: cùng zombie ID 16 có hai lần trúng đạn, 2→1 rồi 1→0 và chết; lần nhập không khớp được ghi là choáng. Cả tám nhóm kiểm tra gameplay đạt. [Báo cáo chiến đấu](evidence/gameplay-tracing/gameplay-summary.json).
- Kiểm tra thứ tự sự kiện, liên kết hình→cast→đạn, PNG đầu vào, sát thương và mặt/ký hiệu: không phát hiện bất nhất trong các tình huống đã chạy. [Kết quả và SHA-256 nguồn đã kiểm tra](evidence/gameplay-tracing/verification.json).

Lượt chơi thực tế có hiện tượng người dùng báo chưa được ghi ở bước xác minh này. Cần chạy lại Gameplay với bộ ghi mới để kết luận trường hợp đó.
