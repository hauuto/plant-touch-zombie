# plant-touch-zombie: thiết kế gameplay 5 map, 30 màn

Cập nhật 11/12/2026. Repo: https://github.com/hauuto/plant-touch-zombie
Tài liệu này **thay thế toàn bộ** bản thiết kế 5 màn trước đó. Mọi mục ghi "Chốt" là quyết định của Hậu.

## 0. Nguồn và trạng thái

Tài liệu được viết sau khi clone và đọc `main`. Các số liệu về tốc độ, máu, khoảng cách lấy từ code thật, không lấy từ bản thiết kế cũ.

| Mục | Bản thiết kế cũ | Repo thật (`main`) |
|---|---|---|
| Số màn | 5 | 6 (`Level_01..06`) |
| Máu zombie | 1 đến 10 | Nhỏ xíu 1, Thường 2, Cà tưng 2, Nón cam 3, Nón sắt 5, Bầu dục 6, Guarantula 16 |
| Tốc độ | x1.0 = 20 s mỗi làn | Đã hạ 0.3 toàn bộ: nền `8.7 / 17.2 ≈ 0.506` đơn vị/giây |
| Hệ trồng cây | Không bàn | Có mã (`SunManager`, `PlantingController`, `SupportPlant`) nhưng `enablePlanting` **mặc định tắt** |
| Boss | Quăng Imp dưới 5 máu | Thêm pha đập (`smashPhases`), quăng Imp ở ngưỡng 8 máu |

**Chốt: không dùng hệ mặt trời và trồng cây phụ.** Tay người chơi đã bận vẽ ký hiệu; thêm một hệ điều khiển cạnh tranh trên cùng ngón tay là quá tải. Mã liên quan để nguyên, giữ cờ `enablePlanting = false`.

### Cải chính quan trọng về cơ chế

`symbolChainLength` **không làm tăng số nét phải vẽ**. Trong `ZombieController`, chuỗi bị kẹp về `min(symbolChainLength, CurrentHp)`, và mỗi nét đúng vừa trừ máu vừa pop một ký hiệu. Chuỗi chỉ là phần **xem trước** các ký hiệu sắp tới.

Số nét để hạ một zombie là `ceil(máu / sát thương cây)`.

Vì vậy đòn xoay độ khó chỉ gồm: máu zombie, tốc độ zombie, mật độ đợt, sát thương cây, số mục tiêu mỗi nét, và thời gian vẽ của ký hiệu.

---

## 1. Cơ chế chung

| Mục | Nội dung |
|---|---|
| Thể loại | Game 2D Android, phối hợp Magic Touch và Plants vs. Zombies |
| Cấu trúc | 5 map, mỗi map 6 màn. Màn 6 của mỗi map là boss |
| Sân chơi | 5 làn ở mọi map, zombie đi từ phải sang trái |
| Thua | Khi zombie vượt hàng cây chính (`plantX`) hoặc ăn hết máu cây chính, trận đấu ngừng nhận lệnh và đạn chưa chạm không gây sát thương. Camera theo zombie vào nhà qua cửa trước, cửa hồ hoặc khuất sau ống khói ở màn mái nhà. Bảng thua hiện sau chuyển cảnh. [Video trong Unity](evidence/house-entry/entry.mp4) |
| Ký hiệu | Mỗi zombie hiện một ký hiệu trên mặt. Vẽ đúng thì cây bắn, zombie mất máu và hiện ký hiệu kế tiếp. Hết máu thì chết |
| Input | Vẽ bằng ngón tay trực tiếp trên màn hình |
| Vẽ sai | Cây bị choáng 0.6 s (`misfireStunSeconds`), combo về 0 |
| Vẽ đúng nhưng không có cây trúng được mục tiêu | Không bắn, hiện thông báo, **không choáng** |
| Mốc khoảng cách | spawn → cây 8.0 đơn vị; spawn → vạch thua 8.7 đơn vị |

---

## 2. Năm map và luật nền

| Map | Tên | Luật nền |
|---|---|---|
| 1 | Vườn ngày | Không có luật đặc biệt. Cây bắn chéo tới mọi làn. Map dạy cơ chế |
| 2 | Vườn đêm | **Nấm lùn: cây theo làn, chuyển làn bằng số.** Không dùng zombie máu cao |
| 3 | Sông | Hai làn giữa là nước. **Hai cây chính cùng lúc, hai loại đạn.** Có zombie lặn và zombie bay |
| 4 | Sông tối | Kết hợp map 2 và map 3: hai nấm trên bè, theo làn, hai loại đạn, có làn nước. Sương mù bật ở màn 4-4 và 4-6 |
| 5 | Nóc nhà | Giữ 5 làn. Hai làn ngoài cùng là mái dốc: zombie ở đó đi nhanh x1.3. Có zombie nhảy dù rơi vào giữa sân |

