# Bộ zombie có ký hiệu trên mặt

Gói `PvZSymbols_Unity_6000_5_8f1.zip` được nhập vào `unity/Assets/PvZSymbolZombies/` trên nhánh `vyx`. Đây là bước kiểm tra demo riêng trước khi nối vào trận đấu.

Tài liệu này giữ kết quả bước nhập/demo ban đầu. Gameplay đã được nối tiếp trong [hướng dẫn zombie mặt ký hiệu](pvz-symbols-gameplay.md); phần AI thật và cách xuất ONNX nằm ở [hướng dẫn nhận dạng](ai-recognition.md).

## Mở demo

1. Mở thư mục `unity` bằng Unity **6000.5.8f1**.
2. Chọn **Tools → PvZ Symbols → 0. Prepare for Unity 6000.5.8f1** khi cần dựng lại prefab/material theo Editor. Lệnh sẽ hỏi lưu scene đang sửa trước khi mở demo riêng. Setup ghi lại prefab và thư viện của gói, nên sao chép prefab đã tùy biến sang thư mục riêng trước khi chạy lại.
3. Scene do Prepare tạo nằm ở `Assets/PvZSymbolZombies/Generated/SymbolsDemo.unity`; nếu tên này đã tồn tại, Unity tạo tên mới có hậu tố số. Gói cũng giữ scene mẫu gốc ở `Generated/Scenes/SymbolsDemo.unity`.
4. Nhấn Play. Dùng **Next / Previous** để xem 15 ký hiệu, **Random for each zombie** để chọn riêng từng con, **Move left and sway** để kiểm tra ký hiệu đi theo thân.
5. Trong Game View, kiểm tra Landscape **1920×1080 (16:9)** và **2400×1080 (20:9)**. Quan sát đặc biệt ký hiệu trên zombie Nón cam, Bầu dục và Imp trên lưng Gargantuar vì vùng mặt nhỏ hơn.

## Kiểm tra bằng Editor

Menu **Tools → PvZ Symbols → 3. Validate Kit** kiểm tra liên kết của 7 prefab, 15 ký hiệu và 8 vị trí mặt.

Menu bổ sung **Tools → PvZ Symbols → 4. Check Demo in Play Mode** mở demo riêng, vào Play Mode, đổi đủ 15 ký hiệu trên cả 7 zombie, kiểm tra cả 8 vị trí mặt và cho 7 zombie di chuyển. Kết quả JSON và ảnh camera render bằng GPU được lưu tại `.utmp/pvz-symbols/` ở gốc repository (được Git bỏ qua). Ảnh camera không bao gồm bảng điều khiển OnGUI của demo.

Có thể chạy kiểm tra tự động trong PowerShell tại gốc repository, khi Unity chưa mở project này:

```powershell
$unityExe = 'C:\Program Files\Unity\Hub\Editor\6000.5.8f1\Editor\Unity.exe'
$unityProject = Join-Path (Get-Location) 'unity'
$checkDir = Join-Path (Get-Location) '.utmp\pvz-symbols'
New-Item -ItemType Directory -Path $checkDir -Force | Out-Null

# Chuẩn bị prefab/material và scene bằng Editor thật.
Start-Process -FilePath $unityExe -WindowStyle Hidden -Wait -ArgumentList @(
  '-batchmode', '-quit', '-projectPath', ('"' + $unityProject + '"'),
  '-executeMethod', 'PvZSymbolZombiesEditor.Unity600058Setup.Prepare',
  '-logFile', ('"' + (Join-Path $checkDir 'unity-prepare.log') + '"')
)

# Không thêm -quit: bước này tự thoát sau khi hoàn thành Play Mode.
Start-Process -FilePath $unityExe -WindowStyle Hidden -Wait -ArgumentList @(
  '-batchmode', '-projectPath', ('"' + $unityProject + '"'),
  '-executeMethod', 'PvZSymbolZombiesEditor.PvZSymbolDemoCheck.Run',
  '-logFile', ('"' + (Join-Path $checkDir 'unity-demo-check.log') + '"')
)
```

