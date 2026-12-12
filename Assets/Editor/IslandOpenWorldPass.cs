using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static partial class IslandOpenWorldPass
{
 public const string Report="SketchfabReports/OpenWorld",Art="Assets/IslandLifeFinal/OpenWorld";
 static IslandOpenWorldPass(){EditorApplication.update+=Poll;}
 static void Poll(){string p=Report+"/Action.request";if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(p))return;string a=File.ReadAllText(p).Trim();File.Delete(p);try{if(a=="Audit")Audit();else if(a=="Build")Build();else if(a=="Test")IslandOpenWorldQA.Run();else if(a=="Polish")Polish();else if(a=="Themes")Themes();File.WriteAllText(Report+"/Result.txt",a+" OK "+DateTime.Now);}catch(Exception e){File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}}
 static string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
 static void Audit(){Directory.CreateDirectory(Report);var rs=Object.FindObjectsByType<MeshRenderer>().Where(r=>r.enabled).ToArray();
 File.WriteAllLines(Report+"/Terrain.txt",rs.Where(r=>r.bounds.size.x>5&&r.bounds.size.z>5&&r.bounds.size.y<12).Select(r=>PathOf(r.transform)+" | "+r.bounds+" | "+string.Join(";",r.sharedMaterials.Where(m=>m!=null).Select(m=>AssetDatabase.GetAssetPath(m)+":"+m.shader.name))));
 File.WriteAllLines(Report+"/Trees.txt",rs.Where(r=>r.name.IndexOf("tree",StringComparison.OrdinalIgnoreCase)>=0||r.name.IndexOf("canopy",StringComparison.OrdinalIgnoreCase)>=0||r.name.IndexOf("crown",StringComparison.OrdinalIgnoreCase)>=0).Select(r=>PathOf(r.transform)+" | "+r.bounds+" | "+AssetDatabase.GetAssetPath(r.GetComponent<MeshFilter>()?.sharedMesh)));
 File.WriteAllLines(Report+"/Residents.txt",Object.FindObjectsByType<IssumResident>().Select(r=>r.displayName+" | "+r.job+" | "+r.transform.position+" | work="+(r.work!=null?r.work.position.ToString():"NULL")+" | "+string.Join(";",r.GetComponentsInChildren<SkinnedMeshRenderer>().Select(s=>s.name+":"+s.sharedMesh.name+":"+string.Join(",",s.sharedMaterials.Where(m=>m!=null).Select(m=>m.mainTexture!=null?AssetDatabase.GetAssetPath(m.mainTexture):m.name))))));
 File.WriteAllLines(Report+"/Props.txt",AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/IslandLifeFinal"}).Select(AssetDatabase.GUIDToAssetPath));
 File.WriteAllLines(Report+"/Primitives.txt",rs.Where(r=>r.GetComponent<MeshFilter>()!=null&&r.GetComponent<MeshFilter>().sharedMesh!=null&&new[]{"Sphere","Capsule","Cylinder"}.Contains(r.GetComponent<MeshFilter>().sharedMesh.name)).Select(r=>PathOf(r.transform)+" | "+r.bounds));
 File.WriteAllLines(Report+"/Bones.txt",Object.FindObjectsByType<IssumResident>().Take(2).SelectMany(r=>r.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s=>s.name.EndsWith("_Body")).Select(s=>r.displayName+": "+string.Join(",",s.bones.Select(b=>b.name)))));
 }
 
}




