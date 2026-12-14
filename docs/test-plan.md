# Kế hoạch kiểm thử 5 map, 30 màn

## 1. Phạm vi và môi trường

Đối chiếu cơ chế với [thiết kế gameplay, mục 8 và 13](gameplay-design-5-map-30-man.md), [ghi chú placeholder](level-placeholders.md), [nhận dạng ký hiệu](ai-recognition.md), [hợp đồng API](api.md) và [theo dõi người chơi](player-tracking.md). Kiểm tra chức năng trong Unity Editor, cảm ứng và hiệu năng trên Android thật, đồng bộ dữ liệu với backend Azure. Các điều kiện qua bên dưới là tiêu chí thiết kế, kể cả khi bản đang thử còn dùng placeholder hoặc chưa có cơ chế.

| Môi trường | Cần ghi trước khi chạy |
|---|---|
| Unity Editor | Phiên bản 6000.5.8f1 theo báo cáo AG-22/AG-23. Cây `unity/` tại các commit build AG-22 và AG-23 lần lượt là `29852bf8af0c65c00a00290fa533805951219219` và `674eb5861cd3a3acf6c0fc157030aecea3e1989c`. SHA-256 của ONNX `7c1ddf3cc85a7fad034fa3c25b6fdd425c23165823ec973fb1fd37e5660d1675`. Máy thử: THIẾU. |
| Android thật | Đã có hai bản APK ARM64. SHA-256 AG-22 là `DD3D4FB3C86520975E150C777C5027EA88ACA42316FDD30F5CBA380421F7AE28`. SHA-256 AG-23 là `D6155878875C0204AC2B4CAB6153E8284EFE35521916A6148921AB0BFD09E5B5`. Kết quả chạy, mẫu máy, phiên bản Android, cấu hình đồ họa và tần số quét: THIẾU. |
| Backend Azure | Đã triển khai qua HTTPS trên VM `vm-memory-sweeper` (`eastasia`). Hồ sơ thử riêng: THIẾU. Kiểm tra `GET /health` trước khi thử tích hợp. |
| Người thử và ngày | Khôi thử điện thoại, dự kiến 14/12/2026. Người thử và thời điểm thực tế của các lượt còn lại: THIẾU. |

Khi cơ chế hoặc thiết bị chưa sẵn sàng, ghi `THIẾU` kèm điều kiện còn thiếu vào ghi chú lúc thực thi. Với placeholder, tách kết quả chức năng khỏi kiểm tra tạo hình. Chỉ điền kết quả sau khi thực hiện ca thử và đối chiếu bằng chứng.

## 2. Bảng kiểm thử 30 màn

