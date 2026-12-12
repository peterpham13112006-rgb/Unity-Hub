using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Unity.AI.Navigation;
using FloatingIslandDefense;
using IslandLife;
using Object=UnityEngine.Object;

public static partial class JapaneseIslandPass
{
 static readonly string[] Models={"MachiyaTeaHouse","FisherCottage","LoftAtelier","TownGable","StoneLantern","BambooClump","ToriiEntrance"};
 static string output;
 static Transform Node(Transform p,string n){var t=new GameObject(n).transform;t.SetParent(p,false);return t;}
 static Transform Find(Transform p,string n)=>p.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==n);
 static Material Mat(Material source)
 {
  string name=source.name.Replace(" (Instance)","");string path=Art+"/Materials/"+name+".mat";
  var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m!=null)return m;
  m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name,enableInstancing=true};
  Color col=source.HasProperty("_BaseColor")?source.GetColor("_BaseColor"):source.color;
  m.SetColor("_BaseColor",col);m.SetFloat("_Smoothness",name.Contains("Glass")?.22f:.16f);
  string texture=name.Contains("Wood")?"SaltOak":name.Contains("Stone")?"OldLimestone":null;
  if(texture!=null){var normal=AssetDatabase.LoadAssetAtPath<Texture>("Assets/IslandLifeFinal/AgedWorld/Textures/"+texture+"_Normal.png");if(normal!=null){m.SetTexture("_BumpMap",normal);m.SetFloat("_BumpScale",.45f);m.EnableKeyword("_NORMALMAP");}var albedo=AssetDatabase.LoadAssetAtPath<Texture>("Assets/IslandLifeFinal/AgedWorld/Textures/"+texture+"_Albedo.png");m.SetTexture("_BaseMap",albedo);}
  if(name.Contains("Glass")){col.a=.15f;m.SetColor("_BaseColor",col);m.SetFloat("_Surface",1);m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);m.SetFloat("_ZWrite",0);m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.renderQueue=3000;m.SetShaderPassEnabled("ShadowCaster",false);}
  if(name.Contains("Lantern")||name.Contains("PaperGlow")){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",new Color(.95f,.55f,.20f)*.40f);}
  AssetDatabase.CreateAsset(m,path);return m;
 }
 static void Import()
 {
  Directory.CreateDirectory(Art+"/Materials");Directory.CreateDirectory(Art+"/Prefabs");AssetDatabase.Refresh();
  var lines=new List<string>();foreach(string name in Models){string path=Art+"/Models/"+name+".fbx";Need(File.Exists(path),"Missing model "+path);var importer=(ModelImporter)AssetImporter.GetAtPath(path);Need(importer!=null,"Import not finished: "+path);if(!importer.isReadable){importer.isReadable=true;importer.importCameras=false;importer.importLights=false;importer.importAnimation=false;importer.SaveAndReimport();}
   var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);Need(source!=null,"Missing imported "+name);var root=new GameObject(name);try{var model=Object.Instantiate(source,root.transform).transform;model.name="Blender geometry";
    var threshold=Find(model,"DoorThreshold");if(threshold!=null){var room=Find(model,"RoomCenter");var inside=Vector3.ProjectOnPlane(room.position-threshold.position,Vector3.up).normalized;model.rotation=Quaternion.FromToRotation(inside,Vector3.forward)*model.rotation;model.position-=threshold.position;}
    foreach(var r in model.GetComponentsInChildren<MeshRenderer>(true)){if(r.name.StartsWith("COL_")){r.enabled=false;var c=r.gameObject.AddComponent<MeshCollider>();c.sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;}else r.sharedMaterials=r.sharedMaterials.Select(Mat).ToArray();}
    foreach(var r in model.GetComponentsInChildren<MeshRenderer>(true))r.gameObject.isStatic=!(Find(model,"DoorHinge")!=null&&r.transform.IsChildOf(Find(model,"DoorHinge")));
    PrefabUtility.SaveAsPrefabAsset(root,Art+"/Prefabs/"+name+".prefab");lines.Add(name+" | inside +Z | "+root.GetComponentsInChildren<MeshRenderer>().Count(r=>r.enabled)+" renderers | real COL_* collision");
   }finally{Object.DestroyImmediate(root);}
  }AssetDatabase.SaveAssets();File.WriteAllLines(Report+"/Import.txt",lines);
 }
 static Transform House(Transform parent,string model,string name,Vector3 threshold,Vector3 outward,float scale)
 {
  var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Prefabs/"+model+".prefab");Need(asset!=null,"Import required "+model);
  var house=Object.Instantiate(asset,parent).transform;house.name=name;house.SetPositionAndRotation(threshold,Quaternion.LookRotation(-outward));house.localScale=Vector3.one*scale;return house;
 }
 static IssumDoor Door(Transform house,Transform parent,IssumDoor reuse=null)
 {
  var marker=Find(house,"DoorThreshold");var outside=Find(house,"DoorOutside");var frame=reuse!=null?reuse.transform:Node(parent,"Cửa • "+house.name);
  var outward=(outside.position-marker.position).normalized;frame.SetPositionAndRotation(marker.position,Quaternion.LookRotation(outward));var ps=frame.parent!=null?frame.parent.lossyScale:Vector3.one;frame.localScale=new Vector3(1/ps.x,1/ps.y,1/ps.z);
  var d=reuse!=null?reuse:frame.gameObject.AddComponent<IssumDoor>();
  if(reuse!=null&&d.first!=null)d.first.gameObject.SetActive(false);
  var oldHinge=Find(house,"DoorHinge");Need(oldHinge!=null,"DoorHinge missing "+house.name);
  var pivot=Node(frame,"Bản lề gỗ mới");pivot.position=oldHinge.position;pivot.rotation=frame.rotation;
  var leaf=Node(pivot,"Cánh cửa • mở hai phía");
  var renderers=oldHinge.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.enabled&&!r.name.StartsWith("COL_")).ToArray();Need(renderers.Length>0,"Missing visible door");
  int id=0;foreach(var r in renderers){var filter=r.GetComponent<MeshFilter>();var mesh=Object.Instantiate(filter.sharedMesh);mesh.name="DoorLeaf-"+house.name+"-"+id;var matrix=leaf.worldToLocalMatrix*r.transform.localToWorldMatrix;mesh.vertices=mesh.vertices.Select(v=>matrix.MultiplyPoint3x4(v)).ToArray();mesh.normals=mesh.normals.Select(v=>matrix.inverse.transpose.MultiplyVector(v).normalized).ToArray();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,output+"/DoorLeaf-"+doorCount+"-"+id+".asset");var node=Node(leaf,r.name);node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;node.gameObject.AddComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials;id++;}
  oldHinge.gameObject.SetActive(false);var bc=leaf.gameObject.AddComponent<BoxCollider>();float sc=house.lossyScale.x;bc.center=new Vector3(.575f*sc,1.05f*sc,0);bc.size=new Vector3(1.15f*sc,2.1f*sc,.075f*sc);
  // Imported axes may mirror the hinge; measure the baked visible mesh rather than assuming a handedness.
  var b=leaf.GetComponentsInChildren<MeshFilter>().Select(f=>f.sharedMesh.bounds).Aggregate((a,c)=>{a.Encapsulate(c);return a;});bc.center=b.center;bc.size=b.size+new Vector3(.004f,0,.008f);
  d.first=leaf;d.firstBlocker=bc;d.second=null;d.secondBlocker=null;d.firstAngle=102;d.outward=outward;d.threshold=marker.position;d.throughPassage=true;
  if(d.originalBlockers!=null)foreach(var c in d.originalBlockers)if(c!=null)c.enabled=false;d.originalBlockers=Array.Empty<BoxCollider>();
  if(d.targetZone==null)d.targetZone=frame.gameObject.AddComponent<BoxCollider>();d.targetZone.isTrigger=true;d.targetZone.center=new Vector3(0,1.05f*sc,0);d.targetZone.size=new Vector3(1.35f*sc,2.1f*sc,.22f);
  var portal=d.GetComponent<IssumRoomEntrance>();if(portal!=null)portal.enabled=false;var preview=d.GetComponent<IssumRoomPreview>();if(preview!=null)Object.DestroyImmediate(preview);
  doorCount++;return d;
 }
 static int doorCount;
 static void Shelter(Transform house,List<CoastalAtmosphere.RainShelter> list)
 {
  var roofs=house.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled&&r.name.Contains("Roof")).ToArray();if(roofs.Length==0)return;var points=roofs.SelectMany(r=>r.GetComponent<MeshFilter>().sharedMesh.vertices.Select(v=>house.InverseTransformPoint(r.transform.TransformPoint(v)))).ToArray();float min=points.Min(v=>v.z),max=points.Max(v=>v.z),height=points.Min(v=>v.y);list.Add(new CoastalAtmosphere.RainShelter{origin=house,halfWidth=points.Max(v=>Mathf.Abs(v.x)),frontEave=new Vector2(min,height),ridge=new Vector2((min+max)*.5f,points.Max(v=>v.y)),rearEave=new Vector2(max,height)});
 }
 static void Build()
 {
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();Need(!scene.isDirty&&!EditorApplication.isPlayingOrWillChangePlaymode,"Need saved main scene");Need(Object.FindAnyObjectByType<JapaneseIslandRevision>()==null,"Already installed, do not duplicate");
  string stamp=DateTime.Now.ToString("yyyyMMdd_HHmmss");string backup="Backups/JapaneseIsland-apply-"+stamp;Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");output=Art+"/Pass-"+stamp;Directory.CreateDirectory(output);AssetDatabase.Refresh();doorCount=0;TerrainIndex();
  var village=Object.FindAnyObjectByType<IslandSlumVillage>();var previous=Object.FindAnyObjectByType<IslandHousingRevision>();Need(village!=null&&previous!=null,"Need repaired island");var day=Object.FindAnyObjectByType<FirstDay>();var input=day.notes.player.GetComponent<IssumDoorInteraction>();var fingerprint=NPCVarietyPass.Fingerprint();var mainland=Object.FindObjectsByType<NavMeshSurface>().Where(n=>n.GetComponent<IslandSlumVillage>()==null).Select(n=>n.navMeshData).ToArray();
  try{
   var root=Node(village.transform,"Đảo Nhật Bản • Bến Đông");var revision=root.gameObject.AddComponent<JapaneseIslandRevision>();revision.originalResidentFingerprint=fingerprint;
   var oldDoors=previous.doors;var oldHouses=previous.houses;foreach(var h in oldHouses)h.gameObject.SetActive(false);var oldPath=previous.transform.Find("Đường đất nối nhà với bến");if(oldPath!=null)oldPath.gameObject.SetActive(false);
   var houses=new List<Transform>();var doors=new List<IssumDoor>();var shelters=day.atmosphere.rainShelters.Where(s=>s.origin!=null&&!oldHouses.Any(h=>s.origin==h||s.origin.IsChildOf(h))).ToList();
   string[] types={"FisherCottage","LoftAtelier","MachiyaTeaHouse","MachiyaTeaHouse","FisherCottage","LoftAtelier"};string[] names={"Nhà thuyền An","Xưởng mộc Bình","Trà quán Chi","Nhà vườn Dũng","Kho hàng Hạnh","Nhà khách Sơn"};
   for(int i=0;i<6;i++){Vector3 p=new Vector3(84+(i%3)*7,6.5f,i<3?-14.4f:-5.6f);var outward=i<3?Vector3.forward:Vector3.back;float scale=i==2||i==3?.34f:.32f;float high=-100;var q=Quaternion.LookRotation(-outward);foreach(float x in new[]{-.8f,0,.8f})foreach(float z in new[]{-.32f,.65f,1.55f})if(Ground(p+q*new Vector3(x,0,z),out var g))high=Mathf.Max(high,g.y);Need(high>0,"No island ground");p.y=high+.02f;var house=House(root,types[i],names[i],p,outward,scale);var d=Door(house,root);houses.Add(house);doors.Add(d);Shelter(house,shelters);}
   revision.houses=houses.ToArray();revision.newIslandDoors=doors.ToArray();previous.houses=houses.ToArray();previous.doors=doors.ToArray();input.doors=input.doors.Where(d=>d!=null&&!oldDoors.Contains(d)).Concat(doors).ToArray();
   var stations=new List<Transform>();foreach(var d in doors)foreach(float offset in new[]{0f,-.7f,.7f}){var t=Node(root,"Công việc trước hiên • "+stations.Count);var p=d.threshold+d.outward*.9f+d.transform.right*offset;if(Ground(p,out var g))p.y=g.y+.015f;t.position=p;stations.Add(t);}village.stations=stations.ToArray();
   JapaneseIslandLandscape.Build(root,village,houses.ToArray(),doors.ToArray(),output);
   Paths(root,village,doors);Navigation(village,root,stations);
   var converted=new List<IssumDoor>();var rows=new List<string>();var shells=Shells();var used=new HashSet<MeshRenderer>();var townRoot=Node(day.transform,"Nhà đảo gốc • kiến trúc và nội thất mới");
   foreach(var d in input.doors.Where(d=>d!=null&&d.second==null&&d.GetComponent<IssumRoomEntrance>()!=null).OrderBy(d=>d.name)){
    var shell=Shell(d,shells);if(shell==null||used.Contains(shell)){rows.Add("KEEP live perspective: no isolated shell "+d.name);continue;}
    // Fit new architecture to the measured original lot, preserving the existing threshold and door ID.
    var inv=Quaternion.Inverse(Quaternion.LookRotation(-d.outward));var mf=shell.GetComponent<MeshFilter>();var vs=mf.sharedMesh.vertices.Select(v=>inv*(mf.transform.TransformPoint(v)-d.threshold)).Where(v=>v.y<.65f).ToArray();if(vs.Length<4)continue;
    float width=vs.Max(v=>v.x)-vs.Min(v=>v.x),depth=vs.Max(v=>v.z)-vs.Min(v=>v.z);float scale=Mathf.Clamp(Mathf.Min(width/5.45f,depth/6f),.245f,.38f);float high=-100,low=100;var rot=Quaternion.LookRotation(-d.outward);for(int x=-1;x<=1;x++)for(int z=0;z<=2;z++)if(Ground(d.threshold+rot*new Vector3(x*2.2f*scale,0,z*2.2f*scale),out var g)){high=Mathf.Max(high,g.y);low=Mathf.Min(low,g.y);}
    if(high<0||high>d.threshold.y+.012f||width<.93f||depth<.92f){rows.Add("KEEP live perspective: slope/compact lot "+d.name+" width="+width+" depth="+depth+" groundDelta="+(high-d.threshold.y));continue;}
    var house=House(townRoot,"TownGable","Mái cong • "+d.name,d.threshold,d.outward,scale);
    shell.enabled=false;var collider=shell.GetComponent<Collider>();if(collider!=null)collider.enabled=false;var portal=d.GetComponent<IssumRoomEntrance>();portal.enabled=false;
    Door(house,d.transform.parent,d);used.Add(shell);converted.Add(d);Shelter(house,shelters);
    // Old vertical skirts are cosmetic; the new measured footing replaces only this house's skirt.
    var skirt=previous.transform.Find("Móng và lối vào nhà cũ");if(skirt!=null)foreach(Transform t in skirt)if(t.name.EndsWith(d.name))t.gameObject.SetActive(false);
    rows.Add("REAL walk-in: "+d.name+" scale="+scale.ToString("F3")+" | original threshold preserved");
   }
   revision.convertedDoors=converted.ToArray();revision.fallbackPortals=input.doors.Count(d=>d!=null&&d.GetComponent<IssumRoomEntrance>()!=null&&d.GetComponent<IssumRoomEntrance>().enabled);day.atmosphere.rainShelters=shelters.ToArray();
   var map=Object.FindAnyObjectByType<IssumMinimap>();map.points=map.points.Where(p=>!(p.kind=="Home"&&p.world.x>77&&p.world.x<106&&p.world.z>-23&&p.world.z<2)).Concat(houses.Select(h=>new IssumMinimap.Point{kind="Home",world=h.position})).ToArray();
   Need(fingerprint==NPCVarietyPass.Fingerprint(),"Original NPC/occupations changed");Need(mainland.SequenceEqual(Object.FindObjectsByType<NavMeshSurface>().Where(n=>n.GetComponent<IslandSlumVillage>()==null).Select(n=>n.navMeshData)),"Mainland NavMesh changed");
   foreach(var o in new Object[]{input,previous,village,day.atmosphere,map,revision})EditorUtility.SetDirty(o);EditorSceneManager.MarkSceneDirty(scene);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
   rows.Insert(0,"Japanese houses=6; converted original houses="+converted.Count+"; live legacy portals="+revision.fallbackPortals+"; original residents/occupations/thresholds/mainland navigation preserved. Backup="+backup);File.WriteAllLines(Report+"/Build.txt",rows);
  }catch{EditorSceneManager.OpenScene(scene.path);throw;}
 }
 static void Paths(Transform root,IslandSlumVillage village,List<IssumDoor> doors)
 {
  var vs=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();void Strip(Vector3 a,Vector3 b,float width){var right=Vector3.Cross(Vector3.up,b-a).normalized*width*.5f;int n=Mathf.Max(2,Mathf.CeilToInt(Vector3.Distance(a,b)/.22f)),start=vs.Count;for(int i=0;i<=n;i++)foreach(int side in new[]{-1,1}){var p=Vector3.Lerp(a,b,i/(float)n)+right*side;if(Ground(p,out var g))p.y=g.y+.012f;vs.Add(p);uv.Add(new Vector2(p.x,p.z));}for(int i=0;i<n;i++){int j=start+i*2;tris.AddRange(new[]{j,j+2,j+1,j+1,j+2,j+3});}}
  Strip(village.landing.position,new Vector3(104,6.2f,-10),1.55f);foreach(var d in doors){var front=d.threshold+d.outward*.35f;Strip(front,new Vector3(front.x,front.y,-10),.65f);}
  var mesh=new Mesh{name="Japanese village fitted paths"};mesh.SetVertices(vs);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();AssetDatabase.CreateAsset(mesh,output+"/Paths.asset");var node=Node(root,"Đường đất nối hiên và bến");node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/IslandLifeFinal/NaturalLandscape/Materials/Ground-0.mat");
 }
 static void Navigation(IslandSlumVillage village,Transform root,List<Transform> stations)
 {
  Physics.SyncTransforms();var surface=village.GetComponent<NavMeshSurface>();var setting=NavMesh.GetSettingsByID(surface.agentTypeID);var capsule=Object.FindAnyObjectByType<FirstDay>().notes.player.GetComponent<CharacterController>();setting.agentRadius=capsule.radius;setting.agentHeight=capsule.height;setting.agentClimb=capsule.stepOffset;setting.agentSlope=capsule.slopeLimit;setting.overrideVoxelSize=true;setting.voxelSize=.035f;var sources=new List<NavMeshBuildSource>();
  foreach(var c in village.GetComponentsInChildren<Collider>()){if(!c.enabled||c.isTrigger||c.GetComponentInParent<IslandSlumWorker>()!=null||c.GetComponentInParent<IssumDoor>()!=null)continue;if(c is MeshCollider m&&m.sharedMesh!=null)sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,sourceObject=m.sharedMesh,transform=m.transform.localToWorldMatrix});else if(c is BoxCollider b)sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,transform=Matrix4x4.TRS(b.transform.TransformPoint(b.center),b.transform.rotation,Vector3.one),size=Vector3.Scale(b.size,b.transform.lossyScale)});}
  var nav=NavMeshBuilder.BuildNavMeshData(setting,sources,new Bounds(new Vector3(87,7,-10),new Vector3(66,14,50)),Vector3.zero,Quaternion.identity);Need(nav!=null,"Japanese island navigation failed");AssetDatabase.CreateAsset(nav,output+"/JapaneseNavigation.asset");surface.RemoveData();surface.navMeshData=nav;surface.AddData();
  var filter=new NavMeshQueryFilter{agentTypeID=surface.agentTypeID,areaMask=1};foreach(var t in stations){Need(NavMesh.SamplePosition(t.position,out var h,1,filter),"No work station "+t.name);t.position=h.position;var path=new NavMeshPath();Need(NavMesh.CalculatePath(village.landing.position,t.position,filter,path)&&path.status==NavMeshPathStatus.PathComplete,"Unreachable work station "+t.name);}
  var workers=village.GetComponentsInChildren<IslandSlumWorker>();for(int i=0;i<workers.Length;i++)workers[i].transform.position=stations[i*3].position;EditorUtility.SetDirty(surface);
 }
}