---

## 3. Cơ chế nấm lùn (map 2, 4, và màn 5-4)

### Luật cơ bản (Chốt)

| Mục | Luật |
|---|---|
| Vị trí | Nấm đứng ở cột sát mép trái, chỉ đổi làn, không đi ngang |
| Bắn | Chỉ trúng zombie **cùng làn** |
| Lệnh chuyển làn | Vẽ số 1–5 ứng với làn 1–5, đánh số từ trên xuống |
| Cây nào di chuyển | Cây có `|làn hiện tại − số|` nhỏ nhất |
| Hoà (hai cây cách đều) | **Cây ở làn nhỏ hơn (phía trên) di chuyển** |
| Làn đích đã có nấm kia | **Hai cây đổi chỗ** |
| Thời gian di chuyển | **Trượt 0.35 s mỗi làn.** Trong lúc trượt không bắn được. Khi đổi chỗ, tính theo khoảng cách xa nhất và **cả hai cây đều không bắn** |
| Hai nấm cùng một làn | Không cho |
| Vẽ số mà mô hình không nhận ra | Choáng 0.6 s như vẽ sai |
| Combo | Lệnh chuyển làn không tính vào chuỗi combo |

### Giải quyết xung đột số 1 và ký hiệu `I`

Hai nét này giống nhau tới mức không nên bắt mô hình phân biệt. Cách giải bằng ngữ cảnh:

- Gộp "số 1" và "ký hiệu I" thành **một class duy nhất**, nghĩa do màn quyết định.
- Màn **có nấm**: nét dọc = lệnh về làn 1, và `I` bị loại khỏi pool ký hiệu của zombie (`excludedSymbols`).
- Màn **không có nấm**: nét dọc = ký hiệu `I`.

Các cặp cần đo trước khi chốt: `3` với `E`, `5` với `sấm`, `4` với `tam giác`, `2` với `gợn sóng`. Cặp nào lẫn quá 10% thì loại ký hiệu tương ứng khỏi pool của màn có nấm, đúng cách đã làm với `I`.

---

## 4. Cơ chế hai loại đạn (map 3 và 4)

| Loại đạn | Tốc độ | Trúng được | Không trúng được |
|---|---|---|---|
| Đạn thẳng | Tức thì | Zombie trên làn đất, zombie **bay** | Zombie đang ở **làn nước** |
| Đạn vòng cầu | 0.7–1.2 s bay | Zombie trên **mọi địa hình**, kể cả nước | Zombie **bay** |

Luật chọn cây: khi vẽ đúng ký hiệu, engine tìm cây **có thể** trúng mục tiêu. Nếu cả hai cây trúng được thì **cây đạn thẳng bắn** (nhanh hơn). Nếu không cây nào trúng được thì không bắn, không choáng.

**Chốt: đạn vòng cầu triệt tiêu ký hiệu ngay lúc bắn, không đợi đạn chạm.** Tức là trừ máu và đổi ký hiệu tại thời điểm cây bắn. Nếu đợi đạn chạm thì trong 1.2 s bay, zombie vẫn giữ ký hiệu cũ và người chơi sẽ vẽ lại đúng ký hiệu đó, làm phí nét. Việc này nằm trong `HandleProjectileImpact` của `GameManager`.

Riêng map 4, nấm thẳng chỉ trúng zombie ở làn nước **nếu chính nó cũng đang ở làn nước đó** (ngang mặt nước, nhờ bè). Đây là lý do lệnh chuyển làn ở map 4 trở thành việc buộc phải làm chứ không phải tiện tay.

---

## 5. Cây chính (9 cây)

| Cây | Đạn | Sát thương | Đa mục tiêu | Thời gian bay | Theo làn | Dùng ở map |
|---|---|---|---|---|---|---|
| Đậu thường | Thẳng | 1 | 1 | 0 | Không | 1 |
| Đậu băng | Thẳng | 1 | 1 | 0 | Không | 1, 3 |
| Đậu 3 tia | Thẳng | 1 | `maxMatchingTargets 3` | 0 | Không | 1, 3 |
| Đậu lửa | Thẳng | 2 | `extraSplashTargets 2`, `splashDamage 1` | 0 | Không | 3, 5 |
| Đậu đôi | Thẳng | 2 | 1 | 0 | Không | 3, 5 |
| Bắp cải | Vòng cầu | 1 | 1 | 0.7 s | Không | 3 |
| Dưa hấu | Vòng cầu | 2 | `extraSplashTargets 2`, `splashDamage 1` | 1.2 s | Không | 3, 5 |
| Nấm thẳng | Thẳng | **2** | 1 | 0 | **Có** | 2, 4, 5 |
| Nấm cầu | Vòng cầu | **2** | lan 1 sát thương sang 2 làn kề | 1.2 s | **Có** | 4 |

