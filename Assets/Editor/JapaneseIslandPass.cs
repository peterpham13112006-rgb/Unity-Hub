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

[InitializeOnLoad] public static partial class JapaneseIslandPass
{
 public const string Report="SketchfabReports/JapaneseIsland",Art="Assets/IslandLifeFinal/JapaneseIsland";
 static JapaneseIslandPass(){EditorApplication.update+=Poll;}
 static void Poll(){string p=Report+"/Action.request";if(!File.Exists(p)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||(scene.isDirty&&File.ReadAllText(p).Trim()!="Finish"))return;string a=File.ReadAllText(p).Trim();File.Delete(p);try{if(a=="Survey")Survey();else if(a=="Import")Import();else if(a=="Build")Build();else if(a=="Expand")Expand();else if(a=="Dense")Dense();else if(a=="Finish")Finish();else if(a=="Test")JapaneseIslandQA.Run();else if(a=="LegacyTest")JapaneseLegacyPortalQA.Run();else throw new Exception(a);File.WriteAllText(Report+"/Result.txt",a+" OK "+DateTime.Now);}catch(Exception e){File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}}
 static void Need(bool b,string m){if(!b)throw new Exception(m);}
 static MeshCollider[] terrain;
 static void TerrainIndex(){terrain=Object.FindObjectsByType<MeshCollider>().Where(c=>c.sharedMesh!=null&&(c.name.StartsWith("Coast_")||c.sharedMesh.name.StartsWith("Coast_")||c.sharedMesh.name=="BenDongCoast"||c.sharedMesh.name.StartsWith("Coastline ")||c.sharedMesh.name.StartsWith("mff_island_"))).ToArray();Physics.SyncTransforms();}
 public static bool Ground(Vector3 p,out Vector3 hit){hit=default;float y=-100;foreach(var c in terrain)if(c.Raycast(new Ray(new Vector3(p.x,65,p.z),Vector3.down),out var h,90)&&h.normal.y>.5f&&h.point.y>y){y=h.point.y;hit=h.point;}return y>0;}
 static MeshRenderer[] Shells()=>Object.FindObjectsByType<MeshRenderer>().Where(r=>r.enabled&&(r.name=="Vỏ nhà có ô cửa"||r.name.StartsWith("Fixed original geometry House"))).ToArray();
 static MeshRenderer Shell(IssumDoor d,MeshRenderer[] all)=>all.Where(r=>r.bounds.SqrDistance(d.threshold)<.25f).OrderBy(r=>r.bounds.size.x*r.bounds.size.z).FirstOrDefault();
 static void Survey(){TerrainIndex();File.WriteAllLines(Report+"/Terrain.txt",terrain.Select(c=>c.name+" | "+c.sharedMesh.name+" | enabled="+c.enabled+" | "+c.bounds+" | "+(c.Raycast(new Ray(new Vector3(84,65,-14.4f),Vector3.down),out var h,90)?h.point+" normal "+h.normal:"no hit")));var shells=Shells();var rows=new List<string>();foreach(var d in Object.FindObjectsByType<IssumDoor>().Where(d=>d.second==null&&d.GetComponent<IssumRoomEntrance>()!=null)){var r=Shell(d,shells);float high=-100,low=100;var q=Quaternion.LookRotation(-d.outward);for(int x=-1;x<=1;x++)for(int z=0;z<=2;z++)if(Ground(d.threshold+q*new Vector3(x*.48f,0,z*.48f),out var p)){high=Mathf.Max(high,p.y);low=Mathf.Min(low,p.y);}rows.Add(d.name+" | at="+d.threshold+" | footprint="+(r!=null?r.bounds.size.ToString():"none")+" | threshold-ground-high="+(d.threshold.y-high).ToString("F3")+" spread="+(high-low).ToString("F3"));}File.WriteAllLines(Report+"/LotSurvey.txt",rows);}
}
