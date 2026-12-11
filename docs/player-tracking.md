# Lưu trạng thái người chơi và thống kê lượt chơi

## Định danh người chơi

- Mỗi bản cài game tự động đăng ký một `player_id` (UUID v4) qua `POST /players` trong `ApiClient.EnsurePlayer` và lưu cục bộ trong `PlayerPrefs` tại khoá `ptz_player_id`.
- Không có hệ thống tài khoản hay đăng nhập, không sử dụng `SystemInfo.deviceUniqueIdentifier` và không thu thập dữ liệu cá nhân.

## Dữ liệu gửi lên server

Sau mỗi lần kết thúc màn chơi (đúng một lần cho mỗi lượt, bất kể thắng hay thua), `GameplayHUD` gọi `ApiClient.ReportRun(...)` để gửi `POST /players/{player_id}/runs` với các trường:

- `level` (`1..6`), `won` (`true`/`false`), `score` (`>= 0`), `stars` (`0..3`, thua là `0`)
- `duration_s`: thời lượng màn tính bằng `Time.time - _levelStartTime` (khi tạm dừng với `Time.timeScale = 0`, thời gian dừng không bị tính)
- `strokes_total`, `strokes_correct` (`<= strokes_total`), `mistakes`, `zombies_killed`
- `symbols`: số lần `correct` và `wrong` cho từng ký hiệu (tối đa 32 khoá, chỉ gồm chữ cái ASCII dài `1..16`).

Khi thắng màn, `ShowVictory` vẫn giữ lời gọi `SaveScore` (`POST /players/{player_id}/scores`) để tương thích ngược, đồng thời lưu tiến độ cục bộ trong `PlayerPrefs`.

## Hàng đợi gửi lại khi offline

- Cả `/runs` và `/scores` đều đi qua cùng hàng đợi lưu bền trong `PlayerPrefs` (khoá `ptz_pending_queue`, tối đa 50 mục; nếu đầy sẽ bỏ mục cũ nhất).
- Khi `EnsurePlayer` thành công hoặc sau mỗi lần gửi thành công, `ApiClient` tự xả hàng đợi theo thứ tự vào trước ra trước và dừng lại ở mục lỗi đầu tiên.
- Phản hồi HTTP `4xx` (lỗi dữ liệu) bị loại khỏi hàng đợi kèm cảnh báo (`Debug.LogWarning`, không in header hay API key) để tránh lặp vô hạn; lỗi mạng, timeout và HTTP `5xx` được giữ lại để gửi lại lần sau.

## Giới hạn đã biết

1. **Gỡ game, xoá dữ liệu hoặc đổi máy**: `ptz_player_id` trong `PlayerPrefs` sẽ mất và bản cài mới sẽ tạo một người chơi mới trên server.
2. **Trùng lượt sau timeout**: nếu server đã xử lý xong request nhưng phản hồi bị timeout trước khi tới client, mục đó được giữ lại trong hàng đợi và lần gửi lại sau có thể ghi thêm một dòng lượt chơi trùng lặp.
3. **Thống kê `wrong` theo ký hiệu AI nhận ra**: trong `GameManager.OnSymbolRecognized`, `symbolId` là ký hiệu mà model AI nhận dạng được chứ không phải ký hiệu người chơi thực sự định vẽ.
4. **Zombie Imp do Boss quăng**: trong `GameManager.HandleZombieDefeated`, các zombie Imp do Gargantuar quăng ra cũng được cộng vào `zombies_killed` khi bị tiêu diệt.