Đậu băng giữ hiệu ứng hiện có: chỉ khi nét bắn kết liễu một zombie thì làm chậm zombie gần nhất, x0.6 trong 4 giây, không cộng dồn.

Bốn cây đầu đã có trong repo. Năm cây mới, trong đó Đậu đôi, Bắp cải, Dưa hấu chỉ là tổ hợp trường đã có trong `PlantData` cộng một kiểu đường đạn mới.

---

## 6. Zombie (13 loại thường)

| Zombie | Máu | Tốc độ | Địa hình | Ghi chú |
|---|---|---|---|---|
| Nhỏ xíu | 1 | 0.9 | Đất | Đã có |
| Thường | 2 | 0.7 | Đất | Đã có |
| Cà tưng | 2 | 1.2 | Đất | Nhảy; mất gậy còn 0.7. Đã có |
| Nón cam | 3 | 0.7 | Đất | Đã có |
| Nón sắt | 5 | 0.7 | Đất | Đã có |
| Bầu dục | 6 | 0.7 | Đất | `biteDps 2`. Đã có |
| Đọc báo | 3 | 0.7 → 1.8 | Đất | Nét đúng đầu tiên phá báo, sau đó tăng tốc |
| Phao | 2 | 0.7 | **Nước** | Chỉ sinh ở làn nước |
| Ống thở | 2 | 0.4 | **Nước** | Đi bộ trên bờ. Xuống hồ lặn 3 giây, chỉ lộ ống thở và miễn sát thương. Nổi 3 giây, đổi ký hiệu mỗi lần nổi và tiếp tục tiến về nhà. |
| Bong bóng | 2 | 0.9 | **Bay** | Chỉ bị đạn thẳng. Nét đúng đầu chọc bóng, rơi xuống thành zombie đi bộ |
| Cửa chắn | 4 | 0.6 | Đất | Miễn sát thương lan và đa mục tiêu |
| Nhảy dù | 2 | — | Đất | Rơi vào một cột giữa sân, thả 1 Nhỏ xíu |
| Xe mìn | 5 | 0.5 | Đất | Khi chết thì nổ, diệt zombie trong 1 ô quanh nó |

**Ở map có nấm (2, 4, màn 5-4): mọi zombie giảm tốc 20%** (0.7 thành 0.56). Lý do ở mục 9.

Thời gian đi hết đoạn spawn → cây, theo `8.0 / (0.506 × tốc độ)`: tốc độ 0.7 là 22.6 s; 0.9 là 17.6 s; 1.2 là 13.2 s; 0.56 là 28.2 s; 0.2 là 79.1 s.

## 7. Năm boss

| Boss | Map | Máu | `smashPhases` | Đặc biệt |
|---|---|---|---|---|
| Guarantula | 1 | 16 | `[0.7]` | Quăng 3 Nhỏ xíu ở máu ≤ 8 (đã có) |
| Guarantula Nấm | 2 | **14** | `[0.75, 0.4]` | Mỗi pha đập phun bào tử: ẩn mọi ký hiệu 2.5 s |
| Cá Mập Zombie | 3 | 20 | `[0.6]` | Đi làn nước; lặn 3 s mỗi 6 s (miễn sát thương); mỗi lần nổi sinh 2 Phao |
| Guarantula Sương | 4 | **16** | `[0.8, 0.55, 0.3]` | Mỗi pha đập phủ sương kín sân 3 s |
| Dr. Zomboss | 5 | 26 (13 + 13) | `[0.5]` mỗi pha | Hết pha 1 bất động 2 s; cầu băng đóng băng 1 làn 4 s; thả Nhỏ xíu nhảy dù mỗi 8 s |

Boss map 2 và map 4 **cố tình nhỏ hơn** boss map 1, vì map có nấm mất khoảng 40% ngân sách nét cho việc di chuyển. Đây không phải nhầm số.

Ba trong năm boss dùng lại hành vi `Gargantuar` với `smashPhases` dài hơn và màu khác. Chỉ Cá Mập và Zomboss cần hành vi mới. Nếu thiếu người làm art, có thể đổi màu sprite Guarantula và ghi rõ việc tái dùng asset trong báo cáo.

### Thời gian đỡ đòn (bắt buộc sửa)

Đỡ đòn đòi 3 nét trong `smashWindupSeconds`, hiện cố định 4.5 s. Với ký hiệu level 5–6 thì 3 nét mất khoảng 5.3 s, nên **người chơi không thể đỡ được đòn nào ở map 4 và map 5**.

| Level ký hiệu | `smashWindupSeconds` |
|---|---|
| 1–2 | 4.5 s |
| 3–4 | 5.5 s |
| 5–6 | 6.5 s |
| Map có nấm | **cộng thêm 1.0 s** (phải đưa nấm về làn boss trước) |

