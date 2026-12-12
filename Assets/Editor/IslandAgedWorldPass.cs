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

[InitializeOnLoad] public static partial class IslandAgedWorldPass
{
 public const string Report="SketchfabReports/AgedWorld",Art="Assets/IslandLifeFinal/AgedWorld";
 static IslandAgedWorldPass(){EditorApplication.update+=Poll;}
 static void Poll(){string p=Report+"/Action.request";if(!File.Exists(p)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;string a;try{a=File.ReadAllText(p).Trim();File.Delete(p);}catch(IOException){return;}try{if(a=="Audit")Audit();else if(a=="Install")Install();else if(a=="Polish")Polish();else if(a=="Signs")DesignSigns();else if(a=="RestTest")IslandRestArmsQA.Run();else if(a=="Test")IslandAgedWorldQA.Run();File.WriteAllText(Report+"/Result.txt",a+" OK");}catch(Exception e){File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}}
 public static string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
 static IEnumerable<T> SceneObjects<T>() where T:Component=>Resources.FindObjectsOfTypeAll<T>().Where(c=>c.gameObject.scene==UnityEngine.SceneManagement.SceneManager.GetActiveScene());
 static void Audit(){Directory.CreateDirectory(Report);var lines=new List<string>();var rs=SceneObjects<MeshRenderer>().Where(r=>r.GetComponent<TextMesh>()==null).ToArray();
  lines.Add("Renderers="+rs.Length+"; NPCs="+SceneObjects<IssumResident>().Count()+"; Doors="+SceneObjects<IssumDoor>().Count());
  foreach(var g in rs.SelectMany(r=>r.sharedMaterials.Where(m=>m!=null).Select(m=>(r,m))).GroupBy(x=>x.m).OrderByDescending(g=>g.Count())){var m=g.Key;lines.Add($"{g.Count()} | {m.name} | {AssetDatabase.GetAssetPath(m)} | {m.shader.name} | base={(m.HasProperty("_BaseMap")?AssetDatabase.GetAssetPath(m.GetTexture("_BaseMap")):"-")} | normal={(m.HasProperty("_BumpMap")?AssetDatabase.GetAssetPath(m.GetTexture("_BumpMap")):"-")} | ex={string.Join(" ; ",g.Take(2).Select(x=>PathOf(x.r.transform)))}");}File.WriteAllLines(Report+"/Materials.txt",lines);
  File.WriteAllLines(Report+"/Signs.txt",SceneObjects<TextMesh>().Where(t=>t.text.Length>4).Select(t=>t.text.Replace("\n"," ~ ")+" | "+PathOf(t.transform)+" | "+t.transform.position+" | parentmeshes="+string.Join(" ; ",t.transform.parent.GetComponentsInChildren<MeshRenderer>().Where(r=>r.GetComponent<TextMesh>()==null).Take(10).Select(r=>r.name+":"+r.bounds))));
  File.WriteAllLines(Report+"/Roots.txt",UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().Select(t=>t.name+" | meshes="+t.GetComponentsInChildren<MeshRenderer>(true).Length));
  File.WriteAllLines(Report+"/AtlasProperties.txt",rs.SelectMany(r=>r.sharedMaterials).Where(m=>m!=null&&m.name=="House_1_AO_tex").Distinct().SelectMany(m=>Enumerable.Range(0,ShaderUtil.GetPropertyCount(m.shader)).Select(i=>ShaderUtil.GetPropertyName(m.shader,i)+" | "+ShaderUtil.GetPropertyType(m.shader,i)+" | "+(ShaderUtil.GetPropertyType(m.shader,i)==ShaderUtil.ShaderPropertyType.TexEnv?AssetDatabase.GetAssetPath(m.GetTexture(ShaderUtil.GetPropertyName(m.shader,i))):""))));
 }
}