| Màn | Cơ chế cần kiểm tra | Điều kiện qua | Kết quả | Ngày | Người test | Ghi chú |
|---|---|---|---|---|---|---|
| 1-1 | Cơ chế vẽ ký hiệu | Nét khớp mặt zombie tạo phát bắn; nét sai không gây sát thương. | NOT RUN | | | |
| 1-2 | Zombie nhiều máu | Nón cam sống sau số đòn đủ hạ zombie Thường cùng điều kiện và chết khi hết máu. | NOT RUN | | | |
| 1-3 | Hiệu ứng làm chậm; zombie nhảy | Đậu băng làm chậm mục tiêu; Cà tưng thực hiện pha nhảy và tiếp tục di chuyển. | NOT RUN | | | |
| 1-4 | Zombie 5 máu | Nón sắt bắt đầu với 5 máu; lượng máu giảm đúng theo đòn và chỉ chết khi hết máu. | NOT RUN | | | |
| 1-5 | Bắn nhiều zombie trùng ký hiệu | Một nét đúng làm Đậu 3 tia bắn nhiều mục tiêu hợp lệ có cùng ký hiệu; mục tiêu khác ký hiệu không bị chọn làm đích trực tiếp. | NOT RUN | | | |
| 1-6 | Pha đập và quăng Imp | Boss thực hiện pha đập và quăng Imp; Imp xuất hiện và tiếp tục hoạt động sau khi đáp. | NOT RUN | | | |
| 2-1 | Luật cùng làn + chuyển làn bằng số, zombie chỉ ở 3 làn giữa | Nấm chỉ bắn cùng làn, lệnh số đổi đúng làn; zombie chỉ sinh ở ba làn giữa. | NOT RUN | | | |
| 2-2 | Mở đủ 5 làn | Cả năm làn có thể nhận zombie; nấm chuyển được đến hai làn ngoài. | NOT RUN | | | |
| 2-3 | Hai cây, luật cây gần số nhất và luật đổi chỗ | Nấm gần làn đích nhất di chuyển; nếu hòa chọn cây phía trên; đích đã có cây thì hai cây đổi chỗ. | NOT RUN | | | |
| 2-4 | Zombie tăng tốc sau khi mất báo | Đọc báo di chuyển nhanh hơn sau khi mất báo; trước đó chưa áp dụng tăng tốc. | NOT RUN | | | |
| 2-5 | Mật độ cao trên 5 làn | Đủ các đợt trên năm làn, chuyển làn và bắn vẫn phản hồi trong đợt đông; màn kết thúc đúng. | NOT RUN | | | |
| 2-6 | Bào tử ẩn ký hiệu 2.5 s | Ký hiệu bị bào tử che 2,5 giây rồi hiện lại nếu zombie còn sống. | NOT RUN | | | |
| 3-1 | Cặp cây, hai loại đạn, làn nước | Cặp cây bắn theo loại mục tiêu; đạn thẳng ưu tiên trên đất, vòng cầu xử lý mục tiêu dưới nước; kiểm tra làn 3 và 4. | NOT RUN | | | |
| 3-2 | Zombie lặn | Ống thở chuyển trạng thái lặn/nổi; dùng cùng ký hiệu so sánh kết quả chọn mục tiêu và sát thương ở hai trạng thái theo thiết kế. | NOT RUN | | | |
| 3-3 | Bắp cải: vòng cầu nhanh, đơn mục tiêu | Bắp cải có hành trình vòng cầu 0,7 giây; một đòn chỉ làm mất máu mục tiêu được chọn. | NOT RUN | | | |
| 3-4 | Zombie bay: chỉ đạn thẳng trúng được | Bong bóng nhận đòn thẳng; đạn vòng cầu không chọn hoặc gây sát thương lên mục tiêu bay. | NOT RUN | | | |
| 3-5 | Ba nhóm mục tiêu cùng lúc | Cùng lúc có mục tiêu đất, nước và mục tiêu lặn; engine chọn cây hợp lệ theo trạng thái từng mục tiêu. | NOT RUN | | | |
| 3-6 | Boss lặn, sinh Phao | Boss thực hiện lặn/nổi và sinh Phao đúng làn nước; chuyển pha không làm kẹt màn. | NOT RUN | | | |
| 4-1 | Kết hợp: theo làn + hai loại đạn + bè vào làn nước | Nấm bắn cùng làn; bè cho phép vào làn nước; nấm thẳng chỉ đánh mục tiêu nước khi cùng làn trên bè. | NOT RUN | | | |
| 4-2 | Zombie miễn sát thương lan | Cửa chắn không mất máu do sát thương lan từ mục tiêu bên cạnh; kiểm tra đòn trực tiếp riêng. | NOT RUN | | | |
| 4-3 | Nhiều zombie nước: buộc đưa nấm thẳng xuống bè nước | Nấm thẳng chỉ đánh được Phao khi đã vào đúng làn nước trên bè. | NOT RUN | | | |
| 4-4 | **Sương mù**: ký hiệu chỉ hiện ở 60% sân bên trái | Ký hiệu nằm ngoài vùng 60% bên trái bị che, hiện lại khi vào vùng đó; kiểm tra hai phía ranh giới. | NOT RUN | | | |
| 4-5 | Zombie sinh giữa sân | Zombie Nhỏ xíu xuất hiện giữa sân; vị trí spawn trên video hoặc trace khớp cơ chế. | NOT RUN | | | |
| 4-6 | 3 pha đập, mỗi pha phủ sương 3 s | Có đúng ba pha đập; từng pha che ký hiệu 3 giây rồi khôi phục hiển thị theo luật nền. | NOT RUN | | | |
| 5-1 | Mái dốc: zombie 2 làn ngoài đi x1.3 | Hai làn ngoài có tốc độ x1,3 so với làn giữa khi so cùng loại zombie và không chịu làm chậm. | NOT RUN | | | |
| 5-2 | Zombie nhảy dù | Zombie Nhảy dù thực hiện pha xuất hiện từ trên cao, đáp hợp lệ và tiếp tục nhận tương tác. | NOT RUN | | | |
| 5-3 | Xe mìn nổ khi chết | Xe mìn chỉ nổ khi chết; đối chiếu sự kiện và tác động thực tế với thiết kế. | NOT RUN | | | |
| 5-4 | Nấm quay lại trên sân có mái dốc | Hai nấm vẫn đổi làn, đổi chỗ và chỉ bắn cùng làn; tốc độ làn ngoài vẫn theo luật mái dốc. | NOT RUN | | | |
| 5-5 | Tổng duyệt | Menu cho chọn 1 trong 8; đội hình và đợt cuối hoàn tất đúng luồng, kiểm tra cả thắng và thua. | NOT RUN | | | |
| 5-6 | Hai pha, cầu băng, Imp nhảy dù | Boss chuyển đủ hai pha, dùng cầu băng và thả Imp nhảy dù; game kết thúc đúng khi hạ boss. | NOT RUN | | | |