---

## 8. Ba mươi màn

Cột **Tải** là nét cần chia nét làm được trong một màn; **Tải đợt cuối** là nhịp nét mà đợt cuối đòi chia cho nhịp tối đa. Cách tính ở mục 9.

| Màn | Cây | Lv ký hiệu | Đội hình | Con | Tải | Tải đợt cuối | Cơ chế mới của màn |
|---|---|---|---|---|---|---|---|
| 1-1 | Đậu thường | 1 | Thường 11 | 11 | 0.29 | 0.35 | Cơ chế vẽ ký hiệu |
| 1-2 | Đậu thường | 1 | Thường 8, Nón cam 3 | 11 | 0.33 | 0.60 | Zombie nhiều máu |
| 1-3 | Đậu băng | 2 | Thường 7, Nón cam 3, Cà tưng 2 | 12 | 0.39 | 0.67 | Hiệu ứng làm chậm; zombie nhảy |
| 1-4 | Đậu băng | 2 | Thường 6, Nón cam 4, Cà tưng 2, Nón sắt 1 | 13 | 0.48 | 0.82 | Zombie 5 máu |
| 1-5 | Đậu 3 tia | 2 | Thường 8, Nón cam 5, Nón sắt 2 | 15 | 0.52 | 0.71 | Bắn nhiều zombie trùng ký hiệu |
| 1-6 | Chọn 1 trong 3 | 2 | Thường 5, Nón cam 4, Nhỏ xíu 4, **BOSS** | 14 | 0.53 | 0.30 | Pha đập và quăng Imp |
| 2-1 | Nấm thẳng ×1 | 2 | Thường 8 | 8 | 0.26 | 0.19 | Luật cùng làn + chuyển làn bằng số, zombie chỉ ở 3 làn giữa |
| 2-2 | Nấm thẳng ×1 | 2 | Thường 8, Nón cam 3 | 11 | 0.45 | 0.32 | Mở đủ 5 làn |
| 2-3 | Nấm ×2 | 2 | Thường 8, Nón cam 4, Cà tưng 2 | 14 | 0.58 | 0.45 | Hai cây, luật cây gần số nhất và luật đổi chỗ |
| 2-4 | Nấm ×2 | 3 | Thường 7, Nón cam 4, Đọc báo 2 | 13 | 0.71 | 0.46 | Zombie tăng tốc sau khi mất báo |
| 2-5 | Nấm ×2 | 3 | Thường 6, Nón cam 4, Cà tưng 3, Nhỏ xíu 2 | 15 | 0.71 | 0.46 | Mật độ cao trên 5 làn |
| 2-6 | Nấm ×2 | 3 | Thường 5, Nón cam 3, Nhỏ xíu 3, **BOSS** | 12 | 0.79 | 0.22 | Bào tử ẩn ký hiệu 2.5 s |
| 3-1 | Đậu 3 tia + Dưa hấu | 3 | Thường 7, Phao 7, Nón cam 5 | 19 | 0.64 | 0.59 | Cặp cây, hai loại đạn, làn nước |
| 3-2 | Đậu băng + Dưa hấu | 4 | Thường 5, Phao 5, Nón cam 4, Ống thở 3 | 17 | 0.76 | 0.80 | Zombie lặn |
| 3-3 | Đậu lửa + Bắp cải | 4 | Nón cam 7, Phao 7, Nón sắt 5, Ống thở 4, Bầu dục 2 | 25 | 0.62 | 0.45 | Bắp cải: vòng cầu nhanh, đơn mục tiêu |
| 3-4 | Đậu đôi + Dưa hấu | 4 | Nón cam 6, Phao 6, Bong bóng 5, Nón sắt 4, Bầu dục 1 | 22 | 0.70 | 0.61 | Zombie bay: chỉ đạn thẳng trúng được |
| 3-5 | Chọn cặp | 4 | Nón cam 6, Nón sắt 6, Phao 6, Ống thở 4, Bầu dục 4 | 26 | 0.69 | 0.57 | Ba nhóm mục tiêu cùng lúc |
| 3-6 | Chọn cặp | 4 | Phao 7, Nón cam 6, Ống thở 4, Nón sắt 4, Bầu dục 2, **BOSS** | 24 | 0.68 | 0.23 | Boss lặn, sinh Phao |
| 4-1 | Nấm thẳng + Nấm cầu | 4 | Thường 7, Phao 4 | 11 | 0.39 | 0.29 | Kết hợp: theo làn + hai loại đạn + bè vào làn nước |
| 4-2 | Nấm thẳng + Nấm cầu | 5 | Thường 6, Phao 4, Cửa chắn 2 | 12 | 0.59 | 0.29 | Zombie miễn sát thương lan |
| 4-3 | Nấm thẳng + Nấm cầu | 5 | Phao 6, Thường 5, Nón cam 3 | 14 | 0.71 | 0.34 | Nhiều zombie nước: buộc đưa nấm thẳng xuống bè nước |
| 4-4 | Nấm thẳng + Nấm cầu | 5 | Thường 5, Phao 4, Nón cam 2 | 11 | 0.62 | 0.48 | **Sương mù**: ký hiệu chỉ hiện ở 60% sân bên trái |
| 4-5 | Nấm thẳng + Nấm cầu | 5 | Thường 5, Phao 5, Nhỏ xíu 4, Nón cam 3 | 17 | **0.84** | 0.42 | Zombie sinh giữa sân |
| 4-6 | Nấm thẳng + Nấm cầu | 5 | Thường 3, Phao 2, Nón cam 1, **BOSS** | 7 | 0.71 | 0.27 | 3 pha đập, mỗi pha phủ sương 3 s |
| 5-1 | Đậu đôi | 5 | Thường 8, Cà tưng 5, Nón cam 5, Nón sắt 2 | 20 | 0.63 | 0.51 | Mái dốc: zombie 2 làn ngoài đi x1.3 |
| 5-2 | Dưa hấu | 6 | Nón cam 6, Nhảy dù 5, Thường 5, Nón sắt 4 | 20 | 0.59 | 0.57 | Zombie nhảy dù |
| 5-3 | Đậu lửa | 6 | Nón cam 6, Nón sắt 5, Xe mìn 3, Bầu dục 3 | 17 | 0.70 | 0.44 | Xe mìn nổ khi chết |
| 5-4 | Nấm ×2 | 6 | Thường 5, Nón cam 3, Cà tưng 3 | 11 | 0.72 | 0.52 | Nấm quay lại trên sân có mái dốc |
| 5-5 | Chọn 1 trong 8 | 6 | Nón cam 5, Nón sắt 3, Cà tưng 3, Bầu dục 2, Xe mìn 1 | 14 | 0.72 | **0.85** | Tổng duyệt |
| 5-6 | Chọn 1 trong 8 | 6 | Nhỏ xíu 6, Nón cam 4, Nón sắt 4, Bầu dục 2, **BOSS** | 17 | 0.78 | 0.33 | Hai pha, cầu băng, Imp nhảy dù |

