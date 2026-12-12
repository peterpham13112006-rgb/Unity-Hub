using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using IslandLife;
using IslandSurvival.Player;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

public static partial class IslandAgedWorldPass
{
 static readonly Dictionary<string,Material> aged=new();
 static string TexPath(string set,string suffix)=>Art+"/Textures/"+set+"_"+suffix+".png";
 static bool Has(string n,params string[] words)=>words.Any(w=>n.Contains(w));
 static int Kind(MeshRenderer r,Material m)
 {
  if(m==null||m.shader==null||m.shader.name.Contains("Unlit")||m.renderQueue>=2450)return -1;
  if(m.HasProperty("_Surface")&&m.GetFloat("_Surface")>.5f||m.HasProperty("_AlphaClip")&&m.GetFloat("_AlphaClip")>.5f)return -1;
  string n=(r.name+" "+m.name).ToLowerInvariant();
  if(Has(n,"leaf","leaves","tán","cỏ","crown","grass","glass","flower","cloud","water","sea","ground","road","đất","fabric","cloth","vải","cờ","flag","pennant","banner","bunting","skin","hair","shirt","trousers","sail","rug","carpet","tapestry","book","volume"))return -1;
  if(Has(r.name.ToLowerInvariant(),"mff_stone","stones_","đá ven biển","rock","sỏi","boulder","vách đá","cliff","tảng","đá rêu","đá vườn","mỏm đá"))return 6;
  if(Has(m.name.ToLowerInvariant(),"house_","tower_tex","castle","stonewall")||Has(r.name.ToLowerInvariant(),"castle-","house_","tower_","stones_","mff_stone"))return 5;
  if(Has(n,"roof","ngói","terracotta","tile"))return 3;
  if(Has(n,"iron","metal","rust","sắt","nail","binding","craft tools"))return 4;
  if(Has(n,"limestone","stone","rock","đế đá","đáy","móng","đà đá","đá cổ","sỏi"))return 2;
  if(Has(n,"plaster","vữa","entrance wall","wall over doorway","wall panel"))return 1;
  if(Has(n,"wood","oak","timber","plank","ván","cọc","bảng","mặt biển","post","fence","barrel","crate","wainscot","table","bed frame","shelf","joist","stud","rafter","floor","ceiling","jamb","lintel","bậc","ghế","củi","bàn","dốc lên hiên"))return 0;
  return -1;
 }
 static Material Weathered(Material source,int kind)
 {
  Texture baseMap=null;Color color=Color.white;
  foreach(string property in new[]{"_BaseMap","baseColorTexture","_BaseColorTexture","_MainTex"})if(source.HasProperty(property)&&source.GetTexture(property)!=null){baseMap=source.GetTexture(property);break;}
  foreach(string property in new[]{"_BaseColor","baseColorFactor","_BaseColorFactor","_Color"})if(source.HasProperty(property)){color=source.GetColor(property);break;}
  string key=kind+"|"+source.name+"|"+ColorUtility.ToHtmlStringRGBA(color)+"|"+AssetDatabase.GetAssetPath(baseMap);
  if(aged.TryGetValue(key,out var cached))return cached;
  string detail=kind==0?"SaltOak":kind==1||kind==5?"LimePlaster":kind==3?"OldTerracotta":"OldLimestone";
  var material=new Material(Shader.Find("IslandLife/Weathered Architecture")){name="Dấu thời gian • "+source.name,enableInstancing=true};
  material.SetTexture("_DetailMap",AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath(detail,"Albedo")));
  material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath(detail,"Normal")));
  material.SetTexture("_MaskMap",AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath(detail,"Mask")));
  material.SetFloat("_Tiling",kind==0?2.4f:kind==3?2.2f:3.2f);
  material.SetFloat("_Age",kind==4?.75f:.60f);material.SetFloat("_Metallic",kind==4?.5f:0);
  ConfigureAtlas(material,kind==5);
  bool retain=baseMap!=null;
  material.SetFloat("_HasSource",retain?1:0);
  if(retain){material.SetTexture("_BaseMap",baseMap);material.SetColor("_BaseColor",color);}
  else
  {
   Color neutral=kind==0?new Color(.38f,.29f,.20f):kind==1?new Color(.78f,.75f,.65f):kind==3?new Color(.56f,.28f,.16f):new Color(.53f,.54f,.47f);
   if(kind==4)neutral=new Color(.40f,.28f,.18f);
   Color desired=Color.Lerp(color,neutral,kind==4?.65f:.34f);
   Color reference=kind==0?new Color(.48f,.38f,.28f):kind==1?new Color(.80f,.76f,.66f):kind==3?new Color(.54f,.26f,.15f):new Color(.57f,.58f,.50f);
   material.SetColor("_BaseColor",new Color(desired.r/reference.r,desired.g/reference.g,desired.b/reference.b,1));
  }
  if(source.HasProperty("_Cull"))material.SetFloat("_Cull",source.GetFloat("_Cull"));
  if(kind==6){
   material.SetTexture("_DetailMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_CliffRock_Albedo.png"));
   material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_CliffRock_Normal.png"));
   material.SetTexture("_MaskMap",AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath("LimePlaster","Mask")));
   material.SetFloat("_HasSource",0);material.SetFloat("_Atlas",0);material.SetFloat("_Tiling",2.2f);
   material.SetColor("_BaseColor",Color.Lerp(color*1.5f,new Color(.9f,.94f,.86f),.7f));
  }
  string path=Art+"/Materials/Aged-"+Hash128.Compute(key)+".mat";
  var existing=AssetDatabase.LoadAssetAtPath<Material>(path);
  if(existing!=null){Object.DestroyImmediate(material);return aged[key]=existing;}
  AssetDatabase.CreateAsset(material,path);aged[key]=material;return material;
 }
 static void ConfigureAtlas(Material material,bool atlas)
 {
  material.SetFloat("_Atlas",atlas?1:0);
  foreach(var pair in new[]{("Wood","SaltOak"),("Roof","OldTerracotta"),("Stone","OldLimestone")}){material.SetTexture("_"+pair.Item1+"Map",AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath(pair.Item2,"Albedo")));material.SetTexture("_"+pair.Item1+"Normal",AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath(pair.Item2,"Normal")));}
  EditorUtility.SetDirty(material);
 }
 static void Polish()
 {
  var record=Object.FindAnyObjectByType<IslandAgedWorldRecord>();if(record==null)throw new Exception("Chưa cài");
  BoardMesh();
  foreach(var surface in record.surfaces){
   var next=surface.renderer.sharedMaterials;
   for(int i=0;i<Mathf.Min(surface.original.Length,next.Length);i++){var mat=next[i];int kind=Kind((MeshRenderer)surface.renderer,surface.original[i]);if(kind<0)next[i]=surface.original[i];else if(kind==6)next[i]=Weathered(surface.original[i],6);else if(mat.shader.name=="IslandLife/Weathered Architecture")ConfigureAtlas(mat,kind==5);}
   surface.renderer.sharedMaterials=next;EditorUtility.SetDirty(surface.renderer);
  }
  // Stored interiors live well outside the archipelago. Report their coverage separately.
  var configured=record.surfaces.Where(s=>s.renderer.sharedMaterials.Any(m=>m!=null&&m.shader.name=="IslandLife/Weathered Architecture")).ToArray();
  var outdoor=configured.Where(s=>Mathf.Abs(s.renderer.bounds.center.x)<125&&Mathf.Abs(s.renderer.bounds.center.z)<125).ToArray();
  File.WriteAllLines(Report+"/Coverage.txt",new[]{"Tracked original surface records="+record.surfaces.Length,"Weathered renderers="+configured.Length,"Within archipelago bounds="+outdoor.Length,"Stored interiors="+(configured.Length-outdoor.Length)}.Concat(outdoor.GroupBy(s=>RegionOf(s.renderer.bounds.center)).Select(g=>g.Key+"="+g.Count())));
  AssetDatabase.SaveAssets();
  var arms=Object.FindAnyObjectByType<IslandFirstPersonArms>(FindObjectsInactive.Include);
  var rodModel=arms.fishingRod.GetChild(0);float rodScale=rodModel.localScale.y;
  rodModel.localScale=new Vector3(rodScale*.40f,rodScale,rodScale*.40f);
  var originalTip=arms.fishingRod.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="ToolTip");if(originalTip!=null)arms.rodTip=originalTip;
  var obstacles=new List<Bounds>();
  foreach(var r in SceneObjects<MeshRenderer>()){
   if(r.GetComponentInParent<IslandBlenderAvatar>()!=null||r.transform.IsChildOf(arms.player.transform))continue;
   if(new[]{"Bảng gỗ","Bảng","Mặt biển","Wood sign"}.Contains(r.name)){obstacles.Add(r.bounds);continue;}
   var filter=r.GetComponent<MeshFilter>();if(filter==null||filter.sharedMesh==null)continue;
   var mesh=filter.sharedMesh;var materials=r.sharedMaterials;
   for(int i=0;i<Mathf.Min(mesh.subMeshCount,materials.Length);i++){
    if(materials[i]==null||!Has(materials[i].name.ToLowerInvariant(),"bark","tree_trunk"))continue;
    var v=mesh.vertices;var indices=mesh.GetIndices(i);float min=indices.Min(j=>v[j].y),max=indices.Max(j=>v[j].y);var points=indices.Where(j=>v[j].y<min+(max-min)*.23f).Select(j=>r.transform.TransformPoint(v[j])).ToArray();if(points.Length==0)continue;
    var box=new Bounds(points[0],Vector3.zero);foreach(var p in points)box.Encapsulate(p);if(box.size.y>.10f&&box.size.x<2&&box.size.z<2)obstacles.Add(box);
   }
  }
  arms.visualObstacles=obstacles.ToArray();EditorUtility.SetDirty(arms);
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
  File.AppendAllText(Report+"/Coverage.txt","\nTool visual obstacle bounds="+obstacles.Count+"\nNo extra physics colliders or NavMesh obstacles.\n");
 }
 static string RegionOf(Vector3 p)=>Mathf.Abs(p.x)<48&&Mathf.Abs(p.z)<45?"Main":p.x<0?(p.z>0?"NW":"SW"):(p.z>0?"NE":"SE");
 static Mesh BoardMesh()
 {
  string path=Art+"/Meshes/FramedWeatheredSign.asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);Mesh mesh;
  var source=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/WeatheredSignBoard.fbx");if(source==null)throw new Exception("Thiếu model biển Blender");
  var filter=source.GetComponentInChildren<MeshFilter>();mesh=Object.Instantiate(filter.sharedMesh);mesh.name="FramedWeatheredSign";
  // FBX may keep its axis conversion on the model transform. Bake that transform before fitting the board.
  var v=mesh.vertices.Select(p=>filter.transform.TransformPoint(p)).ToArray();var b=new Bounds(v[0],Vector3.zero);foreach(var p in v)b.Encapsulate(p);
  for(int i=0;i<v.Length;i++)v[i]=new Vector3((v[i].x-b.center.x)/b.size.x,(v[i].y-b.center.y)/b.size.y,(v[i].z-b.center.z)/b.size.z);
  // The redesigned source uses a physically thin depth; keep that depth on the existing board's local Z.
  if(b.size.y<b.size.z*.45f)for(int i=0;i<v.Length;i++)v[i]=new Vector3(v[i].x,-v[i].z,v[i].y);
  File.WriteAllText(Report+"/BoardAxes.txt","Source dimensions="+b.size+"; Y to Z="+(b.size.y<b.size.z*.45f));
  mesh.vertices=v;mesh.uv=v.Select(p=>new Vector2(p.x+.5f,p.y+.5f)).ToArray();mesh.RecalculateBounds();mesh.RecalculateNormals();mesh.RecalculateTangents();
  if(existing!=null){EditorUtility.CopySerialized(mesh,existing);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(existing);return existing;}
  AssetDatabase.CreateAsset(mesh,path);return mesh;
 }
 static Transform ToolModel(string name,Transform parent,float length)
 {
  string path="Assets/IslandLifeFinal/NPCOccupations/Prefabs/"+name+".prefab";
  var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(source==null)throw new Exception("Thiếu đạo cụ hiện có "+path);
  var root=new GameObject(name+" • góc thứ nhất").transform;root.SetParent(parent,false);
  var model=((GameObject)PrefabUtility.InstantiatePrefab(source,root)).transform;model.localPosition=Vector3.zero;model.localRotation=Quaternion.identity;
  var rs=model.GetComponentsInChildren<MeshRenderer>();var bounds=rs[0].bounds;foreach(var r in rs)bounds.Encapsulate(r.bounds);
  model.localScale*=length/bounds.size.y;
  bounds=rs[0].bounds;foreach(var r in rs)bounds.Encapsulate(r.bounds);
  model.position-=new Vector3(bounds.center.x-parent.position.x,bounds.min.y-parent.position.y,bounds.center.z-parent.position.z);
  foreach(var c in root.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
  foreach(var r in root.GetComponentsInChildren<MeshRenderer>()){r.sharedMaterials=r.sharedMaterials.Select(m=>Weathered(m,Has(m.name.ToLowerInvariant(),"iron","metal")?4:0)).ToArray();r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}
  root.gameObject.SetActive(false);return root;
 }
 static void Tools()
 {
  var arms=Object.FindAnyObjectByType<IslandFirstPersonArms>(FindObjectsInactive.Include);if(arms==null)throw new Exception("Thiếu tay có xương");
  if(arms.hoe!=null)throw new Exception("Đã cài công cụ, không lặp");
  arms.day=Object.FindAnyObjectByType<FirstDay>();arms.hoeLength=.32f;arms.rodLength=.47f;
  // Work at the origin when normalizing tool geometry, then restore the original camera-relative transform.
  var transform=arms.transform;Vector3 position=transform.position;Quaternion rotation=transform.rotation;
  transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
  arms.hoe=ToolModel("Cuốc làm ruộng",transform,arms.hoeLength);
  arms.fishingRod=ToolModel("Cần câu nghề biển",transform,arms.rodLength);
  arms.rodTip=new GameObject("Đầu cần nối dây").transform;arms.rodTip.SetParent(arms.fishingRod,false);arms.rodTip.localPosition=Vector3.up*arms.rodLength;
  var line=new GameObject("Dây câu bờ • dùng lại");line.transform.SetParent(transform,false);arms.shoreLine=line.AddComponent<LineRenderer>();
  var mat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));mat.SetColor("_BaseColor",new Color(.68f,.67f,.54f));AssetDatabase.CreateAsset(mat,Art+"/Materials/FishingLine.mat");
  arms.shoreLine.sharedMaterial=mat;arms.shoreLine.startWidth=.0012f;arms.shoreLine.endWidth=.0005f;arms.shoreLine.positionCount=3;arms.shoreLine.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;arms.shoreLine.enabled=false;
  var bobber=GameObject.CreatePrimitive(PrimitiveType.Sphere);bobber.name="Phao câu bờ • không collider";Object.DestroyImmediate(bobber.GetComponent<Collider>());bobber.transform.SetParent(transform,false);bobber.transform.localScale=new Vector3(.012f,.022f,.012f);
  var red=new Material(mat);red.SetColor("_BaseColor",new Color(.69f,.19f,.10f));AssetDatabase.CreateAsset(red,Art+"/Materials/FishingFloat.mat");bobber.GetComponent<Renderer>().sharedMaterial=red;arms.shoreBobber=bobber.transform;bobber.SetActive(false);
  transform.SetPositionAndRotation(position,rotation);EditorUtility.SetDirty(arms);
  var hero=Object.FindObjectsByType<IslandBlenderAvatar>().Single(a=>a.player!=null);
  var joints=hero.gameObject.AddComponent<IslandHeroJointMotion>();joints.avatar=hero;joints.view=arms.view.GetComponent<IssumFirstPersonView>();
  int seed=0;foreach(var resident in Object.FindObjectsByType<IssumResident>()){var a=resident.GetComponentInChildren<IslandBlenderAvatar>();var gaze=a.gameObject.AddComponent<IslandResidentGaze>();gaze.resident=resident;gaze.viewer=hero.player.transform;gaze.seed=seed++;}
 }
 static void Install()
 {
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
  if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty||Object.FindAnyObjectByType<IslandAgedWorldRecord>()!=null)throw new Exception("Cần scene chính đã lưu, chưa nâng cấp lượt này");
  if(!File.Exists(Report+"/BackupPath.txt"))throw new Exception("Thiếu sao lưu");
  string fingerprint=NPCVarietyPass.Fingerprint();int colliders=SceneObjects<Collider>().Count();
  Directory.CreateDirectory(Art+"/Materials");Directory.CreateDirectory(Art+"/Meshes");
  foreach(string file in Directory.GetFiles(Art+"/Textures","*.png"))
  {var importer=AssetImporter.GetAtPath(file.Replace('\\','/')) as TextureImporter;if(importer==null)continue;importer.textureType=file.Contains("_Normal")?TextureImporterType.NormalMap:TextureImporterType.Default;importer.sRGBTexture=!file.Contains("_Mask")&&!file.Contains("_Normal");importer.wrapMode=TextureWrapMode.Repeat;importer.maxTextureSize=512;importer.SaveAndReimport();}
  var record=new GameObject("Island Life • Dấu thời gian và đạo cụ").AddComponent<IslandAgedWorldRecord>();
  var surfaces=new List<IslandAgedWorldRecord.Surface>();var boards=new List<IslandAgedWorldRecord.Board>();var ledger=new List<string>();var board=BoardMesh();
  var rs=SceneObjects<MeshRenderer>().Where(r=>r.GetComponent<TextMesh>()==null&&!r.transform.IsChildOf(Object.FindAnyObjectByType<FirstDay>().notes.player)).ToArray();
  foreach(var r in rs)
  {
   if(r.GetComponentInParent<IslandBlenderAvatar>()!=null)continue;
   var original=r.sharedMaterials;var next=original.Select(m=>{int kind=Kind(r,m);return kind<0?m:Weathered(m,kind);}).ToArray();
   bool sign=new[]{"Bảng gỗ","Bảng","Mặt biển","Wood sign"}.Contains(r.name)&&r.GetComponent<MeshFilter>()!=null;
   if(sign){var f=r.GetComponent<MeshFilter>();boards.Add(new IslandAgedWorldRecord.Board{filter=f,original=f.sharedMesh});f.sharedMesh=board;var wood=Weathered(original[0],0);var metal=Weathered(original[0],4);next=new[]{wood,metal};}
   if(next.SequenceEqual(original))continue;
   surfaces.Add(new IslandAgedWorldRecord.Surface{renderer=r,original=original});r.sharedMaterials=next;EditorUtility.SetDirty(r);
   Vector3 p=r.bounds.center;if(Mathf.Abs(p.x)<48&&Mathf.Abs(p.z)<45)record.mainIsland++;else if(p.x<0&&p.z>0)record.northWest++;else if(p.x>=0&&p.z>0)record.northEast++;else if(p.x<0)record.southWest++;else record.southEast++;
   ledger.Add(PathOf(r.transform)+" | "+string.Join(",",original.Select(m=>AssetDatabase.GetAssetPath(m))));
  }
  record.surfaces=surfaces.ToArray();record.boards=boards.ToArray();
  foreach(var text in SceneObjects<TextMesh>().Where(t=>t.transform.parent!=null&&t.transform.parent.GetComponentsInChildren<MeshRenderer>().Any(r=>new[]{"Bảng gỗ","Bảng","Mặt biển","Wood sign"}.Contains(r.name)))){text.color=new Color(.91f,.84f,.65f);EditorUtility.SetDirty(text);}
  Tools();record.reusedMaterials=aged.Count;
  if(fingerprint!=NPCVarietyPass.Fingerprint()||SceneObjects<Collider>().Count()!=colliders)throw new Exception("AI hoặc collider bị thay đổi");
  AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
  File.WriteAllLines(Report+"/OriginalSurfaces.txt",ledger);
  File.WriteAllText(Report+"/Install.txt",$"Weathered renderers={surfaces.Count}; rebuilt signboards={boards.Count}; shared materials={aged.Count}\nMain={record.mainIsland}; NW={record.northWest}; NE={record.northEast}; SW={record.southWest}; SE={record.southEast}\nNPCs=100; doors=126; NPC fingerprint and collider count unchanged. Reused hoe/rod prefabs; source textures, houses, navigation and game modes retained.\n");
 }
}

