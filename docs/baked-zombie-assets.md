# Bộ PNG 18 zombie đã ghép ký hiệu

Nhập từ `PvZ_All_18_Zombies_15Symbols_PNG.zip` do người dùng cung cấp, SHA-256 `339086108ac8ad0ec666e4c525a75cfc9ca64682f50319cb64de4687c336fd73`. Các ảnh gameplay và phần lưu trữ nguồn nằm ở hai vị trí:

```text
unity/Assets/PvZBakedSymbols/
  02_New_11/                 11 loại mới và các trạng thái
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

## Nội dung đã nhập

- **18 loại** = 7 loại cũ + 11 loại mới.
- **27 tổ hợp loại/trạng thái**: 25 có lộ mặt, 2 trạng thái lặn không có ký hiệu.
- **375 PNG đã ghép ký hiệu** = 25 trạng thái × 15 hình.
- **2 PNG không ký hiệu**: Ống thở lặn và Cá mập lặn.
- 272 ảnh dùng trong Unity giữ GUID, pivot, PPU và alpha gốc, với Android override 512 px. Hai thư mục nguồn đã ra ngoài cây import của Unity và không cần metadata.
- Giữ nguyên byte mọi PNG/JPG, manifest, CSV và tài liệu trong ZIP. `Validation.json` gốc là nguồn bàn giao; kết quả kiểm tra tại repo nằm riêng trong `docs/evidence/baked-zombie-import/`.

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

## Xem trong Unity

Mở project `unity` bằng Unity **6000.5.8f1**, chờ import. Trong tab Project, mở `Assets/PvZBakedSymbols/02_New_11/`, chọn loại rồi chọn trạng thái. Mỗi trạng thái lộ mặt có file `01_gach.png` đến `15_hexagon.png`. Hai trạng thái lặn có `hidden_no_symbol.png`. JPG trong `art-source/PvZBakedSymbols/Docs/Previews/` cho phép xem đủ 15 hình cùng lúc.

Đây là **ảnh hoàn chỉnh đã có ký hiệu trên mặt**. Khi dùng để hiển thị, chọn PNG theo bộ ba **loại + trạng thái + ID ký hiệu**, không chồng thêm lớp `ZombieSymbol`/`FaceInk` của bộ tách lớp lên hình. Số trong tên file là 01–15, còn `symbol_id` trong manifest/game là 0–14. Ký hiệu/cấp mở khóa đã đối chiếu với `shared/symbols.json`.

Sau bước nhập, nhánh `vyx` đã merge `main` và nối 11 loại mới vào bộ 5 map / 30 màn. `ZombieData.bakedVisuals` trỏ đến bộ ảnh sinh trong `Assets/Generated/BakedZombieVisuals`; `BakedZombieView` chọn đúng loại, trạng thái và ID. 7 loại cũ vẫn dùng prefab tách lớp và các chỉnh sửa vùng mặt trước đó. Xem [tích hợp gameplay và đầu rơi](zombie-gameplay-integration.md) để biết vị trí từng loại, cách thử và kết quả kiểm tra.

## Kiểm tra và tái tạo

Kiểm tra file đã nhập với ZIP, không ghi đè asset hiện có:

```powershell
.\.venv\Scripts\python.exe .\tools\import_baked_zombie_assets.py 'C:\duong-dan\PvZ_All_18_Zombies_15Symbols_PNG.zip' --check
```

Trên checkout chưa có `Assets/PvZBakedSymbols`, bỏ `--check` để nhập. Công cụ dừng nếu thư mục đích đã tồn tại; không ghi đè asset người dùng đã chỉnh. Kiểm tra đường dẫn, CRC, SHA-256, nhóm trạng thái, alpha, ID/cấp ký hiệu và xung đột GUID trước khi đưa staging hoàn chỉnh vào Assets.

Menu Unity **Tools → PvZ Symbols → 5. Validate Baked 18 Zombie Assets** kiểm tra AssetDatabase nhận đủ 272 sprite, 11 loại, 20 trạng thái, với pivot, PPU, kích thước nguồn và alpha đúng manifest. Công cụ cũng đếm 15 PNG ký hiệu và 25 ảnh xem trước trong thư mục lưu nguồn. Menu không mở/lưu scene hoặc gán prefab vào màn.

[Báo cáo nhập file](evidence/baked-zombie-import/import-audit.json) và [kiểm tra Unity](evidence/baked-zombie-import/unity-import.json). Các báo cáo nhập ban đầu giữ đường dẫn trong gói nguồn để đối chiếu. Lượt kiểm tra dùng bản sao project để không làm gián đoạn Editor đang mở; không phải xác minh toàn bộ gameplay hoặc Android.

Bộ asset, công cụ tái tạo và phần tích hợp gameplay nằm trên nhánh `vyx`. Lịch sử merge giữ các cập nhật của `main`; các báo cáo trong `docs/evidence/` ghi phạm vi và thời điểm kiểm tra.
