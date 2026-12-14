# Bằng chứng AG-22 (2026-12-14, trước nộp đồ án — sau PR #53 & #54 `vyx`)

- **Nền gốc**: `origin/main` = `00f93ea8f90943675923fac5fdf3e29927ec443e`, cây `cba169a9bfb0af8bf1e4262274079018a8606f82`.
- **Unity**: `6000.5.8f1` URP (Intel Iris Xe / Direct3D12, target `Android`).
- **Sửa tối thiểu trong Editor test**: `unity/Assets/Editor/AiStrokeGameplayCheck.cs` (dòng 281–288) bổ sung đóng `FirstLevelGuide` sau khi mở màn `2-1` trong `CheckDigits()` (test lỗi thời do PR #54 thêm hướng dẫn cho màn nấm `2-1`).

## Kết quả kiểm chứng

| Mục | Kết quả | Số liệu / Bằng chứng | ĐÃ NHÌN ẢNH |
|---|---|---|---|
| Biên dịch & 20 bộ self-test | **PASS** | `0` lỗi (`172` cảnh báo cũ), **143/143 PASS** (`PlantPickerLayoutSelfTest 11/11`, `WaveGateSelfTest 16/16`, `P0FeedbackAndBudgetSelfTest 5/5` C5 `694/694`), `AUDIT_FAILURES=0` | — |
| `AnimatedZombieGameplayCheck` | **PASS** | `EXIT_CODE=0` | — |
| `AiStrokeGameplayCheck` | **PASS** | `13/15` top-1, `laneCommandsVerified=5`, `tapRejected=True`, ONNX SHA-256 `7c1ddf3cc85a7fad034fa3c25b6fdd425c23165823ec973fb1fd37e5660d1675` | — |
| Console 18 zombie thật | **PASS** | `18/18` spawned + anim, `0` lỗi, `0` cảnh báo | — |
| 2a. `FirstLevelGuide` | **PASS** | Màn `1-1`: `opened=True, pausedWhileOpen=True, clicks=3, closed=True, playingAfter=True, castAfterClose=True (pending=1)`. Màn `1-2`: `guideShown=False, isPlaying=True`. (`guide_1_1_page1.jpg`) | **ĐÃ NHÌN** |
| 2b. `PlantPickerLayout` | **PASS** | `1-6` (`picker_1_6_16x9.jpg`) & `3-5` (`picker_3_5_16x9.jpg`, `picker_3_5_2200x1000.jpg`): không tràn, không lộ `"LET'S ROCK!"` (`letsRockText=False`), thông số `PlantStatsFormatter` đúng, bấm `BẮT ĐẦU` vào `Gameplay` màn `3-5` thành công | **ĐÃ NHÌN** |
| 2c. `BossShroomGargantuar` (2-6) | **PASS** | `hpStart=14, bossDead=True, victoryFired=True, errs=0` (`shroom_boss_2_6.jpg`: đập `RẦM!`, bào tử độc, rớt đầu/mũ nấm) | **ĐÃ NHÌN** |
| 2d. Di chuyển nấm & `HouseEntry` | **PASS** | Màn `2-1`: `four -> lane 3`, `I -> lane 0`, `isSliding=False`. Màn `1-1` thua: `gameOver=True, dur=5.04s, enteringAfter=False, retryPlaying=True, retryEntering=False` | — |
| 2e. Android 18-zombie lineup | **PASS** | `18/18` đầu tròn có viền (gồm Newspaper mới, Basic, Conehead, Buckethead, DuckyTube, Balloon) + bóng đất (`android_lineup18.jpg`) | **ĐÃ NHÌN** |
