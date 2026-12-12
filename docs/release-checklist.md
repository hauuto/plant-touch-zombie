# Checklist build và bàn giao APK

Trạng thái CX-5: **NOT RUN** cho build APK, cài máy thật và kiểm tra Azure. Ngưỡng 12 GB là điều kiện vận hành của CX-5.

## Trước build

- [ ] Dùng checkout sạch dành riêng cho build. Ghi commit, Unity 6000.5.8f1 và đường dẫn Unity.exe. Kiểm tra đã có Android Build Support, SDK, NDK, OpenJDK và ONNX/metadata đúng cặp theo [tài liệu AI](ai-recognition.md).
- [ ] Kiểm tra ổ C: còn ít nhất 12 GB bằng `(Get-PSDrive -Name C).Free -ge 12GB`. Nếu thiếu, dừng trước build.
- [ ] Đóng Unity, xác nhận đúng checkout và xóa cache `unity/Library/Bee` của checkout đó nếu tồn tại. Unity sẽ tạo lại cache. Thực hiện tương tự sau build khi Unity đã thoát. Giữ log và APK.
- [ ] Chuẩn bị `unity/Assets/Resources/api_config.json` từ mẫu, dùng URL Azure HTTPS và khóa demo riêng. Không ghi giá trị khóa vào log.
- [ ] Kiểm tra sau khi merge AG-15 nhánh C xem `BuildAndroid` đã tự đặt `PTZ_ANDROID_BUDGET` chưa. Trên phiên bản CX-5, đặt biến trước khi chạy Unity.

## Build batchmode từ gốc repo

```powershell
# Set PTZ_UNITY_EXE privately to the local Unity 6000.5.8f1 executable.
$env:PTZ_ANDROID_BUDGET = '1'
$project = (Resolve-Path -LiteralPath ./unity).Path
$log = Join-Path $env:TEMP ('ptz-android-' + [guid]::NewGuid() + '.log')
$p = Start-Process -FilePath $env:PTZ_UNITY_EXE -WindowStyle Hidden -Wait -PassThru -ArgumentList @(
  '-batchmode', '-quit', '-buildTarget', 'Android', '-projectPath', ('"' + $project + '"'),
  '-executeMethod', 'PlantTouchZombie.Editor.BuildAndroid.BuildDevelopmentApk',
  '-logFile', ('"' + $log + '"')
)
$p.ExitCode
Select-String -LiteralPath $log -Pattern '\[BuildAndroid\]'
```

- [ ] Kiểm tra mã thoát, log có `Result=Succeeded` và đường dẫn APK. Entry point hiện tại gọi `BuildDevelopmentApk` và đặt `BuildOptions.Development`. THIẾU quy trình APK production đã ký. Khi báo cáo phải ghi loại build thực tế.
- [ ] Khi Editor đã thoát, xem diff. Trong checkout sạch dành riêng cho build, chạy `git restore -- unity/Assets/PvZBakedSymbols/` để phục hồi import setting của lượt build. Kiểm tra lại `git status --short` và dọn cache Bee như trên.
- [ ] Tính SHA-256 bằng `Get-FileHash -LiteralPath $apk -Algorithm SHA256` sau khi gán `$apk` bằng đường dẫn thật từ log. Ghi hash, build SHA, ngày và loại build vào báo cáo.
- [ ] APK chứa API key có thể trích xuất. Chỉ gửi trong nhóm qua tin nhắn riêng. Không commit APK hay `api_config.json`. Xoay khóa Azure sau buổi báo cáo và cập nhật cấu hình ở môi trường tương ứng.

## Kiểm thử Android thật

- [ ] Ghi thiết bị, Android, build SHA, người thử và ngày.
- [ ] Cài APK, vào menu/chọn cây và thử đủ luồng trong [test plan](test-plan.md), gồm ký hiệu, lệnh đổi làn, nước, sương và boss.
- [ ] Kiểm tra ghi thắng/thua lên Azure và hàng đợi offline. Đo FPS theo test plan, gắn log và video với đúng build.
- [ ] Điền kết quả thực tế theo từng ca. Giữ `NOT RUN` ở các ca chưa thử.
