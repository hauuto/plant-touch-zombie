# AG-18 Visual Evidence Screenshots

Ảnh chụp thực tế từ Play Mode (`JPG`, mọi ảnh `<= 400 KB`) chia theo 3 nhánh độc lập cắt từ `origin/main` (`1cc25b3d954570a09270a234a30b668e9d8368b4`):

- **Nhánh 1 (`fix/real-play-fog-and-targeting`)**:
  - `fog_4-4_t{6s,25s}_{16x9,20x9,22x10}_{on,off}.jpg` — Sương gameplay 4-4 trong lượt chơi thật (`Time.timeScale = 1`) qua 4 tỉ lệ (16:9, 20:9, 2200×1000, 4:3): vùng phải `+79.27..+80.61` (`>= 25`), vùng trái `+0.65..+0.91` (`< 3`).
  - `fog_4-2_t{6s,25s}_{16x9,20x9,22x10}_{on,off}.jpg` — Sương trang trí 4-2 trong lượt chơi thật: vùng phải `+21.71..+22.39` (trong khoảng `12..25`), ký hiệu zombie nằm trên sương đọc rõ 100%.
  - `fog_4-4_targeting_hidden_blocked.jpg` — Chứng minh zombie ẩn ký hiệu trong sương (`x=3.88`, `visible=False`) không bị bắn trúng khi vẽ đúng ký hiệu (`hp 2->2, pending 0->0, mistakes 0->1`).
- **Nhánh 2 (`fix/lane-grid-roof-wall`)**:
  - `grid_1.jpg` .. `grid_5.jpg` — Lưới ô 5 làn × 9 cột (khung vàng + chấm đỏ tại chân đặt cây) ở cả 5 map với cây đặt ở cột 0, 4, 8 và đủ 5 làn.
  - `roof_5-5_motion.jpg` — 3 zombie trên màn 5-5 ở 3 vị trí X (phải, giữa, trái) bám theo đường cong mái ngói đỏ.
  - `wall_3-2_climbing.jpg`, `wall_3-2_landed.jpg`, `wall_4-2_climbing.jpg`, `wall_4-2_landed.jpg` — Zombie leo tường hàng rào gỗ bên phải xuống sân ở Map 3-2 và Map 4-2.
- **Nhánh 3 (`fix/armor-drop`)**:
  - `ArmorDropSelfTest` (`5/5 PASS`) kiểm chứng đủ 5 loại giáp (`Conehead`, `Buckethead`, `Football`, `ScreenDoor`, `Newspaper`) và `Basic` (không rớt). *(Ghi chú: ảnh `armor_conehead_before.jpg` chụp cảnh sân 1-2 trước khi wave spawn Conehead; 2 ảnh `dropping`/`after` ghi NOT RUN do `SpawnExtraZombie` trả null trước `StartLevel`.)*
