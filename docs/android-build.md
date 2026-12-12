# Android Build & Texture Budget

## Quy trình build APK

Chạy menu `PlantTouchZombie/Build Android APK` hoặc batchmode:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.5.8f1\Editor\Unity.exe" -quit -batchmode -nographics `
  -projectPath "c:\GitHub\plant-touch-zombie\unity" `
  -executeMethod PlantTouchZombie.Editor.BuildAndroid.BuildDevelopmentApk `
  -logFile build_android.log
```

## Ngân sách texture Android (`PTZ_ANDROID_BUDGET`)

- `BuildAndroid.BuildDevelopmentApk` **tự động bật** `PTZ_ANDROID_BUDGET=1` trong tiến trình build và in dòng log:
  `[BuildAndroid] Android texture budget: ON (PTZ_ANDROID_BUDGET=1; run 'git restore unity/Assets/PvZBakedSymbols/' after build).`
- Nếu trước đó biến chưa bật, `BuildAndroid` tự reimport thư mục `Assets/PvZBakedSymbols` để `AndroidBakedTextureBudget` áp giới hạn **512px, ETC2_RGBA8, tắt mipmap, tắt Read/Write** chỉ cho nền tảng Android trước khi gọi `BuildPipeline.BuildPlayer`.
- Trong các phiên làm việc Editor bình thường, `PTZ_ANDROID_BUDGET` mặc định tắt nên 417 file `.meta` trong `unity/Assets/PvZBakedSymbols/` không bị sửa.

## Bước bắt buộc SAU KHI build APK

Unity 6 ghi cấu hình platform override vào các file `.meta` khi reimport. Sau khi build xong APK, **luôn chạy**:

```powershell
git restore unity/Assets/PvZBakedSymbols/
```

Không bao giờ commit thay đổi `.meta` trong `unity/Assets/PvZBakedSymbols/`, file `.apk`, thư mục `Builds/`, `*.onnx`, hoặc `api_config.json`.
