# Bằng chứng AG-23 (2026-12-14 — Cài đặt âm thanh đồng bộ & Màn Thống kê)

- **Nền gốc**: `origin/main` = `8e86ebdc0f413b61c598652f6ddcd2d6cd55aff2`, cây `8816d75e4761cc1dc65ff7ea1ff21babc4f13db9`.
- **Unity**: `6000.5.8f1` URP (Intel Iris Xe / Direct3D12, target `Android`).
- **Không sửa scene** (`Gameplay.unity`, `MainMenu.unity` giữ nguyên), **không sửa `backend/**` hay `infra/**`**, **không sửa art của Vỹ**.

## Thiết kế nguồn âm thanh dùng chung
- `unity/Assets/Scripts/Gameplay/GameAudioSettings.cs`: lưu `PlayerPrefs` (`ptz_audio_music`, `ptz_audio_sfx`, `ptz_audio_muted`), nạp tự động `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]`, phát sự kiện `Changed`.
- `AudioManager.cs`: `EffectiveBgmVolume = bgmVolume * GameAudioSettings.MusicVolume * _fadeMultiplier` (crossfade không ghi đè `MusicVolume`), SFX nhân `GameAudioSettings.SfxVolume`.
- Đường âm thanh ngoài `AudioManager`: `LevelAmbientAudio.cs` (mưa, rên zombie, sấm) đã nhân `GameAudioSettings.SfxVolume` và đăng ký `GameAudioSettings.Changed`. Không còn `PlayClipAtPoint` hay `_isMuted` cục bộ.

## Kết quả kiểm chứng

| Mục | Kết quả | Số liệu / Ảnh | ĐÃ NHÌN ẢNH |
|---|---|---|---|
| Biên dịch & 21 bộ self-test | **PASS** | `0` lỗi (`188` cảnh báo cũ), **150/150 PASS** (`AudioSettingsSelfTest 7/7` + 20 suite cũ `143/143`, C5 `694/694`), `AUDIT_FAILURES=0` | — |
| `AnimatedZombieGameplayCheck` | **PASS** | `EXIT_CODE=0` | — |
| `AiStrokeGameplayCheck` | **PASS** | `EXIT_CODE=0` (`13/15` top-1, ONNX SHA-256 `7c1ddf...1675`) | — |
| Menu chính có nút `CÀI ĐẶT` & `THỐNG KÊ` | **PASS** | `menu_home_buttons.jpg` | **ĐÃ NHÌN** |
| Bảng Cài đặt ở Menu + đồng bộ nút tắt tiếng | **PASS** | `menu_settings_popup.jpg` (`Nhạc nền 60%`, `Hiệu ứng 80%`, `ÂM THANH: TẮT`, `AudioListener.volume=0.0`) | **ĐÃ NHÌN** |
| Màn Thống kê online (`GET /players/{id}/stats`) | **PASS** | `menu_stats_online.jpg` (`Đã đồng bộ dữ liệu từ máy chủ.`, 16 lượt, 5 thắng, 73.9%, 140 zombie, 5 ký hiệu thấp nhất) | **ĐÃ NHÌN** |
| Màn Thống kê offline (giả lập URL lỗi cục bộ) | **PASS** | `menu_stats_offline.jpg` (`Không kết nối được máy chủ. Hiển thị dữ liệu trên máy.` + dữ liệu sao/màn/điểm cục bộ) | **ĐÃ NHÌN** |
| Đồng bộ tắt tiếng vào màn `1-2`, mở Cài đặt (16:9 & 2200×1000), đóng & bắn tiếp, quay lại Menu | **PASS** | Vào màn `1-2`: `hudLabel="Tắt loa"`, `AudioListener.volume=0.0`. Mở Cài đặt: `tsWhileOpen=0.0` (`gameplay_settings_16x9.jpg`, `gameplay_settings_2200x1000.jpg`). Bật lại tiếng & đóng: `tsAfterClose=1.0`, `hudLabel="Loa: Bật"`, `hp=2->1, pending=1, shotAfterClose=True`. Về Menu: `menuLabel="ÂM THANH: BẬT"`, `AudioListener.volume=1.0`. | **ĐÃ NHÌN** |
