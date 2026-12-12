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

public static partial class IslandHousingRepair
{
 static string output;
 static Transform Node(Transform parent,string name){var t=new GameObject(name).transform;t.SetParent(parent,false);return t;}
 static Transform Box(Transform parent,string name,Vector3 p,Vector3 size,Material mat,bool solid=true){var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localScale=size;go.GetComponent<MeshRenderer>().sharedMaterial=mat;if(!solid)Object.DestroyImmediate(go.GetComponent<Collider>());return go.transform;}
 static Material Tint(Material source,string name,Color color){string path=output+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(mat==null){mat=new Material(source){name=name,enableInstancing=true};if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",color);AssetDatabase.CreateAsset(mat,path);}return mat;}
 [MenuItem("Tools/Island Life/Repair/1 - Survey ground and houses")]
 public static void Inspect()=>Survey();
 [MenuItem("Tools/Island Life/Repair/2 - Repair ground and rebuild Ben Dong houses")]
 public static void Build()
 {
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();Need(scene.path=="Assets/Scenes/IslandLifeFinal.unity"&&!scene.isDirty&&!EditorApplication.isPlayingOrWillChangePlaymode,"Need saved main scene outside Play Mode");Need(Object.FindAnyObjectByType<IslandHousingRevision>()==null,"Already repaired; do not duplicate");
  string stamp=DateTime.Now.ToString("yyyyMMdd_HHmmss");string snapshot="Backups/HousesGround-apply-"+stamp;Directory.CreateDirectory(snapshot);File.Copy(scene.path,snapshot+"/IslandLifeFinal.unity");File.WriteAllText(Report+"/ApplyBackup.txt",Path.GetFullPath(snapshot));output=Art+"/Pass-"+stamp;Directory.CreateDirectory(output);AssetDatabase.Refresh();
  var village=Object.FindAnyObjectByType<IslandSlumVillage>();var original=GameObject.Find("Nhà Gỗ Vọng Triều");Need(village!=null&&original!=null,"Missing source cabin or new island");var source=village.transform.Cast<Transform>().FirstOrDefault(t=>t.name.StartsWith("Làng Slum"));Need(source!=null,"Missing supplied village root");var day=Object.FindAnyObjectByType<FirstDay>();var input=day.notes.player.GetComponent<IssumDoorInteraction>();string fingerprint=NPCVarietyPass.Fingerprint();var mainland=Object.FindObjectsByType<NavMeshSurface>().Where(n=>n.GetComponent<IslandSlumVillage>()==null).Select(n=>n.navMeshData).ToArray();
  try {
   var root=Node(village.transform,"Nhà Bến Đông • cửa và nội thất thật");var revision=root.gameObject.AddComponent<IslandHousingRevision>();revision.previousVillage=source.gameObject;revision.originalResidentFingerprint=fingerprint;source.gameObject.SetActive(false);
   var houses=new List<Transform>();var doors=new List<IssumDoor>();var shelters=day.atmosphere.rainShelters.ToList();
   string[] labels={"Nhà ngư dân An","Xưởng mộc Bình","Tiệm tạp hóa Chi","Nhà làm vườn Dũng","Nhà người giữ kho Hạnh","Nhà khách Sơn"};
   Vector2[] plots={new(-9,-7),new(0,-8),new(9,-7),new(-9,6),new(0,7),new(9,6)};
   Color[] roofs={new(.57f,.30f,.19f),new(.36f,.41f,.42f),new(.39f,.43f,.26f),new(.48f,.34f,.24f),new(.27f,.36f,.42f),new(.48f,.29f,.24f)};
   for(int i=0;i<plots.Length;i++){
    var house=Object.Instantiate(original,root).transform;house.name=labels[i];house.localScale=Vector3.one*(i==5?.72f:.65f);house.rotation=Quaternion.Euler(0,i<3?180:0,0);house.position=new Vector3(91+plots[i].x,6.3f,-10+plots[i].y);
    // Fit the floor to the highest ground sample; a stone footing closes the lower side.
    var heights=new List<float>();foreach(float x in new[]{-2.5f,0,2.5f})foreach(float z in new[]{-3.35f,0,2.4f})if(Ground(house.TransformPoint(new Vector3(x,0,z)),out var h))heights.Add(h.point.y);Need(heights.Count==9,"House footprint has no terrain: "+house.name);house.position=new Vector3(house.position.x,heights.Max()+.10f,house.position.z);
    var shell=house.Find("Kiến trúc và hiên");var footing=shell.Find("Đế đá");float foot=(house.position.y-heights.Min()+.08f)/house.lossyScale.y;var sc=footing.localScale;sc.y=foot;footing.localScale=sc;footing.localPosition=new Vector3(0,-foot*.5f-.045f,-.56f);
    var oldSteps=house.Find("Lối đá lên hiên");if(oldSteps!=null)oldSteps.gameObject.SetActive(false);var stepRoot=Node(house,"Bậc đá bám nền");var point=house.TransformPoint(new Vector3(0,0,-4.42f));Need(Ground(point,out var footHit),"Missing front path");var start=house.InverseTransformPoint(footHit.point)+Vector3.up*.016f;var end=new Vector3(0,0,-3.38f);var stone=footing.GetComponent<MeshRenderer>().sharedMaterial;
    var ramp=Box(stepRoot,"Dốc lên hiên",(start+end)*.5f-Vector3.up*.035f,new Vector3(1.18f,.075f,Vector3.Distance(start,end)+.12f),stone);ramp.localRotation=Quaternion.LookRotation(end-start);
    for(int s=0;s<3;s++)Box(stepRoot,"Mặt bậc đá",Vector3.Lerp(start,end,(s+.5f)/3)-Vector3.up*.025f,new Vector3(1.24f,.05f,Mathf.Abs(end.z-start.z)/3*.96f),stone,false);
    var roof=shell.Find("Mái ngói phiến xanh");foreach(var r in roof.GetComponentsInChildren<MeshRenderer>()){var mats=r.sharedMaterials;for(int m=0;m<mats.Length;m++)mats[m]=Tint(mats[m],"Roof-"+i+"-"+AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(mats[m])),roofs[i]);r.sharedMaterials=mats;}
    var room=house.Find("Nội thất thật");var bed=room.Find("Góc nghỉ");var desk=room.Find("Bàn bản đồ");var tea=room.Find("Bàn trà cạnh cửa sổ");
    if(i==1){bed.gameObject.SetActive(false);var bench=Object.Instantiate(desk,room);bench.name="Bàn làm đồ gỗ";bench.localPosition=new Vector3(1.40f,0,1.20f);bench.localRotation=Quaternion.Euler(0,90,0);}
    if(i==2||i==4){desk.gameObject.SetActive(false);for(int c=0;c<3;c++)Box(room,"Thùng hàng trong kho",new Vector3(-1.40f+c*.33f,.16f,1.05f),new Vector3(.30f,.32f,.35f),desk.GetComponentInChildren<MeshRenderer>(true).sharedMaterial);}
    if(i==3){tea.localPosition=new Vector3(1.4f,0,.35f);desk.name="Bàn phân loại hạt giống";}
    foreach(var r in room.GetComponentsInChildren<MeshRenderer>())if(r.name.Contains("Chăn")||r.name.Contains("Nệm")||r.name.Contains("Chiếu"))r.sharedMaterial=Tint(r.sharedMaterial,"Cloth-"+i+"-"+AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(r.sharedMaterial)),Color.Lerp(roofs[i],new Color(.55f,.61f,.50f),.35f));
    foreach(var label in house.GetComponentsInChildren<TextMesh>())if(label.text.Contains("VỌNG TRIỀU"))label.text=labels[i].ToUpperInvariant();
    var door=house.GetComponentInChildren<IssumDoor>();Need(door!=null&&door.firstBlocker!=null,"Source cabin lacks physical door");door.name="Cửa • "+labels[i];door.threshold=door.transform.position;door.outward=door.transform.forward;door.throughPassage=true;
    foreach(var r in house.GetComponentsInChildren<MeshRenderer>())r.gameObject.isStatic=!r.transform.IsChildOf(door.transform);
    foreach(var light in house.GetComponentsInChildren<Light>()){light.range*=house.lossyScale.x;light.shadows=LightShadows.None;}
    shelters.Add(new CoastalAtmosphere.RainShelter{origin=house,halfWidth=2.79f,frontEave=new Vector2(-3.42f,1.62f),ridge=new Vector2(.28f,2.58f),rearEave=new Vector2(2.51f,1.66f)});
    houses.Add(house);doors.Add(door);PrefabUtility.SaveAsPrefabAsset(house.gameObject,output+"/House-"+(i+1)+".prefab");
   }
   revision.houses=houses.ToArray();revision.doors=doors.ToArray();input.doors=input.doors.Concat(doors).ToArray();EditorUtility.SetDirty(input);day.atmosphere.rainShelters=shelters.ToArray();EditorUtility.SetDirty(day.atmosphere);
   Physics.SyncTransforms();revision.supportedOldHouses=SupportOldHouses(Node(root,"Móng và lối vào nhà cũ"),doors,original.transform.Find("Kiến trúc và hiên/Đế đá").GetComponent<MeshRenderer>().sharedMaterial);
   MakePaths(root,village,doors);RebuildNewNavigation(village,root,doors);
   var map=Object.FindAnyObjectByType<IssumMinimap>();map.points=map.points.Where(p=>!(p.kind=="Market"&&Vector2.Distance(new Vector2(p.world.x,p.world.z),new Vector2(91,-10))<.1f)).Concat(houses.Select(h=>new IssumMinimap.Point{kind="Home",world=h.position})).ToArray();EditorUtility.SetDirty(map);
   Need(fingerprint==NPCVarietyPass.Fingerprint(),"Original NPC data changed");Need(mainland.SequenceEqual(Object.FindObjectsByType<NavMeshSurface>().Where(n=>n.GetComponent<IslandSlumVillage>()==null).Select(n=>n.navMeshData)),"Mainland navigation changed");
   EditorSceneManager.MarkSceneDirty(scene);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);File.WriteAllText(Report+"/Build.txt","New walk-in houses="+houses.Count+"; original house supports="+revision.supportedOldHouses+"; supplied Slum source inactive; 6 original new-island workers retained; old NPC/quest data unchanged; bridge/docks preserved.\n");
  }catch{EditorSceneManager.OpenScene(scene.path);throw;}
 }
 static int SupportOldHouses(Transform root,List<IssumDoor> added,Material stone)
 {
  int count=0;var rows=new List<string>();var terrain=Grounds();var used=new HashSet<MeshRenderer>();
  var shells=Object.FindObjectsByType<MeshRenderer>().Where(r=>r.enabled&&(r.name=="Vỏ nhà có ô cửa"||r.name.StartsWith("Fixed original geometry House"))).ToArray();
  var capsule=Object.FindAnyObjectByType<FirstDay>().notes.player.GetComponent<CharacterController>();
  bool Terrain(Vector3 p,out RaycastHit top){top=default;foreach(var c in terrain)if(c.Raycast(new Ray(new Vector3(p.x,70,p.z),Vector3.down),out var h,90)&&h.normal.y>.45f&&(top.collider==null||h.point.y>top.point.y))top=h;return top.collider!=null;}
  foreach(var door in Object.FindObjectsByType<IssumDoor>().Where(d=>d.second==null&&d.GetComponent<IssumRoomEntrance>()!=null&&!added.Contains(d))){
   string name=IslandNaturalLandscapePass.PathOf(door.transform);var portal=door.GetComponent<IssumRoomEntrance>();
   // These homes already have fitted foundations and sloped approaches. Preserve that complete assembly.
   bool fittedGarden=false;for(var t=door.transform;t!=null;t=t.parent)if(t.name.StartsWith("Nhà vườn mới")&&t.Find("Móng theo cao độ thực")!=null){fittedGarden=true;break;}
   if(fittedGarden){rows.Add("PRESERVED existing garden foundation/ramp: "+name);continue;}
   if(!Terrain(door.threshold,out var center)){rows.Add("SKIP no terrain: "+name);continue;}
   var shell=shells.Where(r=>r.bounds.SqrDistance(door.threshold)<.25f).OrderBy(r=>r.bounds.size.x*r.bounds.size.z).FirstOrDefault();
   if(shell==null){rows.Add("SKIP no matching exterior shell: "+name);continue;}
   if(used.Contains(shell)){rows.Add("SKIP duplicate exterior shell: "+name);continue;}
   var filter=shell.GetComponent<MeshFilter>();if(filter==null||filter.sharedMesh==null||!filter.sharedMesh.isReadable){rows.Add("SKIP unreadable exterior mesh: "+name);continue;}
   var outward=Vector3.ProjectOnPlane(door.outward,Vector3.up).normalized;if(outward.sqrMagnitude<.9f){rows.Add("SKIP invalid door orientation: "+name);continue;}
   var rotation=Quaternion.LookRotation(outward);var inverse=Quaternion.Inverse(rotation);
   var bottom=filter.sharedMesh.vertices.Select(v=>filter.transform.TransformPoint(v)).Where(v=>v.y<=door.threshold.y+.12f).ToArray();
   if(bottom.Length<4){rows.Add("SKIP no measured lower shell vertices: "+name);continue;}
   float topY=Mathf.Min(door.threshold.y-.02f,bottom.Min(v=>v.y)+.035f);
   var footprint=bottom.Select(v=>inverse*(v-door.threshold)).ToArray();float minX=footprint.Min(v=>v.x),maxX=footprint.Max(v=>v.x),minZ=footprint.Min(v=>v.z),maxZ=footprint.Max(v=>v.z);
   if(maxX-minX<.12f||maxZ-minZ<.12f||maxX-minX>9||maxZ-minZ>9){rows.Add("SKIP exterior footprint needs manual review: "+name);continue;}
   // Keep the measured base behind the original facade. No roof/eave AABB and no horizontal cap.
   float doorWidth=door.targetZone!=null?door.targetZone.transform.TransformVector(Vector3.right*door.targetZone.size.x).magnitude:.45f;
   float gapMin=-doorWidth*.5f-.10f,gapMax=doorWidth*.5f+.10f;
   if(portal.islandReturn!=null){var exit=inverse*(portal.islandReturn.position-door.threshold);gapMin=Mathf.Min(gapMin,exit.x-capsule.radius-.10f);gapMax=Mathf.Max(gapMax,exit.x+capsule.radius+.10f);}
   var vertices=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();int segments=0;
   Vector3 World(Vector2 p)=>door.threshold+rotation*new Vector3(p.x,0,p.y);
   void Wall(Vector2 from,Vector2 to){float length=Vector2.Distance(from,to);if(length<.015f)return;int pieces=Mathf.Max(1,Mathf.CeilToInt(length/.35f));for(int part=0;part<pieces;part++){
    var a=World(Vector2.Lerp(from,to,part/(float)pieces));var b=World(Vector2.Lerp(from,to,(part+1f)/pieces));if(!Terrain(a,out var ha)||!Terrain(b,out var hb))continue;
    if(topY-Mathf.Min(ha.point.y,hb.point.y)<.025f)continue;
    // Actual lower shell is already grounded in some spans; leave those portions buried rather than moving it.
    int index=vertices.Count;vertices.Add(new Vector3(a.x,topY,a.z));vertices.Add(new Vector3(b.x,topY,b.z));vertices.Add(new Vector3(a.x,Mathf.Min(topY-.015f,ha.point.y-.04f),a.z));vertices.Add(new Vector3(b.x,Mathf.Min(topY-.015f,hb.point.y-.04f),b.z));
    uv.Add(new Vector2(0,topY));uv.Add(new Vector2(Vector3.Distance(a,b),topY));uv.Add(new Vector2(0,ha.point.y-.04f));uv.Add(new Vector2(Vector3.Distance(a,b),hb.point.y-.04f));tris.AddRange(new[]{index,index+1,index+2,index+1,index+3,index+2});segments++;
   }}
   Wall(new Vector2(minX,minZ),new Vector2(maxX,minZ));Wall(new Vector2(maxX,minZ),new Vector2(maxX,maxZ));Wall(new Vector2(minX,maxZ),new Vector2(minX,minZ));
   // +Z is the door-facing side in this frame. Split its skirting around the full aperture/return corridor.
   Wall(new Vector2(maxX,maxZ),new Vector2(Mathf.Clamp(gapMax,minX,maxX),maxZ));Wall(new Vector2(Mathf.Clamp(gapMin,minX,maxX),maxZ),new Vector2(minX,maxZ));
   if(segments==0){rows.Add("SKIP measured shell base already grounded: "+name+" baseY="+topY.ToString("F3")+" thresholdGap="+(door.threshold.y-center.point.y).ToString("F3"));continue;}
   var mesh=new Mesh{name="StoneSkirting-"+count};mesh.SetVertices(vertices);mesh.SetTriangles(tris,0);mesh.SetUVs(0,uv);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,output+"/StoneSkirting-"+count+".asset");
   var go=Node(root,"Móng đá đứng • giữ lối cửa • "+door.name).gameObject;go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=stone;go.isStatic=true;used.Add(shell);count++;
   rows.Add("HANDLED non-colliding vertical skirting: "+name+"; lower footprint="+(maxX-minX).ToString("F2")+"x"+(maxZ-minZ).ToString("F2")+"; baseY="+topY.ToString("F3")+"; aperture="+gapMin.ToString("F2")+".."+gapMax.ToString("F2")+"; spans="+segments+"; no top face/collider; original return/ramp unchanged");
  }
  rows.Insert(0,"Skirted="+count+"; all original transforms, portal return points, foundations, ramps and colliders preserved.");File.WriteAllLines(Report+"/OriginalHouseSupports.txt",rows);return count;
 }
 static void MakePaths(Transform root,IslandSlumVillage village,List<IssumDoor> doors)
 {
  var verts=new List<Vector3>();var uv=new List<Vector2>();var ids=new List<int>();
  void Strip(Vector3 a,Vector3 b,float width){var delta=b-a;var side=Vector3.Cross(Vector3.up,delta).normalized*width*.5f;int steps=Mathf.Max(2,Mathf.CeilToInt(delta.magnitude/.30f));int start=verts.Count;for(int i=0;i<=steps;i++)foreach(int sign in new[]{-1,1}){var p=Vector3.Lerp(a,b,i/(float)steps)+side*sign;if(Ground(p,out var h))p.y=h.point.y+.009f;verts.Add(p);uv.Add(new Vector2(p.x,p.z));}for(int i=0;i<steps;i++){int j=start+i*2;ids.AddRange(new[]{j,j+2,j+1,j+1,j+2,j+3});}}
  Strip(village.landing.position,new Vector3(104,6.2f,-10),1.25f);foreach(var d in doors){var front=d.threshold+d.outward*1.55f;Strip(new Vector3(front.x,front.y,-10),front,.82f);}
  var mesh=new Mesh{name="Ben Dong fitted paths"};mesh.SetVertices(verts);mesh.SetTriangles(ids,0);mesh.SetUVs(0,uv);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,output+"/BenDongPaths.asset");var path=Node(root,"Đường đất nối nhà với bến").gameObject;path.AddComponent<MeshFilter>().sharedMesh=mesh;path.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/IslandLifeFinal/NaturalLandscape/Materials/Ground-0.mat");path.isStatic=true;
 }
 static void RebuildNewNavigation(IslandSlumVillage village,Transform root,List<IssumDoor> doors)
 {
  var surface=village.GetComponent<NavMeshSurface>();var settings=NavMesh.GetSettingsByID(surface.agentTypeID);var capsule=Object.FindAnyObjectByType<FirstDay>().notes.player.GetComponent<CharacterController>();settings.agentRadius=capsule.radius;settings.agentHeight=capsule.height;settings.agentClimb=capsule.stepOffset;settings.agentSlope=capsule.slopeLimit;settings.overrideVoxelSize=true;settings.voxelSize=.035f;File.WriteAllText(Report+"/NavigationSettings.txt","Capsule-sized new-island bake: radius="+settings.agentRadius+" height="+settings.agentHeight+" climb="+settings.agentClimb+" slope="+settings.agentSlope+" voxel="+settings.voxelSize+"; mainland data untouched.");var sources=new List<NavMeshBuildSource>();foreach(var c in village.GetComponentsInChildren<Collider>()){if(c.isTrigger||c.GetComponentInParent<IslandSlumWorker>()!=null||c.GetComponentInParent<IssumDoor>()!=null)continue;if(c is MeshCollider m&&m.sharedMesh!=null)sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,sourceObject=m.sharedMesh,transform=m.transform.localToWorldMatrix});else if(c is BoxCollider b)sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,transform=Matrix4x4.TRS(b.transform.TransformPoint(b.center),b.transform.rotation,Vector3.one),size=Vector3.Scale(b.size,b.transform.lossyScale)});}
  var nav=NavMeshBuilder.BuildNavMeshData(settings,sources,new Bounds(new Vector3(87,7,-10),new Vector3(66,14,50)),Vector3.zero,Quaternion.identity);Need(nav!=null,"Could not rebuild only new-island navigation");AssetDatabase.CreateAsset(nav,output+"/BenDongNavigation.asset");surface.RemoveData();surface.navMeshData=nav;surface.AddData();EditorUtility.SetDirty(surface);
  var stations=new List<Transform>();foreach(var d in doors)foreach(float offset in new[]{0f,-.8f,.8f}){var p=d.threshold+d.outward*1.7f+d.transform.right*offset;if(NavMesh.SamplePosition(p,out var hit,1,new NavMeshQueryFilter{agentTypeID=surface.agentTypeID,areaMask=1})){var station=Node(root,"Công việc trước hiên • "+stations.Count);station.position=hit.position;stations.Add(station);}}
  Need(stations.Count>=12,"Not enough safe work locations");village.stations=stations.ToArray();EditorUtility.SetDirty(village);var workers=village.GetComponentsInChildren<IslandSlumWorker>();for(int i=0;i<workers.Length;i++){workers[i].transform.position=stations[i*3%stations.Count].position;EditorUtility.SetDirty(workers[i].transform);}
 }
}


