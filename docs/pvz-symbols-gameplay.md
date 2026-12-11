# Zombie mặt ký hiệu trong gameplay

Bước nhận dạng AI sau tích hợp này được ghi riêng trong [Nhận dạng nét vẽ trong Gameplay](ai-recognition.md), gồm cách chạy model đã xuất, kiểm tra bằng nét mô phỏng và các giới hạn M/L hiện còn.

## Cách mở và chơi thử

1. Mở project `plant-touch-zombie/unity` bằng Unity **6000.5.8f1** trên nhánh `vyx`.
2. Nếu đang chạy `SymbolsDemo`, dừng Play Mode và chờ Unity biên dịch các script mới.
3. Mở **`Assets/Scenes/Gameplay.unity`**, chọn tab Game, đặt 16:9 rồi bấm Play.
4. Sau đoạn lia camera, đếm ngược và thời gian đầu đợt, zombie sẽ xuất hiện. Ký hiệu cần vẽ nằm trên mặt. Các ký hiệu chờ không hiển thị phía trên đầu.
5. Trong Editor, có thể kiểm tra đường xử lý chiến đấu bằng các phím: `1` gạch, `2` I, `3` tròn, `4` sóng, `5` V, `6` L, `7` tim, `8` tam giác, `9` N. Bấm vào Game View trước để nhận phím.
6. Vẽ/nhập đúng ký hiệu: cây bắn đạn, zombie nhận sát thương và cập nhật ký hiệu khi đạn chạm. Sai ký hiệu: cây bị choáng theo luật cũ. Khi zombie chết, ký hiệu biến mất và thân nghiêng/mờ dần.

Nhận dạng nét vẽ dùng `TouchDrawCanvas`. Nếu ONNX chưa được xuất/gán vào `SentisSymbolRecognizer`, xem [hướng dẫn tái tạo và gán model](ai-recognition.md). Các phím ở trên cung cấp ID trực tiếp để kiểm tra chiến đấu, không kiểm tra chất lượng AI. Phần tích hợp mặt dùng ánh xạ ID hiện có; phần chuẩn bị ONNX được mô tả riêng trong tài liệu AI.

## Hệ số tốc độ hiện tại

Theo yêu cầu giảm 0,3 ở mọi hệ số: Thường/Nón cam/Xô sắt/Bầu dục `1 → 0,7`; Imp `1,2 → 0,9`; Pogo còn gậy `1,5 → 1,2`; Gargantuar `0,5 → 0,2`. Pogo sau khi mất gậy dùng trường `walkSpeedMultiplier = 0,7` thay cho tốc độ đi bộ cố định x1 trước đây. Quãng đường từ spawn tới vạch thua là 8,7 đơn vị; tốc độ nền vẫn là `8,7 / 17,2 ≈ 0,506` đơn vị/giây. Thời gian đi liên tục tương ứng: nhóm x0,7 khoảng 24,6 giây; Imp 19,1 giây; Pogo 14,3 giây; Gargantuar 86 giây. Chưa phải số đo Android hoặc kết luận cân bằng độ khó cả 6 màn.

## Phần đã nối

- `ZombieData.faceVisualPrefab` tham chiếu đúng prefab cho cả 7 loại zombie. `WaveSpawner` khởi tạo prefab này rồi gắn controller chiến đấu.
- `ZombieFaceView` ánh xạ ID chuẩn của game sang enum của gói, lấy hình thân từ `Visual`, tắt `ZombieMover` của demo để tránh hai hệ cùng di chuyển zombie.
- Máu, tốc độ, điểm, ăn cây, nhảy Pogo, hiệu ứng chậm, đợt sinh zombie và luật thắng/thua vẫn thuộc các controller hiện tại.
- Chỉ ký hiệu hiện tại hiển thị trên mặt; trúng đạn thì mặt chuyển sang ký hiệu tiếp theo. Chuỗi xử lý nội bộ, máu và sát thương giữ nguyên. Chuỗi đỡ đòn của boss cũng hiện lần lượt trên mặt; mặt chuyển đỏ trong pha chuẩn bị đập và vẫn có đếm ngược.
- Mỗi zombie có `SortingGroup` theo làn. Cùng một loại giữ cùng kích thước giữa cả 5 làn; Imp vẫn nhỏ theo đúng loại. Ký hiệu trên mặt được tăng kích thước và làm đậm để dễ đọc hơn ở khung hình nhỏ.
- Hai mặt Gargantuar/Imp dùng chung một mục tiêu. Khi boss ném Imp, ký hiệu trên lưng được ẩn, shader loại bỏ vùng Imp được ghép trong ảnh thân và spawner sinh số Imp theo `throwImpCount`. Vùng cắt này dành riêng cho ảnh `07_gargantuar.png` hiện có; khi thay ảnh phải căn lại.
- Bộ hình mới vẫn là ảnh tĩnh có nhún/lắc và hiệu ứng chết đơn giản; chưa có animation tay chân, ăn cây hay động tác ném Imp đầy đủ.

## Kiểm tra lặp lại

