# Lưu trạng thái người chơi và thống kê lượt chơi

## Định danh người chơi

- Mỗi bản cài game tự động đăng ký một `player_id` (UUID v4) qua `POST /players` trong `ApiClient.EnsurePlayer` và lưu cục bộ trong `PlayerPrefs` tại khoá `ptz_player_id`.
- Tại một thời điểm chỉ có một lượt đăng ký (`EnsurePlayer`) chạy; các lời gọi đồng thời sẽ chờ lượt đang chạy hoàn tất rồi dùng chung kết quả để tránh tạo trùng nhiều `player_id`.
- Không có hệ thống tài khoản hay đăng nhập, không sử dụng `SystemInfo.deviceUniqueIdentifier` và không thu thập dữ liệu cá nhân.

## Dữ liệu gửi lên server

Sau mỗi lần kết thúc màn chơi (đúng một lần cho mỗi lượt, bất kể thắng hay thua), `GameplayHUD` gọi `ApiClient.ReportRun(...)` để gửi `POST /players/{player_id}/runs` với các trường:

- `map` (`1..5`), `stage` (`1..6`), `won` (`true`/`false`), `score` (`>= 0`), `stars` (`0..3`, thua là `0`)
- `duration_s`: thời lượng màn tính bằng `Time.time - _levelStartTime` (khi tạm dừng với `Time.timeScale = 0`, thời gian dừng không bị tính)
- `strokes_total`, `strokes_correct` (`<= strokes_total`), `mistakes`, `zombies_killed`
- `symbols`: số lần `correct` và `wrong` cho từng ký hiệu (tối đa 32 khoá, chỉ gồm chữ cái ASCII dài `1..16`).

Khi thắng màn, `ShowVictory` vẫn giữ lời gọi `SaveScore` (`POST /players/{player_id}/scores` với `map`, `stage`, `score`, `stars`) để tương thích ngược. Mọi tiến độ cục bộ (mở khoá và điểm cao nhất theo `(map, stage)`) dùng chung một nguồn dữ liệu duy nhất là `MapProgress` (`PlayerPrefs` khoá `ptz_ms_*`).

## Hàng đợi gửi lại khi offline

- Cả `/runs` và `/scores` đều đi qua cùng hàng đợi lưu bền trong `PlayerPrefs` (khoá `ptz_pending_queue`, tối đa 50 mục; nếu đầy sẽ bỏ mục cũ nhất).
- Khi `EnsurePlayer` thành công hoặc sau mỗi lần gửi thành công, `ApiClient` tự xả hàng đợi theo thứ tự vào trước ra trước và dừng lại ở mục lỗi đầu tiên. Nếu game mở lên lúc offline (`IsOnline == false`), lần gửi tiếp theo sẽ kiểm tra lại `/health` qua `EnsurePlayer` trước khi xếp hàng.
- Các mã được **giữ lại** để gửi lần sau: HTTP `401`, `403`, `404`, `408`, `429`, mọi lỗi mạng, timeout và HTTP `5xx` (riêng `401`/`403` ghi thêm cảnh báo API key có thể sai hoặc đã đổi, không in header hay key).
- Các mã `4xx` còn lại (như `400`, `422`) bị **loại bỏ** kèm `Debug.LogWarning` (có mã lỗi, không in header hay API key) để tránh lặp vô hạn.

## Giới hạn đã biết

1. **Gỡ game, xoá dữ liệu hoặc đổi máy**: `ptz_player_id` trong `PlayerPrefs` sẽ mất và bản cài mới sẽ tạo một người chơi mới trên server.
2. **Trùng lượt sau timeout**: nếu server đã xử lý xong request nhưng phản hồi bị timeout trước khi tới client, mục đó được giữ lại trong hàng đợi và lần gửi lại sau có thể ghi thêm một dòng lượt chơi trùng lặp.
3. **Thống kê `wrong` theo ký hiệu AI nhận ra**: trong `GameManager.OnSymbolRecognized`, `symbolId` là ký hiệu mà model AI nhận dạng được chứ không phải ký hiệu người chơi thực sự định vẽ.
4. **Zombie Imp do Boss quăng**: trong `GameManager.HandleZombieDefeated`, các zombie Imp do Gargantuar quăng ra cũng được cộng vào `zombies_killed` khi bị tiêu diệt.
