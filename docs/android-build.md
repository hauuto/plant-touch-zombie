# Android Build & Texture Budget

## Quy trình build APK

Chạy menu `PlantTouchZombie/Build Android APK` hoặc batchmode:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.5.8f1\Editor\Unity.exe" -quit -batchmode -nographics `
  -projectPath "c:\GitHub\plant-touch-zombie\unity" `
  -executeMethod PlantTouchZombie.Editor.BuildAndroid.BuildDevelopmentApk `
  -logFile build_android.log
```

## Texture baked trên Android

Metadata đã lưu trong Git đặt giới hạn 512 px, ETC2_RGBA8, tắt mipmap và Read/Write. Kiểm tra bằng `python tools/check_baked_android_textures.py` từ gốc repo.