## 3. Kiểm thử theo cơ chế

| Cơ chế | Thao tác và điều kiện qua | Kết quả |
|---|---|---|
| Luật chọn cây | Tạo mục tiêu đất, nước, bay và trường hợp cả hai cây đều có thể bắn. Vẽ ký hiệu khớp. Cây đạn thẳng được ưu tiên khi cả hai hợp lệ; nếu cả hai không hợp lệ thì không bắn và không choáng. Kiểm tra riêng ký hiệu sai mục tiêu. | |
| Đạn vòng cầu | So khớp thời điểm phóng, trừ máu, đổi ký hiệu và kết thúc hình ảnh đạn. Sát thương và đổi ký hiệu xảy ra lúc phóng, không lặp lúc đạn tới. Kiểm tra Bắp cải đơn mục tiêu, Dưa hấu sát thương lan, Cửa chắn miễn lan và Bong bóng không trúng đạn cầu. | |
| Cây theo làn | Đánh số làn 1–5 từ trên xuống. Thử một cây, hai cây khác khoảng cách, hai cây cách đều, đích có cây và đang trượt. Cây phía trên thắng khi hòa; đổi chỗ giữ hai cây khác làn; trong lúc trượt cây không bắn, lệnh chuyển làn không tính combo. Kiểm tra 0,35 giây mỗi làn, bè làn nước và ngữ cảnh `I` thành lệnh làn 1 khi có nấm. | |
| Lặn | Giữ cùng loại mục tiêu và ký hiệu, so lúc nổi với lúc lặn. Kiểm tra trạng thái chọn đích, sát thương và hình ảnh, bao gồm chuyển trạng thái ngay trước phát bắn. Nếu chưa có hành vi lặn trên build, ghi THIẾU. | |
| Sương mù | Kiểm tra ký hiệu hai phía ranh giới 60% trái ở 4-4; đo riêng bào tử 2,5 giây ở 2-6 và từng pha sương 3 giây ở 4-6. Ký hiệu trở lại theo luật nền khi hiệu ứng kết thúc. | |
| Boss | Chạy cuối mỗi map. Quan sát pha đập/quăng Imp, bào tử, lặn/sinh Phao, ba pha sương và cầu băng/Imp nhảy dù theo từng màn. Kiểm tra chuyển pha, thắng khi hạ boss và thua khi điều kiện thua được kích hoạt. | |

