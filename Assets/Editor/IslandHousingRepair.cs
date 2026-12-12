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
using Object=UnityEngine.Object;

[InitializeOnLoad] public static partial class IslandHousingRepair
{
 public const string Report="SketchfabReports/HousesGround",Art="Assets/IslandLifeFinal/HousesGround";
 static IslandHousingRepair(){EditorApplication.update+=Poll;}
 static void Poll(){string p=Report+"/Action.request";if(!File.Exists(p)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty)return;string a=File.ReadAllText(p).Trim();File.Delete(p);try{if(a=="Survey")Survey();else if(a=="Build")Build();else if(a=="Shore")FinishShore();else if(a=="GroundViewTest")HousingGroundViewQA.Run();else if(a=="GroundFit")FitRoads();else if(a=="Test")HousingRepairQA.Run();else throw new Exception(a);File.WriteAllText(Report+"/Result.txt",a+" OK "+DateTime.Now);}catch(Exception e){File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}}
 static void Need(bool b,string m){if(!b)throw new Exception(m);}
 static MeshCollider[] Grounds()=>Object.FindObjectsByType<MeshCollider>().Where(c=>c.sharedMesh!=null&&(c.sharedMesh.name.StartsWith("Coast_")||c.sharedMesh.name.StartsWith("Coastline ")||c.sharedMesh.name.StartsWith("mff_island_"))).ToArray();
 static bool Ground(Vector3 p,out RaycastHit top){top=default;foreach(var c in Grounds())if(c.Raycast(new Ray(new Vector3(p.x,70,p.z),Vector3.down),out var h,90)&&h.normal.y>.45f&&(top.collider==null||h.point.y>top.point.y))top=h;return top.collider!=null;}
 static void Survey(){var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();Need(scene.path=="Assets/Scenes/IslandLifeFinal.unity"&&!scene.isDirty,"Need saved main scene");Physics.SyncTransforms();var cabin=GameObject.Find("Nhà Gỗ Vọng Triều");var lines=new List<string>();
  lines.Add("CABIN "+cabin.transform.position+" scale "+cabin.transform.lossyScale);
  lines.AddRange(cabin.GetComponentsInChildren<Component>(true).Where(c=>c is MonoBehaviour).Select(c=>IslandNaturalLandscapePass.PathOf(c.transform)+" | "+c.GetType().Name));
  lines.AddRange(cabin.GetComponentsInChildren<Transform>(true).Where(t=>t.parent==cabin.transform||t.parent!=null&&t.parent.parent==cabin.transform).Select(t=>t.name+" | "+t.localPosition+" | "+t.localScale));
  foreach(var d in Object.FindObjectsByType<IssumDoor>().Where(d=>d.second==null)){Ground(d.threshold,out var hit);lines.Add("DOOR "+IslandNaturalLandscapePass.PathOf(d.transform)+" | threshold="+d.threshold+" ground="+hit.point+" gap="+(hit.collider!=null?(d.threshold.y-hit.point.y).ToString("F3"):"none")+" portal="+(d.GetComponent<IssumRoomEntrance>()!=null));}
  File.WriteAllLines(Report+"/Survey.txt",lines);
  File.WriteAllLines(Report+"/Grounds.txt",Object.FindObjectsByType<MeshRenderer>().Where(r=>r.sharedMaterials.Any(m=>m!=null&&m.shader.name.Contains("Ground"))).Select(r=>IslandNaturalLandscapePass.PathOf(r.transform)+" | "+r.bounds+" | "+string.Join(";",r.sharedMaterials.Where(m=>m!=null).Select(m=>m.name+" "+m.shader.name+" zwrite="+(m.HasProperty("_ZWrite")?m.GetFloat("_ZWrite"):99)))+" | collider="+(r.GetComponent<Collider>()!=null)));
  AuditRoadHeights(false);
 }
}

