# Island Life · Bản nộp Ngày 1

Scene khởi động là [IslandLifeFinal.unity](../Assets/Scenes/IslandLifeFinal.unity). Bản này lấy thị trấn Issum, FPS, minimap, địa hình ven biển, cửa, nội thất và các đảo từ IslandLifePlayable. Bản sao lưu trước triển khai nằm tại [Backups/IslandLifeFinal-before-20261118_214415](../Backups/IslandLifeFinal-before-20261118_214415/). SHA-256 của năm scene nguồn khớp bản sao lưu.

Khi kiểm tra ban đầu, Build Settings mở IslandSurvivalMain trước và cả IslandLifeCoastal lẫn IslandLifePlayable đều nằm ngoài danh sách. Bản Windows mới đóng gói IslandLifeFinal làm scene duy nhất. Nguyên nhân của các lần lỗi hiển thị bản đồ trước đây chưa được tái hiện.

## Chơi

1. Chọn **Trò chơi mới**. Dùng WASD, chuột, Space để nhảy. Theo dấu vàng đến trưởng làng và bấm F.
2. Nhặt ba thùng ở kho cạnh chợ. Bấm F ở quản cảng để giao đủ hàng và nhận 50 xu. Số hàng đã giao hiện tại bến.
3. Nhận dầu ở quản cảng. Châm dầu ở hải đăng, chờ hoàng hôn nếu cần, rồi bấm F để bật đèn. Có thể tự xoay camera xem tàu về. Khi tàu đến, màn hình tổng kết hiện ra và có thể sang Ngày 2.
4. Bấm J xem túi đồ và manh mối. Sau khi giao hàng, bấm V để theo dõi việc câu hai cá rồi bán tại chợ. Rương cạnh thuyền kéo lên bờ và ba địa danh trên đảo chính có thể được khám phá theo thứ tự bất kỳ.
5. Esc mở tạm dừng. Game tự lưu các mốc nhiệm vụ, túi đồ, xu, khám phá và trạng thái tàu/đèn vào ô riêng của scene Final. Tạm dừng hoặc thoát game lưu thêm vị trí và giờ. Nếu lưu trong nội thất, lần tải sau đặt người chơi tại lối vào ngoài trời. **Trò chơi mới** bắt đầu lại ô lưu này.

## Kiểm tra và build

- Dùng trực tiếp Unity Editor 6000.6.7f1. Menu **Tools → Island Life → Final** có lệnh mở scene, kiểm tra Play Mode và build Windows x64.
- [Báo cáo Play Mode](../SketchfabReports/FirstDay/FinalPlayLast.txt) kiểm tra giao thiếu/đủ, chống nhận thưởng lặp, Continue giữa nhiệm vụ, thắp đèn sớm, Continue lúc tàu đang về, tổng kết, Ngày 2 và lưu các việc phụ. Bài test đặt nhân vật tại các mốc để kiểm tra logic. Tuyến đi bộ được kiểm tra riêng bằng collider mặt đất và NavMesh.
- Kiểm tra khởi động NavMesh xác nhận 25 agent cư dân và động vật có điểm hợp lệ. Unity Search gặp một ngoại lệ lập chỉ mục trong Editor của bản sao kiểm thử. Báo cáo ghi ngoại lệ này riêng với lỗi runtime.
- [Báo cáo build](../SketchfabReports/FirstDay/FinalBuildLast.txt) ghi đường dẫn exe, dung lượng và số cảnh báo. Khi đóng gói, giữ IslandLife_Data, MonoBleedingEdge, D3D12, các tệp runtime và Issum-Credits.txt cùng thư mục với exe. Thư mục có hậu tố ButDontShipItWithYourGame là dữ liệu debug của Unity.
- [Bản Windows bàn giao](../Builds/IslandLifeFinal-20261118_153250_053/IslandLife.exe) đã khởi động ngoài Editor vào đúng scene. Chẩn đoán xác nhận một camera FPS, một AudioListener, 638 renderer thị trấn, 0 lỗi runtime quan sát được và không có cảnh báo agent ngoài NavMesh trong log standalone. Bản build báo 517 cảnh báo, gồm shader của package. Log khởi động vẫn báo một số hiệu ứng hậu kỳ URP tùy chọn bị strip và kết nối Unity Analytics thất bại.

## Phần còn lại

- Chưa đi bộ toàn tuyến bằng bàn phím trong standalone và chưa đo FPS/draw calls theo từng địa điểm.
- Các điểm giao việc dùng mô hình có sẵn và lời thoại theo tiến độ. Chuyển động của cư dân dùng hệ lịch sinh hoạt có sẵn. Chưa gắn bộ clip riêng cho trưởng làng, ngư dân và người bán cá.
- Dùng âm thanh hoàn thành có sẵn trong dự án. Cảnh tàu về chưa có còi tàu.
- Bơi/lặn FPS, điều khiển thuyền, mở rộng nghề, kinh tế, Random Life và phòng thủ vẫn thuộc phạm vi phát triển tiếp. Ngày 2 duy trì trạng thái và cho phép tiếp tục khám phá.

## Mã triển khai

- FirstDay.cs và FirstDay.FinalRoute.cs xử lý nhiệm vụ, túi đồ Ngày 1, menu, tổng kết và Continue.
- CoastalFieldNotes.cs lưu mẫu khảo sát. HarborLife.cs đồng bộ chuyến tàu với hải đăng. IssumFirstPersonView.cs xử lý con trỏ cùng menu tiếng Việt.
- FirstDayFinalTools.cs và FirstDayFinalPlayTest.cs tạo scene, kiểm tra dữ liệu và build. LighthouseBeam.shader dựng luồng sáng URP.