## 4. Kiểm thử tích hợp

| Ca | Thao tác và điều kiện qua | Kết quả |
|---|---|---|
| Nhận dạng trên điện thoại | Dùng cảm ứng trên APK thật, vẽ ký hiệu đang hiển thị, ký hiệu nhiều nét, nét sai và nét ngoài phân phối. Dùng mẫu đã biết nhãn, ghi lớp mong đợi, lớp dự đoán và trạng thái từ chối riêng. Thử các cặp dễ nhầm 3/E, 5/sấm, 4/tam giác, 2/gợn sóng nếu model có lớp số. Kết quả đúng điều khiển đúng mục tiêu; lớp hoặc công cụ đo chưa có ghi THIẾU. | |
| Gửi kết quả thắng/thua | Dùng hồ sơ thử riêng. Chụp `GET /players/{id}/stats` trước và sau từng lượt, đối chiếu `POST /players/{id}/runs` trả 201 và nội dung map, stage, won, điểm, sao, thời lượng, nét và zombie. Tổng lượt tăng theo số lượt gửi; lượt thua không thay điểm tốt nhất. | |
| Tiến độ map/stage | Thắng hai màn cùng số stage ở hai map khác nhau; mở lại game và đọc `GET /players/{id}/progress` cùng `stats.best`. Hai mục độc lập, khóa mở màn và điểm cao nhất đúng theo map/stage; `level = (map - 1) × 6 + stage`. Với request cũ chỉ có level, kiểm tra nó ghi về map 1. | |
| Offline rồi gửi lại | Chụp stats ban đầu, tắt mạng, chơi thắng/thua, đóng rồi mở lại game khi vẫn offline. Bật mạng và kích hoạt lần gửi theo tài liệu theo dõi người chơi. Kiểm tra hàng đợi còn sau khi khởi động lại, được gửi theo thứ tự và thoát hàng đợi sau phản hồi thành công; đối chiếu mức tăng trên server. Thử timeout sau khi server có thể đã nhận và ghi nhận trùng nếu có theo giới hạn đã biết. | |

## 5. Số liệu trước khi chốt cân bằng

Theo mục 13, cho 2–3 người thử trên Android thật, mỗi người chơi 3 lượt ở 1-1 và 3 lượt ở một màn có level ký hiệu 5–6. Màn đối chứng cụ thể, phiên bản model, mục tiêu FPS và công cụ đo FPS trên thiết bị: THIẾU. So sánh với giả định mục 9 sau khi có số đo.

| Chỉ số | Cách lấy và đối chiếu | Kết quả |
|---|---|---|
| Thời gian hiệu dụng mỗi nét | Tính `duration_s / strokes_total` cho từng lượt có ít nhất một nét. Đây là thời gian chơi chia số nét, gồm cả thời gian chờ trong lượt. Lượt không có nét ghi THIẾU cho phép đo này. Lấy các trường từ payload gửi; trên `/stats` tính số chênh `total_playtime_s` và `strokes_total` giữa hai snapshot nếu chỉ có một lượt được ghi vào khoảng đó. | |
| Tỉ lệ sai trong gameplay | Tính `1 - strokes_correct / strokes_total` với mẫu số khác 0. Đối chiếu chênh `strokes_correct` và `strokes_total` trên `/stats`; lưu `mistakes` từ payload riêng. Chỉ số này không thay cho tỉ lệ nhận dạng sai trên các nét có nhãn chuẩn. | |
| FPS khi có 26 zombie đồng thời | Dùng công cụ đo frame time trên Android thật, chọn khoảng thực sự có 26 zombie sống đồng thời; xác nhận số lượng từ bộ đếm hoặc video. Ở 3-5, 26 zombie là tổng đội hình, nên nếu chưa tái hiện được 26 con cùng lúc thì ghi THIẾU. Lưu FPS trung bình, frame time và cấu hình thiết bị theo cùng khoảng thời gian. `/stats` không trả FPS. | |

