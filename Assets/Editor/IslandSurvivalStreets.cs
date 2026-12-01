using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using IslandLife;
using FloatingIslandDefense;
using Object=UnityEngine.Object;

public static partial class IslandSurvivalVisualPass
{
 public static void Streets(){Guard();var root=GameObject.Find(Root).transform;if(root.Find("Đường chính • nước và cỏ")!=null)throw new Exception("Đã làm đường chính.");var detail=new GameObject("Đường chính • nước và cỏ").transform;detail.SetParent(root,false);floors=IslandSouthwestGround.Floors();grid.Clear();Physics.SyncTransforms();int slots=0;
  foreach(var r in Object.FindObjectsByType<MeshRenderer>().Where(r=>r.name=="Issum • Đảo chính"||r.name=="Issum • Đường cảng và cờ thành")){
   var f=r.GetComponent<MeshFilter>();if(f==null||f.sharedMesh==null)continue;var mesh=f.sharedMesh;var vs=mesh.vertices;var mats=r.sharedMaterials;
   for(int sub=0;sub<Mathf.Min(mats.Length,mesh.subMeshCount);sub++){
    var original=mats[sub];bool road=original.name=="Field loam"||r.name=="Issum • Đường cảng và cờ thành";bool meadow=original.name=="Ground_2"||original.name=="Ground_3"||original.name=="Ground_4";if(!road&&!meadow)continue;
    var m=new Material(Shader.Find("IslandLife/Survival Wet Ground")){name=(road?"Đường đất chính":"Đồng cỏ nền")+" • "+slots};m.SetTexture("_BaseMap",Tex("Diffuse"));m.SetTexture("_BumpMap",Tex("nor_gl"));m.SetTexture("_RoughMap",Tex("Rough"));m.SetTexture("_AOMap",Tex("AO"));m.SetColor("_BaseColor",road?new Color(1.04f,.91f,.76f):new Color(.55f,.70f,.31f));m.SetFloat("_Tiling",1.9f);m.SetFloat("_BumpScale",.75f);m.renderQueue=2001;AssetDatabase.CreateAsset(m,Art+"/Materials/MainStreet-"+slots+".mat");slots++;mats[sub]=m;
    if(!road)continue;var ts=mesh.GetTriangles(sub);for(int i=0;i<ts.Length;i+=3){var t=new Tri{a=f.transform.TransformPoint(vs[ts[i]]),b=f.transform.TransformPoint(vs[ts[i+1]]),c=f.transform.TransformPoint(vs[ts[i+2]])};if(Vector3.Cross(t.b-t.a,t.c-t.a).normalized.y<.86f)continue;var p=(t.a+t.b+t.c)/3;if(Floor(p,out var ground)&&Mathf.Abs(p.y-ground.y)<.2f)AddTri(t);}
   }r.sharedMaterials=mats;PrefabUtility.RecordPrefabInstancePropertyModifications(r);
  }
  if(grid.Count<5)throw new Exception("Không tìm thấy đường chính.");var keys=grid.Keys.ToArray();var doors=Object.FindObjectsByType<IssumDoor>().Select(d=>d.threshold).ToArray();bool Free(Vector3 p,float radius)=>!doors.Any(d=>Vector3.Distance(d,p)<radius+.6f)&&Physics.OverlapCapsule(p+Vector3.up*.07f,p+Vector3.up*.30f,radius,~0,QueryTriggerInteraction.Ignore).All(c=>floors.Contains(c));
  var wet=root.GetComponent<SurvivalWetness>();var centers=wet.puddles.ToList();var radii=wet.radii.ToList();var verts=new List<Vector3>();var colors=new List<Color>();var tris=new List<int>();int ponds=0;
  for(int attempt=0;attempt<5000&&ponds<28;attempt++){var key=keys[rng.Next(keys.Length)];var at=new Vector3(key.x+Rand(0,1),0,key.y+Rand(0,1));if(!OnRoad(at,out float h)||!Floor(at,out var floor)||Mathf.Abs(h-floor.y)>.12f)continue;at.y=h+.022f;if(!Free(at,.25f)||centers.Any(p=>Vector3.Distance(p,at)<1.2f))continue;float rx=Rand(.20f,.48f),rz=Rand(.16f,.34f);bool flat=true;for(int k=0;k<16;k++){float a=k*Mathf.PI/8;if(!OnRoad(at+new Vector3(Mathf.Cos(a)*rx,0,Mathf.Sin(a)*rz),out float y)||Mathf.Abs(h-y)>.028f){flat=false;break;}}if(!flat)continue;
   int start=verts.Count;verts.Add(at);colors.Add(Color.white);for(int k=0;k<32;k++){float a=k*Mathf.PI/16;verts.Add(at+new Vector3(Mathf.Cos(a)*rx,0,Mathf.Sin(a)*rz));colors.Add(new Color(1,1,1,.7f));}for(int k=0;k<32;k++){float a=k*Mathf.PI/16;verts.Add(at+new Vector3(Mathf.Cos(a)*rx*1.08f,0,Mathf.Sin(a)*rz*1.08f));colors.Add(new Color(1,1,1,0));}for(int k=0;k<32;k++){int a=start+1+k,b=start+1+(k+1)%32,c=start+33+k,d=start+33+(k+1)%32;tris.AddRange(new[]{start,b,a,a,b,c,b,d,c});}centers.Add(at);radii.Add(new Vector2(rx,rz));ponds++;}
  var water=new Mesh{name="Vũng nước đường chính"};water.SetVertices(verts);water.SetColors(colors);water.SetTriangles(tris,0);water.RecalculateNormals();water.RecalculateBounds();AssetDatabase.CreateAsset(water,Art+"/Meshes/MainStreetPuddles.asset");MeshObject(detail,"Vũng đọng ngoài ngưỡng cửa",water,AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/Puddles.mat"));wet.puddles=centers.ToArray();wet.radii=radii.ToArray();
  var temp=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/SurvivalGrass.fbx"));var filters=temp.GetComponentsInChildren<MeshFilter>();var batches=new Dictionary<Vector2Int,List<CombineInstance>>();var placed=new HashSet<Vector2Int>();int grass=0;
  for(int attempt=0;attempt<16000&&grass<1400;attempt++){var key=keys[rng.Next(keys.Length)];var p=new Vector3(key.x+Rand(-.5f,1.5f),0,key.y+Rand(-.5f,1.5f));if(OnRoad(p,out _)||!Floor(p,out var ground)||!Free(ground,.065f))continue;bool near=false;for(int k=0;k<8;k++){float a=k*Mathf.PI/4;if(OnRoad(p+new Vector3(Mathf.Cos(a)*.55f,0,Mathf.Sin(a)*.55f),out _)){near=true;break;}}if(!near||!placed.Add(new Vector2Int(Mathf.RoundToInt(p.x*8),Mathf.RoundToInt(p.z*8))))continue;var cell=new Vector2Int(Mathf.FloorToInt(p.x/10),Mathf.FloorToInt(p.z/10));if(!batches.TryGetValue(cell,out var list))batches[cell]=list=new();var matrix=Matrix4x4.TRS(ground,Quaternion.Euler(0,Rand(0,360),0),Vector3.one*Rand(.48f,.86f));foreach(var f in filters)list.Add(new CombineInstance{mesh=f.sharedMesh,transform=matrix*f.transform.localToWorldMatrix});grass++;}
  Object.DestroyImmediate(temp);int index=0;foreach(var bin in batches){MeshObject(detail,"Bụi cỏ đường chính • "+index,Combined("MainStreetGrass-"+index,bin.Value),AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/Grass.mat"));index++;}
  PrefabUtility.SaveAsPrefabAsset(root.gameObject,Art+"/Prefabs/WetRoadMeadow.prefab");AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());File.AppendAllText(Report+"/Build.txt",$"MainStreetSlots={slots}; ExtraPuddles={ponds}; ExtraGrassClumps={grass}; MainGrassBatches={index}; TotalPuddles={centers.Count}\n");
 }
}
