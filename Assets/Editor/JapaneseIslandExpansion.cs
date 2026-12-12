using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using FloatingIslandDefense;
using IslandLife;
using Object=UnityEngine.Object;

public static partial class JapaneseIslandPass
{
 static Bounds ExpansionBounds(Transform t){var rs=t.GetComponentsInChildren<MeshRenderer>().Where(r=>r.enabled&&!r.name.StartsWith("COL_")).ToArray();var b=rs[0].bounds;foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);return b;}
 static void Expand()
 {
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();Need(scene.path=="Assets/Scenes/IslandLifeFinal.unity"&&!scene.isDirty&&!EditorApplication.isPlayingOrWillChangePlaymode,"Need saved main scene outside Play");
  var revision=Object.FindAnyObjectByType<JapaneseIslandRevision>();var previous=Object.FindAnyObjectByType<IslandHousingRevision>();var village=Object.FindAnyObjectByType<IslandSlumVillage>();Need(revision!=null&&previous!=null&&village!=null,"Install Japanese neighborhood first");Need(revision.houses.Length==6,"Expansion already installed or unexpected house count");
  string stamp=DateTime.Now.ToString("yyyyMMdd_HHmmss"),backup="Backups/JapaneseExpansion-"+stamp;Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");output=Art+"/Expansion-"+stamp;Directory.CreateDirectory(output);AssetDatabase.Refresh();TerrainIndex();doorCount=0;
  string originalFingerprint=NPCVarietyPass.Fingerprint();var mainland=Object.FindObjectsByType<NavMeshSurface>().Where(s=>s.GetComponentInParent<IslandSlumVillage>()==null).Select(s=>s.navMeshData).ToArray();var day=Object.FindAnyObjectByType<FirstDay>();var input=day.notes.player.GetComponent<IssumDoorInteraction>();
  try{
   var root=Node(revision.transform,"Xóm mới • nhà và ngõ vườn Nhật");var houses=revision.houses.ToList();var doors=revision.newIslandDoors.ToList();var shelters=day.atmosphere.rainShelters.ToList();var rows=new List<string>();var plots=new List<(Vector2 p,Vector3 outward)>();foreach(float z in new[]{-20.6f,.6f})foreach(float x in new[]{81f,87.5f,94.5f,101f})plots.Add((new Vector2(x,z),z<0?Vector3.forward:Vector3.back));foreach(float x in new[]{79.2f,103.8f})foreach(float z in new[]{-15f,-4.5f})plots.Add((new Vector2(x,z),x<91?Vector3.right:Vector3.left));
   string[] types={"MachiyaTeaHouse","FisherCottage","LoftAtelier"};string[] names={"Tiệm trà vườn Nam","Nhà đan lưới","Nhà gác sách","Nhà vườn mận","Tiệm trà vườn Bắc","Nhà dệt vải","Nhà khách mái ngọc","Xưởng gốm ven vườn","Nhà thợ đèn","Quán ven bến","Nhà thợ giấy","Nhà kho thương nhân"};
   for(int i=0;i<plots.Count;i++){
    Transform house=null;Vector3 threshold=default;float scale=i%3==2?.32f:.34f;var q=Quaternion.LookRotation(-plots[i].outward);
    foreach(var offset in new[]{Vector2.zero,new Vector2(.40f,0),new Vector2(-.40f,0),new Vector2(0,.4f),new Vector2(0,-.4f)}){
     var p=new Vector3(plots[i].p.x+offset.x,6.3f,plots[i].p.y+offset.y);float high=-100;bool valid=true;foreach(float x in new[]{-.84f,0,.84f})foreach(float z in new[]{-.30f,.7f,1.72f}){if(!Ground(p+q*new Vector3(x,0,z),out var g)){valid=false;break;}high=Mathf.Max(high,g.y);}if(!valid||high<5.8f)continue;p.y=high+.018f;
     var candidate=House(root,types[i%3],names[i],p,plots[i].outward,scale);var b=ExpansionBounds(candidate);b.Expand(.24f);if(houses.Any(h=>{var old=ExpansionBounds(h);return b.min.x<old.max.x&&b.max.x>old.min.x&&b.min.z<old.max.z&&b.max.z>old.min.z;})){Object.DestroyImmediate(candidate.gameObject);continue;}house=candidate;threshold=p;break;
    }
    Need(house!=null,"No safe plot for "+names[i]);var door=Door(house,root);houses.Add(house);doors.Add(door);Shelter(house,shelters);
    string family=new[]{"Jade","Slate","Teal"}[i%3];foreach(var r in house.GetComponentsInChildren<MeshRenderer>()){var ms=r.sharedMaterials;for(int n=0;n<ms.Length;n++)if(ms[n]!=null&&ms[n].name.StartsWith("JI_Roof_")){string end=ms[n].name.Substring(ms[n].name.LastIndexOf('_'));var mat=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/JI_Roof_"+family+end+".mat");if(mat!=null)ms[n]=mat;}r.sharedMaterials=ms;}
    // The outer step is the real approach endpoint; a ramp ending at the door would sit under this step.
    float outer=1.73f*scale;var endpoint=threshold+door.outward*outer+Vector3.up*(-.155f*scale+.004f);if(Ground(endpoint+door.outward*.13f,out var fg)&&endpoint.y-fg.y>.075f){float length=Mathf.Max(.55f,(endpoint.y-fg.y)*2.8f);var start=endpoint+door.outward*length;if(Ground(start,out var ground))start.y=ground.y+.008f;var r=Node(house,"Lối lên bậc hiên bám đất");var right=door.transform.right*.21f;var mesh=new Mesh{name="Fitted Japanese porch approach"};mesh.vertices=new[]{start-right,start+right,endpoint-right,endpoint+right}.Select(r.InverseTransformPoint).ToArray();mesh.triangles=new[]{0,1,2,1,3,2};mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};mesh.RecalculateNormals();AssetDatabase.CreateAsset(mesh,output+"/PorchApproach-"+i+".asset");r.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;r.gameObject.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/JI_Stone_Gray.mat");r.gameObject.AddComponent<MeshCollider>().sharedMesh=mesh;r.gameObject.isStatic=true;}
    var lamp=Node(house,"Ánh đèn giấy trong nhà");lamp.localPosition=new Vector3(0,2.15f,2.3f);var light=lamp.gameObject.AddComponent<Light>();light.type=LightType.Point;light.color=new Color(1,.77f,.48f);light.intensity=.4f;light.range=1.35f;light.shadows=LightShadows.None;rows.Add(names[i]+" | "+types[i%3]+" | "+threshold);
   }
   // Hide only this pass's cosmetic planting where new walls or door approaches need room.
   var gardens=revision.transform.Find("Vườn Nhật • cây và đèn bám địa hình");int cleared=0;if(gardens!=null)foreach(Transform plant in gardens){var rs=plant.GetComponentsInChildren<MeshRenderer>();if(!rs.Any(r=>r.enabled&&!r.name.StartsWith("COL_")))continue;var b=ExpansionBounds(plant);bool clash=houses.Skip(6).Any(h=>{var hb=ExpansionBounds(h);hb.Expand(.20f);return b.Intersects(hb);});if(!clash)clash=doors.Skip(6).Any(d=>{var p=b.center;var a=d.threshold;var c=a+d.outward*1.1f;var ac=c-a;float t=Mathf.Clamp01(Vector3.Dot(Vector3.ProjectOnPlane(p-a,Vector3.up),ac)/ac.sqrMagnitude);return Vector2.Distance(new Vector2(p.x,p.z),new Vector2(a.x+ac.x*t,a.z+ac.z*t))<Mathf.Max(b.extents.x,b.extents.z)+.38f;});if(clash){plant.gameObject.SetActive(false);cleared++;}}
   ExpansionGroundAndPaths(root,village,doors,output);
   revision.houses=houses.ToArray();revision.newIslandDoors=doors.ToArray();previous.houses=houses.ToArray();previous.doors=doors.ToArray();input.doors=input.doors.Concat(doors.Skip(6)).ToArray();day.atmosphere.rainShelters=shelters.ToArray();
   Navigation(village,root,village.stations.ToList());var map=Object.FindAnyObjectByType<IssumMinimap>();map.points=map.points.Concat(houses.Skip(6).Select(h=>new IssumMinimap.Point{kind="Home",world=h.position})).ToArray();
   Need(originalFingerprint==NPCVarietyPass.Fingerprint(),"Original resident data changed");Need(mainland.SequenceEqual(Object.FindObjectsByType<NavMeshSurface>().Where(s=>s.GetComponentInParent<IslandSlumVillage>()==null).Select(s=>s.navMeshData)),"Mainland navigation changed");Need(Object.FindObjectsByType<IssumDoor>().Length==144,"Expected 144 active doors");
   foreach(var item in new Object[]{revision,previous,input,day.atmosphere,village,map})EditorUtility.SetDirty(item);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);rows.Insert(0,"Japanese houses=18; added=12; active doors=144; work stations=18 and workers=6 preserved; planting cleared="+cleared+"; original residents/occupations/NavMesh unchanged; backup="+backup);File.WriteAllLines(Report+"/Expansion.txt",rows);
  }catch{EditorSceneManager.OpenScene(scene.path);throw;}
 }
 static void ExpansionGroundAndPaths(Transform root,IslandSlumVillage village,List<IssumDoor> doors,string folder)
 {
  var source=AssetDatabase.LoadAssetAtPath<Material>("Assets/IslandLifeFinal/ReferenceGround/Materials/EastRoadBlend.mat");Need(source!=null,"Missing existing grass/soil PBR material");var grass=new Material(source){name="Japanese garden grass",renderQueue=2004};grass.SetColor("_GrassTint",new Color(.60f,.75f,.43f));AssetDatabase.CreateAsset(grass,folder+"/GardenGrass.mat");var soil=new Material(source){name="Japanese village soil lanes",renderQueue=2006};AssetDatabase.CreateAsset(soil,folder+"/VillageSoil.mat");
  var verts=new List<Vector3>();var colors=new List<Color>();var uv=new List<Vector2>();var ids=new List<int>();const int rings=38,sectors=128;for(int ring=0;ring<=rings;ring++)for(int sector=0;sector<=sectors;sector++){float a=sector*Mathf.PI*2/sectors;float edge=18.6f+.28f*Mathf.Sin(a*5)+.20f*Mathf.Cos(a*9);float rad=edge*ring/rings;var p=new Vector3(91+Mathf.Cos(a)*rad,6,-10+Mathf.Sin(a)*rad);if(Ground(p,out var g))p.y=g.y+.006f;verts.Add(p);uv.Add(new Vector2(p.x,p.z));colors.Add(new Color(0,0,0,Mathf.Clamp01((edge-rad)/.9f)));}for(int ring=0;ring<rings;ring++)for(int sector=0;sector<sectors;sector++){int i=ring*(sectors+1)+sector;ids.AddRange(new[]{i,i+1,i+sectors+1,i+1,i+sectors+2,i+sectors+1});}
  ExpansionSurface(root,"Thảm cỏ chuyển tiếp ra bãi biển",verts,uv,colors,ids,grass,folder+"/GardenGround.asset");verts.Clear();colors.Clear();uv.Clear();ids.Clear();
  void Strip(Vector3 a,Vector3 b,float width){var side=Vector3.Cross(Vector3.up,b-a).normalized;int n=Mathf.Max(2,Mathf.CeilToInt(Vector3.Distance(a,b)/.22f)),start=verts.Count;for(int i=0;i<=n;i++)for(int edge=0;edge<4;edge++){float offset=new[]{-.68f,-.46f,.46f,.68f}[edge]*width;var p=Vector3.Lerp(a,b,i/(float)n)+side*offset;if(Ground(p,out var g))p.y=g.y+.014f;verts.Add(p);uv.Add(new Vector2(p.x,p.z));colors.Add(new Color(1,0,0,edge==0||edge==3?0:1));}for(int i=0;i<n;i++)for(int c=0;c<3;c++){int j=start+i*4+c;ids.AddRange(new[]{j,j+4,j+1,j+1,j+4,j+5});}}
  Strip(village.landing.position,new Vector3(106,6.2f,-10),1.55f);foreach(float z in new[]{-17.5f,-2.5f})Strip(new Vector3(78.1f,6,z),new Vector3(105,6,z),.92f);foreach(float x in new[]{80.4f,102.6f})Strip(new Vector3(x,6,-18.3f),new Vector3(x,6,-1.7f),1.02f);
  foreach(var d in doors){var front=d.threshold+d.outward*.53f;Vector3 to;if(Mathf.Abs(d.outward.x)>.7f)to=new Vector3(d.threshold.x<91?80.4f:102.6f,front.y,front.z);else{float z=d.threshold.z<-18?-17.5f:d.threshold.z>-1?-2.5f:-10;to=new Vector3(front.x,front.y,z);}if(Vector3.Distance(front,to)>.05f)Strip(front,to,.66f);}
  var old=root.parent.Find("Đường đất nối hiên và bến");if(old!=null)old.gameObject.SetActive(false);ExpansionSurface(root,"Đường chính • ngõ vườn • lối vào hiên",verts,uv,colors,ids,soil,folder+"/VillageLanes.asset");
 }
 static void ExpansionSurface(Transform root,string name,List<Vector3> v,List<Vector2> uv,List<Color> c,List<int> ids,Material material,string path){var mesh=new Mesh{name=name};mesh.SetVertices(v.Select(root.InverseTransformPoint).ToArray());mesh.SetUVs(0,uv);mesh.SetColors(c);mesh.SetTriangles(ids,0);mesh.RecalculateNormals();var tangents=Enumerable.Repeat(new Vector4(1,0,0,1),v.Count).ToArray();mesh.tangents=tangents;AssetDatabase.CreateAsset(mesh,path);var t=Node(root,name);t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;t.gameObject.isStatic=true;}
}
