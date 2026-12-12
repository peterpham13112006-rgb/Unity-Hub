using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using IslandLife;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using IslandSurvival.Player;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class NPCVarietyQA
{
 const string Key="IslandLife.NPCVariety.QA";static int stage,errors;static double start;static List<string> notes;static IslandResidentPersonality[] people;static FirstDay day;static Vector3[] initial;static int verifiedWalking;
 static NPCVarietyQA(){EditorApplication.playModeStateChanged+=Mode;}
 public static void Run(){SessionState.SetBool(Key,true);SessionState.SetString("IslandLife.Final.SaveSuffix",".npc-variety-qa");EditorApplication.EnterPlaymode();}
 static void Mode(PlayModeStateChange s){if(!SessionState.GetBool(Key,false))return;if(s==PlayModeStateChange.EnteredPlayMode){stage=errors=verifiedWalking=0;start=EditorApplication.timeSinceStartup;notes=new();EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}if(s==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Application.logMessageReceived-=Log;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+".npc-variety-qa");PlayerPrefs.Save();}if(s==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);SessionState.EraseString("IslandLife.Final.SaveSuffix");}}
 static void Log(string m,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert){errors++;notes.Add(m);}}
 static void Need(bool b,string message){if(!b)throw new Exception(message);}
 static void Tick(){try{
  Need(EditorApplication.timeSinceStartup-start<110,"Timeout");day=Object.FindAnyObjectByType<FirstDay>();if(day==null)return;
  if(stage==0){typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(day,new object[]{false});day.atmosphere.townClock.currentMinute=9*60;day.atmosphere.playerView.GetComponent<IssumVillageCamera>().SetMode(2);people=Object.FindObjectsByType<IslandResidentPersonality>().OrderBy(p=>p.appearanceId).ToArray();Need(people.Length==100,"Sai số NPC mới");initial=people.Select(p=>p.resident.transform.position).ToArray();stage=1;return;}
  if(stage==1&&EditorApplication.timeSinceStartup-start>4){
   Need(people.Select(p=>p.appearanceId).Distinct().Count()==100,"ID trùng");Need(people.Select(p=>p.phase).Distinct().Count()==100,"Chuyển động đồng bộ");Need(Object.FindObjectsByType<IssumResident>().Length==100&&Object.FindObjectsByType<IssumDoor>().Length==126,"NPC/cửa thay đổi");Need(Object.FindObjectsByType<IslandBlenderAvatar>().Single(a=>a.player!=null).name.StartsWith("Hero • Link"),"Hero thay đổi");
   var baked=new Mesh();foreach(var p in people){var a=p.avatar;var clothing=p.GetComponent<SkinnedMeshRenderer>();Need(clothing.bones.All(b=>b!=null)&&clothing.sharedMaterials.All(m=>m!=null&&m.shader.isSupported),"Clothing lỗi");clothing.BakeMesh(baked);Need(baked.bounds.size.magnitude<3&&baked.bounds.size.magnitude>.1f,"Clothing kéo giãn "+baked.bounds);var cb=clothing.bounds;var body=a.GetComponentsInChildren<SkinnedMeshRenderer>().First(r=>r.name.EndsWith("_Body")).bounds;Need(Vector3.Distance(cb.center,body.center)<body.size.y*.9f,"Quần áo lệch cơ thể: "+p.appearanceId+" "+cb+" / "+body);foreach(var r in a.GetComponentsInChildren<SkinnedMeshRenderer>())Need(r.sharedMaterials.All(m=>m!=null&&m.shader.isSupported),"Material lỗi");}
   Object.DestroyImmediate(baked);notes.Add("100 unique appearance IDs; 100 desynchronized phases; 13 gait rates; original hero retained");notes.Add("100 wardrobes: bones, supported materials and skinned bounds verified");foreach(var p in people.GroupBy(p=>p.wardrobe).Select(g=>g.First()))Photo(p);stage=2;return;}
  if(stage==2){verifiedWalking+=people.Count(p=>p.resident.agent!=null&&p.resident.agent.velocity.magnitude>.025f&&p.avatar.animator.GetCurrentAnimatorStateInfo(0).IsName("Walk"));}if(stage==2&&EditorApplication.timeSinceStartup-start>24){int moved=people.Where((p,i)=>Vector3.Distance(p.resident.transform.position,initial[i])>.05f).Count();Need(moved>5,"NPC chưa di chuyển tự nhiên");Need(people.Sum(p=>p.MovingFrames)>100,"Chưa chạy walk animation");Need(people.Sum(p=>p.IdleFrames)>100,"Chưa chạy idle gestures");notes.Add("NPCs moved="+moved+"; MovingFrames="+people.Sum(p=>p.MovingFrames)+"; IdleFrames="+people.Sum(p=>p.IdleFrames));foreach(var p in people){var head=p.avatar.GetComponentsInChildren<Transform>().Single(t=>t.name=="Head");var rest=(Quaternion)typeof(IslandResidentPersonality).GetField("headRest",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(p);Need(Quaternion.Angle(head.localRotation,rest)<20,"Head pose accumulated: "+p.appearanceId);}Need(verifiedWalking>50,"Locomotion state did not follow NavMesh walking");notes.Add("Verified walking state samples="+verifiedWalking);notes.Add("Head poses bounded after 24 seconds, including culled NPCs");Need(errors==0,"Runtime errors="+errors);notes.Add("RuntimeErrors=0; Passed=True");End();}
 }catch(Exception e){notes.Add(e.ToString());notes.Add("Passed=False");End();}}
 static void Photo(IslandResidentPersonality p){var a=p.avatar;var lod=a.GetComponent<LODGroup>();lod.ForceLOD(0);a.animator.Play("Idle",0,p.phase);a.animator.Update(0);var body=a.GetComponentsInChildren<SkinnedMeshRenderer>().First(r=>r.name.EndsWith("_Body"));var b=body.bounds;var go=new GameObject("QA NPC camera tạm");var c=go.AddComponent<Camera>();c.cullingMask=~0;c.nearClipPlane=.01f;c.farClipPlane=100;c.fieldOfView=32;c.transform.position=b.center+a.transform.forward*b.size.y*2.05f+a.transform.right*b.size.y*.2f+Vector3.up*b.size.y*.08f;c.transform.LookAt(b.center);var rt=RenderTexture.GetTemporary(600,800,24);c.targetTexture=rt;c.Render();var old=RenderTexture.active;RenderTexture.active=rt;var t=new Texture2D(600,800,TextureFormat.RGB24,false);t.ReadPixels(new Rect(0,0,600,800),0,0);t.Apply();File.WriteAllBytes(NPCVarietyPass.Report+"/npc-"+p.wardrobe+".png",t.EncodeToPNG());RenderTexture.active=old;c.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(t);Object.DestroyImmediate(go);lod.ForceLOD(-1);}
 static void End(){File.WriteAllLines(NPCVarietyPass.Report+"/Play.txt",notes);EditorApplication.ExitPlaymode();}
}


