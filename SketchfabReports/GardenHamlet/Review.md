# Cụm nhà ven vườn — chờ người dùng xác nhận “đạt”

Ngày bàn giao 20/11/2026, múi giờ Asia/Bangkok. Phạm vi là một cụm đã duyệt trong IslandLifeFinal, ô X 38–48, Z −18 đến −7, và tuyến đường vòng từ spawn tới cụm. Chưa ghi PROGRESS.md, chưa bắt đầu khu tiếp theo.

## Kết quả đặt cụm

| Thành phần | Số lượng và vị trí |
|---|---|
| Nhà có cửa và nội thất | 3 prefab mới, Nhà vườn A tại X/Z 39,9/−15,2; B 43/−15,5; C 46,2/−15,1 |
| Vườn cảnh quan | 3 luống tại X 42,1; 43,25; 44,4, cùng Z −9,25; mỗi luống nghiêng theo nền, có 5 mầm cây trang trí |
| Cây | 1 NormalTree_1 tại 40,2/−17,1 và 1 PalmTree_1 tại 47,2/−16,9 |
| Tầng thấp | 4 Bush_Small ở mép sau nhà và 8 Grass_Small ở mép đối diện đường |
| Đường | Đường trong cụm dài 10 m, rộng danh nghĩa 1,4 m, từ 38/−12,8 tới 48/−12,8; tuyến tiếp cận rộng danh nghĩa 1 m |

Nhà A dịch 0,2 m và C dịch 0,4 m về phía sau so với tâm lấy mẫu khảo sát, trong cùng ranh giới, để giữ hiên ngoài lối đi. Mỗi nhà có đế đá xuống dưới mặt đất, hiên và dốc rộng 0,65 m. Công cụ từ chối dốc hiên vượt 38°, trong khi controller hiện có cho phép 45°. Các vật mới được gom dưới `Issum Garden Hamlet`. Seed 191126 được lưu trong GardenHamletLayout, cùng ranh giới và tuyến tiếp cận.

Nguồn nhà là House_4_AO.001_0, .003_0 và .004_0 có thật trong làng. Công cụ tạo ba prefab riêng, tái sử dụng IssumDoorBuilder, IssumDoor, IssumDoorInteraction, IssumInteriorDesign và IssumRoomEntrance. Nội thất dùng cơ chế chuyển phòng sẵn có. Không thay prefab làng gốc. Các luống dùng FarmingPlot_Base nhưng bỏ CropPlot trên instance mới, vì tương tác gieo trồng chưa thuộc lượt này. Không thêm NPC hay nhiệm vụ.

Đường đất được phân vật liệu trên bản sao mesh hiển thị của đảo chính. Các tam giác chia nhỏ vẫn nằm trên cùng mặt phẳng của tam giác nguồn. Không đặt một tấm đường chồng lên mặt đất. MeshCollider vẫn tham chiếu Coast_0 nguyên bản; không sửa cao độ, mesh nguồn dùng chung, nước, làng hoặc kiến trúc thành. Cỏ và bụi không có collider; hai cây mới chỉ có collider thân.

## File đã đổi và mốc phục hồi

- Scene `D:/SQL/DUANLON/IslandSurvival3D/Assets/Scenes/IslandLifeFinal.unity`.
- Hai file mới `Assets/Scripts/Environment/GardenHamletLayout.cs` và `Assets/Editor/SketchfabIslandTools/IslandLifeGardenHamletTools.cs`, kèm .meta.
- Tài sản mới dưới `Assets/IslandLifeFinal/GardenHamlet/Generated/Pass-20261119_171143_258`, gồm 3 prefab nhà, mesh và vật liệu nội thất sinh riêng. Toàn bộ 82 file chuyển, kể cả .meta và Scene, có SHA-256 trong TransferManifest.json.
- Bản trước sửa tại `D:/SQL/DUANLON/IslandSurvival3D/Backups/GardenHamlet-before-20261119_235930`, gồm Scene/.meta, bản controller, báo cáo FPS và hash của các Scene cùng mesh gốc. Thư mục AddedToolsBeforeTransfer giữ hai công cụ mới ở thời điểm trước chuyển asset.

