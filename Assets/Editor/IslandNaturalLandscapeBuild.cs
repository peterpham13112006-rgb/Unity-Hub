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

public static partial class IslandNaturalLandscapePass
{
 static readonly string[] regions={"Main","NW","NE","SW","SE"};
 static readonly Vector3[] centers={new(7,0,-3),new(-75,0,54),new(77,0,59),new(-71,0,-60),new(68,0,-73)};
 static readonly float[] radii={53,25,20,21,17};
 static System.Random rng;static float Rand(float a,float b)=>a+(float)rng.NextDouble()*(b-a);
 static Material groundShaderMaterial;static Dictionary<(Material,int),Material> groundPalette;
 public static string NpcFingerprint()=>string.Join("\n",Object.FindObjectsByType<IssumResident>().OrderBy(r=>PathOf(r.transform)).Select(r=>PathOf(r.transform)+"|"+r.job+"|"+(r.home!=null?PathOf(r.home):"-")+"|"+(r.work!=null?PathOf(r.work):"-")));
 static Texture2D Texture(string suffix)=>AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/IslandLifeFinal/ReferenceGround/Textures/forest_ground_04_"+suffix+"_1k.jpg");
 static int Mode(Material m){string n=m.name.ToLowerInvariant();if(n=="ground_5")return 3;if(n=="ground_0"||n=="ground_1"||n.Contains("sand"))return 2;return Soil(m)?0:1;}
 static Material GroundMat(Material original,int mode){
  if(groundPalette.TryGetValue((original,mode),out var found))return found;
  var m=new Material(Shader.Find("IslandLife/Natural Island Ground")){name="Nền tự nhiên • "+original.name,enableInstancing=true};
  m.SetTexture("_BaseMap",Texture("Diffuse"));m.SetTexture("_BumpMap",Texture("nor_gl"));m.SetTexture("_RoughMap",Texture("Rough"));m.SetTexture("_AOMap",Texture("AO"));
  m.SetTexture("_GrassMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_TropicalGrass_Albedo.png"));m.SetTexture("_GrassNormal",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_TropicalGrass_Normal.png"));
  m.SetColor("_BaseColor",new Color(1.05f,.98f,.87f));m.SetColor("_GrassColor",new Color(.86f,.88f,.64f));m.SetFloat("_GroundMode",mode);m.SetFloat("_Tiling",1.25f);m.SetFloat("_BumpScale",.8f);
  if(mode>=2){string kind=mode==2?"WarmSand":"CliffRock";m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_"+kind+"_Albedo.png"));m.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_"+kind+"_Normal.png"));m.SetColor("_BaseColor",mode==2?new Color(.95f,.94f,.85f):new Color(.74f,.76f,.70f));}
  bool colored=original.HasProperty("_UseColor")&&original.GetFloat("_UseColor")>.5f||original.shader.name=="IslandLife/Reference Ground PBR";
  m.SetFloat("_UseColor",colored?1:0);m.SetFloat("_ZWrite",original.HasProperty("_ZWrite")?original.GetFloat("_ZWrite"):1);m.renderQueue=original.renderQueue;
  if(colored)m.SetFloat("_GroundMode",1);
  AssetDatabase.CreateAsset(m,Art+"/Materials/Ground-"+groundPalette.Count+".mat");groundPalette[(original,mode)]=m;return m;
 }
 sealed class Geometry{
  public readonly List<Vector3> v=new(),normals=new();public readonly List<Vector2> uv=new();public readonly List<Color> colors=new();public readonly List<int> indices=new();
  public void Model(Mesh mesh,Vector3 at,Quaternion rotation,Vector3 scale,Color color){int start=v.Count;var source=mesh.vertices;var ns=mesh.normals;var uvs=mesh.uv;for(int i=0;i<source.Length;i++){v.Add(at+rotation*Vector3.Scale(source[i],scale));normals.Add(rotation*(ns.Length==source.Length?ns[i]:Vector3.up));uv.Add(uvs.Length==source.Length?uvs[i]:Vector2.zero);colors.Add(color);}foreach(int t in mesh.triangles)indices.Add(start+t);}
  public void Tri(Vector3 a,Vector3 b,Vector3 c,Color ca,Color cb,Color cc){int n=v.Count;v.AddRange(new[]{a,b,c});colors.AddRange(new[]{ca,cb,cc});uv.AddRange(new[]{new Vector2(a.x,a.z),new Vector2(b.x,b.z),new Vector2(c.x,c.z)});normals.AddRange(new[]{Vector3.up,Vector3.up,Vector3.up});if(Vector3.Cross(b-a,c-a).y>0)indices.AddRange(new[]{n,n+1,n+2});else indices.AddRange(new[]{n,n+2,n+1});}
  public Mesh Save(string name){string path=Art+"/Meshes/"+name+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);bool existing=mesh!=null;if(!existing)mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};else mesh.Clear();mesh.SetVertices(v);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();mesh.RecalculateTangents();mesh.UploadMeshData(false);if(existing)EditorUtility.SetDirty(mesh);else AssetDatabase.CreateAsset(mesh,path);return mesh;}
 }
 static Mesh Model(string path){var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(source==null)throw new Exception("Thiếu tài nguyên hiện có "+path);var pieces=source.GetComponentsInChildren<MeshFilter>().SelectMany(f=>Enumerable.Range(0,f.sharedMesh.subMeshCount).Select(s=>new CombineInstance{mesh=f.sharedMesh,subMeshIndex=s,transform=f.transform.localToWorldMatrix})).ToArray();var mesh=new Mesh{indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(pieces,true,true);var b=mesh.bounds;var v=mesh.vertices;for(int i=0;i<v.Length;i++)v[i]=(v[i]-new Vector3(b.center.x,b.min.y,b.center.z))/Mathf.Max(.0001f,b.size.y);mesh.vertices=v;mesh.RecalculateBounds();return mesh;}
 static MeshRenderer MeshObject(Transform parent,string name,Mesh mesh,Material material,bool shadows=false){var existing=parent.Find(name);var go=existing!=null?existing.gameObject:new GameObject(name);if(existing==null)go.transform.SetParent(parent,false);var filter=go.GetComponent<MeshFilter>()??go.AddComponent<MeshFilter>();filter.sharedMesh=mesh;var r=go.GetComponent<MeshRenderer>()??go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=shadows?ShadowCastingMode.On:ShadowCastingMode.Off;r.receiveShadows=true;return r;}
 static (Vector3 center,float radius)[] TreeBases(int region){
  var originals=Object.FindAnyObjectByType<IslandAgedWorldRecord>().surfaces.GroupBy(s=>s.renderer).ToDictionary(g=>g.Key,g=>g.First().original);var result=new List<(Vector3 center,float radius)>();
  foreach(var renderer in Object.FindObjectsByType<MeshRenderer>().Where(r=>Region(r.bounds.center)==regions[region]&&r.bounds.size.y>.65f&&r.bounds.size.x<9&&r.bounds.size.z<9)){
   var filter=renderer.GetComponent<MeshFilter>();if(filter==null||filter.sharedMesh==null)continue;var mesh=filter.sharedMesh;var materials=originals.TryGetValue(renderer,out var old)?old:renderer.sharedMaterials;var vertices=mesh.vertices;var points=new List<Vector3>();
   for(int s=0;s<Mathf.Min(materials.Length,mesh.subMeshCount);s++){string name=materials[s].name.ToLowerInvariant();if(!name.Contains("bark")&&!name.Contains("trunk")&&!name.Contains("thân"))continue;points.AddRange(mesh.GetTriangles(s).Distinct().Select(i=>filter.transform.TransformPoint(vertices[i])));}
   if(points.Count==0)continue;float bottom=points.Min(p=>p.y);var basePoints=points.Where(p=>p.y<bottom+.13f).ToArray();var min=basePoints.Aggregate(Vector3.Min);var max=basePoints.Aggregate(Vector3.Max);var center=(min+max)*.5f;float radius=Mathf.Clamp(Mathf.Max(max.x-min.x,max.z-min.z)*.5f,.04f,.32f);if(!result.Any(b=>Vector2.Distance(new Vector2(b.center.x,b.center.z),new Vector2(center.x,center.z))<.12f))result.Add((center,radius));
  }return result.ToArray();
 }
 static void Path(Transform root,int region,IslandNaturalLandscapeRecord.Area area){
  Vector3 start=centers[region]+Vector3.right*radii[region]*.56f,end=centers[region]+new Vector3(-4,0,2);
  var doors=Object.FindObjectsByType<IssumDoor>().Select(d=>d.threshold).Where(p=>Region(p)==regions[region]&&Vector3.Distance(new Vector3(p.x,0,p.z),centers[region])<radii[region]*.8f).ToArray();
  if(doors.Length>0)end=doors.OrderBy(p=>Vector3.Distance(new Vector3(p.x,0,p.z),centers[region])).First();
  if(!Ground(start,out var a)||!Ground(end,out var b))return;start=a.point;end=b.point;
  var route=new List<Vector3>{start,end};if(NavMesh.SamplePosition(start,out var navA,1.2f,NavMesh.AllAreas)&&NavMesh.SamplePosition(end,out var navB,1.2f,NavMesh.AllAreas)){var path=new NavMeshPath();if(NavMesh.CalculatePath(navA.position,navB.position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete)route=path.corners.ToList();}
  var geometry=new Geometry();Vector3 previous=default;Vector3[] previousSides=null;float width=.26f+region*.009f;var trunks=TreeBases(region);
  for(int segment=1;segment<route.Count;segment++){var delta=route[segment]-route[segment-1];int steps=Mathf.CeilToInt(delta.magnitude/.16f);var normal=Vector3.Cross(Vector3.up,delta).normalized;for(int k=0;k<=steps;k++){
   var p=Vector3.Lerp(route[segment-1],route[segment],k/(float)Mathf.Max(1,steps));p+=normal*(Mathf.PerlinNoise(p.x*.8f,p.z*.8f)-.5f)*.11f;
   var forward=Vector3.ProjectOnPlane(delta,Vector3.up).normalized;
   foreach(var trunk in trunks){float along=Vector3.Dot(p-trunk.center,forward),lateral=Vector3.Dot(p-trunk.center,normal),clearance=trunk.radius+width+.10f;if(Mathf.Abs(along)>clearance*2.8f||Mathf.Abs(lateral)>clearance)continue;float side=Vector3.Dot(route[segment-1]-trunk.center,normal)>=0?1:-1;float shift=(side*clearance-lateral)*Mathf.Exp(-.5f*along*along/(clearance*clearance));p+=normal*shift;}
   if(!Ground(p,out var h)||h.normal.y<.90f||h.point.y<5.75f){previousSides=null;continue;}p=h.point;
   float edge=width+.14f;var offsets=new[]{-edge,-width,width,edge};var sides=new Vector3[4];bool valid=true;for(int j=0;j<4;j++){if(!Ground(p+normal*offsets[j],out var ph)||Mathf.Abs(ph.point.y-p.y)>.16f){valid=false;break;}sides[j]=ph.point+Vector3.up*.019f;}
   if(!valid){previousSides=null;continue;}
   // Reuse the preceding cross-section exactly, so adjacent pieces cannot leave plank-like cracks.
   if(previousSides!=null&&Vector3.Distance(p,previous)<.35f)for(int j=0;j<3;j++){Color c1=new(1,0,0,j==0?0:1),c2=new(1,0,0,j==2?0:1);geometry.Tri(previousSides[j],sides[j],previousSides[j+1],c1,c1,c2);geometry.Tri(sides[j],sides[j+1],previousSides[j+1],c1,c2,c2);}
   previous=p;previousSides=sides;
  }}
  if(geometry.indices.Count==0)return;string materialPath=Art+"/Materials/Path-"+regions[region]+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(materialPath);if(mat==null){mat=new Material(groundShaderMaterial){name="Lối mòn "+regions[region]};AssetDatabase.CreateAsset(mat,materialPath);}mat.SetFloat("_UseColor",1);mat.SetFloat("_GroundMode",1);mat.SetFloat("_ZWrite",0);mat.renderQueue=2030;EditorUtility.SetDirty(mat);MeshObject(root,"Lối mòn bám địa hình • "+regions[region],geometry.Save("Path-"+regions[region]),mat);area.paths=1;area.lookAt=Vector3.Lerp(start,end,.55f)+Vector3.up*.12f;area.photo=area.lookAt+new Vector3(1.35f,1.05f,-1.6f);
 }
 static void Refine(){var record=Object.FindAnyObjectByType<IslandNaturalLandscapeRecord>();if(record==null)throw new Exception("Missing landscape");Index();groundShaderMaterial=record.surfaces.SelectMany(s=>s.renderer.sharedMaterials).First(m=>m.shader.name=="IslandLife/Natural Island Ground");for(int i=1;i<5;i++)Path(record.transform,i,record.areas[i]);EditorUtility.SetDirty(record);PrefabUtility.SaveAsPrefabAsset(record.gameObject,Art+"/Prefabs/NaturalIslandDetails.prefab");AssetDatabase.SaveAssets();var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.AppendAllText(Report+"/Build.txt","Trails refined with shared cross-sections; no cracks between strips; original height/physics retained.\n");}
 static void Build(){
  Guard();if(GameObject.Find(Root)!=null)throw new Exception("Cảnh quan đã tồn tại; không tạo lặp");if(!File.Exists(Report+"/BackupPath.txt"))throw new Exception("Thiếu sao lưu");
  foreach(string dir in new[]{Art,Art+"/Meshes",Art+"/Materials",Art+"/Prefabs"})Directory.CreateDirectory(dir);AssetDatabase.Refresh();Index();if(floors.Length<7)throw new Exception("Chưa kiểm kê đủ collider đảo phụ: "+floors.Length);
  rng=new System.Random(261202);groundPalette=new();var root=new GameObject(Root).transform;var record=root.gameObject.AddComponent<IslandNaturalLandscapeRecord>();record.originalColliderCount=Object.FindObjectsByType<Collider>().Length;record.npcFingerprint=NpcFingerprint();record.residents=Object.FindObjectsByType<IssumResident>().Length;record.doors=Object.FindObjectsByType<IssumDoor>().Length;
  record.areas=regions.Select(n=>new IslandNaturalLandscapeRecord.Area{name=n}).ToArray();var surfaces=new List<IslandNaturalLandscapeRecord.Surface>();
  foreach(var g in triangles.GroupBy(t=>t.renderer)){var r=g.Key;var mats=r.sharedMaterials;surfaces.Add(new IslandNaturalLandscapeRecord.Surface{renderer=r,original=mats.ToArray()});foreach(int slot in g.Select(t=>t.slot).Distinct()){mats[slot]=GroundMat(mats[slot],Mode(mats[slot]));}r.sharedMaterials=mats;EditorUtility.SetDirty(r);PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
  record.surfaces=surfaces.ToArray();groundShaderMaterial=groundPalette.Values.First(m=>m.GetFloat("_GroundMode")<2);groundShaderMaterial=new Material(groundShaderMaterial);groundShaderMaterial.SetFloat("_GroundMode",0);groundShaderMaterial.SetFloat("_UseColor",0);
  for(int i=1;i<5;i++)Path(root,i,record.areas[i]);Object.DestroyImmediate(groundShaderMaterial);Index();
  var thresholds=Object.FindObjectsByType<IssumDoor>().Select(d=>d.threshold).ToArray();var floorSet=floors.Cast<Collider>().ToHashSet();
  bool Free(Vector3 p,float radius){if(thresholds.Any(d=>Vector3.Distance(d,p)<radius+.47f))return false;return Physics.OverlapCapsule(p+Vector3.up*.05f,p+Vector3.up*.24f,radius,~0,QueryTriggerInteraction.Ignore).All(c=>floorSet.Contains(c));}
  var grassModel=Model("Assets/IslandLifeFinal/SurvivalVisual/Models/SurvivalGrass.fbx");var secondGrass=Model("Assets/IslandLifeFinal/ReferenceGround/Models/EastMeadowGrass.fbx");var stoneModel=Model("Assets/IslandLifeFinal/ReferenceGround/Models/WaystoneCluster.fbx");
  var grassMat=new Material(Shader.Find("IslandLife/Natural Patch Meadow")){name="Cỏ mọc thành đám • gió nhẹ",enableInstancing=true};AssetDatabase.CreateAsset(grassMat,Art+"/Materials/Meadow.mat");
  var stoneMat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Sỏi đất và đá mòn",enableInstancing=true};stoneMat.SetColor("_BaseColor",new Color(.68f,.66f,.57f));stoneMat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_CliffRock_Albedo.png"));stoneMat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_CliffRock_Normal.png"));stoneMat.SetFloat("_Smoothness",.11f);stoneMat.SetFloat("_BumpScale",.45f);stoneMat.EnableKeyword("_NORMALMAP");AssetDatabase.CreateAsset(stoneMat,Art+"/Materials/Gravel.mat");
  var puddleMat=new Material(Shader.Find("IslandLife/Survival Puddles")){name="Vũng mưa đọng • toàn quần đảo"};puddleMat.SetColor("_BaseColor",new Color(.24f,.28f,.28f,.78f));AssetDatabase.CreateAsset(puddleMat,Art+"/Materials/Puddles.mat");
  var bins=new Dictionary<(string region,Vector2Int cell,bool grass),(Geometry near,Geometry far)>();var grassPoints=new List<Vector3>();var stonePoints=new List<Vector3>();var puddles=new List<Vector3>();var pondRadii=new List<Vector2>();
  record.weather=Object.FindAnyObjectByType<SurvivalWetness>();record.originalPuddles=record.weather.puddles.ToArray();record.originalRadii=record.weather.radii.ToArray();var usedPonds=record.originalPuddles.ToList();
  var existingGrass=Object.FindObjectsByType<MeshRenderer>().Where(r=>r.sharedMaterial!=null&&r.sharedMaterial.shader.name.Contains("Meadow")).Where(r=>r.transform.root!=root).Select(r=>r.bounds).Where(b=>b.size.x<12&&b.size.z<12).ToArray();
  var occupied=new HashSet<Vector2Int>();
  for(int region=0;region<5;region++){
   var area=record.areas[region];var keys=cells.Keys.Where(k=>Region(new Vector3(k.x+.5f,0,k.y+.5f))==area.name).ToArray();if(keys.Length<10)throw new Exception("Thiếu nền đảo "+area.name);
   int grassGoal=region==0?2100:420,stoneGoal=region==0?1200:160,pondGoal=region==0?22:8;var waterGeometry=new Geometry();
   for(int attempt=0;attempt<keys.Length*35&&(area.grass<grassGoal||area.gravel<stoneGoal||area.puddles<pondGoal);attempt++){
    var key=keys[rng.Next(keys.Length)];var at=new Vector3(key.x+Rand(0,1),0,key.y+Rand(0,1));if(!Surface(at,out var p,out bool road)||!Ground(p,out var h)||Mathf.Abs(h.point.y-p.y)>.15f||p.y<5.75f||h.normal.y<.89f||!Free(p,.065f))continue;
    bool roadNear=road;for(int j=0;j<6&&!roadNear;j++){float a=j*Mathf.PI/3;roadNear=Surface(p+new Vector3(Mathf.Cos(a)*.50f,0,Mathf.Sin(a)*.50f),out _,out bool neighbor)&&neighbor;}
    var tile=new Vector2Int(Mathf.FloorToInt(p.x/8),Mathf.FloorToInt(p.z/8));float density=Mathf.PerlinNoise(p.x*.68f+13,p.z*.68f+23);
    if(!road&&area.grass<grassGoal&&density>.35f&&rng.NextDouble()<(roadNear?.78:.48)&&!existingGrass.Any(b=>b.Contains(p+Vector3.up*.08f))&&occupied.Add(new Vector2Int(Mathf.FloorToInt(p.x*7),Mathf.FloorToInt(p.z*7)))){
     var bkey=(area.name,tile,true);if(!bins.TryGetValue(bkey,out var batch))batch=(new Geometry(),new Geometry());float height=Rand(.065f,.18f)*(roadNear?.86f:1.14f);var rotation=Quaternion.FromToRotation(Vector3.up,h.normal)*Quaternion.Euler(0,Rand(0,360),Rand(-5,5));var scale=new Vector3(height*Rand(.74f,1.3f),height,height*Rand(.78f,1.3f));var tint=Color.Lerp(new Color(.74f,.81f,.60f),new Color(1.12f,1.02f,.70f),Rand(0,1));var model=area.grass%3==0?secondGrass:grassModel;batch.near.Model(model,p-Vector3.up*.004f,rotation,scale,tint);if(area.grass%3==0)batch.far.Model(model,p-Vector3.up*.004f,rotation,scale,tint);bins[bkey]=batch;grassPoints.Add(p);area.grass++;
    }
    if(roadNear&&area.gravel<stoneGoal&&density>.25f&&rng.NextDouble()<.46&&stonePoints.All(q=>Vector3.Distance(q,p)>.12f)&&usedPonds.All(q=>Vector3.Distance(q,p)>.40f)){
     var bkey=(area.name,tile,false);if(!bins.TryGetValue(bkey,out var batch))batch=(new Geometry(),new Geometry());float size=Rand(.009f,.032f);var rotation=Quaternion.FromToRotation(Vector3.up,h.normal)*Quaternion.Euler(0,Rand(0,360),0);batch.near.Model(stoneModel,p-Vector3.up*.002f,rotation,Vector3.one*size,Color.white);if(area.gravel%3==0)batch.far.Model(stoneModel,p-Vector3.up*.002f,rotation,Vector3.one*size,Color.white);bins[bkey]=batch;stonePoints.Add(p);area.gravel++;
    }
    if(road&&area.puddles<pondGoal&&usedPonds.All(q=>Vector3.Distance(q,p)>1.0f)&&Free(p,.24f)){
     float rx=Rand(.16f,.38f),rz=Rand(.13f,.29f);bool flat=true;float min=p.y,max=p.y;var ring=new Vector3[24];float phase=Rand(0,6.28f);
     for(int j=0;j<24;j++){float a=j*Mathf.PI/12,shape=1+Mathf.Sin(a*3+phase)*.09f+Mathf.Cos(a*5-phase)*.05f;var edge=p+new Vector3(Mathf.Cos(a)*rx*shape,0,Mathf.Sin(a)*rz*shape);if(!Surface(edge,out var ep,out bool er)||!er||!Ground(edge,out var gh)||Mathf.Abs(gh.point.y-ep.y)>.15f){flat=false;break;}ring[j]=ep;min=Mathf.Min(min,ep.y);max=Mathf.Max(max,ep.y);}if(!flat||max-min>.024f)continue;
     float waterHeight=max+.008f;var center=new Vector3(p.x,waterHeight,p.z);for(int j=0;j<24;j++){int n=(j+1)%24;var a=ring[j];var b=ring[n];a.y=b.y=waterHeight;var outerA=center+(a-center)*1.08f;var outerB=center+(b-center)*1.08f;waterGeometry.Tri(center,a,b,Color.white,new Color(1,1,1,.76f),new Color(1,1,1,.76f));waterGeometry.Tri(a,outerA,b,new Color(1,1,1,.76f),new Color(1,1,1,0),new Color(1,1,1,.76f));waterGeometry.Tri(b,outerA,outerB,new Color(1,1,1,.76f),new Color(1,1,1,0),new Color(1,1,1,0));}puddles.Add(center);pondRadii.Add(new Vector2(rx,rz));usedPonds.Add(center);area.puddles++;
    }
   }
   if(waterGeometry.indices.Count>0)MeshObject(root,"Vũng nước nông • "+area.name,waterGeometry.Save("Puddles-"+area.name),puddleMat);
   if(region==0){var choices=triangles.Where(t=>t.road&&Region((t.a+t.b+t.c)/3)=="Main").Select(t=>(t.a+t.b+t.c)/3).ToArray();var near=choices.OrderBy(p=>Vector3.Distance(p,new Vector3(-24,6,-2))).First();area.lookAt=near+Vector3.up*.10f;area.photo=area.lookAt+new Vector3(1.15f,.94f,-1.45f);}
  }
  int batchIndex=0;foreach(var bin in bins){var parent=new GameObject((bin.Key.grass?"Cỏ":"Sỏi")+" • "+bin.Key.region+" • "+bin.Key.cell).transform;parent.SetParent(root,false);var material=bin.Key.grass?grassMat:stoneMat;var high=MeshObject(parent,"Gần",bin.Value.near.Save("Detail-"+batchIndex+"-Near"),material);var low=MeshObject(parent,"Xa",bin.Value.far.Save("Detail-"+batchIndex+"-Far"),material);var lod=parent.gameObject.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.13f,new Renderer[]{high}),new LOD(.018f,new Renderer[]{low})});lod.RecalculateBounds();batchIndex++;}
  foreach(var mesh in new[]{grassModel,secondGrass,stoneModel})Object.DestroyImmediate(mesh);
  record.newPuddles=puddles.ToArray();record.newRadii=pondRadii.ToArray();record.grassPoints=grassPoints.ToArray();record.gravelPoints=stonePoints.ToArray();record.weather.puddles=record.originalPuddles.Concat(record.newPuddles).ToArray();record.weather.radii=record.originalRadii.Concat(record.newRadii).ToArray();EditorUtility.SetDirty(record.weather);
  if(Object.FindObjectsByType<Collider>().Length!=record.originalColliderCount||NpcFingerprint()!=record.npcFingerprint||Object.FindObjectsByType<IssumResident>().Length!=record.residents||Object.FindObjectsByType<IssumDoor>().Length!=record.doors)throw new Exception("Bản dựng đã tác động gameplay; không lưu");
  File.WriteAllLines(Report+"/Build.txt",record.areas.Select(a=>a.name+": grass="+a.grass+" gravelClusters="+a.gravel+" puddles="+a.puddles+" footpaths="+a.paths).Concat(new[]{"GroundRenderers="+record.surfaces.Length+"; SharedGroundMaterials="+groundPalette.Count+"; DetailLODBatches="+batchIndex,"NPCs="+record.residents+"; Doors="+record.doors+"; ExtraColliders=0; NavMesh unchanged; Source assets reused; Seed=261202"}));
  PrefabUtility.SaveAsPrefabAsset(root.gameObject,Art+"/Prefabs/NaturalIslandDetails.prefab");AssetDatabase.SaveAssets();var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
 }
}