Màn căng nhất không phải boss mà là **4-5** và đợt cuối của **5-5**. Đó là chủ ý.

Zombie **bong bóng không xuất hiện ở map 4**: ở đó nấm thẳng đang bị buộc xuống làn nước, mà bong bóng chỉ bị đạn thẳng, nên có thể thành bế tắc.

### Ký hiệu theo map

| Map | Level ký hiệu theo màn (1 → 6) | Pool |
|---|---|---|
| 1 | 1, 1, 2, 2, 2, 2 | 4 rồi 7 |
| 2 | 2, 2, 2, 3, 3, 3 | 7 rồi 10, **trừ `I`** |
| 3 | 3, 4, 4, 4, 4, 4 | 10 rồi 13 |
| 4 | 4, 5, 5, 5, 5, 5 | 13 rồi 14, **trừ `I`** |
| 5 | 5, 6, 6, 6, 6, 6 | 14 rồi 15, màn 5-4 **trừ `I`** |

Quy tắc: màn 1 của mỗi map giữ level của map trước để giảm tải lúc đổi bối cảnh. Map 2 đi chậm hơn lộ trình vì gánh cơ chế nấm.

**`duplicateSymbolBias` ở màn 1-5 phải khoảng 0.45**, không phải 0.12–0.15 như các level hiện có. Với bias 0.15 và pool 7 ký hiệu, hệ số đa mục tiêu thực tế của đậu 3 tia chỉ khoảng 1.15, tức cây gần như vô dụng.

---

## 9. Mô hình cân bằng

Đơn vị cân bằng là **nét vẽ**, vì đó là tài nguyên duy nhất người chơi có và nó tuần tự.

### Giả định về người chơi (chưa đo, xem mục 13)

| Level ký hiệu | Thời gian một nét | Tỉ lệ nét bị sai |
|---|---|---|
| 1 | 0.85 s | 8% |
| 2 | 0.95 s | 8% |
| 3 | 1.05 s | 12% |
| 4 | 1.15 s | 12% |
| 5 | 1.30 s | 15% |
| 6 | 1.40 s | 15% |

Thời gian hiệu dụng một nét = `(T + p × 0.6) / (1 − p)`, trong đó 0.6 là `misfireStunSeconds`.

### Ngân sách một màn