Để hoàn tác cụm, dừng Play và giữ lại mọi chỉnh sửa mới của bạn trước. Sao chép IslandLifeFinal.unity và .meta từ mốc trên về Assets/Scenes, rồi mở lại Scene trong Editor hiện tại. Thao tác này khôi phục luôn mesh hiển thị và danh sách cửa trước sửa. Hai công cụ cùng tài sản sinh mới có thể giữ trên đĩa vì không tự chạy và Scene cũ không tham chiếu chúng. Không cần xóa asset hàng loạt.

Đối chiếu tài liệu Scene trước/sau cho thấy không xóa đối tượng cũ. Chỉ 4 tài liệu cũ thay đổi: SceneRoots thêm một root; IssumDoorInteraction thêm 3 cửa; MeshFilter đảo chính đổi mesh hiển thị; MeshRenderer đảo chính thêm vật liệu đất. 92 tài liệu mới thuộc root cụm, instance và override của chúng. Sáu Scene khác, Coast_0 nguồn, PlayerController, IssumFirstPersonView, FirstDay.FinalRoute và FPSRuntimeObservation.json đều khớp hash trước sửa. Ba khóa lưu game độc lập của bản Windows khớp fingerprint trước khảo sát. Không lưu dữ liệu thử vào save của người dùng.

## Kiểm tra đã chạy

Unity 6000.6.7f1, URP 17.6.0. Dùng bản sao vật lý độc lập `D:/SQL/DUANLON/Backups/IslandLifeFinal-QA-20261118`, không chạy batchmode trên dự án chính đang có phiên Editor giữ project.

| Kiểm tra | Kết quả |
|---|---|
| Dựng lại hai lần cùng seed | Cùng vị trí, tỷ lệ, góc xoay và số lượng; chỉ một cụm trong Scene |
| Đi giữa tuyến từ spawn, qua xóm, tới 3 hiên rồi quay về | 218,71 m; đủ các waypoint; mở, vào phòng, ra và đóng cả 3 cửa |
| Đi lệch +0,4 m và −0,4 m trên tuyến, cả hai chiều | 191,16 m và 192,88 m; hoàn thành |
| Runtime của lượt đi | 0 lỗi được ghi trong cửa sổ kiểm thử; 3/3 cửa đạt |
| Nạp lại Scene đã lưu, sau khi trả controller QA về mã nguồn gốc | Đúng một cụm; 3 prefab còn liên kết; 0 missing script, 0 material/shader null hoặc error shader trong cụm; đủ tham chiếu 3 cửa và phòng |
| Collider địa hình | Vẫn đúng originalGroundMesh |
| Chuyển bản kiểm tra vào dự án chính | 82/82 file khớp SHA-256, Scene chính và QA cùng hash 9FA7A4E8C47F63530AA0240A6BD0303D0BA7DE06814727F434007CC147DB47E3 |

Phép đi thử dùng trục input tự động đưa vào PlayerController.Update/HandleMovement thực trên bản QA; gia tốc, trọng lực và CharacterController.Move vẫn chạy. Kiểm tra cửa gọi hàm tìm prompt, TryToggle và Traverse của hệ hiện có. Chưa xác nhận thao tác bàn phím F bằng tay hoặc standalone. Đã gỡ các script kiểm thử tạm khỏi QA và trả PlayerController về bản gốc; các móc thử không có trong dự án chính.

Ảnh trước/sau dùng cùng camera, thông số chiếu và ánh sáng 13:00 trong QA. Ảnh “before” được tái dựng lúc Play bằng cách ẩn riêng root mới và trả renderer đất về mesh/vật liệu nguyên bản; không lưu Scene hay save. Ảnh không có lớp HUD OnGUI. Có đủ góc trên cao, đầu tuyến nhìn ra biển và cuối tuyến nhìn về thành, tên file `garden-hamlet-before/after-overview/entry/towers.png` trong thư mục báo cáo này.

## Giới hạn và vấn đề còn lại

