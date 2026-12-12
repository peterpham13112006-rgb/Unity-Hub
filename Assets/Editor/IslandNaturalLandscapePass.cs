using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static partial class IslandNaturalLandscapePass
{
 public const string Report="SketchfabReports/NaturalLandscape",Art="Assets/IslandLifeFinal/NaturalLandscape",Root="Island Life • Cảnh quan quần đảo tự nhiên";
 static IslandNaturalLandscapePass(){EditorApplication.update+=Poll;}
 static void Poll(){string path=Report+"/Action.request";if(!File.Exists(path)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;string action;try{action=File.ReadAllText(path).Trim();File.Delete(path);}catch(IOException){return;}try{Guard();if(action=="Survey")Survey();else if(action=="Build")Build();else if(action=="Refine")Refine();else if(action=="Test")IslandNaturalLandscapeQA.Run();else throw new Exception("Unknown landscape action "+action);File.WriteAllText(Report+"/Result.txt",action+" OK "+DateTime.Now.ToString("HH:mm:ss"));}catch(Exception e){File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}}
 static void Guard(){var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty)throw new Exception("Cần scene IslandLifeFinal đã lưu, ngoài Play Mode");}
 public static string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
 public static string Region(Vector3 p)=>Mathf.Abs(p.x)<48&&Mathf.Abs(p.z)<45?"Main":p.x<0?(p.z>0?"NW":"SW"):(p.z>0?"NE":"SE");
 static MeshCollider[] floors;
 static readonly Dictionary<Vector2Int,List<Triangle>> cells=new();
 static readonly List<Triangle> triangles=new();
 public struct Triangle{public Vector3 a,b,c;public bool road;public MeshRenderer renderer;public int slot;}
 static bool Candidate(MeshRenderer r,HashSet<MeshFilter> floorFilters)=>floorFilters.Contains(r.GetComponent<MeshFilter>())||r.sharedMaterials.Any(m=>m!=null&&(m.shader.name=="IslandLife/Survival Wet Ground"||m.shader.name=="IslandLife/Reference Ground PBR"||m.shader.name=="IslandLife/Natural Island Ground"))||r.name=="Ngõ quanh sân"||r.name.StartsWith("Đường đất liên tục");
 static bool Soil(Material m){if(m.HasProperty("_GroundMode"))return m.GetFloat("_GroundMode")<.5f;string n=m.name.ToLowerInvariant();if(n.Contains("đồng cỏ")||n.Contains("meadow"))return false;if(n.Contains("đất")||n.Contains("soil")||n.Contains("loam")||n.Contains("road")||n.Contains("path"))return true;if(m.HasProperty("_BaseColor")){var c=m.GetColor("_BaseColor");return c.r>c.g*1.08f&&c.g>c.b*1.12f;}return false;}
 static bool Land(Material m)=>m!=null&&(m.shader.name.Contains("Ground")||Soil(m)||m.name.StartsWith("Ground_")||m.name.Contains("cỏ nền"));
 static bool Ground(Vector3 p,out RaycastHit hit){hit=default;float top=-100;foreach(var c in floors)if(c.bounds.min.x<=p.x&&c.bounds.max.x>=p.x&&c.bounds.min.z<=p.z&&c.bounds.max.z>=p.z&&c.Raycast(new Ray(new Vector3(p.x,65,p.z),Vector3.down),out var h,90)&&h.normal.y>.78f&&h.point.y>5.32f&&h.point.y<25&&h.point.y>top){hit=h;top=h.point.y;}return top>0;}
 static Vector2Int Cell(Vector3 p)=>new(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.z));
 static void Index(){floors=IslandSouthwestGround.Floors().Concat(Object.FindObjectsByType<MeshCollider>().Where(c=>c.sharedMesh!=null&&c.sharedMesh.name.StartsWith("Coast_"))).Distinct().ToArray();cells.Clear();triangles.Clear();Physics.SyncTransforms();var floorFilters=floors.Select(f=>f.GetComponent<MeshFilter>()).Where(f=>f!=null).ToHashSet();
  foreach(var r in Object.FindObjectsByType<MeshRenderer>().Where(r=>Candidate(r,floorFilters))){var filter=r.GetComponent<MeshFilter>();if(filter==null||filter.sharedMesh==null)continue;var mesh=filter.sharedMesh;var vs=mesh.vertices;var colors=mesh.colors;var mats=r.sharedMaterials;
   for(int s=0;s<Mathf.Min(mats.Length,mesh.subMeshCount);s++){if(!Land(mats[s]))continue;var ids=mesh.GetTriangles(s);bool color=mats[s].HasProperty("_UseColor")&&mats[s].GetFloat("_UseColor")>.5f||mats[s].shader.name=="IslandLife/Reference Ground PBR";
    for(int k=0;k<ids.Length;k+=3){var t=new Triangle{a=filter.transform.TransformPoint(vs[ids[k]]),b=filter.transform.TransformPoint(vs[ids[k+1]]),c=filter.transform.TransformPoint(vs[ids[k+2]]),renderer=r,slot=s,road=Soil(mats[s])};var mid=(t.a+t.b+t.c)/3;if(Mathf.Abs(mid.x)>110||Mathf.Abs(mid.z)>110||Vector3.Cross(t.b-t.a,t.c-t.a).normalized.y<.78f||!Ground(mid,out var h)||Mathf.Abs(h.point.y-mid.y)>.16f)continue;if(color&&colors.Length==vs.Length)t.road=(colors[ids[k]].r+colors[ids[k+1]].r+colors[ids[k+2]].r)/3>.54f;triangles.Add(t);
     var min=Vector3.Min(t.a,Vector3.Min(t.b,t.c));var max=Vector3.Max(t.a,Vector3.Max(t.b,t.c));for(int x=Mathf.FloorToInt(min.x);x<=Mathf.FloorToInt(max.x);x++)for(int z=Mathf.FloorToInt(min.z);z<=Mathf.FloorToInt(max.z);z++){var key=new Vector2Int(x,z);if(!cells.TryGetValue(key,out var list))cells[key]=list=new();list.Add(t);}
    }
   }
  }
 }
 static bool Surface(Vector3 p,out Vector3 point,out bool road){point=default;road=false;float top=-100;if(!cells.TryGetValue(Cell(p),out var list))return false;foreach(var t in list){var u=new Vector2(t.b.x-t.a.x,t.b.z-t.a.z);var v=new Vector2(t.c.x-t.a.x,t.c.z-t.a.z);var w=new Vector2(p.x-t.a.x,p.z-t.a.z);float det=u.x*v.y-v.x*u.y;if(Mathf.Abs(det)<.000001f)continue;float a=(w.x*v.y-v.x*w.y)/det,b=(u.x*w.y-w.x*u.y)/det;if(a<-.0001f||b<-.0001f||a+b>1.0001f)continue;float y=t.a.y+(t.b.y-t.a.y)*a+(t.c.y-t.a.y)*b;if(y<top-.005f)continue;if(y>top+.005f){road=t.road;top=y;}else road|=t.road;point=new Vector3(p.x,y,p.z);}return top>0;}
 public static void Survey(){Index();Directory.CreateDirectory(Report);var lines=new List<string>{"Floors="+floors.Length+"; verified triangles="+triangles.Count+"; indexed cells="+cells.Count};lines.AddRange(floors.Select(f=>PathOf(f.transform)+" | "+f.sharedMesh.name+" | "+f.bounds));lines.AddRange(triangles.GroupBy(t=>(t.renderer,t.slot)).Select(g=>PathOf(g.Key.renderer.transform)+" | slot="+g.Key.slot+" | "+g.Key.renderer.sharedMaterials[g.Key.slot].name+" | "+g.Key.renderer.sharedMaterials[g.Key.slot].shader.name+" | tris="+g.Count()+" road="+g.Count(t=>t.road)));File.WriteAllLines(Report+"/Survey.txt",lines);File.WriteAllLines(Report+"/RegionSurvey.txt",triangles.GroupBy(t=>Region((t.a+t.b+t.c)/3)).Select(g=>g.Key+" triangles="+g.Count()+" road="+g.Count(t=>t.road)+" cells="+cells.Keys.Count(k=>Region(new Vector3(k.x,0,k.y))==g.Key)));}
}