| Mục | Giá trị |
|---|---|
| Khung đợt map thường | 8 đợt, delay 9, 8, 7, 6, 5, 7, 6, 5 giây; cộng 22 s đuôi; cửa sổ 75 s |
| Khung đợt map có nấm | 6 đợt, delay 8, 7, 6, 6, 5, 5 giây; cộng 20 s đuôi; cửa sổ 57 s |
| Hao hụt ở map có nấm | −30% (nét dùng cho lệnh số), rồi −15% (thời gian trượt không bắn được) |
| Hao hụt do sương mù | −12% (chờ zombie vào vùng thấy ký hiệu) |
| Nét cần của một màn | `Σ ceil(máu / sát thương) / hệ số đa mục tiêu` |

Hệ số đa mục tiêu dùng khi tính: đậu thường, đậu băng, đậu đôi, bắp cải, nấm thẳng là 1.00; đậu 3 tia 1.15; dưa hấu 1.35; đậu lửa 1.50; cặp hai nấm ở map 4 là 1.15.

Dải tải mục tiêu: 0.25–0.40 màn dạy, 0.45–0.65 giữa game, 0.65–0.85 cuối game. Trên 0.90 là không thắng được.

### Những gì mô hình chỉ ra và bắt buộc phải sửa

| # | Thay đổi | Số liệu |
|---|---|---|
| 1 | **Nấm sát thương 2**, không phải 1 | Với sát thương 1, map 2 có tải 1.02 và map 4 có tải 1.37, tức bất khả thi |
| 2 | **Map có nấm: zombie giảm tốc 20%** | Không giảm thì tải đợt cuối ở 2-5, 4-3, 4-4, 5-4 vượt 1.0 |
| 3 | **Map 2 không dùng Nón sắt, Bầu dục, Cửa chắn** | Zombie 5–6 máu trong map theo làn đẩy tải lên trên 0.9 dù chỉ 4 con trên sân |
| 4 | **`smashWindupSeconds` giãn theo level, cộng 1 s ở map nấm** | Màn 4-6 cần 5.9 s nhưng hiện cố định 4.5 s |
| 5 | **Máu boss 16, 14, 20, 16, 26** | Boss ở map theo làn phải nhỏ hơn boss map thường |
| 6 | **Không tăng `misfireStunSeconds`** ở bất kỳ màn nào | Nhân đôi choáng làm tải tăng khoảng 12%, map 4 đã là map chật nhất |
| 7 | **`duplicateSymbolBias` màn 1-5 lên 0.45** | Hệ số đa mục tiêu thực tế của đậu 3 tia chỉ 1.15 với bias hiện tại |

Ghi nhận thêm: **đậu lửa mạnh hơn hẳn các cây còn lại** (khoảng 3 máu mỗi nét). Đó là lý do map 3 cần 22–26 zombie mỗi màn mới đạt tải mong muốn. Nếu muốn giảm số lượng zombie thì phải hạ `splashDamage` hoặc chỉ cho đậu lửa ở một màn mỗi map.

---

## 10. Trường dữ liệu mới

| Nơi | Trường | Giá trị |
|---|---|---|
| `PlantData` | `projectileStyle` | `Straight` hoặc `Lob` |
| `PlantData` | `projectileFlightTime` | 0 đạn thẳng; 0.7 bắp cải; 1.2 dưa hấu và nấm cầu |
| `PlantData` | `laneBound` | true cho hai loại nấm |
| `PlantData` | `adjacentLaneSplash` | 0, hoặc 1 cho nấm cầu |
| `PlantData` | `canHitFlying`, `canHitWaterLane` | Suy ra từ `projectileStyle`, để read-only để tránh cấu hình lệch |
| `LevelData` | `mapIndex` 1–5, `stageIndex` 1–6 | Thay cho `levelNumber` |
| `LevelData` | `symbolLevel` 1–6 | **Tách khỏi số màn.** Hiện `SymbolDatabase.GetPoolForLevel` nhận thẳng `levelNumber`, nên màn 7 trở đi sẽ tự lấy hết 15 ký hiệu |
| `LevelData` | `laneTerrain` | Mảng 5 phần tử: `Land`, `Water`, `RoofSlope`. Một trường này giải quyết cả map sông và map nóc nhà |
| `LevelData` | `heroPlants` | Danh sách cây chính của màn (1 hoặc 2 cây) |
| `LevelData` | `playerPicksPlants` | true ở các màn cho chọn |
| `LevelData` | `fogEnabled` | true ở màn 4-4 và 4-6 |
| `LevelData` | `excludedSymbols` | Loại `I` ở màn có nấm |
| `LevelData` | `mapTheme` | Nền theo map, thay cho `isNight` kiểu bool và hai sprite day/night |
| `ZombieData` | `movementTerrain` | `Land`, `Water`, `Flying`. Quyết định đạn nào trúng được |
| `ZombieData` | `submergeCycle` | Chu kỳ lặn của Ống thở và boss Cá Mập |