- Lượt QA có lỗi Editor Search có sẵn `ArgumentOutOfRangeException: Index was out of range...` tại `UnityEditor.Search.SearchDatabase.EnumerateAll` / `IndexationOnStartup`, tách khỏi lỗi runtime. Còn warning API cũ và thông báo mạng/licensing; không xử lý trong lượt xây cụm.
- Log của phiên Editor chính xác nhận import tài sản và hoàn tất chu kỳ refresh. Công cụ điều khiển không còn thấy cửa sổ Unity chính sau import dù tiến trình còn chạy. Chưa quan sát lại Console chính sau đó, không kết luận Console chính sạch và không mở phiên Editor thứ hai trên project đang khóa.
- Tuyến NavMesh tắt qua làng từng vướng collider vẫn còn. Dùng tuyến vòng đã kiểm tra, không thay điều hướng NPC trong lượt này.
- Chưa bake đường NPC tại cụm, chưa kiểm tra NPC qua dốc hiên. Lối vào nhà là điểm hẹp cần xem lại ở lượt NPC.
- Vườn hiện là cảnh quan. Chưa thêm cư dân, nhiệm vụ hoặc ghi nhận mốc 100 NPC. Chưa build Windows và chưa thay bản .exe cũ.

## Checklist để người dùng duyệt

1. Trong Editor của IslandSurvival3D, dừng Play nếu đang chạy. Mở `Assets > Scenes > IslandLifeFinal` bằng nhấp đúp. Nếu có chỉnh sửa chưa lưu, lưu chúng vào bản riêng trước khi nạp lại Scene.
2. Chọn menu `Tools > Island Life > Garden Hamlet > 0 - Open and view cluster`. Menu này chọn `Issum Garden Hamlet` và đưa Scene View về tâm X/Y/Z 43/8/−12,8. Không chọn mục Build khi chỉ muốn xem. Menu được xác minh từ mã đã biên dịch; chưa bấm lại trên giao diện chính sau import.
3. Mở rộng root trong Hierarchy, chọn lần lượt Nhà vườn A/B/C và nhấn F để nhìn chân đế/hiên. Xoay Scene View nhìn ngang từng đầu dốc và từ trên xuống để xem bề rộng lối, vị trí luống, cây và tháp.
4. Mở Console bằng `Window > General > Console`, bấm Play ở thanh trên, chọn tab Game rồi `Trò chơi mới`. Dùng W/A/S/D và chuột. Đi theo đường đất vòng ngoài tới xóm: X/Z −21,82/−20 → 35/−20 → 35/−12,8 → 38/−12,8 → 48/−12,8. Tuyến dài khoảng 96 m một chiều ở tỷ lệ controller hiện tại; có thể theo dõi vị trí Transform của Player trong Inspector khi tạm dừng.
5. Đi hết đoạn rồi quay lại, thử hai mép và rẽ lên từng hiên. Nhìn cửa khi gần, nhấn F theo prompt để mở, đi qua cửa vào phòng rồi ra lại. Ở cuối đường quay về thành, kiểm tra vẫn nhận ra hàng tháp. Xem ba ảnh đối chiếu trong báo cáo để nhận vị trí.

- [ ] Ba nhà tiếp đất, không có khe hở hoặc mép hiên làm mắc capsule.
- [ ] Đi từ spawn tới cuối xóm và về được, thử cả hai mép đường.
- [ ] Cả 3 cửa mở/đóng và phòng vào/ra được khi thao tác bằng tay.
- [ ] Vườn, cây và bụi hợp bố cục; đường, biển và tháp đọc rõ ở tầm mắt.
- [ ] Ghi lại lỗi Console nếu có khi thử.

Chờ “đạt” hoặc “sửa: ...”. Sau “đạt” mới ghi kết quả đã chấp nhận vào PROGRESS.md và trình A–B cho mảng liền kề nối xóm sang ruộng/vườn cây. Giữ đường nội bộ Z −12,8 ±0,7 m, tuyến tiếp cận ±0,5 m, các dốc hiên và vùng đứng cửa khỏi cây/đá mới. Giữ hành lang ngắm từ cuối tuyến về hàng tháp; vùng luống nằm phía Z −9,25, cây nền nằm phía Z khoảng −17. Các khu khác cần một lượt duyệt riêng.