Menu **PlantTouchZombie → Check Face Zombies in Gameplay** mở scene gameplay và chạy các tình huống có kiểm soát trong Play Mode. Menu hỏi lưu scene đang sửa trước khi chạy.

Trong scene kiểm tra chưa lưu, runner vô hiệu hóa Sentis/backend, cung cấp ID ký hiệu trực tiếp và rút ngắn khoảng chờ của đợt đầu bằng bản sao dữ liệu màn. Không ghi thay đổi đó vào scene hoặc Level asset. Vì thế kết quả kiểm tra này xác minh phần tích hợp gameplay, không phải độ chính xác hay độ trễ AI.

Để không làm gián đoạn Editor đang mở, lần xác minh của tác vụ chạy trên bản sao `Assets`, `Packages`, `ProjectSettings` tại `.utmp/pvz-gameplay-check/`. Log, báo cáo và ảnh nằm trong `.utmp/pvz-gameplay/`; bản sao và cache này được Git bỏ qua.

Runner kiểm tra: prefab/sorting, ánh xạ 15 ký hiệu trên 7 loại zombie, không có huy hiệu ký hiệu phía trên đầu và chuỗi nội bộ giữ nguyên, cast sai/đúng và viên đạn thật, chết/điểm, khởi động cả 6 màn, boss ném Imp và đỡ đòn, hết hạn đỡ, vượt vạch thua và hạ zombie cuối để thắng.

## Cập nhật: chỉ hiển thị ký hiệu trên mặt

Theo yêu cầu người dùng, bỏ phần xem trước ký hiệu nhỏ trên đầu cho cả 7 loại zombie, bao gồm pha đỡ đòn của Gargantuar. Ký hiệu cần vẽ chỉ hiện trên mặt và thay đổi sau khi xử lý đòn trúng. Vòng tròn nền của huy hiệu chờ cũng được ẩn. Bộ sprite cũ dùng trong fixture đối chiếu giữ một huy hiệu ký hiệu hiện tại để có thể kiểm tra chiến đấu khi không có mặt mới.

Ảnh minh chứng của tình huống đặt đủ 7 loại trên sân: [trước khi bỏ huy hiệu chờ](evidence/face-only/before-overhead-1920x1080.png), [sau khi chỉ còn ký hiệu trên mặt](evidence/face-only/after-faces-1920x1080.png). Boss đang đỡ đòn: [trước](evidence/face-only/before-boss-overhead.png), [sau](evidence/face-only/boss-after-throw.png). Báo cáo kiểm tra mới nằm tại [face-only/gameplay-check.json](evidence/face-only/gameplay-check.json).

## Cập nhật: kích thước theo làn và độ rõ ký hiệu

Lỗi căn hình trước đây lấy khoảng trống phía trên làm giới hạn chiều cao cho từng instance, nên zombie ở làn trên cùng bị thu nhỏ dù không phải Imp. Ví dụ Nón cam cao 0,85 đơn vị ở làn trên, trong khi cùng loại ở các làn dưới cao 1,44. Phần căn hình hiện giữ kích thước mỗi loại đồng nhất giữa 5 làn, vẫn dùng tỉ lệ loại zombie và ảnh gốc.

Ký hiệu chính được phóng ít nhất 1,3 lần so với kích thước canvas gốc và giữ canvas tối thiểu 0,34 đơn vị thế giới; các slot Imp phụ trên lưng boss chỉ phóng 1,3 lần vì dùng chung mục tiêu với mặt chính. Shader tăng nét bằng lấy mẫu lân cận 1,5 texel, giữ loại bỏ nền trắng. PNG nguồn, ngưỡng AI, máu và tốc độ không đổi ở cập nhật này.

Kiểm tra 7 loại × 5 làn xác nhận kích thước theo loại đồng nhất; canvas ký hiệu chính tương đương ít nhất 20 pixel khi quy đổi theo chiều cao khung 360 pixel. Đây là kích thước toàn canvas có cả khoảng trắng nguồn, không phải chiều cao nét mực hoặc số đo đọc hiểu trên thiết bị thật.

- Nón cam ở đủ 5 làn, 16:9: [trước](evidence/readability/before-lanes-1280x720.png) → [sau](evidence/readability/after-lanes-1280x720.png).
- Khung 20:9: [trước](evidence/readability/before-lanes-1280x576.png) → [sau](evidence/readability/after-lanes-1280x576.png).
- [Đủ 15 ký hiệu trên Nón cam, 16:9](evidence/readability/symbols-1280x720.png) và [20:9](evidence/readability/symbols-1280x576.png).
- [Báo cáo so sánh và nguồn đã kiểm tra](evidence/readability/verification.json), [báo cáo gameplay](evidence/readability/gameplay-check.json).

Ảnh là tình huống đặt zombie có kiểm soát trong Windows Editor, không phải đội hình tự nhiên của một màn. Chưa xác minh độ rõ, cảm ứng hoặc hiệu năng shader trên điện thoại Android thật.

## Cập nhật cục bộ: nới vùng mặt để chứa ký hiệu

