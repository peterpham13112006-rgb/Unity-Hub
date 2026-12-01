# Công cụ import Sketchfab Island — thao tác thủ công trong Unity 6

Trạng thái bàn giao: CHỈ CHUẨN BỊ FILE/CÔNG CỤ. Chưa cài glTFast, chưa mở Unity, chưa import mô hình, chưa tạo scene/prefab và chưa render/test trong Editor.

## 1. Mở công cụ

1. Bạn mở dự án IslandSurvival3D trong Unity và dừng Play.
2. Để Unity nhận các file Editor mới và biên dịch. Bộ công cụ không tham chiếu namespace/assembly GLTFast nên không cần glTFast để kiểm tra mã của chính công cụ.
3. Mở **Tools > Floating Island Defense > Sketchfab Island Importer**.
4. Bấm **1. Verify original source files**. Công cụ kiểm SHA-256 của 47 file nguồn và đường dẫn buffer/ảnh.

Không cần chạy World Generator cũ hoặc tái tạo bản đồ hiện có.

## 2. Cài package do bạn chủ động chọn

- Công cụ mặc định đề xuất bản ổn định **6.19.0** của **com.unity.cloud.gltfast** từ Unity Registry.
- Package chỉ được yêu cầu cài khi bạn bấm **2. Install official Unity glTFast**. Bạn cũng có thể tự dùng Window > Package Manager > Add package by name.
- Đợi Package Manager hoàn tất và Unity hết biên dịch. Kiểm Console trước khi sang bước 3. Tương thích thực tế với 6000.6.7f1 vẫn cần phép kiểm tra này.
- Nếu package đã có, nút cài bị tắt và công cụ hiển thị phiên bản đang dùng. Công cụ không tự nâng/hạ phiên bản đó hoặc đổi Render Pipeline.
- Nút cài chỉ chấp nhận tên package chính thức cố định và chuỗi phiên bản ổn định dạng x.y.z; không nhận Git URL/registry bên thứ ba.

