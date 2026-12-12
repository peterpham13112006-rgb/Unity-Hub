using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using IslandLife;
using IslandLife.UI;
using FloatingIslandDefense;
using Object=UnityEngine.Object;

// Operates only on the existing saved scene. Capture camera is destroyed before saving.
[InitializeOnLoad] public static class IslandMinimapPolish
{
 const string Report="SketchfabReports/Minimap", Art="Assets/IslandLifeFinal/Minimap",Key="IslandLife.Minimap.QA";
 static int stage,errors;static double at,start;static FirstDay day;static IslandWorldMap map;static IssumMinimap mini;static List<string> log;
 static IslandMinimapPolish(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=Mode;}
 static void Poll(){string p=Report+"/Action.request";if(!File.Exists(p)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;string action=File.ReadAllText(p).Trim();File.Delete(p);try{if(action=="Bake")Bake();else if(action=="Test")Run();else throw new Exception(action);File.WriteAllText(Report+"/Result.txt",action+" OK "+DateTime.Now);}catch(Exception e){File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}}
 static void Need(bool b,string message){if(!b)throw new Exception(message);}
 static void Bake()
 {
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();Need(scene.path=="Assets/Scenes/IslandLifeFinal.unity"&&!scene.isDirty,"Need saved original scene");
  mini=Object.FindAnyObjectByType<IssumMinimap>();Need(mini!=null&&mini.mapWidth>0,"Minimap missing");Directory.CreateDirectory(Art);File.WriteAllLines(Report+"/Materials.txt",Object.FindObjectsByType<MeshRenderer>().SelectMany(r=>r.sharedMaterials).Where(m=>m!=null).Distinct().Select(m=>m.name+" | "+m.shader.name));
  var hidden=new List<Renderer>();var originals=new Dictionary<Renderer,Material[]>();var tempMats=new List<Material>();var lights=Object.FindObjectsByType<Light>().Where(l=>l.enabled&&l.type==LightType.Directional).ToArray();
  bool fog=RenderSettings.fog;var ambient=RenderSettings.ambientMode;var color=RenderSettings.ambientLight;float intensity=RenderSettings.ambientIntensity;var sun=RenderSettings.sun;float lodBias=QualitySettings.lodBias;
  var node=new GameObject("Minimap capture • temporary"){hideFlags=HideFlags.HideAndDontSave};var lamp=new GameObject("Minimap light • temporary"){hideFlags=HideFlags.HideAndDontSave};
  var rt=RenderTexture.GetTemporary(2048,2048,24,RenderTextureFormat.ARGB32);var previous=RenderTexture.active;
  try {
   foreach(var r in Object.FindObjectsByType<Renderer>())if(r.enabled&&(r is ParticleSystemRenderer||r is SkinnedMeshRenderer||r.name.Contains("Cloud",StringComparison.OrdinalIgnoreCase)||r.name.Contains("Moon",StringComparison.OrdinalIgnoreCase)||r.name.Contains("Sun",StringComparison.OrdinalIgnoreCase)||r.bounds.min.y>50||r.sharedMaterials.Any(m=>m!=null&&(m.name.Contains("Cloud",StringComparison.OrdinalIgnoreCase)||m.shader.name.Contains("Cloud",StringComparison.OrdinalIgnoreCase)||m.renderQueue>=3000&&!m.shader.name.Contains("Water",StringComparison.OrdinalIgnoreCase)&&!m.shader.name.Contains("Ocean",StringComparison.OrdinalIgnoreCase)&&!m.shader.name.Contains("Puddle",StringComparison.OrdinalIgnoreCase))))){r.enabled=false;hidden.Add(r);}
   var bakeShader=Shader.Find("Hidden/IslandLife/AtlasBake");Need(bakeShader!=null&&bakeShader.isSupported,"Atlas shader unavailable");
   foreach(var r in Object.FindObjectsByType<MeshRenderer>().Where(r=>r.enabled)){
    originals[r]=r.sharedMaterials;var replacements=new List<Material>();
    foreach(var src in r.sharedMaterials){var mat=new Material(bakeShader);tempMats.Add(mat);replacements.Add(mat);if(src==null)continue;
     string sh=src.shader.name;bool water=sh.Contains("Water",StringComparison.OrdinalIgnoreCase)||sh.Contains("Ocean",StringComparison.OrdinalIgnoreCase)||sh.Contains("Puddle",StringComparison.OrdinalIgnoreCase);mat.SetFloat("_VertexColor",sh.Contains("Pine Vertex")||sh.Contains("Meadow")?1:0);bool ground=sh.Contains("Ground")||sh.Contains("Natural Island");
     if(ground){mat.SetFloat("_Ground",1);mat.SetFloat("_Dirt",src.HasProperty("_GroundMode")&&src.GetFloat("_GroundMode")<.5f?1:0);mat.SetFloat("_VertexBlend",sh.Contains("Reference")||src.HasProperty("_UseColor")&&src.GetFloat("_UseColor")>.5f?1:0);mat.SetFloat("_VertexAlpha",sh.Contains("Reference")||src.HasProperty("_UseColor")&&src.GetFloat("_UseColor")>.5f?1:0);}
     else {var tint=src.HasProperty("_BaseColor")?src.GetColor("_BaseColor"):src.HasProperty("_Color")?src.GetColor("_Color"):new Color(.48f,.57f,.38f);tint.a=1;mat.SetColor("_BaseColor",tint);if(src.HasProperty("_BaseMap")&&src.GetTexture("_BaseMap")!=null){mat.SetTexture("_BaseMap",src.GetTexture("_BaseMap"));mat.SetTextureScale("_BaseMap",src.GetTextureScale("_BaseMap"));mat.SetTextureOffset("_BaseMap",src.GetTextureOffset("_BaseMap"));}else if(src.HasProperty("_MainTex"))mat.SetTexture("_BaseMap",src.GetTexture("_MainTex"));mat.SetFloat("_Cutout",src.IsKeywordEnabled("_ALPHATEST_ON")?1:0);}
    if(water){mat.SetFloat("_Ground",0);mat.SetColor("_BaseColor",new Color(.065f,.23f,.29f));mat.SetTexture("_BaseMap",Texture2D.whiteTexture);}
    }r.sharedMaterials=replacements.ToArray();
   }
   QualitySettings.lodBias=100;
   foreach(var l in lights)l.enabled=false;
   var light=lamp.AddComponent<Light>();light.type=LightType.Directional;light.color=new Color(1,.95f,.85f);light.intensity=1.1f;light.shadows=LightShadows.None;lamp.transform.rotation=Quaternion.Euler(65,-30,0);
   RenderSettings.sun=light;RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.60f,.68f,.68f);RenderSettings.ambientIntensity=1;
   var camera=node.AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.orthographicSize=mini.mapWidth*.5f;camera.transform.SetPositionAndRotation(new Vector3(mini.mapCenter.x,120,mini.mapCenter.y),Quaternion.Euler(90,0,0));camera.nearClipPlane=.05f;camera.farClipPlane=150;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.07f,.23f,.28f);camera.allowHDR=false;camera.allowMSAA=false;camera.cullingMask=~(1<<2);camera.useOcclusionCulling=false;camera.targetTexture=rt;
   var request=new RenderPipeline.StandardRequest{destination=rt};Need(RenderPipeline.SupportsRenderRequest(camera,request),"Pipeline capture unavailable");RenderPipeline.SubmitRenderRequest(camera,request);
   RenderTexture.active=rt;var pixels=new Texture2D(2048,2048,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,2048,2048),0,0);pixels.Apply();File.WriteAllBytes(Art+"/IslandAtlas.png",pixels.EncodeToPNG());Object.DestroyImmediate(pixels);
  }finally{QualitySettings.lodBias=lodBias;foreach(var entry in originals)if(entry.Key!=null)entry.Key.sharedMaterials=entry.Value;foreach(var m in tempMats)Object.DestroyImmediate(m);foreach(var r in hidden)if(r!=null)r.enabled=true;foreach(var l in lights)if(l!=null)l.enabled=true;RenderSettings.sun=sun;RenderSettings.fog=fog;RenderSettings.ambientMode=ambient;RenderSettings.ambientLight=color;RenderSettings.ambientIntensity=intensity;RenderTexture.active=previous;Object.DestroyImmediate(node);Object.DestroyImmediate(lamp);RenderTexture.ReleaseTemporary(rt);}
  AssetDatabase.ImportAsset(Art+"/IslandAtlas.png",ImportAssetOptions.ForceSynchronousImport);var importer=(TextureImporter)AssetImporter.GetAtPath(Art+"/IslandAtlas.png");importer.textureType=TextureImporterType.Default;importer.sRGBTexture=true;importer.mipmapEnabled=true;importer.maxTextureSize=2048;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Bilinear;importer.SaveAndReimport();
  mini.island=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/IslandAtlas.png");mini.visibleWorldWidth=38;EditorUtility.SetDirty(mini);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
  File.WriteAllText(Report+"/Bake.txt","2048px atlas from the existing island scene; source world bounds unchanged; temporary lights, renderer visibility, fog and ambient restored; no runtime camera added.\nBackup="+File.ReadAllText(Report+"/BackupPath.txt"));
 }
 static void Run(){SessionState.SetString(Key+".Save",PlayerPrefs.GetString(FirstDay.FinalSaveKey,""));SessionState.SetBool(Key,true);SessionState.SetString("IslandLife.Final.SaveSuffix",".minimap-qa");EditorApplication.ExecuteMenuItem("Window/General/Game");EditorApplication.EnterPlaymode();}
 static void Mode(PlayModeStateChange state){if(!SessionState.GetBool(Key,false))return;if(state==PlayModeStateChange.EnteredPlayMode){stage=errors=0;start=at=EditorApplication.timeSinceStartup;log=new();Application.logMessageReceived+=Log;EditorApplication.update+=Tick;Application.runInBackground=true;}if(state==PlayModeStateChange.ExitingPlayMode){Application.logMessageReceived-=Log;EditorApplication.update-=Tick;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+".minimap-qa");PlayerPrefs.Save();}if(state==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);SessionState.EraseString(Key+".Save");SessionState.EraseString("IslandLife.Final.SaveSuffix");}}
 static void Log(string m,string stack,LogType t){if(t==LogType.Error||t==LogType.Exception||t==LogType.Assert){errors++;if(log.Count<20)log.Add(m+" | "+stack);}}
 static void Call(string name,params object[] args)=>typeof(FirstDay).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(day,args);
 static void Next(int s){stage=s;at=EditorApplication.timeSinceStartup;}
 static void Capture(string name)=>ScreenCapture.CaptureScreenshot(Path.GetFullPath(Report+"/"+name+".png"));
 static void CheckAnnexClicks(){var expansion=Object.FindAnyObjectByType<IslandArchipelagoExpansion>();if(expansion==null)return;map.ResetView();foreach(var district in expansion.districts){Need(district.terrain.Raycast(new Ray(district.center+Vector3.up*50,Vector3.down),out var ground,80),"Missing annex click ground");Need(map.TryMapPoint(map.ScreenForWorld(district.center),out var clicked),"Annex map click rejected: "+district.name);Need(Mathf.Abs(clicked.y-ground.point.y)<.025f,"Annex click missed actual ground: "+district.name+" "+clicked+" vs "+ground.point);}log.Add("PASS map clicks use actual terrain elevation on all six annexes, ignoring roofs");}
 static void Tick(){try{
  Need(EditorApplication.timeSinceStartup-start<100,"Map QA timeout");double elapsed=EditorApplication.timeSinceStartup-at;
  if(stage==0){day=Object.FindAnyObjectByType<FirstDay>();if(day==null)return;Call("StartFinalGame",false);day.atmosphere.townClock.currentMinute=600;map=IslandWorldMap.Active;mini=Object.FindAnyObjectByType<IssumMinimap>();Need(map!=null&&mini!=null,"Map missing");Next(1);return;}
  if(stage==1&&elapsed>2){Need(mini.island.width==2048,"Atlas not assigned");Need((mini.LocalPositionFor(mini.PlayerOnMap)-Vector2.one*.5f).magnitude<.0001f,"Player not centered");Need(mini.LocalPositionFor(mini.PlayerOnMap+Vector3.forward).y<.5f,"North orientation incorrect");Need(mini.LocalPositionFor(mini.PlayerOnMap+Vector3.right).x>.5f,"East orientation incorrect");Need(Shader.Find("Hidden/IslandLife/Minimap").isSupported,"Map shader unsupported");Capture("minimap-after");log.Add("Local map: 2048 atlas, player centered, north/east projection correct, circular shader supported.");Next(2);return;}
  if(stage==2&&elapsed>1){float time=Time.timeScale;var cursor=Cursor.lockState;Need(map.Open(),"Cannot open map");SessionState.SetFloat(Key+".Scale",time);SessionState.SetInt(Key+".Cursor",(int)cursor);Next(3);return;}
  if(stage==3&&elapsed>1){CheckAnnexClicks();Need(Time.timeScale==0&&Cursor.lockState==CursorLockMode.None,"Map input not paused");Need(map.MarkerCountForLayer(IslandWorldMap.MapLayer.Residents)==100,"Original residents changed");Need(map.MarkerCountForLayer(IslandWorldMap.MapLayer.Docks)==day.notes.landingPoints.Length,"Dock list incomplete");map.SetFilter(IslandWorldMap.MapLayer.Residents,true);Need(map.GetFilter(IslandWorldMap.MapLayer.Residents),"Filter failed");map.SetZoom(2.5f);map.CenterOnPlayer();Need(map.TryMapPoint(map.ScreenForWorld(mini.PlayerOnMap),out var world),"Map inverse conversion failed");Need(Vector2.Distance(new Vector2(world.x,world.z),new Vector2(mini.PlayerOnMap.x,mini.PlayerOnMap.z))<.01f,"Coordinate mapping drift");map.SetWaypoint(day.notes.landingPoints[day.notes.landingPoints.Length-1].position,"Làng Bến Đông");Need(map.HasWaypoint,"Waypoint failed");map.ResetView();Capture("world-map-after");Next(4);return;}
  if(stage==4&&elapsed>1){map.Close();Need(Time.timeScale==SessionState.GetFloat(Key+".Scale",1)&&(int)Cursor.lockState==SessionState.GetInt(Key+".Cursor",0),"Cursor/time not restored");Capture("minimap-waypoint");Next(5);return;}
  if(stage==5&&elapsed>1){map.ClearWaypoint();Need(!map.HasWaypoint,"Waypoint clear failed");Need(Object.FindObjectsByType<Camera>().Count(c=>c.isActiveAndEnabled)==1,"Extra runtime camera");Need(Object.FindObjectsByType<IssumDoor>().Length==126+(Object.FindAnyObjectByType<IslandHousingRevision>()?.doors?.Length??0)+(Object.FindAnyObjectByType<IslandSettlementRevision>()?.addedDoorCount??0),"Doors changed");Need(PlayerPrefs.GetString(FirstDay.FinalSaveKey,"")==SessionState.GetString(Key+".Save",""),"User save changed");Need(errors==0,"Runtime errors="+errors);log.Add("World map: all docks including Bến Đông; filter, zoom, coordinate round trip, waypoint, open/close cursor/time passed. Original 100 residents and 126 doors preserved plus registered replacement-island doors; user save preserved; one camera.");log.Add("RuntimeErrors=0; Passed=True");End();}
 }catch(Exception e){log.Add(e.ToString());log.Add("Passed=False");End();}}
 static void End(){if(map!=null&&IslandWorldMap.IsOpen)map.Close();File.WriteAllLines(Report+"/Play.txt",log);EditorApplication.ExitPlaymode();}
}


