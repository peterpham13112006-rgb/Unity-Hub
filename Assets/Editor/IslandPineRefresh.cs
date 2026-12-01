using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

// Apply/Supplement giữ transform và collider gốc của 30 cây đã thay.
// Ngoại lệ được duyệt cho đúng cây cuối: RelocateWithColliderLast có thể dời cả nhánh/collider <=1m
// nếu vượt mọi kiểm tra an toàn; ghi vị trí trước/sau vào JSON, không đổi shape hoặc bake NavMesh.
public static class IslandPineRefresh
{
 public const string RootName="Island Life • Thông cải thiện";
 public const string Art="Assets/IslandLifeFinal/PineRefresh";
 public const string Report="SketchfabReports/SkyWildlifeRefresh";
 const string Library="Assets/low-poly-nature-pack-1000-game-assets/source/Nature_Library_1087.glb";
 [Serializable] public class Replacement{public string originalId,originalName,replacement;public bool originalEnabled;public Vector3 ground;public float oldHeight,newHeight,widthScale;public bool colliderFreeVisualRelocation;public Vector3 originalGround;public float visualOffset;public bool colliderMovedTogether;public string originalNodeId,originalColliderId,colliderType;public Vector3 originalNodePosition,newNodePosition,nodeDelta;public int protectedNpcRoutes,protectedPointCount;}
 [Serializable] public class Result{public string source=Library;public int found,replaced,skipped;public List<Replacement> replacements=new();public List<string> notes=new();}