Sau khi phóng ký hiệu, một số góc của dấu chạm hoặc vượt viền mặt, đặc biệt với Nón cam. Bản sửa cục bộ nới vùng mặt bằng UV trong shader, dựa trên anchor và bán kính an toàn của prefab; không sửa PNG nguồn. Hệ số nới là 1,25, riêng Nón cam là 1,4 do vùng dưới mép nón hẹp hơn. Vùng mặt cũng nới theo nhịp phóng của ký hiệu lúc trúng đạn để giữ khoảng trống với viền. Kích thước ký hiệu, máu, tốc độ và AI giữ như trước.

Kiểm tra 15 hình × 8 vị trí mặt × trạng thái bình thường/phóng tối đa: 240 trường hợp, đối chiếu các điểm nét mực (gồm độ nở nét của shader) với vùng mặt xám qua phép UV, kết hợp quan sát ảnh render. Tám nhóm kiểm tra chiến đấu/boss vẫn đạt trên bản gameplay local. Đây là kiểm tra Windows Editor, chưa xác minh Android thật.

- Nón cam với 15 dấu ở 16:9: [trước](evidence/face-fit/before-symbols-1280x720.png) → [sau](evidence/face-fit/after-symbols-1280x720.png).
- Khung 20:9: [trước](evidence/face-fit/before-symbols-1280x576.png) → [sau](evidence/face-fit/after-symbols-1280x576.png).
- [Cả 7 loại](evidence/face-fit/seven-types-1920x1080.png), [boss sau khi ném Imp](evidence/face-fit/boss-after-throw.png), [báo cáo kiểm chứng](evidence/face-fit/verification.json).

Bản nới mặt này được đưa vào nhánh `vyx` cùng bộ asset và tích hợp 30 màn; kết quả phía trên là mốc kiểm tra trước khi tích hợp zombie mới.

## Kết quả tích hợp ban đầu ngày 11/12/2026

Unity **6000.5.8f1**, Windows Editor, **RTX 3050 Laptop / Direct3D 12**: biên dịch và Play Mode **đạt**, không có lỗi runtime trong lượt kiểm tra cuối. Báo cáo gồm 8 nhóm kiểm tra, 105 lần gán ký hiệu từ controller, 120 lượt kiểm tra mặt. Các ký hiệu được cấp bằng ID để kiểm tra tích hợp, không chạy suy luận AI.

- [Báo cáo Play Mode](evidence/pvz-gameplay/gameplay-check.json) và [đối chiếu mã nguồn bản sao với workspace](evidence/pvz-gameplay/source-audit.json).
- [Trước: ký hiệu dạng huy hiệu](evidence/pvz-gameplay/before-legacy-1920x1080.png), [sau: ký hiệu trên mặt 16:9](evidence/pvz-gameplay/after-faces-1920x1080.png), [sau: 20:9](evidence/pvz-gameplay/after-faces-2400x1080.png).
- [Boss trước khi ném Imp](evidence/pvz-gameplay/boss-before-throw.png), [sau khi ném và bắt đầu pha đỡ](evidence/pvz-gameplay/boss-after-throw.png).

Các ảnh đội hình là tình huống kiểm tra đặt đủ 7 loại trên sân, không phải đội hình xuất hiện tự nhiên ở Màn 1. Kiểm tra 6 màn xác nhận khởi động và sinh zombie, chưa phải chơi hoàn tất từng màn. Lượt này cấp ID trực tiếp; lượt nhận dạng AI từ tọa độ nét được ghi trong tài liệu AI ở trên. Chưa kiểm tra thiết bị Android thật hoặc chất lượng animation tay chân.

Chạy bằng CLI khi project kiểm tra chưa mở:

```powershell
$unityExe = 'C:\Program Files\Unity\Hub\Editor\6000.5.8f1\Editor\Unity.exe'
$checkProject = Join-Path (Get-Location) '.utmp\pvz-gameplay-check'
$env:PTZ_CHECK_OUTPUT = Join-Path (Get-Location) '.utmp\pvz-gameplay'
Start-Process -FilePath $unityExe -WindowStyle Hidden -Wait -ArgumentList @(
  '-batchmode', '-projectPath', ('"' + $checkProject + '"'),
  '-screen-width', '1920', '-screen-height', '1080',
  '-executeMethod', 'PlantTouchZombie.EditorTools.ZombieFaceGameplayCheck.Run',
  '-logFile', ('"' + (Join-Path $env:PTZ_CHECK_OUTPUT 'unity-gameplay-check.log') + '"')
)
```

Runner tự thoát sau khi ghi kết quả. Không thêm `-quit` hoặc `-nographics`. Bản sao kiểm tra cần được cập nhật từ mã nguồn hiện tại trước mỗi lượt xác minh sau khi sửa code.

## Cập nhật 5 map / 30 màn và đầu rơi

Sau khi merge `main` vào `vyx`, 11 zombie mới đã dùng đúng bộ PNG theo trạng thái trong các đợt được cấu hình. Mỗi đòn sát thương rơi đầu mang ký hiệu cũ; đòn chết giữ thân đứng rồi mờ đi. Xem [hướng dẫn tích hợp và kết quả kiểm tra](zombie-gameplay-integration.md). Các kết quả 6 màn / 7 loại phía trên là mốc kiểm tra trước đợt tích hợp này.