Ngoài ra `SupportPlantCatalog.ForLevel(levelNumber)` hiện mở gói hạt theo số màn; vì bỏ hệ trồng cây nên không dùng, nhưng không được để nó suy từ `levelNumber` nếu sau này bật lại.

---

## 11. Thứ tự triển khai code

| # | Việc | Ghi chú |
|---|---|---|
| 1 | Nhiều cây chính cùng lúc, cộng luật engine chọn cây bắn | Chạm `GameManager.OnSymbolRecognized` và `PlantController`. Là nền cho map 3 và 4 |
| 2 | Cây theo làn: lệnh số, trượt, đổi chỗ | Dùng lại ở map 2, 4, 5 |
| 3 | Đường đạn vòng cầu, **triệt tiêu ký hiệu ngay lúc bắn** | `Projectile.cs` hiện chỉ có đạn thẳng |
| 4 | Bảng địa hình làn và luật trúng theo địa hình | Dùng cho nước, bay, mái dốc |
| 5 | Lặn: ẩn ký hiệu và miễn sát thương theo chu kỳ | Ống thở và boss 3 |
| 6 | Sương mù: lớp che và luật hiển thị ký hiệu theo vị trí x | Chỉ 2 màn nhưng vẫn phải làm đủ |
| 7 | Zombie sinh giữa sân (bia mộ, nhảy dù) | `WaveSpawner` hiện chỉ sinh ở `spawnX` |

Mục 1 và 2 là nền của mọi thứ sau, nên làm trước.

---

## 12. Backend: tách map và stage (Chốt)

| Chỗ | Hiện tại | Thành |
|---|---|---|
| `backend/main.py:13` | `MAX_LEVEL = 6` | `MAX_MAP = 5`, `MAX_STAGE = 6` |
| `Score`, `RunCreate` | `level: int ge=1 le=6` | `map: int ge=1 le=5`, `stage: int ge=1 le=6` |
| Bảng `scores` | `PRIMARY KEY (player_id, level)` | hai cột `map`, `stage`; `PRIMARY KEY (player_id, map, stage)` |
| Bảng `runs` | cột `level` kèm CHECK | hai cột `map`, `stage` |
| `upsert_best_score` | `(player_id, level, score, stars)` | thêm `stage`, sửa `ON CONFLICT` |
| `GET /progress`, `GET /scores` | `ORDER BY level` | `ORDER BY map, stage` |
| `backend/test_main.py` | 26 chỗ có chữ `level` | sửa theo |
| `ApiClient.cs` | `GetLocalUnlockedLevel`, `ptz_best_score_{level}`, `MaxLevel` | khoá PlayerPrefs theo `map_stage`; mở màn theo từng map |

DB SQLite hiện tại sẽ không tương thích. Vì đang là dữ liệu phát triển, giữ bảng players, migrate scores/runs vì xoá bảng players sẽ làm máy cũ gặp 404 mãi.

---

## 13. Việc phải đo trước khi tạo 30 level asset

Toàn bộ bảng mục 8 treo trên hai số đang là **giả định**: thời gian vẽ một nét và tỉ lệ nét bị nhận sai trên điện thoại thật.

Repo đã có đủ công cụ, không cần viết thêm: `GameplayTrace` ghi từng lượt cast, và `RunCreate` đã có `duration_s`, `strokes_total`, `strokes_correct`, `mistakes`.

1. Cho 2–3 người chơi màn 1-1 và một màn ký hiệu level 5–6, mỗi màn 3 lượt.
2. Thời gian một nét = `duration_s / strokes_total`. Tỉ lệ sai = `1 − strokes_correct / strokes_total`.
3. So với giả định ở mục 9.

Độ nhạy: tải tỉ lệ gần như tuyến tính với thời gian một nét. **Nếu thời gian thực tế cao hơn giả định 20%, khoảng 8 màn sẽ vượt 0.85** và phải giảm số lượng zombie. Vì vậy nên làm màn 1-1 và 1-5 trước, đo, rồi mới chốt 30 đội hình.

Cần đo thêm: **FPS với 26 zombie trên sân** (đội hình map 3). Bản APK thử trước đây chỉ khoảng 30 FPS với sân ít zombie hơn. Nếu không đạt thì map 3 phải đổi hướng: ít con hơn nhưng máu cao hơn.

---

## 14. Nhận dạng ký hiệu

Repo đang dùng DINOv2-small (và một biến thể ViT-B/16) làm backbone trích đặc trưng, cộng logistic regression, xuất ONNX chạy trên điện thoại qua Sentis.