 public static void Apply()
 {
  if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetActiveScene().name!="IslandLifeFinal")throw new InvalidOperationException("Cần Scene IslandLifeFinal đang mở ở Edit Mode.");
  if(GameObject.Find(RootName)!=null)throw new InvalidOperationException("Nhóm thông đã có; dừng để tránh thay trùng.");
  var originals=Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).Where(r=>r.enabled&&r.gameObject.activeInHierarchy&&r.name.StartsWith("mff_tree_pine_",StringComparison.OrdinalIgnoreCase)).ToArray();
  if(originals.Length==0)throw new InvalidOperationException("Không tìm thấy renderer thông gốc mff_tree_pine_ đang bật.");
  var source=AssetDatabase.LoadAssetAtPath<GameObject>(Library);if(source==null)throw new FileNotFoundException("Chưa nhập được thư viện thiên nhiên có sẵn.",Library);
  var sources=source.GetComponentsInChildren<MeshFilter>(true);
  Mesh Read(string name){var f=sources.FirstOrDefault(t=>t.name==name||t.name.StartsWith(name+"_",StringComparison.Ordinal));if(f==null||f.sharedMesh==null)throw new InvalidDataException("Thiếu mesh có thật: "+name);if(f.sharedMesh.colors.Length!=f.sharedMesh.vertexCount)throw new InvalidDataException("Mesh thiếu màu đỉnh: "+name);return f.sharedMesh;}
  var nearSources=new[]{Read("tree_spruce_03"),Read("tree_spruce_05"),Read("tree_spruce_12")};var farSource=Read("tree_spruce_30");
  Directory.CreateDirectory(Art+"/Meshes");Directory.CreateDirectory(Art+"/Materials");Directory.CreateDirectory(Art+"/Prefabs");Directory.CreateDirectory(Report);AssetDatabase.Refresh();
  var shader=Shader.Find("IslandLife/Pine Vertex PBR");if(shader==null||ShaderUtil.ShaderHasError(shader))throw new InvalidDataException("Shader URP cho thông chưa biên dịch được.");
  var material=new Material(shader){name="Thông • màu lá và vỏ từ asset gốc",enableInstancing=true};material.SetFloat("_Smoothness",.10f);material.SetFloat("_WindStrength",.018f);AssetDatabase.CreateAsset(material,Art+"/Materials/Pine.mat");
  Mesh Unit(Mesh original,string name,Vector2 footprint){var mesh=Object.Instantiate(original);mesh.name=name;var b=mesh.bounds;float height=Mathf.Max(.001f,b.size.y);var verts=mesh.vertices;for(int i=0;i<verts.Length;i++){var p=verts[i];p-=new Vector3(b.center.x,b.min.y,b.center.z);p/=height;if(footprint.x>0){p.x*=footprint.x/(b.size.x/height);p.z*=footprint.y/(b.size.z/height);}verts[i]=p;}mesh.vertices=verts;mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Art+"/Meshes/"+name+".asset");return mesh;}
  var prefabs=new GameObject[3];for(int variant=0;variant<3;variant++){
   var near=Unit(nearSources[variant],"Spruce-"+variant+"-Near",Vector2.zero);var far=Unit(farSource,"Spruce-"+variant+"-Far",new Vector2(near.bounds.size.x,near.bounds.size.z));
   var go=new GameObject("Thông thiên nhiên • mẫu "+variant);MeshRenderer Level(string name,Mesh mesh){var child=new GameObject(name);child.transform.SetParent(go.transform,false);child.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=child.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.On;renderer.receiveShadows=true;return renderer;}
   var nearRenderer=Level("Tán chi tiết",near);var farRenderer=Level("Tán xa nhẹ hơn",far);var lod=go.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.08f,new Renderer[]{nearRenderer}),new LOD(.008f,new Renderer[]{farRenderer})});lod.fadeMode=LODFadeMode.None;lod.RecalculateBounds();prefabs[variant]=PrefabUtility.SaveAsPrefabAsset(go,Art+"/Prefabs/Spruce-"+variant+".prefab");Object.DestroyImmediate(go);
  }
  var root=new GameObject(RootName).transform;var result=new Result{found=originals.Length};
  var buildings=Object.FindObjectsByType<Renderer>().Where(r=>r.enabled&&IsBuilding(r)&&r.bounds.size.y>.2f&&r.bounds.size.x<35&&r.bounds.size.z<35).Select(r=>r.bounds).ToArray();
  var floors=IslandSouthwestGround.Floors();Physics.SyncTransforms();
  foreach(var old in originals.OrderBy(r=>GlobalObjectId.GetGlobalObjectIdSlow(r).ToString())){
   var bounds=old.bounds;if(bounds.size.y<.5f||bounds.size.y>12){result.skipped++;result.notes.Add("Giữ nguyên kích thước bất thường: "+old.name);continue;}
   var feet=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);float best=.65f;foreach(var floor in floors)if(floor.Raycast(new Ray(new Vector3(feet.x,65,feet.z),Vector3.down),out var hit,100)&&hit.normal.y>.60f){float delta=Mathf.Abs(hit.point.y-bounds.min.y);if(delta<best){feet.y=hit.point.y;best=delta;}}
   var go=(GameObject)PrefabUtility.InstantiatePrefab(prefabs[result.replaced%prefabs.Length],root);go.name="Thông cải thiện • "+old.name;go.transform.SetPositionAndRotation(feet,Quaternion.Euler(0,old.transform.eulerAngles.y,0));float height=bounds.size.y;go.transform.localScale=Vector3.one*height;
   float width=1;Bounds NewBounds(){var b=go.GetComponentInChildren<MeshRenderer>().bounds;foreach(var r in go.GetComponentsInChildren<MeshRenderer>())b.Encapsulate(r.bounds);return b;}
   bool TouchesHouse(){var b=NewBounds();b.Expand(new Vector3(.10f,0,.10f));return buildings.Any(h=>b.Intersects(h));}
   // Không dịch chuyển cây để né nhà; chỉ thu tán theo X/Z, hoặc giữ cây cũ nếu chân đã nằm trong nhà.
   for(int attempt=0;attempt<6&&TouchesHouse();attempt++){width*=.82f;go.transform.localScale=new Vector3(height*width,height,height*width);}
   if(TouchesHouse()){Object.DestroyImmediate(go);result.skipped++;result.notes.Add("Giữ nguyên vì chưa thể né nhà tại chỗ: "+old.name+" "+feet);continue;}
   old.enabled=false;EditorUtility.SetDirty(old);result.replacements.Add(new Replacement{originalId=GlobalObjectId.GetGlobalObjectIdSlow(old).ToString(),originalName=old.name,originalEnabled=true,replacement=go.name,ground=feet,oldHeight=height,newHeight=NewBounds().size.y,widthScale=width});result.replaced++;
  }
  File.WriteAllText(Report+"/Pines.json",JsonUtility.ToJson(result,true));File.WriteAllLines(Report+"/Pines.txt",new[]{"Nguồn: "+Library,"Found="+result.found+"; Replaced="+result.replaced+"; Kept="+result.skipped,"3 mẫu gần, 1 nguồn mẫu xa; LOD=0.08/0.008; không thêm collider, không sửa transform gốc.","Lá và vỏ giữ màu đỉnh của asset người dùng cung cấp; URP PBR, bóng đổ và gió ngọn nhẹ.","Chưa chạy Play hoặc benchmark FPS từ công cụ này."}.Concat(result.notes));
  if(result.replaced==0)throw new InvalidOperationException("Chưa thay được cây thông nào an toàn; cần xem Pines.txt.");
 }
 public static void RelocateWithColliderLast()
 {
  if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetActiveScene().name!="IslandLifeFinal")throw new InvalidOperationException("Cần IslandLifeFinal ở Edit Mode.");
  var root=GameObject.Find(RootName);if(root==null)throw new InvalidOperationException("Thiếu nhóm thông đã cải thiện.");var result=JsonUtility.FromJson<Result>(File.ReadAllText(Report+"/Pines.json"));var notes=new List<string>();
  void Write()=>File.WriteAllLines(Report+"/Pines-ColliderRelocation.txt",notes);
  var old=Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).SingleOrDefault(r=>r.enabled&&r.gameObject.activeInHierarchy&&r.name=="mff_tree_pine_2.005_0");if(old==null){notes.Add("Không có renderer còn bật của đúng cây cuối; không thay hoặc rải thêm.");Write();return;}
  var ownNode=old.transform.parent!=null&&old.transform.parent.name.StartsWith("mff_tree_pine_",StringComparison.OrdinalIgnoreCase)?old.transform.parent:old.transform;var own=ownNode.GetComponentsInChildren<Collider>(true);notes.Add("Cây="+old.name+"; ownNode="+ColliderPath(ownNode)+"; colliderCount="+own.Length);
  if(own.Length!=1||!own[0].enabled||!own[0].gameObject.activeInHierarchy||ownNode.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true).Length!=0){notes.Add("Giữ nguyên: cần đúng 1 collider đang hoạt động và không có NavMeshObstacle riêng.");Write();return;}
  if(ownNode.GetComponentsInChildren<Rigidbody>(true).Any(r=>!r.isKinematic)){notes.Add("Giữ nguyên: nhánh cây có Rigidbody động.");Write();return;}
  var body=own[0];var originalNodePosition=ownNode.position;var floors=new HashSet<Collider>(IslandSouthwestGround.Floors());var ownSet=new HashSet<Collider>(own);var oldBounds=old.bounds;var baseAt=new Vector3(oldBounds.center.x,oldBounds.min.y,oldBounds.center.z);
  bool GroundAt(Vector3 at,float expected,out Vector3 point){point=default;float best=.6001f;foreach(var c in floors)if(c is MeshCollider f&&f.Raycast(new Ray(new Vector3(at.x,65,at.z),Vector3.down),out var hit,100)&&hit.normal.y>.80f){float difference=Mathf.Abs(hit.point.y-expected);if(difference<best){best=difference;point=hit.point;}}return best<=.6f;}
  if(!GroundAt(baseAt,baseAt.y,out var originalGround)){notes.Add("Giữ nguyên: không xác minh được đất dưới chân cũ.");Write();return;}
  bool House(Collider c){for(var t=c.transform;t!=null;t=t.parent){string n=t.name.ToLowerInvariant();if(n.Contains("house")||n.Contains("vỏ nhà")||n.Contains("mô hình nhà")||n.Contains("nhà bổ sung")||n.Contains("nhà gỗ")||n.Contains("castle")||n.Contains("tường thành"))return true;}return false;}
  var probe=originalGround+Vector3.up*(oldBounds.size.y*.3f);var house=Object.FindObjectsByType<Collider>().Where(c=>c.enabled&&c.gameObject.activeInHierarchy&&!c.isTrigger&&!ownSet.Contains(c)&&!floors.Contains(c)&&House(c)).OrderBy(c=>{var p=c is MeshCollider mesh&&!mesh.convex?c.bounds.ClosestPoint(probe):c.ClosestPoint(probe);return (p-probe).sqrMagnitude;}).FirstOrDefault();
  if(house==null){notes.Add("Giữ nguyên: chưa xác minh được nhà gần nhất.");Write();return;}var away=Vector3.ProjectOnPlane(originalGround-house.bounds.center,Vector3.up);if(away.sqrMagnitude<.0001f){notes.Add("Giữ nguyên: không xác minh được hướng xa nhà.");Write();return;}away.Normalize();
  var protectedPoints=new List<Vector3>();var protectedLabels=new List<string>();void Protect(Vector3 p,string label){protectedPoints.Add(p);protectedLabels.Add(label);}var residents=Object.FindObjectsByType<FloatingIslandDefense.Residents.IssumResident>();int routeCount=0;
  if(residents.Length!=100){notes.Add("Giữ nguyên: số NPC hiện tại="+residents.Length+", chưa đủ cơ sở bảo vệ 100 tuyến.");Write();return;}
  foreach(var resident in residents){
   if(resident.home==null||resident.work==null){notes.Add("Giữ nguyên: NPC thiếu home/work: "+resident.name);Write();return;}
   var filter=new UnityEngine.AI.NavMeshQueryFilter{agentTypeID=resident.agent!=null?resident.agent.agentTypeID:0,areaMask=UnityEngine.AI.NavMesh.AllAreas};bool startOk=UnityEngine.AI.NavMesh.SamplePosition(resident.home.position,out var from,1.5f,filter);bool endOk=UnityEngine.AI.NavMesh.SamplePosition(resident.work.position,out var to,1.5f,filter);var path=new UnityEngine.AI.NavMeshPath();
   if(!startOk||!endOk||!UnityEngine.AI.NavMesh.CalculatePath(from.position,to.position,filter,path)||path.status!=UnityEngine.AI.NavMeshPathStatus.PathComplete){notes.Add("Giữ nguyên: không xác minh được tuyến home↔work của "+resident.name);Write();return;}
   Protect(from.position,"NPC "+resident.displayName+" home");Protect(to.position,"NPC "+resident.displayName+" work");for(int i=1;i<path.corners.Length;i++){float length=Vector3.Distance(path.corners[i-1],path.corners[i]);for(float s=0;s<length;s+=.18f)Protect(Vector3.Lerp(path.corners[i-1],path.corners[i],s/length),"NPC "+resident.displayName+" home↔work");}routeCount++;
  }
  var day=Object.FindAnyObjectByType<IslandLife.FirstDay>();if(day==null||day.notes==null){notes.Add("Giữ nguyên: thiếu dữ liệu nhiệm vụ/bến.");Write();return;}
  foreach(var t in new[]{day.guide,day.dockmaster,day.beacon,day.notes.player})if(t!=null)Protect(t.position,"Quest/dock "+t.name);foreach(var t in day.notes.landingPoints)if(t!=null)Protect(t.position,"Quest/dock "+t.name);
  var doors=Object.FindObjectsByType<FloatingIslandDefense.IssumDoor>();foreach(var door in doors.Where(d=>d.name.IndexOf("Castle-gate",StringComparison.OrdinalIgnoreCase)>=0)){Protect(door.threshold,"Gate "+door.name);Protect(door.threshold+door.outward*.4f,"Gate approach "+door.name);}foreach(var portal in Object.FindObjectsByType<FloatingIslandDefense.IssumRoomEntrance>())if(portal.door!=null&&portal.door.name.IndexOf("Castle-gate",StringComparison.OrdinalIgnoreCase)>=0&&portal.islandReturn!=null)Protect(portal.islandReturn.position,"Gate return "+portal.name);
  var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Prefabs/Spruce-"+(result.replaced%3)+".prefab");if(prefab==null)throw new InvalidDataException("Thiếu prefab thông có thật.");var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root.transform);go.name="Thông cải thiện • "+old.name;go.transform.rotation=Quaternion.Euler(0,old.transform.eulerAngles.y,0);float height=oldBounds.size.y,width=1;bool accepted=false;Vector3 finalGround=originalGround,delta=Vector3.zero;string blocker="";float bestMargin=float.NegativeInfinity;string bestRoute="";
  bool BodyClear(){foreach(var other in Physics.OverlapBox(body.bounds.center,body.bounds.extents,Quaternion.identity,~0,QueryTriggerInteraction.Ignore)){if(floors.Contains(other)||ownSet.Contains(other)||other.transform.IsChildOf(go.transform))continue;bool supported=body is BoxCollider||body is SphereCollider||body is CapsuleCollider||body is MeshCollider mc&&mc.convex;if(!supported||Physics.ComputePenetration(body,body.transform.position,body.transform.rotation,other,other.transform.position,other.transform.rotation,out _,out float distance)&&distance>.001f){blocker="Collider thân "+body.GetType().Name+" bounds="+body.bounds+" giao "+ColliderPath(other.transform)+" ("+other.GetType().Name+")";return false;}}return true;}
  try{
   foreach(float radius in new[]{.2f,.4f,.6f,.8f,1f}){foreach(float angle in new[]{0f,20f,-20f,40f,-40f,60f,-60f}){
    var candidate=originalGround+Quaternion.Euler(0,angle,0)*away*radius;if(!GroundAt(candidate,originalGround.y,out var feet))continue;var shift=feet-originalGround;if(shift.magnitude>1.0001f||doors.Any(d=>Vector2.Distance(new Vector2(feet.x,feet.z),new Vector2(d.threshold.x,d.threshold.z))<=.65f))continue;
    ownNode.position=originalNodePosition+shift;Physics.SyncTransforms();float protectedRadius=new Vector2(body.bounds.extents.x,body.bounds.extents.z).magnitude+.18f;
    int closest=-1;float minimum=float.PositiveInfinity;for(int pi=0;pi<protectedPoints.Count;pi++){var p=protectedPoints[pi];float distance=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(body.bounds.center.x,body.bounds.center.z));if(distance<minimum){minimum=distance;closest=pi;}}float margin=minimum-protectedRadius;if(margin>bestMargin){bestMargin=margin;bestRoute=protectedLabels[closest]+" at "+protectedPoints[closest]+"; candidate="+feet+"; minimum="+minimum.ToString("F3")+"; required="+protectedRadius.ToString("F3")+"; margin="+margin.ToString("F3");}if(minimum<=protectedRadius){blocker="Khoảng trống tuyến: "+protectedLabels[closest]+" at "+protectedPoints[closest]+"; minimum="+minimum.ToString("F3")+"; required="+protectedRadius.ToString("F3");ownNode.position=originalNodePosition;Physics.SyncTransforms();continue;}if(!BodyClear()){ownNode.position=originalNodePosition;Physics.SyncTransforms();continue;}
    go.transform.position=feet;foreach(float horizontal in new[]{1f,.85f,.7225f,.6141f,.5220f,.4437f}){go.transform.localScale=new Vector3(height*horizontal,height,height*horizontal);if(!CanopyPhysicsClear(go,height,floors,ownSet,out blocker))continue;accepted=true;width=horizontal;finalGround=feet;delta=shift;break;}
    if(accepted)break;ownNode.position=originalNodePosition;Physics.SyncTransforms();
   }if(accepted)break;}
   if(!accepted){notes.Add("Giữ nguyên: không có chỗ <=1m đủ khoảng trống cho collider, 100 tuyến NPC, nhiệm vụ, cửa và tán. Vướng cuối="+blocker);notes.Add("Best route clearance: "+bestRoute);return;}
   old.enabled=false;EditorUtility.SetDirty(old);EditorUtility.SetDirty(ownNode);if(PrefabUtility.IsPartOfPrefabInstance(old))PrefabUtility.RecordPrefabInstancePropertyModifications(old);if(PrefabUtility.IsPartOfPrefabInstance(ownNode))PrefabUtility.RecordPrefabInstancePropertyModifications(ownNode);result.notes.RemoveAll(n=>n.Contains(old.name));result.replacements.Add(new Replacement{originalId=GlobalObjectId.GetGlobalObjectIdSlow(old).ToString(),originalName=old.name,originalEnabled=true,replacement=go.name,ground=finalGround,oldHeight=height,newHeight=height,widthScale=width,originalGround=originalGround,visualOffset=delta.magnitude,colliderMovedTogether=true,originalNodeId=GlobalObjectId.GetGlobalObjectIdSlow(ownNode).ToString(),originalColliderId=GlobalObjectId.GetGlobalObjectIdSlow(body).ToString(),colliderType=body.GetType().Name,originalNodePosition=originalNodePosition,newNodePosition=ownNode.position,nodeDelta=delta,protectedNpcRoutes=routeCount,protectedPointCount=protectedPoints.Count});result.replaced++;result.skipped=Mathf.Max(0,result.found-result.replaced);
   notes.Add("Đã thay cây cuối và dời cả nhánh/collider cùng delta="+delta+"; độ dài="+delta.magnitude.ToString("F3")+"; collider="+body.GetType().Name+"; widthScale="+width.ToString("F3"));notes.Add("NodeId="+GlobalObjectId.GetGlobalObjectIdSlow(ownNode)+"; originalPosition="+originalNodePosition+"; newPosition="+ownNode.position);notes.Add("Bảo vệ "+routeCount+" tuyến NPC và "+protectedPoints.Count+" điểm; clearance bán kính bounds collider +0,18; không đổi shape collider, nhà hoặc NavMesh.");result.notes.AddRange(notes.Skip(1));File.WriteAllText(Report+"/Pines.json",JsonUtility.ToJson(result,true));File.WriteAllLines(Report+"/Pines.txt",new[]{"Nguồn: "+Library,"Found="+result.found+"; Replaced="+result.replaced+"; Kept="+result.skipped,"Cây cuối: dời cả nhánh và collider nếu đạt kiểm tra, xem Pines-ColliderRelocation.txt."}.Concat(result.notes));
  }finally{if(!accepted){ownNode.position=originalNodePosition;Physics.SyncTransforms();Object.DestroyImmediate(go);}Write();}
 }
 public static void RelocateLast()
 {
  if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetActiveScene().name!="IslandLifeFinal")throw new InvalidOperationException("Cần IslandLifeFinal ở Edit Mode.");
  var root=GameObject.Find(RootName);if(root==null)throw new InvalidOperationException("Thiếu nhóm thông đã cải thiện.");var result=JsonUtility.FromJson<Result>(File.ReadAllText(Report+"/Pines.json"));
  var old=Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).SingleOrDefault(r=>r.enabled&&r.gameObject.activeInHierarchy&&r.name=="mff_tree_pine_2.005_0");var notes=new List<string>();
  void Write(){File.WriteAllLines(Report+"/Pines-Relocation.txt",notes);}
  if(old==null){notes.Add("Không có renderer còn bật của đúng cây cuối; không tạo thêm.");Write();return;}
  var ownNode=old.transform.parent!=null&&old.transform.parent.name.StartsWith("mff_tree_pine_",StringComparison.OrdinalIgnoreCase)?old.transform.parent:old.transform;var ownColliders=ownNode.GetComponentsInChildren<Collider>(true);
  notes.Add("Cây: "+old.name+"; collider riêng trong subtree="+ownColliders.Length);
  // Chỉ được dời phần nhìn nếu cây gốc hoàn toàn không có collider riêng.
  if(ownColliders.Length>0){notes.Add("Giữ nguyên: không dời visual lệch collider gốc.");Write();return;}
  if(ownNode.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true).Any(o=>o.enabled)){notes.Add("Giữ nguyên: có NavMeshObstacle riêng đang bật.");Write();return;}
  var bounds=old.bounds;var origin=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);var floors=new HashSet<Collider>(IslandSouthwestGround.Floors());
  bool FloorAt(Vector3 at,out Vector3 point){point=default;float best=.6001f;foreach(var c in floors)if(c is MeshCollider floor&&floor.Raycast(new Ray(new Vector3(at.x,65,at.z),Vector3.down),out var hit,100)&&hit.normal.y>.80f){float delta=Mathf.Abs(hit.point.y-origin.y);if(delta<best){best=delta;point=hit.point;}}return best<=.6f;}
  if(FloorAt(origin,out var oldFeet))origin=oldFeet;
  bool IsHouse(Collider c){for(var t=c.transform;t!=null;t=t.parent){string name=t.name.ToLowerInvariant();if(name.Contains("house")||name.Contains("vỏ nhà")||name.Contains("mô hình nhà")||name.Contains("nhà bổ sung")||name.Contains("nhà gỗ")||name.Contains("castle")||name.Contains("tường thành"))return true;}return false;}
  var probe=origin+Vector3.up*(bounds.size.y*.3f);var house=Object.FindObjectsByType<Collider>().Where(c=>c.enabled&&c.gameObject.activeInHierarchy&&!c.isTrigger&&!floors.Contains(c)&&IsHouse(c)).OrderBy(c=>{var p=c is MeshCollider meshCollider&&!meshCollider.convex?c.bounds.ClosestPoint(probe):c.ClosestPoint(probe);return (p-probe).sqrMagnitude;}).FirstOrDefault();
  if(house==null){notes.Add("Giữ nguyên: chưa xác minh được collider nhà gần nhất.");Write();return;}
  var away=Vector3.ProjectOnPlane(origin-house.bounds.center,Vector3.up);if(away.sqrMagnitude<.0001f){notes.Add("Giữ nguyên: không xác minh được hướng ra xa nhà.");Write();return;}away.Normalize();notes.Add("Nhà gần nhất: "+ColliderPath(house.transform));
  var doors=Object.FindObjectsByType<FloatingIslandDefense.IssumDoor>().Select(d=>d.threshold).ToArray();var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Prefabs/Spruce-"+(result.replaced%3)+".prefab");if(prefab==null)throw new InvalidDataException("Thiếu prefab thông có thật.");
  var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root.transform);go.name="Thông cải thiện • "+old.name;float height=bounds.size.y;go.transform.rotation=Quaternion.Euler(0,old.transform.eulerAngles.y,0);bool accepted=false;float width=1;Vector3 acceptedFeet=origin;string blocker="";
  foreach(float distance in new[]{.2f,.4f,.6f,.8f,1f}){
   foreach(float angle in new[]{0f,20f,-20f,40f,-40f}){
    var candidate=origin+Quaternion.Euler(0,angle,0)*away*distance;if(!FloorAt(candidate,out var feet))continue;if(Vector2.Distance(new Vector2(origin.x,origin.z),new Vector2(feet.x,feet.z))>1.001f)continue;
    if(doors.Any(d=>Vector2.Distance(new Vector2(d.x,d.z),new Vector2(feet.x,feet.z))<=.65f))continue;
    if(Physics.OverlapCapsule(feet+Vector3.up*.12f,feet+Vector3.up*.6f,.10f,~0,QueryTriggerInteraction.Ignore).Any(c=>!floors.Contains(c)))continue;
    go.transform.position=feet;
    foreach(float horizontal in new[]{1f,.85f,.7225f,.6141f,.5220f,.4437f}){go.transform.localScale=new Vector3(height*horizontal,height,height*horizontal);if(!CanopyPhysicsClear(go,height,floors,new HashSet<Collider>(),out blocker))continue;accepted=true;width=horizontal;acceptedFeet=feet;break;}
    if(accepted)break;
   }
   if(accepted)break;
  }
  if(!accepted){Object.DestroyImmediate(go);notes.Add("Giữ nguyên: không có chỗ trong bán kính <=1 bảo đảm đất, cửa và tán; vướng cuối="+blocker);Write();return;}
  old.enabled=false;EditorUtility.SetDirty(old);float offset=Vector2.Distance(new Vector2(origin.x,origin.z),new Vector2(acceptedFeet.x,acceptedFeet.z));result.notes.RemoveAll(n=>n.Contains(old.name));
  result.replacements.Add(new Replacement{originalId=GlobalObjectId.GetGlobalObjectIdSlow(old).ToString(),originalName=old.name,originalEnabled=true,replacement=go.name,ground=acceptedFeet,oldHeight=height,newHeight=height,widthScale=width,colliderFreeVisualRelocation=true,originalGround=origin,visualOffset=offset});result.replaced++;result.skipped=Mathf.Max(0,result.found-result.replaced);
  notes.Add("Đã thay: chỉ dời visual "+offset.ToString("F3")+" đơn vị; từ "+origin+" tới "+acceptedFeet+"; widthScale="+width.ToString("F3")+"; original collider count=0.");notes.Add("Không đổi GameObject/transform gốc, collider, nhà hoặc NavMesh. Không rải thêm cây ngoài cây cuối này.");result.notes.AddRange(notes.Skip(2));
  File.WriteAllText(Report+"/Pines.json",JsonUtility.ToJson(result,true));File.WriteAllLines(Report+"/Pines.txt",new[]{"Nguồn: "+Library,"Found="+result.found+"; Replaced="+result.replaced+"; Kept="+result.skipped,"3 mẫu thông gần, LOD xa nhẹ hơn; không thêm collider.","Cây cuối chỉ dời visual khi subtree gốc không có collider; xem Pines-Relocation.txt."}.Concat(result.notes));Write();
 }
 static string ColliderPath(Transform t)=>t.parent==null?t.name:ColliderPath(t.parent)+"/"+t.name;
 static bool CanopyPhysicsClear(GameObject go,float height,HashSet<Collider> floors,HashSet<Collider> ownColliders,out string blocker)
 {
  blocker="";foreach(var filter in go.GetComponentsInChildren<MeshFilter>(true)){
   var mesh=filter.sharedMesh;var vertices=mesh.vertices;var colors=mesh.colors;int layers=Mathf.Clamp(Mathf.CeilToInt(height/.20f),12,48);var bounds=new Bounds[layers];var populated=new bool[layers];
   for(int i=0;i<vertices.Length;i++){var v=vertices[i];if(v.y<.12f)continue;var color=colors.Length==vertices.Length?colors[i]:Color.green;if(color.g<color.r*1.03f||color.g<color.b*1.03f)continue;int layer=Mathf.Clamp(Mathf.FloorToInt(v.y*layers),0,layers-1);if(!populated[layer]){bounds[layer]=new Bounds(v,Vector3.zero);populated[layer]=true;}else bounds[layer].Encapsulate(v);}
   if(!populated.Any(v=>v)){blocker="Không xác minh được màu đỉnh lá "+filter.name;return false;}
   for(int layer=0;layer<layers;layer++){if(!populated[layer])continue;var b=bounds[layer];var half=Vector3.Scale(b.extents,filter.transform.lossyScale);half=new Vector3(Mathf.Max(.025f,Mathf.Abs(half.x))+.025f,Mathf.Max(.025f,Mathf.Abs(half.y))+.015f,Mathf.Max(.025f,Mathf.Abs(half.z))+.025f);foreach(var collider in Physics.OverlapBox(filter.transform.TransformPoint(b.center),half,filter.transform.rotation,~0,QueryTriggerInteraction.Ignore)){if(floors.Contains(collider)||ownColliders.Contains(collider)||collider.transform.IsChildOf(go.transform))continue;blocker=ColliderPath(collider.transform)+" ("+collider.GetType().Name+") lớp "+layer+" / "+filter.name;return false;}}
  }
  return true;
 }
 public static void Supplement()
 {
  if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetActiveScene().name!="IslandLifeFinal")throw new InvalidOperationException("Cần IslandLifeFinal ở Edit Mode.");
  var root=GameObject.Find(RootName);if(root==null)throw new InvalidOperationException("Cần chạy Apply và kiểm tra nhóm thông trước.");
  string reportPath=Report+"/Pines.json";if(!File.Exists(reportPath))throw new FileNotFoundException("Thiếu danh sách thông đã khảo sát.",reportPath);
  var result=JsonUtility.FromJson<Result>(File.ReadAllText(reportPath));var floors=new HashSet<Collider>(IslandSouthwestGround.Floors());var accepted=new List<string>();var blocked=new List<string>();
  string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
  var remaining=Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).Where(r=>r.enabled&&r.gameObject.activeInHierarchy&&(r.name=="mff_tree_pine_0.005_0"||r.name=="mff_tree_pine_2.005_0")).ToArray();Physics.SyncTransforms();
  foreach(var old in remaining){
   var bounds=old.bounds;var feet=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);float best=.65f;foreach(var floor in floors)if(floor is MeshCollider meshFloor&&meshFloor.Raycast(new Ray(new Vector3(feet.x,65,feet.z),Vector3.down),out var hit,100)&&hit.normal.y>.60f){float delta=Mathf.Abs(hit.point.y-bounds.min.y);if(delta<best){feet.y=hit.point.y;best=delta;}}
   var ownNode=old.transform.parent!=null&&old.transform.parent.name.StartsWith("mff_tree_pine_",StringComparison.OrdinalIgnoreCase)?old.transform.parent:old.transform;var ownColliders=new HashSet<Collider>(ownNode.GetComponentsInChildren<Collider>(true));
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Prefabs/Spruce-"+(result.replaced%3)+".prefab");if(prefab==null)throw new InvalidDataException("Thiếu prefab thông đã tạo.");
   var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root.transform);go.name="Thông cải thiện • "+old.name;go.transform.SetPositionAndRotation(feet,Quaternion.Euler(0,old.transform.eulerAngles.y,0));float height=bounds.size.y,width=1;go.transform.localScale=Vector3.one*height;
   string lastBlocker="";
   bool PhysicsClear(){
    // Kiểm tra từng lớp tán thật của cả hai LOD, không dùng hộp bao toàn bộ lâu đài.
    foreach(var filter in go.GetComponentsInChildren<MeshFilter>(true)){
     var mesh=filter.sharedMesh;var vertices=mesh.vertices;var colors=mesh.colors;int layers=Mathf.Clamp(Mathf.CeilToInt(height/.20f),12,48);var layerBounds=new Bounds[layers];var hasLeaf=new bool[layers];
     for(int i=0;i<vertices.Length;i++){var v=vertices[i];if(v.y<.12f)continue;var color=colors.Length==vertices.Length?colors[i]:Color.green;if(color.g<color.r*1.03f||color.g<color.b*1.03f)continue;int layer=Mathf.Clamp(Mathf.FloorToInt(v.y*layers),0,layers-1);if(!hasLeaf[layer]){layerBounds[layer]=new Bounds(v,Vector3.zero);hasLeaf[layer]=true;}else layerBounds[layer].Encapsulate(v);}
     if(!hasLeaf.Any(v=>v)){lastBlocker="Không xác minh được màu đỉnh lá của "+filter.name;return false;}
     for(int layer=0;layer<layers;layer++){if(!hasLeaf[layer])continue;var b=layerBounds[layer];var half=Vector3.Scale(b.extents,filter.transform.lossyScale);half=new Vector3(Mathf.Max(.025f,Mathf.Abs(half.x))+.025f,Mathf.Max(.025f,Mathf.Abs(half.y))+.015f,Mathf.Max(.025f,Mathf.Abs(half.z))+.025f);var center=filter.transform.TransformPoint(b.center);
      foreach(var collider in Physics.OverlapBox(center,half,filter.transform.rotation,~0,QueryTriggerInteraction.Ignore)){if(floors.Contains(collider)||ownColliders.Contains(collider)||collider.transform.IsChildOf(go.transform))continue;lastBlocker=PathOf(collider.transform)+" ("+collider.GetType().Name+") lớp "+layer+" / "+filter.name;return false;}
     }
    }
    return true;
   }
   bool safe=false;for(int attempt=0;attempt<6;attempt++){go.transform.localScale=new Vector3(height*width,height,height*width);if(PhysicsClear()){safe=true;break;}width*=.85f;}
   if(!safe){Object.DestroyImmediate(go);blocked.Add(old.name+": giữ renderer cũ vì vẫn vướng collider thật: "+lastBlocker);continue;}
   old.enabled=false;EditorUtility.SetDirty(old);result.notes.RemoveAll(n=>n.Contains(old.name));result.replacements.Add(new Replacement{originalId=GlobalObjectId.GetGlobalObjectIdSlow(old).ToString(),originalName=old.name,originalEnabled=true,replacement=go.name,ground=feet,oldHeight=height,newHeight=height,widthScale=width});result.replaced++;accepted.Add(old.name+": thay bằng kiểm tra tán từng lớp, widthScale="+width.ToString("F3")+", chân="+feet);
  }
  result.skipped=Mathf.Max(0,result.found-result.replaced);result.notes.AddRange(blocked);File.WriteAllText(reportPath,JsonUtility.ToJson(result,true));File.WriteAllLines(Report+"/Pines.txt",new[]{"Nguồn: "+Library,"Found="+result.found+"; Replaced="+result.replaced+"; Kept="+result.skipped,"Supplement: xét hai cây còn lại theo OverlapBox từng lớp lá của cả hai LOD; bỏ terrain và collider đúng nhánh cây cũ.","Không đổi transform/collider gốc, không thêm collider, không dịch nhà."}.Concat(accepted).Concat(result.notes));File.WriteAllLines(Report+"/Pines-Supplement.txt",accepted.Concat(blocked).DefaultIfEmpty("Không có renderer còn bật trong hai cây cần kiểm tra."));
 }
 static bool IsBuilding(Renderer renderer){string name=renderer.name.ToLowerInvariant();return name.Contains("house")||name.Contains("vỏ nhà")||name.Contains("mảng mái")||name.Contains("mô hình nhà")||name.Contains("castle")||name.Contains("tường thành")||name.Contains("sàn nhà và hiên");}
}