Trong Editor, lấy `events.jsonl` và ảnh nét từ `.utmp/gameplay-traces/` theo con trỏ `latest.txt`. Dùng `level_start` để phân đoạn theo lượt. Nối `gesture_submitted → recognition_result → cast_received → projectile_hit` qua `gestureId`, `castId`, `projectileId` để giải thích các lần sai, từ chối hoặc trúng mục tiêu. Dùng `elapsed` và `frame` để căn mốc sự kiện, không dùng log theo sự kiện làm phép đo FPS. Theo [hướng dẫn GameplayTrace](gameplay-tracing.md), trace này chỉ chạy trong Editor. Trên Android dùng video, log thiết bị và dữ liệu backend. `/stats/overview` là tổng hợp toàn hệ thống, không dùng để tính số liệu cho một lượt.

## 6. Mẫu ghi bằng chứng

Mỗi lượt dùng một thư mục `docs/evidence/test-plan/<ngay-YYYY-MM-DD>/<ma-ca>-<ma-luot>/`. Các đường dẫn dưới đây là mẫu để điền khi có bằng chứng. Xóa API key, header xác thực và dữ liệu nhận diện trước khi chia sẻ.

| Trường | Nội dung |
|---|---|
| Mã ca, màn, lượt | THIẾU |
| Người thử, thời điểm và múi giờ | THIẾU |
| Build SHA, môi trường và model | THIẾU |
| Bước thực hiện và mốc thời gian lỗi | THIẾU |
| Ảnh | THIẾU — `docs/evidence/test-plan/<ngay>/<ma-ca>-<ma-luot>/screenshot.png` |
| Video | THIẾU — `docs/evidence/test-plan/<ngay>/<ma-ca>-<ma-luot>/capture.mp4` |
| Log | THIẾU — `docs/evidence/test-plan/<ngay>/<ma-ca>-<ma-luot>/events.jsonl` hoặc `android-log.txt` trong cùng thư mục |
| Snapshot backend | THIẾU — `stats-before.json`, `stats-after.json` và `progress.json` trong cùng thư mục |
| Kết quả | |
| Ghi chú | |

## 7. Hồi quy sau cập nhật

| Mục tiêu | Các bước | Kết quả mong đợi | Kết quả |
|---|---|---|---|
| Sát thương tại va chạm | Vẽ đúng ký hiệu cho một mục tiêu bằng đạn thẳng rồi đạn vòng cầu. Tạm dừng hoặc đối chiếu trace tại phóng và trúng, lặp với đòn kết liễu. | Máu, ký hiệu và hiệu ứng kết liễu giữ nguyên lúc phóng, chỉ cập nhật khi đạn chạm; splash chỉ áp dụng một lần. | NOT RUN |
| Lá sen và chuyển làn | Vào map 4, đưa nấm xuống làn nước bằng I/two/three/four/five rồi chuyển tiếp. Quan sát cây và lá sen riêng. | Cây đổi đúng làn, lá sen giữ vị trí trên làn nước. Chữ số không xuất hiện trên zombie. | NOT RUN |
| Sương mù | Ở 4-4 và 4-6, theo dõi ký hiệu ở hai phía ranh giới, sau đó kích hoạt pha sương boss. | Vùng trái 60% cho thấy ký hiệu khi sương nền bật; pha boss che toàn sân trong 3 giây rồi trở về luật nền. | NOT RUN |
| Thông số chọn cây | Mở 1-6, 3-5 và 5-5. So tên, thông số hiển thị và lựa chọn hợp lệ với PlantData; xác nhận cây xuất hiện trong màn. | Số lựa chọn và thông số khớp dữ liệu, cặp bắt buộc không thể chọn sai kiểu. | NOT RUN |
| Nhận dạng 19 lớp | Dùng APK thật vẽ 15 ký hiệu và 2–5. Đối chiếu nhận dạng, từ chối và lệnh làn. Kiểm tra scene với ngưỡng prob 0,70 và dist 0,35. | Ký hiệu thường chọn mục tiêu, số 2–5 chỉ chuyển làn; mẫu không đạt ngưỡng bị từ chối. | NOT RUN |
| FPS và tổng hợp Azure | Chạy tải khoảng 26 zombie đồng thời, xác nhận số thực và ghi frame time trên thiết bị. Chụp `/stats/overview` trước/sau một lượt và gửi lại sau khi offline. | Có số đo cùng cấu hình thiết bị; tổng lượt và wins thay đổi phù hợp dữ liệu gửi trong cửa sổ thử cô lập. Ngưỡng FPS đạt: THIẾU. | NOT RUN |

