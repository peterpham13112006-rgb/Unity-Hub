using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

// Công cụ đọc và nâng cấp tài nguyên trực tiếp trên Scene chính; yêu cầu riêng trong workspace.
[InitializeOnLoad] public static partial class IslandSurvivalVisualPass
{
 public const string Report="SketchfabReports/SurvivalVisual",Art="Assets/IslandLifeFinal/SurvivalVisual",Root="Island Life • Đất ẩm và thảm cỏ sinh tồn";
 static IslandSurvivalVisualPass(){EditorApplication.update+=Poll;}
 static void Poll(){string p=Report+"/Action.request";if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(p))return;string action;try{action=File.ReadAllText(p).Trim();if(action.Length==0)return;File.Delete(p);}catch(IOException){return;}try{if(action=="Survey")Survey();else if(action=="Build")Build();else if(action=="Finish")Finish();else if(action=="Streets")Streets();else if(action=="Test")SurvivalVisualQA.Run();File.WriteAllText(Report+"/Result.txt",action+" OK");}catch(Exception e){File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}}
 static void Guard(){if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!="Assets/Scenes/IslandLifeFinal.unity"||UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)throw new Exception("Cần IslandLifeFinal đã lưu, ở Edit Mode.");}
 [Serializable] public class Surface{public string path,mesh;public Vector3 center,size;public string[] materials;}
 [Serializable] public class SurveyData{public Surface[] surfaces;public string[] avatars;public int residents,doors,missing;}
 static bool Brown(Material m){if(m==null)return false;string n=m.name.ToLowerInvariant();if(n.Contains("đất")||n.Contains("road")||n.Contains("path")||n.Contains("ground"))return true;if(!m.HasProperty("_BaseColor"))return false;var c=m.GetColor("_BaseColor");return c.r>c.g*1.15f&&c.g>c.b*1.15f&&c.g<.53f;}
 static string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
 public static void Survey(){Guard();Directory.CreateDirectory(Report);var rs=Object.FindObjectsByType<MeshRenderer>();var skins=Object.FindObjectsByType<SkinnedMeshRenderer>();var data=new SurveyData{surfaces=rs.Where(r=>r.bounds.size.x>.5f&&r.bounds.size.z>.5f&&r.bounds.size.y<3&&r.sharedMaterials.Any(Brown)).Select(r=>new Surface{path=PathOf(r.transform),mesh=AssetDatabase.GetAssetPath(r.GetComponent<MeshFilter>()?.sharedMesh),center=r.bounds.center,size=r.bounds.size,materials=r.sharedMaterials.Select(m=>m==null?"MISSING":m.name+"|"+AssetDatabase.GetAssetPath(m)).ToArray()}).ToArray(),avatars=skins.Where(r=>r.name.Contains("Explorer")||r.name.Contains("Villager")).Take(12).Select(r=>PathOf(r.transform)+" | "+r.bounds.size+" | "+string.Join(";",r.sharedMaterials.Select(m=>m.name))).ToArray(),residents=Object.FindObjectsByType<FloatingIslandDefense.Residents.IssumResident>().Length,doors=Object.FindObjectsByType<FloatingIslandDefense.IssumDoor>().Length,missing=Object.FindObjectsByType<Transform>().Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject))};File.WriteAllText(Report+"/Survey.json",JsonUtility.ToJson(data,true));}
}
