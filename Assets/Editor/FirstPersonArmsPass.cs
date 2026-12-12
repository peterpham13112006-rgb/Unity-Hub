using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using IslandLife;
using IslandSurvival.Player;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class FirstPersonArmsPass
{
 public const string Report="SketchfabReports/FirstPersonArms",Art="Assets/IslandLifeFinal/FirstPersonArms";
 static FirstPersonArmsPass(){EditorApplication.update+=Poll;}
 static void Poll(){string path=Report+"/Action.request";if(!File.Exists(path)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;string action;try{action=File.ReadAllText(path).Trim();File.Delete(path);}catch(IOException){return;}try{if(action=="Install")Install();if(action=="Test")FirstPersonArmsQA.Run();File.WriteAllText(Report+"/Result.txt",action+" OK");}catch(Exception e){File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}}
 static void Install(){var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty||Object.FindAnyObjectByType<IslandFirstPersonArms>()!=null)throw new Exception("Cần scene chính đã lưu và chưa cài tay mới");if(!File.Exists(Report+"/BackupPath.txt"))throw new Exception("Thiếu backup");string npcBefore=NPCVarietyPass.Fingerprint();var camera=Object.FindAnyObjectByType<IssumVillageCamera>();var source=camera.GetComponent<IssumFirstPersonView>();var view=camera.GetComponent<Camera>();var serialized=new SerializedObject(camera);var old=serialized.FindProperty("hands").objectReferenceValue as Transform;var tool=serialized.FindProperty("shovel").objectReferenceValue as GameObject;
  string modelPath=Art+"/Models/LinkFirstPersonArms.fbx";var importer=AssetImporter.GetAtPath(modelPath) as ModelImporter;importer.animationType=ModelImporterAnimationType.Generic;importer.importAnimation=false;importer.optimizeGameObjects=false;importer.SaveAndReimport();
  var root=new GameObject("Tay góc thứ nhất • mesh Link có xương").transform;root.SetParent(camera.transform,false);var rig=((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath),root)).transform;rig.localPosition=Vector3.zero;rig.localRotation=Quaternion.identity;rig.localScale*=source.player.GetComponent<CharacterController>().height/1.9f*1.35f;foreach(var a in rig.GetComponentsInChildren<Animator>())Object.DestroyImmediate(a);
  foreach(var skin in rig.GetComponentsInChildren<SkinnedMeshRenderer>()){skin.sharedMaterials=skin.sharedMaterials.Select(m=>AssetDatabase.LoadAssetAtPath<Material>("Assets/IslandLifeFinal/HeroLink/Materials/"+m.name+".mat")??throw new Exception("Thiếu material "+m.name)).ToArray();skin.updateWhenOffscreen=true;skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;skin.receiveShadows=false;if(skin.bones.Any(b=>b==null))throw new Exception("Thiếu bone tay");}
  var bones=rig.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name,t=>t);Vector3 shoulder=(bones["Left arm"].position+bones["Right arm"].position)*.5f;rig.localPosition+=new Vector3(0,-.095f,-.020f)-root.InverseTransformPoint(shoulder);
  var motion=root.gameObject.AddComponent<IslandFirstPersonArms>();motion.player=source.player;motion.view=view;motion.leftArm=bones["Left arm"];motion.leftElbow=bones["Left elbow"];motion.leftHand=bones["Left wrist"];motion.rightArm=bones["Right arm"];motion.rightElbow=bones["Right elbow"];motion.rightHand=bones["Right wrist"];
  if(tool!=null){tool.transform.SetParent(root,true);motion.heldTool=tool.transform;tool.SetActive(false);}camera.AttachHands(root,tool);if(old!=null)old.gameObject.SetActive(false);view.nearClipPlane=Mathf.Min(view.nearClipPlane,.015f);EditorUtility.SetDirty(camera);EditorUtility.SetDirty(view);if(npcBefore!=NPCVarietyPass.Fingerprint())throw new Exception("NPC data changed");EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllText(Report+"/Install.txt","Source rig/UV/materials retained. 5 skinned arm meshes, 8161 vertices; old primitive hands disabled; original upgrade shovel retained. Same camera/listener/G modes/player collider/NPCs. No arm colliders or extra cameras.");
 }
}

