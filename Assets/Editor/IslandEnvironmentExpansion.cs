using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.AI;
using UnityEditor.Animations;
using IslandLife;
using IslandSurvival.Player;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

// Công cụ làm việc trực tiếp trong Scene chính; mọi phần bổ sung nằm dưới một gốc riêng.
public static class IslandEnvironmentExpansion
{
 public const string ScenePath="Assets/Scenes/IslandLifeFinal.unity";
 public const string Report="SketchfabReports/EnvironmentExpansion";
 public const string RootName="Island Life • Vườn và khu dân cư bổ sung";
 public const string Art="Assets/IslandLifeFinal/EnvironmentExpansion";
 [Serializable] public class Entry {public string name,path,mesh;public Vector3 center,size;public string[] materials;}
 [Serializable] public class SurveyData {public int objects,renderers,missingScripts,residents,doors,terrains;public Entry[] entries;public string[] scenePaths,modelPaths,prefabPaths;}
 public static void Survey(){
  Directory.CreateDirectory(Report);EditorSceneManager.OpenScene(ScenePath);
  var transforms=Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None);
  var renderers=Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude,FindObjectsSortMode.None);
  var data=new SurveyData{objects=transforms.Length,renderers=renderers.Length,
   missingScripts=transforms.Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)),
   residents=transforms.Count(t=>t.GetComponent("IssumResident")!=null),doors=transforms.Count(t=>t.GetComponent("IssumDoor")!=null),
   terrains=Terrain.activeTerrains.Length,
   scenePaths=AssetDatabase.FindAssets("t:Scene",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath).ToArray(),
   modelPaths=AssetDatabase.FindAssets("t:Model",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath).ToArray(),
   prefabPaths=AssetDatabase.FindAssets("t:Prefab",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath).ToArray(),
   entries=renderers.Where(r=>r.bounds.size.sqrMagnitude>.001f).Select(r=>new Entry{name=r.name,path=PathOf(r.transform),center=r.bounds.center,size=r.bounds.size,
    mesh=r.GetComponent<MeshFilter>()!=null?AssetDatabase.GetAssetPath(r.GetComponent<MeshFilter>().sharedMesh):"",
    materials=r.sharedMaterials.Select(m=>m!=null?AssetDatabase.GetAssetPath(m):"MISSING").ToArray()}).ToArray()};
  File.WriteAllText(Report+"/Survey.json",JsonUtility.ToJson(data,true));
  var caps=Object.FindObjectsByType<CharacterController>(FindObjectsSortMode.None);
  File.WriteAllLines(Report+"/Player.txt",caps.Select(c=>$"{PathOf(c.transform)} height={c.height} radius={c.radius} step={c.stepOffset} slope={c.slopeLimit}"));
  Capture("before-overview",new Vector3(8,115,-95),new Vector3(8,5,0),76);
  Capture("before-top",new Vector3(8,175,0),new Vector3(8,5,0),72);
  Debug.Log($"Khảo sát: {data.objects} objects; {data.renderers} renderers; missing={data.missingScripts}");
 }
 public static string PathOf(Transform t){return t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;}
 public static void Capture(string name,Vector3 eye,Vector3 target,float size){
  var go=new GameObject("Ảnh kiểm tra tạm");var cam=go.AddComponent<Camera>();cam.transform.position=eye;cam.transform.LookAt(target);
  cam.orthographic=true;cam.orthographicSize=size;cam.nearClipPlane=.1f;cam.farClipPlane=1000;
  var rt=RenderTexture.GetTemporary(1400,1000,24);cam.targetTexture=rt;cam.Render();
  var old=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(1400,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1400,1000),0,0);tex.Apply();
  File.WriteAllBytes(Report+"/"+name+".png",tex.EncodeToPNG());RenderTexture.active=old;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(tex);Object.DestroyImmediate(go);
 }
 static Dictionary<string,Material> palette=new Dictionary<string,Material>();
 static List<Bounds> occupied;
 static List<Vector3> protectedPoints;
 static MeshCollider[] floors;
 static System.Random rng;
 static Transform expansion;
 static List<string> notes;
 static int houses,trees,details,paths;
 static float slopeTolerance=.16f;
 static readonly Color[] cloth={new Color(.12f,.30f,.34f),new Color(.43f,.24f,.14f),new Color(.36f,.42f,.23f),new Color(.35f,.22f,.38f),new Color(.22f,.30f,.48f),new Color(.62f,.44f,.20f)};
 static Material MaterialFor(Material source,int variant){
  variant%=6;
  string name=source!=null?System.Text.RegularExpressions.Regex.Replace(source.name,@"_\d+$",""):"IL_Shirt";string key=name+"_"+variant;
  if(palette.TryGetValue(key,out var cached))return cached;
  string existingPath=Art+"/Materials/"+key.Replace("/","_")+".mat";
  var existing=AssetDatabase.LoadAssetAtPath<Material>(existingPath);if(existing!=null){palette[key]=existing;return existing;}
  var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.name=key;
  Color c=source!=null?(source.HasProperty("_BaseColor")?source.GetColor("_BaseColor"):source.color):Color.gray;
  if(name.Contains("Shirt"))c=cloth[variant%cloth.Length];
  if(name.Contains("Skin"))c=Color.Lerp(new Color(.47f,.27f,.17f),new Color(.82f,.60f,.41f),(variant%5)/4f);
  if(name.Contains("Hair"))c=variant%3==0?new Color(.11f,.07f,.04f):variant%3==1?new Color(.28f,.16f,.065f):new Color(.055f,.045f,.035f);
  if(name.Contains("Trousers"))c=variant%2==0?new Color(.29f,.24f,.17f):new Color(.18f,.23f,.26f);
  m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",.18f);m.SetFloat("_Cull",0);m.enableInstancing=true;
  AssetDatabase.CreateAsset(m,Art+"/Materials/"+key.Replace("/","_")+".mat");palette[key]=m;return m;
 }
 static AnimatorController Controller(string model){
  string path=Art+"/Models/"+model+".fbx";
  var importer=(ModelImporter)AssetImporter.GetAtPath(path);
  importer.animationType=ModelImporterAnimationType.Generic;importer.importAnimation=true;importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
  var clips=importer.defaultClipAnimations;
  foreach(var clip in clips){clip.loopTime=!clip.name.Contains("Jump");clip.lockRootHeightY=true;clip.keepOriginalPositionY=true;}
  importer.clipAnimations=clips;importer.SaveAndReimport();
  var animations=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).ToArray();
  var controller=AnimatorController.CreateAnimatorControllerAtPath(Art+"/"+model+".controller");
  foreach(var state in new[]{"Idle","Walk","Run","Jump","Swim"}){
   var clip=animations.FirstOrDefault(c=>c.name.EndsWith("_"+state)||c.name.EndsWith("|"+state)||c.name==state);
   if(clip==null)throw new Exception("Thiếu animation "+model+" "+state+"; "+string.Join(",",animations.Select(a=>a.name)));
   var node=controller.layers[0].stateMachine.AddState(state);node.motion=clip;if(state=="Idle")controller.layers[0].stateMachine.defaultState=node;
  }
  return controller;
 }
 static void InstallAvatar(Transform owner,float height,bool female,int variant,AnimatorController controller,PlayerController player,NavMeshAgent agent){
  var old=owner.GetComponentsInChildren<Renderer>(true).Where(r=>!(r is ParticleSystemRenderer)&&r.GetComponent<TextMesh>()==null&&r.GetComponentInParent<Camera>()==null).ToArray();
  foreach(var r in old){r.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
  string model=female?"VillagerFemale":"ExplorerMale";
  var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/"+model+".fbx");
  var visual=(GameObject)PrefabUtility.InstantiatePrefab(prefab,owner);visual.name="Blender • "+model+" • "+variant;
  visual.transform.localPosition=Vector3.zero;visual.transform.localRotation=Quaternion.identity;
  visual.transform.localScale=Vector3.one*(height/1.93f/Mathf.Max(.001f,owner.lossyScale.y));
  if(player!=null){var cap=player.GetComponent<CharacterController>();visual.transform.localPosition=Vector3.up*(cap.center.y-cap.height*.5f);}
  foreach(var t in visual.GetComponentsInChildren<Transform>(true))t.gameObject.layer=player!=null?2:0;
  foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
   skin.sharedMaterials=skin.sharedMaterials.Select(m=>MaterialFor(m,variant)).ToArray();skin.updateWhenOffscreen=player!=null;
   if(player==null&&((skin.name.Contains("Hat")&&variant%4!=0)||(skin.name.Contains("Pack")&&variant%3!=0)))skin.enabled=false;
   PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
  }
  var anim=visual.GetComponent<Animator>();if(anim==null)anim=visual.AddComponent<Animator>();
  anim.runtimeAnimatorController=controller;anim.applyRootMotion=false;anim.cullingMode=player!=null?AnimatorCullingMode.AlwaysAnimate:AnimatorCullingMode.CullUpdateTransforms;
  var relay=visual.AddComponent<IslandBlenderAvatar>();relay.animator=anim;relay.player=player;relay.agent=agent;
 }
 static Bounds BoundsOf(GameObject go){var r=go.GetComponentsInChildren<Renderer>(true);var b=r.Length>0?r[0].bounds:new Bounds(go.transform.position,Vector3.one);foreach(var x in r)b.Encapsulate(x.bounds);return b;}
 static GameObject VisualPrefab(GameObject source,string name){
  var root=new GameObject(name);root.transform.position=Vector3.zero;
  foreach(var r in source.GetComponentsInChildren<MeshRenderer>(true)){
   if(r.GetComponent<TextMesh>()!=null||!r.enabled)continue;var filter=r.GetComponent<MeshFilter>();if(filter==null||filter.sharedMesh==null)continue;
   var child=new GameObject(r.name);child.transform.SetParent(root.transform,false);
   child.transform.position=r.transform.position-source.transform.position;child.transform.rotation=r.transform.rotation;child.transform.localScale=r.transform.lossyScale;
   child.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;child.AddComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials;
  }
  var b=BoundsOf(root);foreach(Transform c in root.transform)c.position-=new Vector3(b.center.x,b.min.y,b.center.z);
  var p=PrefabUtility.SaveAsPrefabAsset(root,Art+"/Prefabs/"+name+".prefab");Object.DestroyImmediate(root);return p;
 }
 static GameObject PlantPrefab(string name){
  var model=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/"+name+".fbx");var go=(GameObject)PrefabUtility.InstantiatePrefab(model);
  foreach(var r in go.GetComponentsInChildren<Renderer>(true))r.sharedMaterials=r.sharedMaterials.Select(m=>MaterialFor(m,0)).ToArray();
  foreach(var group in go.GetComponentsInChildren<LODGroup>())Object.DestroyImmediate(group);
  var hi=go.GetComponentsInChildren<Renderer>(true).Where(r=>r.name.EndsWith("LOD0")).ToArray();
  var low=go.GetComponentsInChildren<Renderer>(true).Where(r=>r.name.EndsWith("LOD1")).ToArray();
  if(hi.Length>0&&low.Length>0){var group=go.AddComponent<LODGroup>();group.SetLODs(new[]{new LOD(.16f,hi),new LOD(.025f,low)});group.RecalculateBounds();}
  var p=PrefabUtility.SaveAsPrefabAsset(go,Art+"/Prefabs/"+name+".prefab");Object.DestroyImmediate(go);return p;
 }
 static bool Ground(Vector3 at,out Vector3 point){
  point=default;float best=-1000;
  foreach(var floor in floors)if(floor.Raycast(new Ray(at+Vector3.up*80,Vector3.down),out var hit,150)&&hit.normal.y>.87f&&hit.point.y>5.24f&&hit.point.y<20&&hit.point.y>best){best=hit.point.y;point=hit.point;}
  return best>-999;
 }
 static bool Clear(Vector3 p,Vector2 half){
  var box=new Bounds(new Vector3(p.x,p.y+.6f,p.z),new Vector3(half.x*2,1.2f,half.y*2));
  foreach(var b in occupied)if(p.x+half.x>b.min.x&&p.x-half.x<b.max.x&&p.z+half.y>b.min.z&&p.z-half.y<b.max.z)return false;
  foreach(var q in protectedPoints)if(Mathf.Abs(p.y-q.y)<1.7f&&Mathf.Abs(p.x-q.x)<half.x+.65f&&Mathf.Abs(p.z-q.z)<half.y+.65f)return false;
  foreach(var shift in new[]{new Vector3(half.x,0,half.y),new Vector3(-half.x,0,half.y),new Vector3(half.x,0,-half.y),new Vector3(-half.x,0,-half.y)})
   if(!Ground(p+shift,out var corner)||Mathf.Abs(corner.y-p.y)>slopeTolerance)return false;
  return true;
 }
 static bool Spot(Vector3 center,float radius,Vector2 half,out Vector3 p){
  for(int i=0;i<500;i++){
   var at=center+new Vector3(((float)rng.NextDouble()*2-1)*radius,0,((float)rng.NextDouble()*2-1)*radius);
   if(Ground(at,out p)&&Clear(p,half)){occupied.Add(new Bounds(p+Vector3.up*.5f,new Vector3(half.x*2,1,half.y*2)));return true;}
  }
  p=default;return false;
 }
 static void PathTo(Vector3 p){
  if(!NavMesh.SamplePosition(p,out var nav,6,NavMesh.AllAreas))return;
  Vector3 target=protectedPoints.Where(q=>Vector3.Distance(q,p)>1f).OrderBy(q=>Vector3.Distance(q,p)).FirstOrDefault();if(Vector3.Distance(target,p)>18)return;
  float distance=Vector3.Distance(target,p);int n=Mathf.CeilToInt(distance/.3f);
  for(int i=0;i<n;i++){
   Vector3 a=Vector3.Lerp(p,target,(i+.5f)/n);if(!Ground(a,out var ground))continue;
   var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name="Lối nhánh đất · "+paths++;Object.DestroyImmediate(go.GetComponent<Collider>());
   go.transform.SetParent(expansion,true);go.transform.position=ground+Vector3.up*.009f;go.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(target-p,Vector3.up));go.transform.localScale=new Vector3(.48f,.012f,distance/n+.025f);
   go.GetComponent<Renderer>().sharedMaterial=palette["Path"];go.isStatic=true;
  }
 }
 public static void Build(){
  EditorSceneManager.OpenScene(ScenePath);if(GameObject.Find(RootName)!=null)throw new Exception("Lượt bổ sung đã có, không rải lặp.");
  Directory.CreateDirectory(Art+"/Materials");Directory.CreateDirectory(Art+"/Prefabs");AssetDatabase.Refresh();
  var day=Object.FindAnyObjectByType<FirstDay>();var player=day.notes.player.GetComponent<PlayerController>();
  var residents=Object.FindObjectsByType<IssumResident>(FindObjectsSortMode.None).OrderBy(r=>r.identity).ToArray();int originalDoors=Object.FindObjectsByType<IssumDoor>(FindObjectsSortMode.None).Length;
  notes=new List<string>();rng=new System.Random(271126);var root=new GameObject(RootName);expansion=root.transform;
  var males=Controller("ExplorerMale");var females=Controller("VillagerFemale");
  InstallAvatar(player.transform,player.GetComponent<CharacterController>().height,false,0,males,player,null);
  for(int i=0;i<residents.Length;i++){
   var r=residents[i];float height=r.motion!=null&&r.motion.bodyHeight>.1f?r.motion.bodyHeight:Mathf.Clamp(r.agent.height,.39f,.65f);
   InstallAvatar(r.transform,height*(.96f+(i%4)*.025f),i%3==1,i+1,i%3==1?females:males,null,r.agent);
  }
  foreach(var contact in new[]{day.guide,day.dockmaster,day.fishingTeacher,day.fishMerchant}.Where(t=>t!=null).Distinct())
   if(contact.GetComponentInParent<IssumResident>()==null)InstallAvatar(contact,.48f,false,5,males,null,null);
  var groundNames=new[]{"Issum • Đảo chính","Đảo Rừng","Đảo Mỏ","Đảo Đồng Cỏ","Đảo Bí Ẩn"};
  floors=Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None).Where(c=>groundNames.Contains(c.name)||c.sharedMesh!=null&&(c.sharedMesh.name.StartsWith("Coast_")||c.sharedMesh.name.StartsWith("mff_island_"))).ToArray();
  occupied=Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r=>r.enabled&&r.GetComponentInParent<Camera>()==null&&r.bounds.size.y>.12f&&r.bounds.size.x<25&&r.bounds.size.z<25&&r.bounds.center.y>5&&r.bounds.center.y<22).Select(r=>{var b=r.bounds;b.Expand(.35f);return b;}).ToList();
  protectedPoints=new List<Vector3>();
  foreach(var r in residents){foreach(var t in new[]{r.home,r.work,r.social,r.patrol})if(t!=null)protectedPoints.Add(t.position);
   if(r.home!=null&&r.work!=null){var path=new NavMeshPath();if(NavMesh.CalculatePath(r.home.position,r.work.position,NavMesh.AllAreas,path))for(int i=1;i<path.corners.Length;i++){float length=Vector3.Distance(path.corners[i-1],path.corners[i]);for(float d=0;d<length;d+=.5f)protectedPoints.Add(Vector3.Lerp(path.corners[i-1],path.corners[i],d/length));}}}
  foreach(var d in Object.FindObjectsByType<IssumDoor>(FindObjectsSortMode.None)){protectedPoints.Add(d.threshold);protectedPoints.Add(d.threshold+d.outward*.6f);}
  foreach(var t in day.cargo.Concat(day.discoveries).Concat(day.notes.landingPoints).Concat(new[]{day.guide,day.dockmaster,day.beacon,day.fishingSpot}).Where(t=>t!=null))protectedPoints.Add(t.position);
  var road=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Đất lối nhánh"};road.SetColor("_BaseColor",new Color(.47f,.34f,.19f));AssetDatabase.CreateAsset(road,Art+"/Materials/Path.mat");palette["Path"]=road;
  var mango=PlantPrefab("MangoTree");var banana=PlantPrefab("BananaPlant");
  var sourceHouses=Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t=>new[]{"Nhà vườn A","Nhà vườn B","Nhà vườn C"}.Contains(t.name)).Take(3).ToArray();
  var housePrefabs=sourceHouses.Select((t,i)=>VisualPrefab(t.gameObject,"ArchitectureVariant"+i)).ToArray();
  var benchSource=Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).First(r=>r.name.StartsWith("bench.")&&r.bounds.size.y<1.5f);
  var bench=VisualPrefab(benchSource.gameObject,"Ghế làng tái sử dụng");
  var stallSource=Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).First(t=>t.name=="stall2.001");
  var stall=VisualPrefab(stallSource.gameObject,"Sạp hàng mái vải");
  var flowers=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Vegetation/Plants/Flower_3_Clump.fbx");
  var grass=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Vegetation/Plants/Grass_Large_Extruded.fbx");
  var bush=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Vegetation/Bushes/Bush_Small.fbx");
  var centers=new[]{new Vector3(-30,6,-26),new Vector3(42,6,12),new Vector3(-15,6,31),new Vector3(-75,7,54),new Vector3(77,7,59),new Vector3(-71,7,-60),new Vector3(68,7,-73)};
  var newDoors=new List<IssumDoor>();int roomIndex=0;
  foreach(var center in centers){
   var group=new GameObject("Khu bổ sung "+center.x+" "+center.z).transform;group.SetParent(expansion,false);
   int localHouses=0,localPlants=0;
   for(int i=0;i<2;i++)if(sourceHouses.Length>0&&Spot(center,12,new Vector2(1.5f,1.5f),out var p)){
    var src=sourceHouses[houses%sourceHouses.Length];var go=Object.Instantiate(src.gameObject,group);go.name="Nhà bổ sung "+(++houses);
    var originalBounds=BoundsOf(go);Vector3 diff=new Vector3(p.x-originalBounds.center.x,p.y-originalBounds.min.y+.015f,p.z-originalBounds.center.z);go.transform.position+=diff;
    // Giữ nguyên tỷ lệ và các cơ cấu cửa đã hoạt động; chỉ đổi vị trí cả cụm.
    foreach(var d in go.GetComponentsInChildren<IssumDoor>(true)){
     d.threshold+=diff;var portal=d.GetComponent<IssumRoomEntrance>();
     if(portal!=null&&portal.room!=null){var originalRoom=portal.room;var cloned=Object.Instantiate(originalRoom.gameObject,group);cloned.transform.position=new Vector3(500+roomIndex++*7,18,500);portal.room=cloned.transform;portal.entry=cloned.transform.Find("Arrive");portal.exit=cloned.transform.Find("Walk out");portal.player=player.GetComponent<CharacterController>();portal.exitCover=new[]{cloned.transform.Find("Interior entrance shadow").GetComponent<Renderer>()};cloned.SetActive(false);}
     newDoors.Add(d);
    }
    PathTo(p);localHouses++;
   }
   for(int i=0;i<18;i++)if(Spot(center,14,new Vector2(.85f,.85f),out var p)){
    var source=i%3==0?banana:mango;var go=(GameObject)PrefabUtility.InstantiatePrefab(source,group);go.transform.position=p;go.transform.rotation=Quaternion.Euler(0,(float)rng.NextDouble()*360,0);go.transform.localScale=Vector3.one*(.53f+(float)rng.NextDouble()*.17f);
    var trunk=go.AddComponent<CapsuleCollider>();trunk.radius=.13f;trunk.height=1.8f;trunk.center=Vector3.up*.9f;go.isStatic=true;trees++;localPlants++;
   }
   for(int i=0;i<18;i++)if(Spot(center,13,new Vector2(.18f,.18f),out var p)){
    var src=i%3==0?flowers:i%3==1?grass:bush;if(src==null)continue;
    var go=(GameObject)PrefabUtility.InstantiatePrefab(src,group);var b=BoundsOf(go);float height=i%3==1?.12f:.21f;go.transform.localScale*=height/Mathf.Max(.01f,b.size.y);b=BoundsOf(go);go.transform.position+=p-new Vector3(b.center.x,b.min.y,b.center.z);go.isStatic=true;details++;
   }
   foreach(var src in new[]{bench,stall})if(Spot(center,12,new Vector2(.65f,.65f),out var p)){
    var go=(GameObject)PrefabUtility.InstantiatePrefab(src,group);go.transform.position=p;go.transform.rotation=Quaternion.Euler(0,(float)rng.NextDouble()*300,0);var b=BoundsOf(go);var box=go.AddComponent<BoxCollider>();box.center=go.transform.InverseTransformPoint(b.center);box.size=b.size;go.isStatic=true;details++;
   }
   notes.Add($"Khu {center}: {localHouses} nhà, {localPlants} cây ăn quả/nhiệt đới; vùng và tuyến cũ được loại trừ.");
  }
  var input=player.GetComponent<IssumDoorInteraction>();input.doors=input.doors.Concat(newDoors).ToArray();
  var rules=root.AddComponent<IslandPlayModes>();rules.day=day;rules.checkpoints=new[]{day.guide,day.dockmaster,day.beacon};
  if(residents.Length!=100||Object.FindObjectsByType<IssumResident>(FindObjectsSortMode.None).Length!=100)throw new Exception("Số cư dân thay đổi ngoài phạm vi");
  if(Object.FindObjectsByType<IssumDoor>(FindObjectsSortMode.None).Length!=originalDoors+newDoors.Count)throw new Exception("Danh sách cửa sai");
  EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
  notes.Add($"Avatars={1+residents.Length}; Houses={houses}; FruitTrees={trees}; Details={details}; PathPieces={paths}; NewDoors={newDoors.Count}; Seed=271126");
  File.WriteAllLines(Report+"/Build.txt",notes);Capture("after-overview",new Vector3(8,115,-95),new Vector3(8,5,0),76);
 }
 static bool Vegetation(Renderer r){string p=PathOf(r.transform);return new[]{"NormalTree","PalmTree","MangoTree","BananaPlant","Bush","Grass","Flower","Cây","Cỏ","Tán xa"}.Any(s=>p.Contains(s));}
 static Transform VegetationRoot(Renderer r){var t=r.transform;while(t.parent!=null&&(t.parent.name.Contains("Tree")||t.parent.name.Contains("Plant")||t.parent.name.StartsWith("Cây")||t.parent.name.StartsWith("Cỏ")||t.parent.name.StartsWith("Bush")))t=t.parent;return t;}
 static bool Touch(Bounds a,Bounds b){return a.min.x<b.max.x&&a.max.x>b.min.x&&a.min.z<b.max.z&&a.max.z>b.min.z&&Mathf.Abs(a.center.y-b.center.y)<5;}
 public static void Finish(){
  EditorSceneManager.OpenScene(ScenePath);expansion=GameObject.Find(RootName).transform;var day=Object.FindAnyObjectByType<FirstDay>();var player=day.notes.player.GetComponent<PlayerController>();
  rng=new System.Random(271127);notes=File.ReadAllLines(Report+"/Build.txt").ToList();
  var avatars=Object.FindObjectsByType<IslandBlenderAvatar>(FindObjectsSortMode.None);
  int count=0;foreach(var avatar in avatars){int v=avatar.player!=null?0:++count;foreach(var skin in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true)){skin.sharedMaterials=skin.sharedMaterials.Select(m=>MaterialFor(m,v)).ToArray();PrefabUtility.RecordPrefabInstancePropertyModifications(skin);}}
  // Bỏ ba prefab vỏ tạm chưa dùng; các nhà thật sẽ giữ nguyên hệ cửa và prefab nguồn đã kiểm chứng.
  for(int i=0;i<3;i++)AssetDatabase.DeleteAsset(Art+"/Prefabs/ArchitectureVariant"+i+".prefab");
  var groundNames=new[]{"Issum • Đảo chính","Đảo Rừng","Đảo Mỏ","Đảo Đồng Cỏ","Đảo Bí Ẩn"};
  floors=Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None).Where(c=>groundNames.Contains(c.name)||c.sharedMesh!=null&&(c.sharedMesh.name.StartsWith("Coast_")||c.sharedMesh.name.StartsWith("mff_island_"))).ToArray();
  var floorMeshes=floors.Select(f=>f.sharedMesh).ToHashSet();
  var all=Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r=>r.enabled&&r.bounds.center.y>5&&r.bounds.center.y<22&&r.bounds.size.y>.12f&&r.bounds.size.x<25&&r.bounds.size.z<25&&r.GetComponent<MeshFilter>()!=null&&!floorMeshes.Contains(r.GetComponent<MeshFilter>().sharedMesh)).ToArray();
  var greenery=all.Where(Vegetation).ToArray();
  occupied=all.Where(r=>!Vegetation(r)).Select(r=>{var b=r.bounds;b.Expand(.22f);return b;}).ToList();
  protectedPoints=new List<Vector3>();
  foreach(var r in Object.FindObjectsByType<IssumResident>(FindObjectsSortMode.None))foreach(var t in new[]{r.home,r.work,r.social,r.patrol})if(t!=null)protectedPoints.Add(t.position);
  foreach(var door in Object.FindObjectsByType<IssumDoor>(FindObjectsSortMode.None)){protectedPoints.Add(door.threshold);protectedPoints.Add(door.threshold+door.outward*.7f);}
  foreach(var t in day.cargo.Concat(day.discoveries).Concat(day.notes.landingPoints).Concat(new[]{day.guide,day.dockmaster,day.beacon,day.fishingSpot}).Where(t=>t!=null))protectedPoints.Add(t.position);
  var templates=Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t=>new[]{"Nhà vườn A","Nhà vườn B","Nhà vườn C"}.Contains(t.name)).Take(3).ToArray();
  var centers=new[]{new Vector3(-30,6,-26),new Vector3(42,6,12),new Vector3(-15,6,31),new Vector3(-75,7,54),new Vector3(77,7,59),new Vector3(-71,7,-60),new Vector3(68,7,-73)};
  palette["Path"]=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/Path.mat");
  var newDoors=new List<IssumDoor>();int relocated=0;int houseCount=0;
  foreach(var center in centers){int local=0;
   for(int attempt=0;attempt<35&&local<2;attempt++){
    slopeTolerance=.45f;if(!Spot(center,15,new Vector2(1.03f,1.03f),out var p))break;
    var lot=occupied[occupied.Count-1];var affected=greenery.Where(r=>r!=null&&Touch(r.bounds,lot)).Select(VegetationRoot).Distinct().ToArray();
    if(affected.Length>5){occupied.RemoveAt(occupied.Count-1);continue;}
    // Dời từng cây ra ngoài nền nhà; không xóa cây và không sửa mesh gốc.
    var relocation=new List<(Transform node,Vector3 target)>();bool ok=true;
    foreach(var t in affected){var b=BoundsOf(t.gameObject);var saved=occupied;occupied=all.Where(r=>r!=null&&!r.transform.IsChildOf(t)).Select(r=>r.bounds).Concat(saved).ToList();slopeTolerance=.6f;
     if(!Spot(center,21,new Vector2(Mathf.Clamp(b.extents.x,.2f,1.1f),Mathf.Clamp(b.extents.z,.2f,1.1f)),out var to)){ok=false;occupied=saved;break;}
     occupied=saved;relocation.Add((t,to));}
    if(!ok){occupied.RemoveAt(occupied.Count-1);continue;}
    foreach(var move in relocation){var b=BoundsOf(move.node.gameObject);move.node.position+=move.target-new Vector3(b.center.x,b.min.y,b.center.z);PrefabUtility.RecordPrefabInstancePropertyModifications(move.node);relocated++;}
    var source=templates[houseCount%templates.Length];var go=Object.Instantiate(source.gameObject,expansion);go.name="Nhà vườn mới • "+(++houseCount);
    var bounds=BoundsOf(go);float top=p.y;foreach(var shift in new[]{new Vector3(1,0,1),new Vector3(-1,0,1),new Vector3(1,0,-1),new Vector3(-1,0,-1)})if(Ground(p+shift,out var q))top=Mathf.Max(top,q.y);
    var delta=new Vector3(p.x-bounds.center.x,top+.02f-bounds.min.y,p.z-bounds.center.z);go.transform.position+=delta;
    var baseGo=GameObject.CreatePrimitive(PrimitiveType.Cube);baseGo.name="Móng theo cao độ thực";baseGo.transform.SetParent(go.transform,true);baseGo.transform.position=new Vector3(p.x,(top+p.y)*.5f-.04f,p.z);baseGo.transform.localScale=new Vector3(1.85f,Mathf.Max(.10f,top-p.y+.12f),1.85f);baseGo.GetComponent<Renderer>().sharedMaterial=palette["Path"];baseGo.isStatic=true;
    foreach(var door in go.GetComponentsInChildren<IssumDoor>(true)){
     door.threshold+=delta;var portal=door.GetComponent<IssumRoomEntrance>();
     if(portal!=null&&portal.room!=null){var room=Object.Instantiate(portal.room.gameObject,expansion);room.name="Phòng riêng • "+houseCount;room.transform.position=new Vector3(550+houseCount*7,18,550);portal.room=room.transform;portal.entry=room.transform.Find("Arrive");portal.exit=room.transform.Find("Walk out");portal.exitCover=new[]{room.transform.Find("Interior entrance shadow").GetComponent<Renderer>()};portal.player=player.GetComponent<CharacterController>();room.SetActive(false);}
     newDoors.Add(door);protectedPoints.Add(door.threshold+door.outward*.7f);PathTo(door.threshold+door.outward*.7f);
    }
    local++;
   }
   notes.Add($"Khu nhà mới {center}: {local} nhà; cây vướng nền được dời, không xóa.");
  }
  var input=player.GetComponent<IssumDoorInteraction>();input.doors=input.doors.Concat(newDoors).Distinct().ToArray();
  // Tái sử dụng đèn lồng hiện có để bổ sung điểm sáng bên các khu dân cư, giữ thứ tự bit lưu cũ.
  var night=day.nightwatch;var lanterns=night.lanterns.ToList();var lampSource=night.lanterns[0].point.gameObject;
  int lamps=0;foreach(var center in centers){slopeTolerance=.35f;if(!Spot(center,13,new Vector2(.32f,.32f),out var p))continue;
   var go=Object.Instantiate(lampSource,expansion);go.name="Đèn khu mới • "+lamps;var b=BoundsOf(go);go.transform.position+=p-new Vector3(b.center.x,b.min.y,b.center.z);
   var glow=new GameObject("Ánh đèn thắp tay");glow.transform.SetParent(go.transform,false);glow.transform.localPosition=Vector3.up*.9f;var light=glow.AddComponent<Light>();light.color=new Color(1,.72f,.36f);light.intensity=.65f;light.range=2.2f;light.shadows=LightShadows.None;glow.SetActive(false);
   if(lanterns.Count<30)lanterns.Add(new IssumNightwatch.Lantern{point=go.transform,glow=glow,radius=1.5f});lamps++;
  }night.lanterns=lanterns.ToArray();
  // Chỉ nâng vật liệu của các đối tượng mới; giữ texture đang có khi chuyển URP.
  int fixedMaterials=0;var converted=new Dictionary<Material,Material>();
  foreach(var r in expansion.GetComponentsInChildren<Renderer>(true)){
   var ms=r.sharedMaterials;bool changed=false;
   for(int i=0;i<ms.Length;i++)if(ms[i]!=null&&!ms[i].shader.name.Contains("Universal")&&!ms[i].shader.name.Contains("Shader Graphs")){
    if(!converted.TryGetValue(ms[i],out var replacement)){replacement=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="ReusedURP-"+fixedMaterials};replacement.SetColor("_BaseColor",ms[i].HasProperty("_Color")?ms[i].color:Color.white);if(ms[i].HasProperty("_MainTex"))replacement.SetTexture("_BaseMap",ms[i].GetTexture("_MainTex"));replacement.SetFloat("_Smoothness",.15f);replacement.enableInstancing=true;AssetDatabase.CreateAsset(replacement,Art+"/Materials/Reuse-"+fixedMaterials+++".mat");converted[ms[i]]=replacement;}
    ms[i]=replacement;changed=true;
   }
   if(changed){r.sharedMaterials=ms;PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
  }
  EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
  var used=AssetDatabase.GetDependencies(ScenePath,true).ToHashSet();int removed=0;
  foreach(var guid in AssetDatabase.FindAssets("t:Material",new[]{Art+"/Materials"})){string path=AssetDatabase.GUIDToAssetPath(guid);if(!used.Contains(path)){AssetDatabase.DeleteAsset(path);removed++;}}
  notes.Add($"Nhà mới={houseCount}; cửa mới={newDoors.Count}; cây dời={relocated}; đèn thêm={lamps}; material thừa đã loại={removed}; avatar dùng chung sáu bảng màu.");File.WriteAllLines(Report+"/Build.txt",notes);
 }
 public static void ConnectAndFence(){
  EditorSceneManager.OpenScene(ScenePath);expansion=GameObject.Find(RootName).transform;
  if(expansion.Find("Hàng rào vườn")!=null)return;
  var names=new[]{"Issum • Đảo chính","Đảo Rừng","Đảo Mỏ","Đảo Đồng Cỏ","Đảo Bí Ẩn"};
  floors=Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None).Where(c=>names.Contains(c.name)||c.sharedMesh!=null&&(c.sharedMesh.name.StartsWith("Coast_")||c.sharedMesh.name.StartsWith("mff_island_"))).ToArray();
  var oldDoors=Object.FindObjectsByType<IssumDoor>(FindObjectsSortMode.None).Where(d=>!d.transform.IsChildOf(expansion)).ToArray();
  var day=Object.FindAnyObjectByType<FirstDay>();protectedPoints=oldDoors.Select(d=>d.threshold+d.outward*.65f).Concat(day.notes.landingPoints.Select(t=>t.position)).Where(p=>p.y>4&&p.y<22).ToList();
  palette["Path"]=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/Path.mat");paths=1000;
  foreach(var door in expansion.GetComponentsInChildren<IssumDoor>())PathTo(door.threshold+door.outward*.7f);
  var group=new GameObject("Hàng rào vườn").transform;group.SetParent(expansion,false);
  var wood=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Gỗ vườn"};wood.SetColor("_BaseColor",new Color(.32f,.21f,.115f));wood.SetFloat("_Smoothness",.12f);wood.enableInstancing=true;AssetDatabase.CreateAsset(wood,Art+"/Materials/FenceWood.mat");
  var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Buildings/Modular_Fence_Wood.obj");int fences=0;
  foreach(var home in expansion.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("Nhà vườn mới •")).ToArray()){
   var b=BoundsOf(home.gameObject);var at=b.center+new Vector3(1.28f,0,0);if(!Ground(at,out var ground))continue;
   bool blocked=Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Any(r=>r.enabled&&!r.transform.IsChildOf(home)&&r.bounds.size.y>.2f&&r.bounds.size.x<20&&r.bounds.size.z<20&&Mathf.Abs(r.bounds.center.y-ground.y)<2&&r.bounds.Contains(ground+Vector3.up*.2f));if(blocked)continue;
   var go=(GameObject)PrefabUtility.InstantiatePrefab(source,group);go.name="Rào gỗ sân nhà "+(++fences);var rb=BoundsOf(go);float scale=1.1f/Mathf.Max(rb.size.x,rb.size.z);go.transform.localScale*=scale;rb=BoundsOf(go);go.transform.position+=ground-new Vector3(rb.center.x,rb.min.y,rb.center.z);
   foreach(var r in go.GetComponentsInChildren<Renderer>())r.sharedMaterials=r.sharedMaterials.Select(_=>wood).ToArray();go.isStatic=true;
  }
  File.AppendAllText(Report+"/Build.txt",$"\nLối nhánh theo nền={paths-1000}; hàng rào sân={fences}.\n");
  EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
 }
 static bool WalkCell(Vector3 p,out Vector3 ground){
  if(!Ground(p,out ground))return false;
  var hits=Physics.OverlapCapsule(ground+Vector3.up*.16f,ground+Vector3.up*.37f,.085f,~0,QueryTriggerInteraction.Ignore);
  return hits.All(c=>!c.enabled||floors.Contains(c));
 }
 public static void RepairHousePlacement(){
  EditorSceneManager.OpenScene(ScenePath);expansion=GameObject.Find(RootName).transform;int fixedHomes=0;
  foreach(Transform home in expansion){
   if(!home.name.StartsWith("Nhà vườn mới"))continue;
   var foundation=home.Find("Móng theo cao độ thực");if(foundation==null)continue;
   Vector3 target=foundation.position;float top=foundation.GetComponent<Renderer>().bounds.max.y;
   // Phòng gốc nằm ngoài bản đồ nhưng là con của prefab; không dùng nó để đo vỏ nhà ngoài đảo.
   var orphanRooms=home.GetComponentsInChildren<Transform>(true).Where(t=>t!=home&&t.Find("Arrive")!=null&&t.Find("Walk out")!=null).ToArray();
   foreach(var orphan in orphanRooms)Object.DestroyImmediate(orphan.gameObject);
   var rs=home.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled&&!r.transform.IsChildOf(foundation)&&r.GetComponent<TextMesh>()==null).ToArray();
   var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);
   home.position+=new Vector3(target.x-b.center.x,top+.02f-b.min.y,target.z-b.center.z);foundation.position=target;
   foreach(var door in home.GetComponentsInChildren<IssumDoor>(true)){door.threshold=door.transform.position;door.outward=Vector3.ProjectOnPlane(door.transform.forward,Vector3.up).normalized;}
   fixedHomes++;
  }
  File.AppendAllText(Report+"/Build.txt",$"Đo lại vỏ nhà ngoài đảo, bỏ phòng bản sao không dùng: {fixedHomes} nhà.\n");EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
  GroundPaths();
 }
 public static void FinalizeAndTest(){
  EditorSceneManager.OpenScene(ScenePath);expansion=GameObject.Find(RootName).transform;
  var names=new[]{"Issum • Đảo chính","Đảo Rừng","Đảo Mỏ","Đảo Đồng Cỏ","Đảo Bí Ẩn"};floors=Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None).Where(c=>names.Contains(c.name)||c.sharedMesh!=null&&(c.sharedMesh.name.StartsWith("Coast_")||c.sharedMesh.name.StartsWith("mff_island_"))).ToArray();Physics.SyncTransforms();
  int count=0;foreach(Transform home in expansion){if(!home.name.StartsWith("Nhà vườn mới"))continue;
   var door=home.GetComponentInChildren<IssumDoor>();var old=home.Find("Dốc lên hiên");if(old==null)continue;var material=old.GetComponent<Renderer>().sharedMaterial;
   Vector3 a=default,b=default;bool found=false;var pivot=home.Find("Móng theo cao độ thực").position;var pos=home.position;var rotation=home.rotation;
   foreach(float turn in new[]{0f,90f,-90f,180f}){var spin=Quaternion.AngleAxis(turn,Vector3.up);home.SetPositionAndRotation(pivot+spin*(pos-pivot),spin*rotation);door.threshold=door.transform.position;door.outward=Vector3.ProjectOnPlane(door.transform.forward,Vector3.up).normalized;Physics.SyncTransforms();a=door.threshold+door.outward*.38f;
    for(float distance=1.1f;distance<5.2f;distance+=.2f){if(!Ground(a+door.outward*distance,out var ground))continue;var end=ground+Vector3.up*.018f;float slope=Mathf.Atan2(Mathf.Abs(a.y-end.y),distance)*Mathf.Rad2Deg;if(slope>32)continue;b=end;found=true;break;}if(found)break;
   }
   if(!found)throw new Exception("Chưa đo được đầu dốc nhà "+home.name);
   Object.DestroyImmediate(old.gameObject);var ramp=GameObject.CreatePrimitive(PrimitiveType.Cube);ramp.name="Dốc lên hiên";ramp.transform.SetParent(home,true);ramp.transform.rotation=Quaternion.LookRotation(a-b,Vector3.up);ramp.transform.position=(a+b)*.5f-ramp.transform.up*.045f;ramp.transform.localScale=new Vector3(.65f,.09f,Vector3.Distance(a,b)+.12f);ramp.GetComponent<Renderer>().sharedMaterial=material;ramp.isStatic=true;
   var marker=home.Find("Đầu lối lên cửa");if(marker!=null)marker.position=b+door.outward*.10f;count++;
  }
  File.AppendAllText(Report+"/Build.txt",$"Đo và nối lại {count} dốc hiên xuống nền thật; giới hạn dốc 32 độ.\n");var paths=expansion.Find("Lối đi nối nhà mới");if(paths!=null)Object.DestroyImmediate(paths.gameObject);EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());GroundPaths();IslandExpansionQA.Run();
 }
 public static void GroundPaths(){
  EditorSceneManager.OpenScene(ScenePath);expansion=GameObject.Find(RootName).transform;var previousPaths=expansion.Find("Lối đi nối nhà mới");if(previousPaths!=null){if(previousPaths.childCount>0)return;Object.DestroyImmediate(previousPaths.gameObject);}
  var names=new[]{"Issum • Đảo chính","Đảo Rừng","Đảo Mỏ","Đảo Đồng Cỏ","Đảo Bí Ẩn"};floors=Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None).Where(c=>names.Contains(c.name)||c.sharedMesh!=null&&(c.sharedMesh.name.StartsWith("Coast_")||c.sharedMesh.name.StartsWith("mff_island_"))).ToArray();Physics.SyncTransforms();
  var group=new GameObject("Lối đi nối nhà mới").transform;group.SetParent(expansion,false);var mat=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/Path.mat");int routes=0,pieces=0;
  var old=Object.FindObjectsByType<IssumDoor>(FindObjectsSortMode.None).Where(d=>!d.transform.IsChildOf(expansion)).Select(d=>d.threshold+d.outward*.85f).ToArray();
  foreach(var door in expansion.GetComponentsInChildren<IssumDoor>()){
   // Tọa độ ngưỡng là tọa độ thế giới; bản sao từ hierarchy có transform cha khác cần đo lại.
   door.threshold=door.transform.position;door.outward=Vector3.ProjectOnPlane(door.transform.forward,Vector3.up).normalized;
   Vector3 start=door.threshold+door.outward*1.25f;
   Ground(start,out var debugGround);File.AppendAllText(Report+"/PathDiagnostics.txt",door.name+" at "+start+" ground="+debugGround+" floors="+floors.Length+" blockers="+string.Join(",",Physics.OverlapCapsule(debugGround+Vector3.up*.16f,debugGround+Vector3.up*.37f,.085f,~0,QueryTriggerInteraction.Ignore).Select(c=>c.name))+"\n");
   var targets=old.Where(q=>Vector2.Distance(new Vector2(q.x,q.z),new Vector2(start.x,start.z))<20).OrderBy(q=>Vector3.Distance(q,start)).Take(8).ToArray();
   List<Vector3> result=null;
   foreach(var target in targets){result=FindGroundRoute(start,target);if(result!=null)break;}
   if(result==null||result.Count<2)continue;routes++;
   // Một dải mesh liên tục cho mỗi tuyến, tránh nhiều hộp đè mặt nhau tại góc rẽ.
   var vertices=new List<Vector3>();var triangles=new List<int>();var uv=new List<Vector2>();float along=0;
   for(int i=0;i<result.Count;i++){
    var tangent=result[Mathf.Min(result.Count-1,i+1)]-result[Mathf.Max(0,i-1)];var side=Vector3.Cross(Vector3.up,tangent).normalized*.20f;
    if(i>0)along+=Vector3.Distance(result[i-1],result[i]);
    foreach(var offset in new[]{-side,side}){var at=result[i]+offset;if(Ground(at,out var edge))at=edge;vertices.Add(at+Vector3.up*.025f);}
    uv.Add(new Vector2(0,along));uv.Add(new Vector2(1,along));
    if(i<result.Count-1){int k=i*2;triangles.AddRange(new[]{k,k+2,k+1,k+1,k+2,k+3});}
   }
   string folder=Art+"/Paths";Directory.CreateDirectory(folder);AssetDatabase.Refresh();string path=folder+"/Branch-"+routes+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);bool fresh=mesh==null;if(fresh)mesh=new Mesh();else mesh.Clear();mesh.name="Đường nhánh "+routes;mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.SetUVs(0,uv);mesh.RecalculateNormals();mesh.RecalculateBounds();if(fresh)AssetDatabase.CreateAsset(mesh,path);else EditorUtility.SetDirty(mesh);
   var strip=new GameObject("Đường đất liên tục "+routes);strip.transform.SetParent(group,false);strip.AddComponent<MeshFilter>().sharedMesh=mesh;strip.AddComponent<MeshRenderer>().sharedMaterial=mat;strip.isStatic=true;pieces+=result.Count-1;
  }
  File.AppendAllText(Report+"/Build.txt",$"Đường nhánh kiểm tra capsule trên nền: {routes} tuyến, {pieces} đoạn; không cần NavMesh trong Edit Mode.\n");EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
 }
 public static void SmoothPathsAndTest(){
  EditorSceneManager.OpenScene(ScenePath);var group=GameObject.Find(RootName).transform.Find("Lối đi nối nhà mới");if(group!=null)Object.DestroyImmediate(group.gameObject);EditorSceneManager.SaveScene(SceneManager.GetActiveScene());GroundPaths();AssetDatabase.SaveAssets();IslandExpansionQA.Run();
 }
 static List<Vector3> FindGroundRoute(Vector3 from,Vector3 to){
  const float step=.35f;var origin=new Vector3(Mathf.Min(from.x,to.x)-3,0,Mathf.Min(from.z,to.z)-3);
  int w=Mathf.CeilToInt((Mathf.Abs(from.x-to.x)+6)/step),h=Mathf.CeilToInt((Mathf.Abs(from.z-to.z)+6)/step);
  var points=new Dictionary<Vector2Int,Vector3>();var invalid=new HashSet<Vector2Int>();
  Func<Vector2Int,bool> valid=k=>{
   if(k.x<0||k.y<0||k.x>w||k.y>h||invalid.Contains(k))return false;if(points.ContainsKey(k))return true;
   if(WalkCell(origin+new Vector3(k.x*step,0,k.y*step),out var g)){points[k]=g;return true;}invalid.Add(k);return false;
  };
  Vector2Int a=new Vector2Int(Mathf.RoundToInt((from.x-origin.x)/step),Mathf.RoundToInt((from.z-origin.z)/step)),b=new Vector2Int(Mathf.RoundToInt((to.x-origin.x)/step),Mathf.RoundToInt((to.z-origin.z)/step));
  Func<Vector2Int,Vector2Int> nearest=k=>{for(int r=0;r<5;r++)for(int x=-r;x<=r;x++)for(int y=-r;y<=r;y++){var q=k+new Vector2Int(x,y);if(valid(q))return q;}return k;};
  a=nearest(a);b=nearest(b);if(!valid(a)||!valid(b))return null;
  var queue=new List<Vector2Int>{a};var cost=new Dictionary<Vector2Int,float>{{a,0}};var parent=new Dictionary<Vector2Int,Vector2Int>();var closed=new HashSet<Vector2Int>();
  var directions=new[]{new Vector2Int(1,0),new Vector2Int(-1,0),new Vector2Int(0,1),new Vector2Int(0,-1)};
  for(int n=0;queue.Count>0&&n<6000;n++){
   var current=queue.OrderBy(k=>cost[k]+Vector2Int.Distance(k,b)).First();queue.Remove(current);if(current==b){var route=new List<Vector3>{points[b]};while(current!=a){current=parent[current];route.Add(points[current]);}route.Reverse();return route;}closed.Add(current);
   foreach(var d in directions){var next=current+d;if(closed.Contains(next)||!valid(next)||Mathf.Abs(points[next].y-points[current].y)>.13f)continue;float c=cost[current]+1;if(!cost.TryGetValue(next,out var before)||c<before){cost[next]=c;parent[next]=current;if(!queue.Contains(next))queue.Add(next);}}
  }
  return null;
 }
}
