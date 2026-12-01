using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using IslandLife;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

// Mọi phần bổ sung phục vụ cảng thật, nằm trong một gốc riêng để hoàn tác.
public static class IslandHarborGarden
{
 public const string Report="SketchfabReports/HarborGarden",Art="Assets/IslandLifeFinal/HarborGarden",Root="Island Life • Vườn và sinh hoạt cảng";
 [Serializable] public class Sample{public Vector3 p;public bool valid;}
 [Serializable] public class SurveyData{public int nx=77,nz=85;public float step=.25f;public Vector3 origin=new Vector3(-40,0,-5);public Sample[] samples;}
 static MeshCollider[] floors;
 public static bool Ground(Vector3 at,out Vector3 p){if(floors==null||floors.Any(c=>c==null))floors=IslandSouthwestGround.Floors();p=default;float top=-100;foreach(var c in floors)if(c.Raycast(new Ray(new Vector3(at.x,65,at.z),Vector3.down),out var h,90)&&h.normal.y>.8f&&h.point.y>5.35f&&h.point.y<18&&h.point.y>top){p=h.point;top=p.y;}return top> -99;}
 public static void Survey(){Directory.CreateDirectory(Report);EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");floors=IslandSouthwestGround.Floors();Physics.SyncTransforms();var d=new SurveyData();d.samples=new Sample[d.nx*d.nz];for(int z=0;z<d.nz;z++)for(int x=0;x<d.nx;x++){var at=d.origin+new Vector3(x*d.step,0,z*d.step);bool ok=Ground(at,out var p);d.samples[z*d.nx+x]=new Sample{p=ok?p:at,valid=ok};}File.WriteAllText(Report+"/Surface.json",JsonUtility.ToJson(d));File.WriteAllLines(Report+"/Objects.txt",Object.FindObjectsByType<Renderer>().Where(r=>r.bounds.max.x> -40&&r.bounds.min.x< -21&&r.bounds.max.z> -5&&r.bounds.min.z<16&&r.bounds.min.y<18).Select(r=>r.name+" | "+r.bounds.center+" | "+r.bounds.size));var day=Object.FindAnyObjectByType<FirstDay>();File.WriteAllLines(Report+"/RoutePoints.txt",Object.FindObjectsByType<IssumDoor>().Where(d=>d.threshold.x< -21&&d.threshold.x> -40&&d.threshold.z> -5&&d.threshold.z<16).Select(d=>d.name+" "+d.threshold).Concat(new[]{"ExistingBirds="+day.atmosphere.birds.Length}));}
 static readonly Vector2[] Route={new Vector2(-29,3),new Vector2(-27,5),new Vector2(-26,8),new Vector2(-24,10)};
 public static float Distance(Vector3 p){float best=999;var q=new Vector2(p.x,p.z);for(int i=1;i<Route.Length;i++){var a=Route[i-1];var v=Route[i]-a;best=Mathf.Min(best,Vector2.Distance(q,a+v*Mathf.Clamp01(Vector2.Dot(q-a,v)/v.sqrMagnitude)));}return best;}
 static Bounds Box(GameObject go){var rs=go.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}
 public static void Build(){
  var scene=EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");if(GameObject.Find(Root)!=null)throw new Exception("Khu đã tồn tại; không rải trùng.");
  string backup="Backups/HarborGarden-before-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");File.Copy(scene.path+".meta",backup+"/IslandLifeFinal.unity.meta");File.WriteAllText(Report+"/BackupPath.txt",Path.GetFullPath(backup));
  Directory.CreateDirectory(Art+"/Meshes");Directory.CreateDirectory(Art+"/Materials");Directory.CreateDirectory(Art+"/Prefabs");AssetDatabase.Refresh();
  var floors=IslandSouthwestGround.Floors();Physics.SyncTransforms();var d=JsonUtility.FromJson<SurveyData>(File.ReadAllText(Report+"/Surface.json"));var root=new GameObject(Root).transform;
  var vertices=new Vector3[d.samples.Length];var colors=new Color[vertices.Length];var uv=new Vector2[vertices.Length];var tris=new List<int>();
  for(int z=0;z<d.nz;z++)for(int x=0;x<d.nx;x++){int i=z*d.nx+x;var s=d.samples[i];vertices[i]=s.p+Vector3.up*.018f;uv[i]=new Vector2(s.p.x,s.p.z);float edge=Mathf.Min(Mathf.Min(x,d.nx-1-x),Mathf.Min(z,d.nz-1-z))*d.step;float alpha=Mathf.SmoothStep(0,1,edge/.75f)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(5.38f,5.7f,s.p.y));float noise=(Mathf.PerlinNoise(s.p.x*2,s.p.z*2)-.5f)*.17f;float soil=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.95f,Distance(s.p)+noise));colors[i]=new Color(soil,0,0,s.valid?alpha:0);}
  // Giữ mặt trang trí sát mesh thật, bỏ tam giác qua khe hoặc vách dốc; không tạo collider mới.
  void Tri(int a,int b,int c){if(d.samples[a].valid&&d.samples[b].valid&&d.samples[c].valid&&Mathf.Max(vertices[a].y,Mathf.Max(vertices[b].y,vertices[c].y))-Mathf.Min(vertices[a].y,Mathf.Min(vertices[b].y,vertices[c].y))<.25f){tris.Add(a);tris.Add(b);tris.Add(c);}}
  for(int z=0;z<d.nz-1;z++)for(int x=0;x<d.nx-1;x++){int a=z*d.nx+x,b=a+1,c=a+d.nx,e=c+1;Tri(a,c,b);Tri(b,c,e);}
  var surface=new Mesh{name="Harbor Ground Overlay",indexFormat=IndexFormat.UInt32};surface.vertices=vertices;surface.colors=colors;surface.uv=uv;surface.SetTriangles(tris,0);surface.RecalculateNormals();surface.RecalculateTangents();surface.RecalculateBounds();AssetDatabase.CreateAsset(surface,Art+"/Meshes/Ground.asset");
  var mat=Object.Instantiate(AssetDatabase.LoadAssetAtPath<Material>(IslandReferenceGroundPass.Art+"/Materials/ReferenceGround.mat"));mat.name="Đất và cỏ cảng";mat.SetColor("_GrassTint",new Color(.64f,.76f,.38f));AssetDatabase.CreateAsset(mat,Art+"/Materials/Ground.mat");var ground=new GameObject("Đất–cỏ • bám địa hình thật");ground.transform.SetParent(root,false);ground.AddComponent<MeshFilter>().sharedMesh=surface;ground.AddComponent<MeshRenderer>().sharedMaterial=mat;ground.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
  var doors=Object.FindObjectsByType<IssumDoor>().Select(t=>t.threshold).ToArray();var corridors=new List<Vector3>();foreach(var npc in Object.FindObjectsByType<IssumResident>())if(npc.home!=null&&npc.work!=null){var path=new NavMeshPath();if(NavMesh.CalculatePath(npc.home.position,npc.work.position,NavMesh.AllAreas,path))for(int j=1;j<path.corners.Length;j++){float length=Vector3.Distance(path.corners[j-1],path.corners[j]);for(float s=0;s<length;s+=.4f)corridors.Add(Vector3.Lerp(path.corners[j-1],path.corners[j],s/length));}}
  bool Free(Vector3 p,float radius){if(doors.Any(t=>Vector2.Distance(new Vector2(p.x,p.z),new Vector2(t.x,t.z))<radius+.65f))return false;return Physics.OverlapCapsule(p+Vector3.up*.1f,p+Vector3.up*.65f,radius,~0,QueryTriggerInteraction.Ignore).All(c=>floors.Contains(c));}
  bool Corridor(Vector3 p,float radius)=>corridors.Any(t=>Vector2.Distance(new Vector2(p.x,p.z),new Vector2(t.x,t.z))<radius);
  var scenery=Object.FindObjectsByType<Renderer>().Where(r=>r.bounds.size.y>.22f&&r.bounds.size.y<12&&r.bounds.size.x<9&&r.bounds.size.z<9).Select(r=>r.bounds).ToArray();
  bool VisualClear(Vector3 p,float margin)=>!scenery.Any(b=>p.x>b.min.x-margin&&p.x<b.max.x+margin&&p.z>b.min.z-margin&&p.z<b.max.z+margin);
  var rng=new System.Random(291130);var bins=new Dictionary<Material,List<CombineInstance>>();
  var grass=new[]{"Grass-Olive","Grass-Sunlit","Grass-Deep"}.Select(n=>AssetDatabase.LoadAssetAtPath<Material>(IslandReferenceGroundPass.Art+"/Materials/"+n+".mat")).ToArray();var stone=AssetDatabase.LoadAssetAtPath<Material>(IslandReferenceGroundPass.Art+"/Materials/Stone-Moss.mat");var petal=AssetDatabase.LoadAssetAtPath<Material>(IslandReferenceGroundPass.Art+"/Materials/Flowers-Ivory.mat");
  void Add(string path,Vector3 p,float height,Material material,bool flowers=false){var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));go.transform.rotation=Quaternion.Euler(0,(float)rng.NextDouble()*360,0);var b=Box(go);go.transform.localScale*=height/Mathf.Max(.001f,b.size.y);b=Box(go);go.transform.position+=p-new Vector3(b.center.x,b.min.y,b.center.z);foreach(var f in go.GetComponentsInChildren<MeshFilter>())for(int sub=0;sub<f.sharedMesh.subMeshCount;sub++){var m=flowers&&sub>0?petal:material;if(!bins.ContainsKey(m))bins[m]=new List<CombineInstance>();bins[m].Add(new CombineInstance{mesh=f.sharedMesh,subMeshIndex=sub,transform=f.transform.localToWorldMatrix});}Object.DestroyImmediate(go);}
  int grasses=0,flowers=0,stones=0,bushes=0;
  for(int attempt=0;attempt<6500;attempt++){var at=new Vector3(-33+(float)rng.NextDouble()*11,0,3+(float)rng.NextDouble()*12);if(!Ground(at,out var p)||p.y<5.72f||!Free(p,.10f)||!VisualClear(p,.08f))continue;float distance=Distance(p);if(distance<.68f)continue;
   if(grasses<750){Add(IslandReferenceGroundPass.Art+"/Models/EastMeadowGrass.fbx",p,.10f+(float)rng.NextDouble()*.13f,grass[rng.Next(3)]);grasses++;}
   if(flowers<65&&distance>1&&rng.NextDouble()<.16&&!Corridor(p,.35f)){Add("Assets/Art/Vegetation/Plants/Flower_3_Clump.fbx",p,.09f+(float)rng.NextDouble()*.07f,grass[0],true);flowers++;}
   if(stones<45&&distance<1.1f){Add(IslandReferenceGroundPass.Art+"/Models/WaystoneCluster.fbx",p,.025f,stone);stones++;}
   if(bushes<14&&distance>1.3f&&rng.NextDouble()<.045f&&!Corridor(p,.7f)&&Free(p,.4f)){Add("Assets/Art/Vegetation/Bushes/Bush_Small.fbx",p,.22f,grass[2]);bushes++;}
   if(grasses>=750&&flowers>=65&&stones>=45&&bushes>=14)break;
  }
  int index=0;foreach(var bin in bins){var mesh=new Mesh{name="Harbor Details "+index,indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(bin.Value.ToArray(),true,true);AssetDatabase.CreateAsset(mesh,Art+"/Meshes/Details-"+index+".asset");var go=new GameObject("Cụm gộp • "+bin.Key.name);go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=bin.Key;r.shadowCastingMode=ShadowCastingMode.Off;index++;}
  // Chỉ thêm cây ở khoảng trống rộng, ngoài cửa và các đường NPC. Không tác động prefab gốc.
  var existing=Object.FindObjectsByType<Renderer>().Where(r=>r.bounds.size.y>1&&r.bounds.size.y<9&&r.bounds.size.x<12&&r.bounds.size.z<12).Select(r=>r.bounds).ToList();int trees=0;
  for(int attempt=0;attempt<500&&trees<4;attempt++){var at=new Vector3(-31+(float)rng.NextDouble()*8,0,6+(float)rng.NextDouble()*9);if(!Ground(at,out var p)||p.y<5.8f||Distance(p)<1.4f||Corridor(p,.9f)||!Free(p,.5f)||existing.Any(b=>Vector2.Distance(new Vector2(b.center.x,b.center.z),new Vector2(p.x,p.z))<1.7f))continue;
   var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Vegetation/Trees/NormalTree_"+(trees%3+1)+".fbx"),root);go.name="Cây vườn cảng • "+trees;go.transform.rotation=Quaternion.Euler(0,(float)rng.NextDouble()*360,0);var b=Box(go);go.transform.localScale*=2.5f/b.size.y;b=Box(go);go.transform.position+=p-new Vector3(b.center.x,b.min.y,b.center.z);
   foreach(var col in go.GetComponentsInChildren<Collider>())Object.DestroyImmediate(col);foreach(var r in go.GetComponentsInChildren<MeshRenderer>()){var ms=r.sharedMaterials;for(int i=0;i<ms.Length;i++)ms[i]=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/"+(i==0&&ms.Length>1?"M_Tree_Bark":"M_Tree_Leaves")+".mat");r.sharedMaterials=ms;}existing.Add(Box(go));trees++;
  }
  int props=AddSupplies(root,doors,corridors);int birds=AddBirds(root);
  PrefabUtility.SaveAsPrefabAsset(root.gameObject,Art+"/Prefabs/HarborGarden.prefab");AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
  File.WriteAllText(Report+"/Build.txt",$"Grass={grasses}; Flowers={flowers}; Stones={stones}; Bushes={bushes}; Trees={trees}; CombinedMeshes={index}; Seed=291130\nOverlayTriangles={tris.Count/3}; Supplies={props}; AddedBirds={birds}; OriginalTerrainAndNavMeshUnchanged=True\n");HarborGardenCheck.Run();
 }
 public static void Finish(){var scene=EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");floors=IslandSouthwestGround.Floors();Physics.SyncTransforms();var root=GameObject.Find(Root).transform;var doors=Object.FindObjectsByType<IssumDoor>().Select(d=>d.threshold).ToArray();var corridors=new List<Vector3>();foreach(var npc in Object.FindObjectsByType<IssumResident>())if(npc.home!=null&&npc.work!=null){var path=new NavMeshPath();if(NavMesh.CalculatePath(npc.home.position,npc.work.position,NavMesh.AllAreas,path))for(int i=1;i<path.corners.Length;i++){float length=Vector3.Distance(path.corners[i-1],path.corners[i]);for(float s=0;s<length;s+=.4f)corridors.Add(Vector3.Lerp(path.corners[i-1],path.corners[i],s/length));}}int props=AddSupplies(root,doors,corridors);File.AppendAllText(Report+"/Build.txt","SuppliesFinal="+props+"\n");if(props<3)throw new Exception("Không đủ khoảng trống an toàn cho dụng cụ; không lưu lần bổ sung này.");PrefabUtility.SaveAsPrefabAsset(root.gameObject,Art+"/Prefabs/HarborGarden.prefab");AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);HarborGardenCheck.Run();}
 static int AddSupplies(Transform root,Vector3[] doors,List<Vector3> corridors){
  var rng=new System.Random(291131);int count=0;var occupied=new List<Bounds>();
  var scenery=Object.FindObjectsByType<Renderer>().Where(r=>(!r.transform.IsChildOf(root)||r.name.StartsWith("NormalTree"))&&r.bounds.size.y>.2f&&r.bounds.size.y<12&&r.bounds.size.x<9&&r.bounds.size.z<9).Select(r=>r.bounds).ToArray();
  var day=Object.FindAnyObjectByType<FirstDay>();var landings=day.notes.landingPoints.Where(t=>t!=null).Select(t=>t.position).ToArray();
  bool Clear(Vector3 p){if(Distance(p)<1.1f||doors.Any(d=>Vector2.Distance(new Vector2(p.x,p.z),new Vector2(d.x,d.z))<1.2f)||corridors.Any(d=>Vector2.Distance(new Vector2(p.x,p.z),new Vector2(d.x,d.z))<1.05f)||landings.Any(d=>Vector2.Distance(new Vector2(p.x,p.z),new Vector2(d.x,d.z))<2))return false;
   if(scenery.Concat(occupied).Any(b=>p.x>b.min.x-.35f&&p.x<b.max.x+.35f&&p.z>b.min.z-.35f&&p.z<b.max.z+.35f))return false;return Physics.OverlapCapsule(p+Vector3.up*.12f,p+Vector3.up*.6f,.3f,~0,QueryTriggerInteraction.Ignore).All(c=>floors.Contains(c));}
  for(int attempt=0;attempt<1400&&count<6;attempt++){
   var at=new Vector3(-30+(float)rng.NextDouble()*7,0,5+(float)rng.NextDouble()*9);if(!Ground(at,out var p)||p.y<5.85f||!Clear(p))continue;
   string name=count%3==0?"FishDryingRack_Full":count%3==1?"WoodenCrate":"WoodenBarrel";float height=count%3==0?.72f:count%3==1?.25f:.38f;
   var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Props/"+name+".obj"),root);go.name="Nghề biển • "+name+" • "+count;go.transform.rotation=Quaternion.Euler(0,(float)rng.NextDouble()*360,0);var b=Box(go);go.transform.localScale*=height/b.size.y;b=Box(go);go.transform.position+=p-new Vector3(b.center.x,b.min.y,b.center.z);b=Box(go);
   foreach(var c in go.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
   foreach(var r in go.GetComponentsInChildren<MeshRenderer>()){var ms=r.sharedMaterials;for(int i=0;i<ms.Length;i++){string token=(r.name+" "+ms[i]?.name).ToLowerInvariant();ms[i]=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/"+(token.Contains("fish")?"M_Camp_Fish":"M_Wood_Weathered")+".mat");}r.sharedMaterials=ms;}
   var collision=new GameObject("Va chạm dụng cụ nghề biển");collision.transform.SetParent(root,false);var box=collision.AddComponent<BoxCollider>();box.center=b.center;box.size=b.size;occupied.Add(b);count++;
  }
  return count;
 }
 static int AddBirds(Transform root){var atmosphere=Object.FindAnyObjectByType<FirstDay>().atmosphere;if(atmosphere.birds==null||atmosphere.birds.Length==0)return 0;var all=atmosphere.birds.ToList();for(int i=0;i<2;i++){var bird=Object.Instantiate(atmosphere.birds[i%atmosphere.birds.Length].gameObject,root).transform;bird.name="Chim bay cảng • "+i;bird.position=new Vector3(-34+i*5,16+i,9+i*3);foreach(var c in bird.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);all.Add(bird);}atmosphere.birds=all.ToArray();EditorUtility.SetDirty(atmosphere);return 2;}
}