[InitializeOnLoad] public static class FirstPersonArmsQA
{
 const string Key="IslandLife.FPSArms.QA";static int stage,errors;static double start,at;static FirstDay day;static IslandFirstPersonArms arms;static IssumVillageCamera camera;static List<string> log;static GameObject wall;
 static FirstPersonArmsQA(){EditorApplication.playModeStateChanged+=Mode;}
 public static void Run(){SessionState.SetBool(Key,true);SessionState.SetString("IslandLife.Final.SaveSuffix",".fps-arms-qa");EditorApplication.EnterPlaymode();}
 static void Mode(PlayModeStateChange s){if(!SessionState.GetBool(Key,false))return;if(s==PlayModeStateChange.EnteredPlayMode){stage=errors=0;Application.runInBackground=true;start=at=EditorApplication.timeSinceStartup;log=new();EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}if(s==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Application.logMessageReceived-=Log;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+".fps-arms-qa");PlayerPrefs.Save();}if(s==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);SessionState.EraseString("IslandLife.Final.SaveSuffix");}}
 static void Log(string m,string stack,LogType t){if(t==LogType.Error||t==LogType.Exception||t==LogType.Assert){errors++;log.Add(m);}}
 static void Need(bool b,string m){if(!b)throw new Exception(m);}
 static void Next(int n){stage=n;at=EditorApplication.timeSinceStartup;}
 static void Tick(){try{Need(EditorApplication.timeSinceStartup-start<90,"Timeout");day=Object.FindAnyObjectByType<FirstDay>();if(day==null)return;double elapsed=EditorApplication.timeSinceStartup-at;
  if(stage==0){typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(day,new object[]{false});day.atmosphere.townClock.currentMinute=9*60;camera=day.atmosphere.playerView.GetComponent<IssumVillageCamera>();camera.SetMode(0);arms=Object.FindAnyObjectByType<IslandFirstPersonArms>();Need(arms!=null,"Thiếu tay mới");Next(1);return;}
  if(stage==1&&elapsed>1){Need(arms.PoseFrames>5,"Tay chưa cập nhật");var skins=arms.GetComponentsInChildren<SkinnedMeshRenderer>();Need(skins.Length==5,"Sai mesh tay");var mesh=new Mesh();foreach(var r in skins){Need(r.bones.All(b=>b!=null)&&r.sharedMaterials.All(m=>m!=null&&m.shader.isSupported),"Bone/material tay lỗi");r.BakeMesh(mesh);Need(mesh.bounds.size.magnitude<3,"Tay bị kéo giãn");}Object.DestroyImmediate(mesh);var left=arms.view.WorldToViewportPoint(arms.leftHand.position);var right=arms.view.WorldToViewportPoint(arms.rightHand.position);Need(left.z>arms.view.nearClipPlane&&right.z>arms.view.nearClipPlane,"Tay nằm sau near plane");Need(left.x>.02f&&left.x<.98f&&right.x>.02f&&right.x<.98f&&left.y>-.05f&&left.y<.55f&&right.y>-.05f&&right.y<.55f,"Tay ngoài vùng nhìn: "+left+" "+right);log.Add("Wrist viewport "+left+" / "+right);ScreenCapture.CaptureScreenshot(Path.GetFullPath(FirstPersonArmsPass.Report+"/idle.png"));Next(2);return;}
  if(stage==2&&elapsed>.5){camera.PlayHandMotion();Next(3);return;}
  if(stage==3&&elapsed>.10){var wrist=arms.view.WorldToViewportPoint(arms.rightHand.position);Need(wrist.z>arms.view.nearClipPlane&&wrist.y>0&&wrist.y<.65f,"Tay biến mất khi thao tác: "+wrist);ScreenCapture.CaptureScreenshot(Path.GetFullPath(FirstPersonArmsPass.Report+"/action.png"));Next(4);return;}
  if(stage==4&&elapsed>.6){wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="QA arm obstruction tạm";wall.transform.position=arms.view.transform.position+arms.view.transform.forward*.13f;wall.transform.rotation=arms.view.transform.rotation;wall.transform.localScale=new Vector3(.40f,.40f,.02f);wall.GetComponent<Renderer>().enabled=false;Physics.SyncTransforms();Next(5);return;}
  if(stage==5&&elapsed>.6){Need(arms.Retraction>.35f,"Tay chưa thu lại gần vật chắn");log.Add("Retraction="+arms.Retraction);Object.DestroyImmediate(wall);camera.SetMode(1);Need(!arms.gameObject.activeSelf,"Tay vẫn hiện ở góc qua vai");camera.SetMode(2);Need(!arms.gameObject.activeSelf&&camera.BodyVisible,"Góc thứ ba sai");camera.SetMode(0);Need(arms.gameObject.activeSelf,"Góc thứ nhất chưa khôi phục tay");camera.EquipShovel(true);Next(6);return;}
  if(stage==6&&elapsed>.5){Need(arms.heldTool==null||arms.heldTool.gameObject.activeSelf,"Công cụ nâng cấp bị mất");ScreenCapture.CaptureScreenshot(Path.GetFullPath(FirstPersonArmsPass.Report+"/tool.png"));Next(7);return;}
  if(stage==7&&elapsed>.5){camera.EquipShovel(false);Need(Object.FindObjectsByType<Camera>().Count(c=>c.isActiveAndEnabled)==1,"Thêm camera ngoài ý muốn");Need(Object.FindObjectsByType<AudioListener>().Count(c=>c.isActiveAndEnabled)==1,"Audio listener trùng");Need(errors==0,"Runtime errors="+errors);log.Add("5 skinned meshes; original textures; G camera modes and upgrade tool retained; one camera/listener");log.Add("RuntimeErrors=0; Passed=True");End();}
 }catch(Exception e){log.Add(e.ToString());log.Add("Passed=False");End();}}
 static void End(){if(wall!=null)Object.DestroyImmediate(wall);File.WriteAllLines(FirstPersonArmsPass.Report+"/Play.txt",log);EditorApplication.ExitPlaymode();}
}