`-Wait` bảo đảm bước Prepare đóng trước khi chạy bước sau. Không dùng `-nographics`, vì bước kiểm tra cần render shader bằng GPU.

## Kết quả kiểm tra ngày 11/12/2026

- Unity **6000.5.8f1** đã biên dịch và thực hiện Prepare thành công; dựng/ghi lại 12 asset native của gói.
- Play Mode trên **Windows Editor, RTX 3050 Laptop, Direct3D 12** đạt: **105 lần gán ký hiệu** (7×15), **120 lượt gán mặt** (8×15), **7/7 zombie di chuyển**. Không ghi nhận lỗi runtime trong lượt kiểm tra đạt.
- Đã render 15 bộ ảnh ký hiệu ở 1920×1080, một ảnh ký hiệu khác nhau ở 2400×1080 và một ảnh sau khi di chuyển. Đã quan sát ảnh đại diện: nền trắng của ký hiệu được loại bỏ, cả mặt chính và mặt Imp trên lưng Gargantuar hiển thị đúng.
- Kiểm tra import: **34/34 ảnh giữ nguyên byte**, thứ tự/cấp mở khóa đủ 15 ký hiệu khớp dữ liệu game, không có GUID trùng trong `unity/Assets`.
- Ảnh bằng chứng: [demo 16:9](evidence/pvz-symbols/demo-16x9.png), [demo 20:9](evidence/pvz-symbols/demo-20x9.png). Báo cáo tóm tắt: [verification.json](evidence/pvz-symbols/verification.json).
- `Docs/Validation.json` và phần giới hạn trong `README_VI.txt` của gói được giữ làm hồ sơ lúc tạo ZIP; chúng chưa bao gồm lần chạy Editor tại repository này. Kết quả hiện tại nằm ở báo cáo tóm tắt phía trên.
- Chưa kiểm tra trên thiết bị Android thật. Ảnh chứng minh camera render của demo riêng, chưa phải trận đấu gameplay và không bao gồm bảng điều khiển OnGUI.

## Phạm vi tích hợp hiện tại

Phần dưới ghi nhận trạng thái kết thúc bước import demo. Bước nối vào trận đấu sau đó được mô tả trong [Zombie mặt ký hiệu trong gameplay](pvz-symbols-gameplay.md); các giới hạn về chưa nối `WaveSpawner`/`CurrentSymbol` trong danh sách dưới đã được xử lý ở bước này.

- Asset, mã runtime/editor, shader, material, prefab và demo được giữ trong thư mục riêng của gói; các file `.meta` đi kèm được giữ lúc nhập.
- Không thay thế `ZombieController`, `WaveSpawner`, database ký hiệu hoặc scene gameplay hiện tại. Chưa có cầu nối từ `CurrentSymbol` của game sang `ZombieSymbol` của gói.
- Ký hiệu của gói có cùng thứ tự 0–14 và cùng cấp mở khóa với `shared/symbols.json`, nhưng dùng enum `PvZSymbolZombies.SymbolId`; game dùng ID chuỗi như `dash`, `heart`, `lightning`. Khi nối gameplay phải ánh xạ rõ ràng, không dùng trực tiếp thứ tự class của mô hình AI.
- Hai mặt trên Gargantuar hiện dùng chung một ký hiệu. Gói chưa mô tả hai mục tiêu độc lập hoặc việc ẩn Imp trên lưng sau khi ném.
- Ảnh zombie mới là ảnh toàn thân tĩnh; chuyển động demo là tiến/nhún/lắc. Chưa thay thế được animation đi/chết/ăn cây/ném Imp của bộ spritesheet hiện tại.
- Các map/cây/đạn đi kèm được nhập để giữ gói đầy đủ, chưa gán vào 6 màn chơi.
- Kiểm tra trên Windows Editor không thay thế kiểm tra shader, độ rõ và hiệu năng trên điện thoại Android thật.