Tài liệu chính thức: [Installation](https://docs.unity3d.com/Packages/com.unity.cloud.gltfast@6.19/manual/installation.html), [Editor Import](https://docs.unity3d.com/Packages/com.unity.cloud.gltfast@6.19/manual/ImportEditor.html).

## 3. Import và tạo prefab/scene riêng

1. Bấm **3. Copy, import and create SketchfabIslandTest**.
2. Công cụ tạo một thư mục phiên bản mới ở `Assets/Experiments/FloatingIslandDefense/IssumTown_<UTC timestamp>/`.
3. Bộ source được chép byte-for-byte vào `Source/`, giữ nguyên scene.gltf, scene.bin, textures/ và license.txt; từng file được đối chiếu checksum. File gốc không bị sửa.
4. glTFast import bản sao. Công cụ tạo `IssumTown.prefab` từ prefab import, giữ nguyên hierarchy/skin/TRS và chỉ thêm wrapper căn tâm phía ngoài. Scale gốc được giữ.
5. Lần đầu tạo `Assets/Scenes/SketchfabIslandTest.unity`. Nếu tên đó đã tồn tại, scene mới cùng tên được lưu trong thư mục phiên bản mới; không ghi đè scene đã có.
6. Scene mới có camera bao toàn đảo, ánh sáng trung tính ấm nhẹ và ambient riêng. Không gắn nhân vật/controller/HUD hay gameplay cũ vào bản đồ thử.
7. Scene được tạo additive, lưu đúng scene mới rồi đóng; scene bạn đang làm được trả lại làm active. Các scene cũ không bị tự lưu hoặc thay thế.

`ImportRun.json` trong thư mục phiên bản ghi đường dẫn scene/prefab, số lượng mesh/material, phiên bản package, cảnh báo/lỗi ghi trong lúc import, bounds và các hash được bảo vệ. Nếu import lỗi, có `IMPORT_FAILED.txt`; giữ thư mục này để xem nguyên nhân. Thông báo tạo scene không đồng nghĩa đã qua kiểm tra hình ảnh.

## 4. Mở và kiểm tra thực tế

1. Bấm **4. Open the created test scene**. Unity có thể hỏi xử lý các thay đổi chưa lưu ở scene đang mở; bạn tự chọn phù hợp. Công cụ không tự quyết định lưu bỏ thay đổi đó.
2. Scene test cần là scene duy nhất đang load để ảnh chụp không lẫn bản đồ cũ.
3. Nhìn đảo trong Scene/Game. Có thể bấm Play để xem camera, nhưng công cụ kiểm tra bên dưới chạy ngoài Play.
4. Bấm **5. Validate scene + capture four views**.
5. Báo cáo và 4 ảnh PNG 1600×900 được ghi vào `<thư mục dự án>/SketchfabReports/<thư mục phiên bản>/<UTC timestamp>/`. Explorer mở đến vị trí báo cáo khi thao tác hoàn tất.

Công cụ kiểm:
- MeshFilter/SkinnedMeshRenderer có mesh, submesh/index và material references.
- Shader tồn tại, được hỗ trợ và không báo shader-error; texture đang gắn được đối chiếu với 44 ảnh nguồn theo đường dẫn/tên.
- Số renderer/material/skin so với baseline 637/48/1.
- Các local transform và thứ tự con của bản đặt trong scene so với prefab đã import; các file prefab/script/component bị missing.
- Bounds, renderer ngoài frustum, ảnh có dấu hiệu trống hoặc nhiều pixel giống màu magenta.
- Hash file nguồn, scene cũ, controller, prefab/model nhân vật và cấu hình pipeline được theo dõi.
- Cảnh báo/lỗi Unity phát trong thời gian thao tác. Không xóa Console và không tuyên bố lịch sử Console trước đó sạch lỗi.

Lưu ý khi đọc báo cáo:
- `actualUnityInspection` chỉ thành true sau khi **bạn** chạy lệnh kiểm tra trong Unity.
- `structuralChecksPassed` chỉ nói về các kiểm tra cấu trúc đã chạy và cần đủ texture bindings được chứng minh. Nếu importer đổi tên/chuyển đổi texture, trạng thái có thể còn chờ xác minh dù ảnh nguồn đã có.
- `visualReviewRequired` luôn true: bạn phải xem ảnh để xác nhận màu sắc, transparency, đầy đủ nhà/cây/công trình và vị trí. Ảnh magenta là dấu hiệu cần xem, không tự kết luận mọi vật màu tím đều là shader lỗi.
- Trạng thái đúng/không đúng của màu, toàn cảnh và các chi tiết khuất không được suy ra chỉ từ số mesh.

## 5. Kiểm tra khả năng collider

- Validation tạo tối đa 3 collider static tạm trên các mesh lớn, readable, thử raycast vào tam giác rồi xóa đúng các object/mesh tạm đó. Không sửa mesh nguồn. Kết quả có trong `colliderProbes`.
- Probe này chỉ đánh giá khả năng tạo collider trên mẫu đã thử; không chứng nhận toàn đảo đã đi lại được hoặc đã có NavMesh.
- Để tạo collider thật: trong **scene test**, chọn đúng các object đất/đường/cầu/bậc thang, rồi bấm **Add static colliders to selected test-scene objects**.
- Không chọn root toàn đảo nếu chưa phân loại mesh. Công cụ bỏ qua mesh không readable, object tắt, vật liệu transparent, mesh skinned và Rigidbody dynamic. Không tự đoán walkability từ các tên Plane/Cube.
- Nếu mesh không readable, bật Read/Write trên **bản import dẫn xuất** theo tùy chọn importer rồi import lại bản đó; không chỉnh file Sketchfab gốc.
- Sau khi xem và chấp nhận colliders, Ctrl+S để lưu **scene test**. Có Undo cho thao tác thêm collider.
- Chưa bake NavMesh, chưa sửa Player Controller và chưa chuyển gameplay sang Floating Island Defense.

## 6. Checklist của bạn

- [ ] Console không có lỗi C# khi nạp bốn file công cụ.
- [ ] glTFast cài/resolve và biên dịch được với Unity 6000.6.7f1.
- [ ] Scene test mở được, camera nhìn trọn đảo và đáy đảo.
- [ ] Có đủ 637 mesh renderer và 48 material; 44 ảnh nguồn được gắn/xác minh.
- [ ] Golem không mất skin/bind pose; các node không bị đổi local transform sau khi đưa vào scene.
- [ ] Bốn ảnh render không trống/hồng, các công trình không mất hoặc lệch. Xem cả góc bên và góc từ trên.
- [ ] Collider probe báo kết quả rõ ràng; vùng cần đi được chọn đúng và kiểm raycast thực tế.
- [ ] Mở lại scene đã lưu và kiểm lần nữa để bắt missing reference sau reload.
- [ ] File nguồn/scene cũ/controller/nhân vật/pipeline giữ nguyên theo checksum.

## 7. File công cụ

- SketchfabIslandWindow.cs: cửa sổ và các lệnh do bạn bấm; theo dõi yêu cầu Package Manager.
- SketchfabIslandImport.cs: bản sao source, prefab, scene, ánh sáng/camera và collider cho selection trong scene test.
- SketchfabIslandValidation.cs: kiểm tra references/hierarchy/shader/texture, capture bốn góc qua RenderPipeline render request và collider probes.
- SketchfabIslandData.cs: dữ liệu báo cáo, kiểm đường dẫn/checksum, bounds và log capture.
- SourceReference.json: hash của 47 file mô hình, baseline số lượng và danh sách file cần bảo vệ.

Không có startup hook, AssetPostprocessor tự động, bản đồ test giả hoặc runtime script gắn vào scene từ bộ công cụ này.

## 8. Kiểm tra đã làm khi chuẩn bị

- Kiểm tra tĩnh cú pháp và API của bốn file C# bằng Roslyn, dùng 385 reference metadata từ Unity 6.6 của dự án: không lỗi và không diagnostic API lỗi thời.
- Không Emit DLL, không mở Unity, không cài package, không chạy import, scene, collider hoặc render. Kết quả tĩnh không thay thế kiểm thử trong Editor.

Nguồn API render-request đối chiếu: [Unity RenderPipeline](https://raw.githubusercontent.com/Unity-Technologies/UnityCsReference/master/Runtime/Export/RenderPipeline/RenderPipeline.cs) và source URP 17.6 đang có trong project.
