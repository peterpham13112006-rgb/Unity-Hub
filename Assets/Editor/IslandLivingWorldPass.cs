using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using IslandLife;
using Object=UnityEngine.Object;

public static class IslandLivingWorldPass
{
 public const string Report="SketchfabReports/LivingIsland",Art="Assets/IslandLifeFinal/LivingIsland",Root="Island Life • Bầu trời và ánh sáng sống";
 public static void Before(){Directory.CreateDirectory(Report);EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");var sky=Object.FindAnyObjectByType<FirstDay>().atmosphere;File.WriteAllLines(Report+"/RenderSurvey.txt",new[]{"Unity="+Application.unityVersion,"Pipeline="+GraphicsSettings.currentRenderPipeline?.name,"Sky="+AssetDatabase.GetAssetPath(sky.sky),"SkyShader="+sky.sky?.shader.name,"Sun="+sky.sun?.name,"SunShadows="+sky.sun?.shadows,"SunShadowStrength="+sky.sun?.shadowStrength,"Volumes="+string.Join(",",Object.FindObjectsByType<Volume>().Select(v=>v.name+":"+AssetDatabase.GetAssetPath(v.sharedProfile)))});LivingIslandCheck.Run(false);}
 public static void Build(){
  Directory.CreateDirectory(Report);var scene=EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");if(GameObject.Find(Root)!=null)throw new Exception("Lượt bầu trời đã tồn tại; không dựng trùng.");
  string backup="Backups/LivingIsland-before-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");File.Copy(scene.path+".meta",backup+"/IslandLifeFinal.unity.meta");File.WriteAllText(Report+"/BackupPath.txt",Path.GetFullPath(backup));
  var day=Object.FindAnyObjectByType<FirstDay>();var root=new GameObject(Root);var profile=root.AddComponent<IslandSkyAtmosphere>();profile.atmosphere=day.atmosphere;var shader=Shader.Find("IslandLife/Coastal Living Sky");if(shader==null||ShaderUtil.ShaderHasError(shader))throw new Exception("Shader trời mới chưa hợp lệ.");var sky=new Material(shader){name="Trời biển • ngày đêm"};AssetDatabase.CreateAsset(sky,Art+"/CoastalLivingSky.mat");day.atmosphere.sky=sky;EditorUtility.SetDirty(day.atmosphere);RenderSettings.skybox=sky;day.atmosphere.sun.shadows=LightShadows.Soft;day.atmosphere.sun.shadowStrength=.82f;
  ApplyAgent("IslandPineRefresh");ApplyAgent("IslandWildlifeRefresh");
  AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);LivingIslandCheck.Run(true);
 }
 public static void Supplement(){var scene=EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");string checkpoint="Backups/LivingIsland-refine-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(checkpoint);File.Copy(scene.path,checkpoint+"/IslandLifeFinal.unity");File.Copy(scene.path+".meta",checkpoint+"/IslandLifeFinal.unity.meta");ApplyAgent("IslandPineRefresh","Supplement");ApplyAgent("IslandWildlifeRefresh","Supplement");AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);LivingIslandCheck.Run(true);}
 static void ApplyAgent(string name,string method="Apply"){var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(name)).FirstOrDefault(t=>t!=null);if(type==null)throw new Exception("Chưa có công cụ agent "+name);type.GetMethod(method,BindingFlags.Static|BindingFlags.Public).Invoke(null,null);}
 public static void Finish(){var scene=EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");ApplyAgent("IslandPineRefresh","RelocateLast");var sky=Object.FindAnyObjectByType<FirstDay>().atmosphere;sky.sky.SetVector("_SunDirection",-sky.sun.transform.forward);EditorUtility.SetDirty(sky.sky);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);LivingIslandCheck.Run(true);}
 public static void FinishCollider(){var scene=EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");string checkpoint="Backups/LivingIsland-last-pine-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(checkpoint);File.Copy(scene.path,checkpoint+"/IslandLifeFinal.unity");File.Copy(scene.path+".meta",checkpoint+"/IslandLifeFinal.unity.meta");File.WriteAllText(Report+"/LastPineCheckpoint.txt",Path.GetFullPath(checkpoint));ApplyAgent("IslandPineRefresh","RelocateWithColliderLast");AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);LivingIslandCheck.Run(true);}
 public static void Review(){EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");LivingIslandCheck.Run(true);}
}