## 8. Kiểm thử tự động trong Unity (batchmode)

Dùng Unity 6000.5.8f1 và một bản sao project. Chạy từng entry point với `-batchmode -projectPath <unity> -executeMethod <entry-point> -logFile <log>`. Kiểm tra điều kiện riêng trong mã trước khi chạy: `RunJsonSelfTest` cần backend thử, nhóm AI cần ONNX và metadata. Các runner gameplay có thể tự vào Play Mode, vì vậy để runner điều khiển thoát nếu cần. CX-6 chưa chạy Unity. Cột cuối ghi tình trạng log mới nhất của vòng AG-15/AG-16; các bằng chứng lịch sử ở docs/evidence vẫn giữ nguyên.

| Nhóm | Mục đích | Giá trị -executeMethod | Kết quả lần chạy gần nhất |
|---|---|---|---|
| `AiStrokeGameplayCheck` | Replay nét vẽ và luồng nhận dạng | `PlantTouchZombie.EditorTools.AiStrokeGameplayCheck.Run` | **PASS** (AG-25, GPU D3D12, ONNX `7c1ddf...1675`, 13/15 chuẩn, `laneCmd=5`, `tapRej=True`, `totalMs 120–161 ms`) |
| `AnimatedZombieGameplayCheck` | Kiểm tra 30 màn rig, `GargantuarThrow`, `HouseEntry`, `FireSplash` | `PlantTouchZombie.EditorTools.AnimatedZombieGameplayCheck.Run` | **PASS** (AG-25) |
| `ArmorDropSelfTest` | Rớt giáp và giữ ký hiệu cho 5 loại giáp + Basic | `PlantTouchZombie.Editor.ArmorDropSelfTest.Run` | **5/5 PASS** (AG-25) |
| `AudioSelectionSelfTest` | Chọn nhạc và âm thanh môi trường | `PlantTouchZombie.Editor.AudioSelectionSelfTest.Run` | **6/6 PASS** (AG-25) |
| `AudioSettingsSelfTest` | Đồng bộ tắt tiếng, âm lượng PlayerPrefs, crossfade, parse `/stats`, format UI Thống kê, Cloud status | `PlantTouchZombie.Editor.AudioSettingsSelfTest.Run` | **9/9 PASS** (AG-25) |
| `BakedZombieIntegrationCheck` | Kiểm tra 30 màn với zombie baked và rơi đầu | `PlantTouchZombie.EditorTools.BakedZombieIntegrationCheck.Run` | **NGỪNG DÙNG** (thư mục `Assets/PvZBakedSymbols` đã gỡ ở PR #44/#47) |
| `DeferredHitSelfTest` | Sát thương khi đạn chạm | `PlantTouchZombie.Editor.DeferredHitSelfTest.Run` | **5/5 PASS** (AG-19) |
| `FogTargetingSelfTest` | Chặn bắn zombie ẩn ký hiệu trong sương vùng | `PlantTouchZombie.Editor.FogTargetingSelfTest.Run` | **4/4 PASS** (AG-21, sau cập nhật fixture xóa `_dazeUntil`) |
| `HeroFiringRulesSelfTest` | Chọn cây và mục tiêu hợp lệ | `PlantTouchZombie.Editor.HeroFiringRulesSelfTest.Run` | **8/8 PASS** (AG-19) |
| `LaneAlignmentSelfTest` | Căn làn nước, mái nhà và lá sen cố định | `PlantTouchZombie.Editor.LaneAlignmentSelfTest.Run` | **7/7 PASS** (AG-19) |
| `LobProjectileSelfTest` | Quỹ đạo và xử lý đạn vòng cầu | `PlantTouchZombie.Editor.LobProjectileSelfTest.Run` | **6/6 PASS** (AG-19) |
| `Map4FogSelfTest` | Hiển thị ký hiệu và lớp sương map 4 | `PlantTouchZombie.Editor.Map4FogSelfTest.Run` | **9/9 PASS** (AG-19) |
| `NoIOnLaneBoundSelfTest` | Loại I và chữ số khỏi bể ký hiệu ở màn laneBound | `PlantTouchZombie.Editor.NoIOnLaneBoundSelfTest.Run` | **5/5 PASS** (AG-19) |
| `P0FeedbackAndBudgetSelfTest` | Phản hồi, cue đỏ baked, 694 texture Android ETC2 | `PlantTouchZombie.Editor.P0FeedbackAndBudgetSelfTest.Run` | **5/5 PASS** (AG-21; C5 `694/694` hợp lệ gồm ngoại lệ kích thước default cho `olive.png`, `DuckyTube.png`, `Balloon.png`) |
| `PartALaneSelfTest` | Đổi làn và quy tắc nấm | `PlantTouchZombie.Editor.PartALaneSelfTest.Run` | **10/10 PASS** (AG-19) |
| `PartAPlantPickerSelfTest` | Quy tắc chọn cây | `PlantTouchZombie.Editor.PartAPlantPickerSelfTest.Run` | **6/6 PASS** (AG-19) |
| `PartBZombiesSelfTest` | Hành vi zombie đặc biệt | `PlantTouchZombie.Editor.PartBZombiesSelfTest.Run` | **10/10 PASS** (AG-19) |
| `PartCBossFogSelfTest` | Pha boss và sương | `PlantTouchZombie.Editor.PartCBossFogSelfTest.Run` | **8/8 PASS** (AG-19) |
| `PlantPickerLayoutSelfTest` | Bố cục màn chọn cây (16:9 & 20:9) | `PlantTouchZombie.Editor.PlantPickerLayoutSelfTest.Run` | **11/11 PASS** (AG-22) |
| `PlantScaleAndTrajectorySelfTest` | Kích thước cây và quỹ đạo đạn | `PlantTouchZombie.Editor.PlantScaleAndTrajectorySelfTest.Run` | **3/3 PASS** (AG-19) |
| `PlantStatsTextSelfTest` | Nội dung thông số cây | `PlantTouchZombie.Editor.PlantStatsTextSelfTest.Run` | **9/9 PASS** (AG-19) |
| `PvZBakedZombieImportCheck` | Kiểm tra asset zombie baked | `PlantTouchZombie.EditorTools.PvZBakedZombieImportCheck.Run` | **NGỪNG DÙNG** (`Assets/PvZBakedSymbols` đã gỡ) |
| `RoofWallAndGridSelfTest` | Bám mái Map 5, leo tường Map 3/4, lưới & scale hồ | `PlantTouchZombie.Editor.RoofWallAndGridSelfTest.Run` | **4/4 PASS** (AG-19) |
| `RunJsonSelfTest` | Payload lượt chơi và backend thử | `PlantTouchZombie.Editor.RunJsonSelfTest.Run` | NOT RUN ở AG-19 (cần backend cục bộ) |
| `SpeculativeRecognitionSelfTest` | Nhận dạng dự đoán trước, hủy nét 2, sương, cờ tắt, lệnh làn | `PlantTouchZombie.Editor.SpeculativeRecognitionSelfTest.Run` | **5/5 PASS** (AG-25) |
| `SymbolSlugMapperSelfTest` | Ánh xạ lớp nhận dạng | `PlantTouchZombie.Editor.SymbolSlugMapperSelfTest.Run` | **6/6 PASS** (AG-25) |
| `WaveGateSelfTest` | Điều kiện mở đợt zombie và tiến độ wave theo thời gian | `PlantTouchZombie.Editor.WaveGateSelfTest.Run` | **16/16 PASS** (AG-21) |
| `ZombieFaceGameplayCheck` | Hiển thị ký hiệu mặt zombie trong gameplay | `PlantTouchZombie.EditorTools.ZombieFaceGameplayCheck.Run` | NOT RUN riêng (đã kiểm 18 zombie rig trong [AG-19](evidence/unity-verify/all_18_zombies_lineup.jpg)) |

### Kiểm tra cũ phụ thuộc bộ ảnh baked

Hai entry point dưới đây vẫn tìm ảnh trong `Assets/PvZBakedSymbols`, thư mục đã bị xoá khỏi project Unity. Chạy chúng trên checkout hiện tại sẽ báo lỗi hoặc đánh dấu kiểm tra thất bại.

- `BakedZombieIntegrationCheck` gọi `BakedZombieAssetBuilder.Build()`. Builder vẫn đọc đường dẫn sprite cũ từ manifest và sẽ báo thiếu sprite.
- `PvZBakedZombieImportCheck` xác minh các ảnh theo đường dẫn cũ trong manifest và sẽ báo thiếu asset.

`P0FeedbackAndBudgetSelfTest` đã chuyển phần kiểm tra Android texture sang `Assets/ZombieAnimation` và `Assets/Resources/ArmorDrops`. Kiểm tra C5 đối chiếu `ETC2_RGBA8`, trạng thái override và giới hạn theo kích thước nguồn, gồm năm ngoại lệ (`Unarmored_BasicBody.png` 2048, `BossShark/rider_torso.png` 2048, `hidden_no_symbol.png` 512, `Classic/olive.png` 512 và `DuckyTube.png` 512). Đã biên dịch và chạy đạt **5/5 PASS** (C5 `693/693` hợp lệ) cùng toàn bộ **20/20** bộ self-test (`133/133 PASS`) và `AUDIT_FAILURES=0` ở vòng AG-20 ([bằng chứng AG-20](evidence/ag20/README.md)).

## B5 · Chu kỳ bước của Basic_Walk

`python tools/check_basic_walk.py` giải thứ tự 46 sprite từ clip, cắt theo rect trong metadata (tọa độ trên ảnh là `H - y - height`) và tìm các cụm màu nâu sẫm ở 24% dưới cùng mỗi frame. Biểu đồ ghi tâm ngang theo cụm thấp nhất và các cụm cao hơn. Khi hai giày chồng nhau, phép đo có thể gộp chúng thành một cụm.

Ảnh theo thứ tự phát và biểu đồ cho thấy hai lần đổi chân trước–sau, trong khoảng frame 3–10 và 28–36 (đánh số từ 1). Đây là chu kỳ hai bước. Giữ nguyên 24 mẫu/giây, khóa cuối ở 1,875 giây và mốc kết thúc clip ở 1,9166666 giây để giữ đủ frame cuối. [Ảnh 46 frame](evidence/basic-walk-contact-sheet.png) · [Biểu đồ tâm giày](evidence/basic-walk-shoe-centroids.png).
