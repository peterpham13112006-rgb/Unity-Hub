using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using IslandLife;
using IslandSurvival.Player;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class SurvivalVisualQA
{
 const string Key="IslandLife.SurvivalVisual.QA";static int stage,errors;static double at,start;static FirstDay day;static SurvivalWetness wet;static List<string> log;
 static SurvivalVisualQA(){EditorApplication.playModeStateChanged+=Mode;}
 public static void Run(){SessionState.SetBool(Key,true);SessionState.SetString("IslandLife.Final.SaveSuffix",".survival-visual-qa");EditorApplication.ExecuteMenuItem("Window/General/Game");EditorApplication.EnterPlaymode();}
 static void Mode(PlayModeStateChange s){if(!SessionState.GetBool(Key,false))return;if(s==PlayModeStateChange.EnteredPlayMode){stage=errors=0;start=at=EditorApplication.timeSinceStartup;log=new();Application.logMessageReceived+=Log;EditorApplication.update+=Tick;}if(s==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Application.logMessageReceived-=Log;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+".survival-visual-qa");PlayerPrefs.Save();}if(s==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);SessionState.EraseString("IslandLife.Final.SaveSuffix");}}
 static void Log(string m,string stack,LogType t){if(t==LogType.Error||t==LogType.Assert||t==LogType.Exception){errors++;log.Add(m);}}
 static void Require(bool b,string message){if(!b)throw new Exception(message);}
 static void Next(int i){stage=i;at=EditorApplication.timeSinceStartup;}
 static void Capture(string n)=>ScreenCapture.CaptureScreenshot(Path.GetFullPath(IslandSurvivalVisualPass.Report+"/"+n+".png"));
 static void Tick(){try{Require(EditorApplication.timeSinceStartup-start<90,"Hết thời gian QA");double elapsed=EditorApplication.timeSinceStartup-at;day=Object.FindAnyObjectByType<FirstDay>();if(day==null)return;
  if(stage==0){typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(day,new object[]{false});wet=Object.FindAnyObjectByType<SurvivalWetness>();Require(wet!=null,"Thiếu vùng ẩm");Require(wet.puddles.Length>=42,"Sai số vũng nước");day.atmosphere.townClock.currentMinute=9*60;var view=day.atmosphere.playerView.GetComponent<IssumVillageCamera>();view.SetMode(2);Next(1);return;}
  if(stage==1&&elapsed>2){Require(Object.FindObjectsByType<IssumResident>().Length==100,"Sai số cư dân");Require(Object.FindObjectsByType<IssumDoor>().Length==126,"Sai số cửa");var avatars=Object.FindObjectsByType<IslandBlenderAvatar>();Require(avatars.Length==105,"Sai số avatar hoạt động");foreach(var a in avatars){Require(a.animator!=null&&a.animator.runtimeAnimatorController!=null,"Thiếu Animator");Require(a.GetComponent<LODGroup>()!=null,"Thiếu LOD");foreach(var s in a.GetComponentsInChildren<SkinnedMeshRenderer>()){Require(s.bones.All(b=>b!=null),"Mất bone");Require(s.sharedMaterials.All(m=>m!=null&&m.shader.isSupported),"Material không hợp lệ");}}
   var hero=avatars.Single(a=>a.player!=null);var baker=new Mesh();foreach(var state in new[]{"Idle","Walk","Run","Jump","Swim"}){hero.animator.Play(state,0,.35f);hero.animator.Update(0);foreach(var r in hero.GetComponentsInChildren<SkinnedMeshRenderer>()){r.BakeMesh(baker);Require(baker.bounds.size.magnitude<4,"Mesh biến dạng quá mức ở "+state+": "+baker.bounds);}}Object.DestroyImmediate(baker);
   foreach(var sample in new[]{hero,avatars.First(a=>a.name.Contains("VillagerFemale"))}){var thigh=sample.GetComponentsInChildren<Transform>().Single(t=>t.name=="Thigh_L");var mode=sample.animator.cullingMode;sample.animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;sample.animator.Play("Idle",0,.25f);sample.animator.Update(0);var idle=thigh.localRotation;sample.animator.Play("Run",0,.25f);sample.animator.Update(0);float angle=Quaternion.Angle(idle,thigh.localRotation);Require(angle>3,"Clip chạy chưa điều khiển xương: "+sample.name);log.Add("Run bone delta "+sample.name+"="+angle.ToString("F1")+" độ");sample.animator.Play("Idle",0,0);sample.animator.Update(0);sample.animator.cullingMode=mode;}
   log.Add("105 avatars; 100 cư dân; 126 cửa. Đủ bones/materials/LOD. Idle/Walk/Run/Jump/Swim bake không biến dạng vượt giới hạn.");Next(5);return;}
  if(stage==5&&elapsed>1){Capture("after-gameplay");Next(2);return;}
  if(stage==2&&elapsed>1){wet.wetness=.95f;day.atmosphere.townClock.currentMinute=13*60;Next(3);return;}
  if(stage==3&&elapsed>5){Capture("after-rain");Require(wet.RainActive==1,"Mưa chưa kích hoạt vòng gợn");log.Add("Wetness="+wet.wetness.ToString("F2")+"; Rain="+wet.RainActive+"; shader wet="+Shader.GetGlobalFloat("_IslandRainWet"));CaptureHero();Next(4);return;}
  if(stage==4&&elapsed>1){Require(errors==0,"Có lỗi runtime");log.Add("RuntimeErrors="+errors);log.Add("Passed=True");End();}
 }catch(Exception e){log.Add(e.ToString());log.Add("Passed=False");End();}}
 static void End(){File.WriteAllLines(IslandSurvivalVisualPass.Report+"/Play.txt",log);EditorApplication.ExitPlaymode();}
 static void CaptureHero(){var hero=Object.FindObjectsByType<IslandBlenderAvatar>().Single(a=>a.player!=null);var body=hero.GetComponentsInChildren<SkinnedMeshRenderer>().First(r=>r.name.EndsWith("_Body"));var b=body.bounds;var go=new GameObject("Ảnh cận kiểm tra tạm");var cam=go.AddComponent<Camera>();cam.cullingMask=~0;cam.nearClipPlane=.01f;cam.farClipPlane=100;cam.fieldOfView=35;cam.transform.position=b.center+hero.transform.forward*(b.size.y*2.0f)+Vector3.up*b.size.y*.10f;cam.transform.LookAt(b.center);var rt=RenderTexture.GetTemporary(700,900,24);cam.targetTexture=rt;cam.Render();var old=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(700,900,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,700,900),0,0);tex.Apply();File.WriteAllBytes(IslandSurvivalVisualPass.Report+"/hero-detail.png",tex.EncodeToPNG());RenderTexture.active=old;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(tex);Object.DestroyImmediate(go);}
}
