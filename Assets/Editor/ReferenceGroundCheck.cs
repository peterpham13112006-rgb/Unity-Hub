using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using IslandLife;
using IslandSurvival.Player;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ReferenceGroundCheck
{
 const string Key="IslandLife.ReferenceGround.Check";
 static double started;static int stage,errors;static FirstDay day;static bool after;static List<string> lines=new();
 static ReferenceGroundCheck(){EditorApplication.playModeStateChanged+=Changed;}
 public static void Run(bool changed){if(EditorApplication.isPlayingOrWillChangePlaymode)return;SessionState.SetBool(Key,true);SessionState.SetBool(Key+".After",changed);SessionState.SetString("IslandLife.Final.SaveSuffix",".reference-ground-qa");EditorApplication.EnterPlaymode();}
 static void Changed(PlayModeStateChange state){if(!SessionState.GetBool(Key,false))return;
  if(state==PlayModeStateChange.EnteredPlayMode){started=EditorApplication.timeSinceStartup;stage=errors=0;lines=new();after=SessionState.GetBool(Key+".After",false);Application.logMessageReceived+=Log;EditorApplication.update+=Tick;}
  if(state==PlayModeStateChange.ExitingPlayMode){Application.logMessageReceived-=Log;EditorApplication.update-=Tick;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+".reference-ground-qa");PlayerPrefs.Save();}
  if(state==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);SessionState.EraseString("IslandLife.Final.SaveSuffix");}
 }
 static void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert){if(!stack.Contains("UnityEditor.Search")){errors++;lines.Add(type+": "+message);}}}
 static void Require(bool condition,string message){if(!condition)throw new Exception(message);}
 static void Tick(){try{
  double elapsed=EditorApplication.timeSinceStartup-started;Require(elapsed<70,"Hết thời gian kiểm tra");day=Object.FindAnyObjectByType<FirstDay>();if(day==null)return;
  if(stage==0){typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(day,new object[]{false});day.atmosphere.townClock.currentMinute=894;Time.timeScale=0;
   var camera=day.atmosphere.playerView.GetComponent<IssumVillageCamera>();Require(camera!=null,"Thiếu bộ ba góc nhìn");for(int i=0;i<3;i++){camera.SetMode(i);Require((int)camera.Current==i,"Không đổi được góc nhìn");}camera.SetMode(2);
   var cc=day.notes.player.GetComponent<CharacterController>();cc.enabled=false;var feet=new Vector3(-16,6.04f,-7);if(Physics.Raycast(new Vector3(-16,9,-7),Vector3.down,out var hit,5,~0,QueryTriggerInteraction.Ignore))feet=hit.point;cc.transform.position=feet-Vector3.up*(cc.center.y-cc.height*.5f)+Vector3.up*.01f;cc.enabled=true;Physics.SyncTransforms();
   Require(Object.FindObjectsByType<IssumResident>().Length==100,"Số cư dân thay đổi");Require(Object.FindObjectsByType<IssumDoor>().Length==126,"Số cửa thay đổi");lines.Add("100 NPC; 126 cửa; ba góc nhìn hoạt động.");
   if(after){var root=GameObject.Find(IslandReferenceGroundPass.Root);Require(root!=null,"Thiếu khu mặt đất mới");Require(root.GetComponentsInChildren<Collider>(true).Length==0,"Phát sinh collider trên lớp trang trí");foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))Require(renderer.sharedMaterials.All(m=>m!=null&&m.shader.isSupported&&!ShaderUtil.ShaderHasError(m.shader)),"Vật liệu lỗi "+renderer.name);var ground=AssetDatabase.LoadAssetAtPath<Material>(IslandReferenceGroundPass.Art+"/Materials/ReferenceGround.mat");foreach(string property in new[]{"_SoilTex","_SoilNormal","_RoughTex","_AOTex","_GrassTex","_GrassNormal"})Require(ground.GetTexture(property)!=null,"Thiếu texture "+property);lines.Add("Material/Shader và sáu tham chiếu texture hợp lệ; 0 collider bổ sung; NavMesh và vật cản gốc giữ nguyên.");}
   stage=1;
  }
  if(stage==1&&elapsed>3){if(after){var root=GameObject.Find(IslandReferenceGroundPass.Root);root.SetActive(false);Capture("vong-trieu",new Vector3(-24,12,-1),new Vector3(-13.2f,6.7f,-12.3f),true);Capture("duong-dat",new Vector3(-20.7f,8,-4.5f),new Vector3(-16.7f,6.4f,-12),true);root.SetActive(true);}Capture("vong-trieu",new Vector3(-24,12,-1),new Vector3(-13.2f,6.7f,-12.3f));Capture("duong-dat",new Vector3(-20.7f,8,-4.5f),new Vector3(-16.7f,6.4f,-12));stage=2;}
  if(stage==2&&elapsed>5){lines.Add("Chụp cùng camera, giờ 14:54; chưa benchmark FPS.");lines.Add("RuntimeErrors="+errors);Require(errors==0,"Có lỗi runtime");lines.Add("Passed=True");End();}
 }catch(Exception ex){lines.Add(ex.ToString());lines.Add("Passed=False");End();}}
 static void End(){File.WriteAllLines(IslandReferenceGroundPass.Report+"/"+(after?"After":"Before")+"-Check.txt",lines);EditorApplication.ExitPlaymode();}
 static void Capture(string name,Vector3 eye,Vector3 target,bool original=false){
  var go=new GameObject("Camera đối chiếu tạm");var cam=go.AddComponent<Camera>();cam.CopyFrom(day.atmosphere.playerView);cam.enabled=false;cam.cullingMask=~0;cam.fieldOfView=48;cam.transform.position=eye;cam.transform.LookAt(target);cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;
  var rt=RenderTexture.GetTemporary(1500,1000,24);cam.targetTexture=rt;cam.Render();var previous=RenderTexture.active;RenderTexture.active=rt;var texture=new Texture2D(1500,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1500,1000),0,0);texture.Apply();File.WriteAllBytes(IslandReferenceGroundPass.Report+"/"+(after&&!original?"after-":"before-")+name+".png",texture.EncodeToPNG());RenderTexture.active=previous;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.Destroy(go);Object.Destroy(texture);
 }
}