Kết quả hiện có trong `ml/best_dinov2s_lr/lopo_summary.json`: đánh giá leave-one-person-out trên 4 người, accuracy trung bình **98.8%**; với ngưỡng từ chối thì coverage 95.7% và độ chính xác trên mẫu được nhận 99.75%. Ma trận nhầm lẫn cho thấy khoảng 28 mẫu mỗi class cộng dồn qua 4 fold, tức khoảng 7 mẫu mỗi người mỗi class, với `aug_copies = 5`.

Việc cần làm cho cơ chế nấm:

| Việc | Khối lượng |
|---|---|
| Thêm 4 class số (2, 3, 4, 5) | Khoảng 7 mẫu × 4 người × 4 class = **112 nét vẽ mới** |
| Số 1 | Không cần class mới, dùng lại class `I` |
| Huấn luyện lại | 19 class thay vì 15, cùng pipeline |
| Hiệu chỉnh lại ngưỡng từ chối | `temperature`, `prob_thr`, `dist_thr` trong `reject.py` phải tính lại, không dùng lại giá trị cũ |
| Bắt buộc cho báo cáo | Ma trận nhầm lẫn 19×19, nêu rõ các cặp số với chữ |

Yêu cầu bắt buộc giữ nguyên: tiền xử lý nét vẽ khi train và khi chạy trong game phải dùng cùng một quy trình (chuẩn hoá bounding box, render ảnh nhị phân).

Giới hạn phải ghi trong báo cáo: dataset do chính nhóm vẽ nên chưa chứng minh được tổng quát hoá sang người chơi khác. Nên nhờ vài người ngoài nhóm vẽ mỗi ký hiệu một ít mẫu để làm tập test riêng.

`shared/symbols.json` vẫn là nguồn duy nhất về ký hiệu. Thứ tự mảng là thứ tự class index của mô hình, **không được xáo**: dash, I, circle, wave, V, L, heart, triangle, N, lightning, M, square, E, star, hexagon. Bốn class số mới phải thêm vào **cuối mảng**.

---

## 15. Đối chiếu rubric và phân công

| Tiêu chí (20 điểm mỗi tiêu chí) | Cách đạt |
|---|---|
| Unity 2D hoặc 3D | Unity 2D, 6000.5.8f1, target Android |
| AR hoặc deep learning | CNN/ViT nhận dạng 19 class nét vẽ, tự fine-tune, chạy trên điện thoại qua ONNX |
| Mobile deployment | APK Android, `com.hauuto.planttouchzombie` |
| Cloud integration | Backend FastAPI + SQLite trên Azure, lưu hồ sơ, điểm, tiến độ theo map và stage |
| Docker | Docker Compose trên Azure VM, Caddy làm HTTPS |

| Người | Việc |
|---|---|
| Hậu | Hạ tầng, repo, rồi gameplay |
| Khôi | Dataset và mô hình, gồm 4 class số mới |
| Vỹ | Thiết kế màn (30 level asset theo bảng mục 8) và asset |

Asset lấy từ https://github.com/FregD156/PvZ_Assets, giảng viên cho phép dùng, ghi nguồn trong `docs/licenses.md`.

---

## 16. Chưa chốt

| # | Việc | Ảnh hưởng |
|---|---|---|
| 1 | Tốc độ trượt 0.35 s mỗi làn và mật độ đợt: chỉ chốt được sau khi có bản chạy trên điện thoại | Toàn bộ bảng mục 8 |
| 2 | Luật hoà của lệnh số khi hai nấm **khác loại** ở map 4: giữ luật vị trí, hay thêm cách gọi đích danh | Trải nghiệm map 4. Đề xuất: giữ luật vị trí ở bản đầu |
| 3 | Các cặp ký hiệu lẫn với số (`3`/`E`, `5`/`sấm`, `4`/`tam giác`, `2`/`gợn sóng`) | Pool ký hiệu của màn có nấm |
| 4 | FPS với 26 zombie | Đội hình map 3 |

## 17. Giới hạn của mô hình cân bằng (để ghi báo cáo)

Mô hình **không** tính: zombie bị cây chặn và dừng lại để ăn (làm game dễ hơn mô hình); chi phí định tuyến nấm chỉ là hệ số ước lượng 30% và 15%, chưa đo; việc người chơi chọn sai mục tiêu ở map 3 khi đọc sai địa hình; thời gian học của người chơi.

Đây là mô hình ngân sách để loại các màn bất khả thi và dựng đường cong độ khó, không phải bản thay thế cho chơi thử.

## Cập nhật CD-01 — hồ bơi 6 làn

Map 3 và 4 có 6 làn: hai làn cỏ, hai làn nước, hai làn cỏ. Thay đổi này thay cho mô tả "5 làn ở mọi map" phía trên. Map 1, 2 và 5 giữ 5 làn. Số lượng zombie mỗi màn không đổi.
