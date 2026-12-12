# Zombie mới trong 30 màn và hiệu ứng đầu rơi

Nhánh `vyx` đã merge `origin/main` tại `0719d7c` bằng merge commit `296d4a8`. Giữ các chỉnh sửa trước merge, bao gồm nới mặt/ký hiệu của 7 zombie cũ. Phạm vi thay đổi và các giới hạn đã biết được ghi bên dưới.

Trước khi gửi PR, nhánh tiếp tục đồng bộ `main` tại `5725a0a` (cập nhật UX #18) bằng merge commit `5680bed`; chạy lại kiểm tra tích hợp trên bản đã merge.

## Zombie mới đã nối vào gameplay

`LevelCatalog` trong Resources nạp đủ 5 map × 6 màn. Các đợt sinh vẫn dùng dữ liệu từ `Assets/Data/LevelTable/levels.json` và `Assets/Data/Levels/Map1..5/`. Không tự thêm số lượng hoặc đổi cân bằng các đợt.

| Zombie | Màn xuất hiện | Ảnh theo trạng thái |
|---|---|---|
| Đọc báo | 2-4 | `default`, `angry` khi mất báo |
| Phao | 3-1..3-6, 4-1..4-6 | `default` |
| Ống thở | 3-2, 3-3, 3-5, 3-6 | `surface`, `submerged` không dấu |
| Bong bóng | 3-4 | `flying`, `grounded` sau đòn đầu |
| Cửa chắn | 4-2 | `intact`, `damage1`, `damage2` theo HP |
| Nhảy dù | 5-2 | `airborne` khi đang rơi, `landed` khi chạm đất |
| Xe mìn | 5-3, 5-5 | `default` |
| Gargantuar Nấm | 2-6 | `default`; ký hiệu bị ẩn khi có bào tử |
| Cá Mập Zombie | 3-6 | `surface`, `submerged` không dấu |
| Gargantuar Sương | 4-6 | `default`; ký hiệu bị ẩn khi có sương |
| Dr. Zomboss | 5-6 | `intact` trên 13 HP, `damage1` ở 7–13 HP, `damage2` ở 1–6 HP |

`ZombieData.bakedVisuals` trỏ đến 11 bộ `BakedZombieVisuals` trong `Assets/Generated/BakedZombieVisuals/`. Bộ mới được ưu tiên hơn `faceVisualPrefab` tham chiếu tạm trước đây. Ảnh đã có ký hiệu trên mặt: không tạo thêm lớp ký hiệu/huy hiệu cũ chồng lên. 7 loại ban đầu tiếp tục dùng `ZombieFaceView` và prefab tách lớp.

Mỗi trạng thái lộ mặt có đủ 15 ID chuẩn của game. PNG, JPG và GUID trong ZIP vẫn giữ nguyên. `Assets/Data/BakedZombieFaceRegions.json` chỉ mô tả vùng mặt/vùng tách đầu bằng tọa độ UV; shader cắt khi vẽ, không sửa pixel ảnh nguồn. Vùng đầu của bộ tách lớp được tính từ face anchor sẵn có.

## Đầu rơi sau sát thương

Theo xác nhận của người dùng, **mỗi đòn gây sát thương đều rơi đầu cũ**, không chỉ đòn kết liễu:

- Chụp phần đầu và ký hiệu **trước khi** trừ HP, đổi trạng thái hoặc đổi ký hiệu. Đầu tách ra là hiệu ứng hình ảnh độc lập, rơi xuống làn, xoay nhẹ rồi biến mất sau 0.85 giây; không có collider, không nhận thêm sát thương và không tạo điểm.
- Nếu còn sống, thân tiếp tục di chuyển với đầu/ký hiệu hiện tại. Nét vẽ đúng vẫn đổi ký hiệu theo cơ chế chuỗi có sẵn; sát thương thường/splash vẫn giữ ký hiệu theo luật cũ.
- Khi chết, đầu cuối cùng rơi, phần đầu trên thân bị ẩn và thân đứng thẳng rồi mờ đi. Bỏ động tác nghiêng/ngã 75 độ của bộ face prefab.
- Không rơi đầu khi sát thương bằng 0/âm, zombie đã chết, đang chờ kết liễu hoặc đang lặn. Giữ cơ chế từ chối nét vẽ/vẽ sai hiện có.
- **Cập nhật AG-13 (sát thương khi đạn chạm cho cả đạn thẳng lẫn đạn vòng cầu)**: Khi bắn, game chỉ ghi nhận `PendingIncomingDamage` (ưu tiên không chọn thêm đạn vào zombie đã có sát thương đang bay đủ giết nó); **chỉ khi đạn chạm zombie** (`HandleProjectileImpact`) mới trừ HP thật, phát hiệu ứng đầu rơi, đổi sprite hư hại, đổi ký hiệu mới và tính hiệu ứng phụ (`slowNearestOnKill`, `extraSplashTargets`, `adjacentLaneSplash` theo vị trí lúc chạm). Nếu zombie chết, rời sân hoặc lặn (`IsSubmerged`) trước khi đạn tới, đạn rơi hụt và không trừ máu; `WaveGate` và thanh tiến độ luôn tính theo HP/số chết thật.

`GameplayTrace.faceSymbol` đọc chung từ `ZombieVisualView`, nên log tiếp tục đối chiếu được ký hiệu trên mặt cho cả bộ cũ và bộ mới.

## Mở và thử

1. Mở thư mục `D:\LEARNING\Nam4_Ki1\CongNgheMoi\Project\plant-touch-zombie\unity` bằng Unity **6000.5.8f1** và chờ biên dịch/import.
2. Mở `Assets/Scenes/Gameplay.unity`. Trước khi Play, chọn GameManager và đặt `Start Level Index` nếu muốn thử nhanh một màn: `9` = 2-4, `12` = 3-1, `15` = 3-4, `19` = 4-2, `25` = 5-2, `26` = 5-3, `29` = 5-6. Chạy trực tiếp scene để không mang lựa chọn màn từ menu sang.
3. Vẽ đúng dấu trên mặt: đầu mang dấu cũ rơi xuống; zombie còn HP hiện dấu tiếp theo. Tiếp tục tới đòn kết liễu để thấy thân không ngã.

Menu **Tools → PvZ Symbols → 6. Bind New Zombies To Gameplay** tái tạo 11 bộ tham chiếu và gán vào dữ liệu zombie; không sửa các đợt hay scene. Menu **7. Check 30 Stages And Falling Heads** chạy kiểm tra tích hợp, mở Gameplay và vào Play Mode; nên chạy trên bản sao project vì menu này đổi scene đang mở.

Sau cập nhật UX #18 từ `main`, map 3/4 dùng `map3_pool_day.jpg` và `map4_pool_night.jpg`. Ảnh hồ gốc chia 6 hàng nên một làn nước còn lệch mép hồ khoảng 0.21 đơn vị; chi tiết nằm trong [ghi chú asset](level-placeholders.md). Gói zombie không bổ sung nền sông riêng. Một số cây mới vẫn dùng ảnh thay thế, ví dụ Dưa hấu dùng hình/đạn Đậu lửa.

## Kết quả kiểm tra

Lượt xác minh trong Unity 6000.5.8f1 trên bản sao project:

- Nạp đủ 30 màn trong Gameplay; sinh từng loại trong các đợt qua `WaveSpawner`, trên làn hợp lệ theo địa hình; đủ 11 loại mới.
- Kiểm tra 20 trạng thái mới, 165 trường hợp ký hiệu (11 loại × 15 ID) và 72 trường hợp sát thương cơ bản cho cả 18 loại; kiểm tra thêm lặn/nổi, sương, chuyển trạng thái và đòn vòng cầu kết liễu.
- Bộ kiểm tra zombie đặc biệt, boss/sương và đạn vòng cầu từ `main` đều đạt.
- Kiểm tra lại `WaveGate` và chọn âm thanh sau khi đồng bộ UX #18 từ `main`.
- [Báo cáo Play Mode](evidence/zombie-gameplay-integration/integration-check.json), [đối chiếu file](evidence/zombie-gameplay-integration/source-audit.json).

Ảnh thực tế từ Play Mode: [trước khi trúng](evidence/zombie-gameplay-integration/heads-before-hit.png), [sau sát thương và đổi dấu](evidence/zombie-gameplay-integration/heads-after-damage.png), [sau đòn kết liễu](evidence/zombie-gameplay-integration/heads-after-kill.png).

Đội hình minh họa từng map: [1](evidence/zombie-gameplay-integration/map-1-zombies.png), [2](evidence/zombie-gameplay-integration/map-2-zombies.png), [3](evidence/zombie-gameplay-integration/map-3-zombies.png), [4](evidence/zombie-gameplay-integration/map-4-zombies.png), [5](evidence/zombie-gameplay-integration/map-5-zombies.png). Đây là fixture đặt các loại của map trên sân để xem hình, HUD được ẩn khi chụp; không phải đội hình tự sinh cùng lúc ở màn đầu map.

Lượt kiểm tra cấp ID ký hiệu trực tiếp để xác minh gameplay/hiển thị, không chạy suy luận AI hoặc kiểm tra thiết bị Android. Chưa phải chơi hoàn tất từng đợt của 30 màn.
