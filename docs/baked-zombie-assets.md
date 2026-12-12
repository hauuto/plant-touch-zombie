# Bộ PNG 18 zombie đã ghép ký hiệu

Gói nguồn `PvZ_All_18_Zombies_15Symbols_PNG.zip` do người dùng cung cấp có SHA-256 `339086108ac8ad0ec666e4c525a75cfc9ca64682f50319cb64de4687c336fd73`. Phần lưu trữ bộ ảnh baked nằm ngoài cây import Unity:

```text
art-source/PvZBakedSymbols/
  01_Old_7/                  7 loại cũ, mỗi loại 15 hình
  Docs/
    Manifest.json            377 bản ghi ảnh zombie
    Danh_sach_anh.csv
    README_VI.txt
    Validation.json          báo cáo đi kèm ZIP
    Symbol_source_hashes.json
    Symbols_Original_224/    15 PNG ký hiệu nguồn
    Previews/                25 JPG xem trước các bộ ký hiệu
```

## Nội dung của gói nguồn

- **18 loại** = 7 loại cũ + 11 loại mới.
- **27 tổ hợp loại/trạng thái**: 25 có lộ mặt, 2 trạng thái lặn không có ký hiệu.
- **375 PNG đã ghép ký hiệu** = 25 trạng thái × 15 hình.
- **2 PNG không ký hiệu**: Ống thở lặn và Cá mập lặn.
- Lần nhập ban đầu đưa 272 ảnh vào Unity. Bộ ảnh đó đã được gỡ khỏi project, và ảnh lặn của Snorkel được chuyển sang `unity/Assets/ZombieAnimation/Special/` cùng GUID gốc.
- PNG/JPG lưu trữ, manifest, CSV và tài liệu nguồn giữ nguyên byte của gói bàn giao. `Validation.json` là báo cáo đi kèm gói, còn kết quả kiểm tra được lưu tại `docs/evidence/baked-zombie-import/`.

| Thư mục mới | Trạng thái |
|---|---|
| `08_newspaper` | `default`, `angry` |
| `09_duckytube` | `default` |
| `10_snorkel` | `surface`, `submerged` |
| `11_balloon` | `flying`, `grounded` |
| `12_screendoor` | `intact`, `damage1`, `damage2` |
| `13_parachute` | `airborne`, `landed` |
| `14_minecart` | `default` |
| `15_gargantuar_mushroom` | `default` |
| `16_shark` | `surface`, `submerged` |
| `17_gargantuar_fog` | `default` |
| `18_zomboss` | `intact`, `damage1`, `damage2` |

## Hệ hiển thị hiện tại

Game hiện lấy rig, ảnh tách lớp và prefab animation trong `unity/Assets/ZombieAnimation/`. Snorkel dùng thêm `Special/hidden_no_symbol.png` qua `Special/Snorkel.asset` khi lặn. JPG trong `art-source/PvZBakedSymbols/Docs/Previews/` cho phép xem lại các tổ hợp ký hiệu của gói cũ.

Các ảnh baked trong gói được lập danh mục theo **loại + trạng thái + ID ký hiệu**. Tên ảnh dùng số 01–15, còn `symbol_id` trong manifest là 0–14. Ký hiệu và cấp mở khóa đã được đối chiếu với `shared/symbols.json`.

Hồ sơ [tích hợp gameplay và đầu rơi](zombie-gameplay-integration.md) ghi lại vị trí từng loại, cách thử và kết quả của lần tích hợp ban đầu.

## Đối chiếu bản lưu

`tools/import_baked_zombie_assets.py` là công cụ lưu trữ để đối chiếu gói ZIP và tái tạo lần nhập cũ. Trên bản sao project đã phục dựng lần nhập, chế độ `--check` đối chiếu các asset và ghi báo cáo vào `.utmp/baked-zombies/`:

```powershell
.\.venv\Scripts\python.exe .\tools\import_baked_zombie_assets.py 'C:\duong-dan\PvZ_All_18_Zombies_15Symbols_PNG.zip' --check
```

Chế độ nhập từng ghi vào `Assets/PvZBakedSymbols` và thuộc quy trình phục dựng bản cũ. Công cụ đối chiếu đường dẫn, CRC, SHA-256, nhóm trạng thái, alpha, ID ký hiệu và xung đột GUID.

Kiểm tra Unity cũ **Tools → PvZ Symbols → 5. Validate Baked 18 Zombie Assets** yêu cầu thư mục baked đã bị gỡ. Xem [kế hoạch kiểm thử](test-plan.md) để biết tình trạng các kiểm tra phụ thuộc bộ ảnh cũ.

[Báo cáo nhập file](evidence/baked-zombie-import/import-audit.json) và [kiểm tra Unity](evidence/baked-zombie-import/unity-import.json). Các báo cáo nhập ban đầu giữ đường dẫn trong gói nguồn để đối chiếu. Lượt kiểm tra dùng bản sao project để không làm gián đoạn Editor đang mở; không phải xác minh toàn bộ gameplay hoặc Android.
