using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;
using IslandLife;
using IslandSurvival.Player;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

// Dùng profile kiểm thử riêng, không ghi tiến trình chơi thật.
[InitializeOnLoad] public static class SouthwestGroundCheck
{
 const string Key="IslandLife.Southwest.QA";static int stage,errors;static double began;static FirstDay day;static List<string> lines;
 static SouthwestGroundCheck(){EditorApplication.playModeStateChanged+=Mode;}
 public static void Run(){SessionState.SetBool(Key,true);SessionState.SetBool(Key+".OK",false);SessionState.SetString("IslandLife.Final.SaveSuffix",".southwest-ground-qa");EditorApplication.EnterPlaymode();}
 static void Mode(PlayModeStateChange s){if(!SessionState.GetBool(Key,false))return;if(s==PlayModeStateChange.EnteredPlayMode){stage=errors=0;began=EditorApplication.timeSinceStartup;lines=new();Application.logMessageReceived+=Log;EditorApplication.update+=Tick;}if(s==PlayModeStateChange.ExitingPlayMode){Application.logMessageReceived-=Log;EditorApplication.update-=Tick;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+".southwest-ground-qa");PlayerPrefs.Save();}if(s==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);SessionState.EraseString("IslandLife.Final.SaveSuffix");if(Application.isBatchMode)EditorApplication.Exit(SessionState.GetBool(Key+".OK",false)?0:1);}}
 static void Log(string m,string stack,LogType t){if((t==LogType.Error||t==LogType.Exception||t==LogType.Assert)&&!stack.Contains("UnityEditor.Search")){errors++;lines.Add(m);}}
 static void Require(bool ok,string m){if(!ok)throw new Exception(m);}
 static void Tick(){try{
  Require(EditorApplication.timeSinceStartup-began<90,"Hết thời gian kiểm tra");day=Object.FindAnyObjectByType<FirstDay>();if(day==null)return;
  if(stage==0){typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(day,new object[]{false});day.atmosphere.townClock.currentMinute=894;Time.timeScale=0;
   Require(Object.FindObjectsByType<IssumResident>().Length==100,"Số NPC thay đổi");Require(Object.FindObjectsByType<IssumDoor>().Length==126,"Số cửa thay đổi");var view=day.atmosphere.playerView.GetComponent<IssumVillageCamera>();for(int i=0;i<3;i++){view.SetMode(i);Require((int)view.Current==i,"Lỗi góc nhìn");}view.SetMode(2);
   var root=GameObject.Find(IslandSouthwestGround.Root);Require(root!=null,"Không có khu Tây Nam");Require(root.GetComponentsInChildren<Collider>(true).Length==0,"Phát sinh collider trang trí");foreach(var r in root.GetComponentsInChildren<Renderer>(true))Require(r.sharedMaterials.All(m=>m!=null&&m.shader.isSupported&&!ShaderUtil.ShaderHasError(m.shader)),"Material lỗi: "+r.name);
   var mesh=root.GetComponentInChildren<MeshFilter>().sharedMesh;int measured=0;float maxOffset=0;foreach(var v in mesh.vertices.Where((v,i)=>i%7==0)){if(IslandSouthwestGround.Ground(v,out var p)){maxOffset=Mathf.Max(maxOffset,Mathf.Abs(v.y-p.y));measured++;}}Require(measured>100&&maxOffset<.03f,"Lớp nền lệch mặt đất: "+maxOffset);lines.Add("100 NPC, 126 cửa, 3 góc nhìn; vật liệu hợp lệ; 0 collider mới.");lines.Add("Đo nền: "+measured+" điểm; độ lệch cao nhất="+maxOffset.ToString("F4")+" m.");
   var a=new Vector3(-24,6,-24.8f);var b=new Vector3(-29,6,-23);bool foundA=NavMesh.SamplePosition(a,out var ha,2,NavMesh.AllAreas);bool foundB=NavMesh.SamplePosition(b,out var hb,2,NavMesh.AllAreas);Require(foundA&&foundB,"Không lấy được hai điểm NavMesh");var path=new NavMeshPath();Require(NavMesh.CalculatePath(ha.position,hb.position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete,"Tuyến đi cũ không liên thông");lines.Add("NavMesh nối được hai đầu tuyến Tây Nam; chưa giả lập bàn phím đi bộ.");stage=1;
  }
  if(stage==1&&EditorApplication.timeSinceStartup-began>3){var root=GameObject.Find(IslandSouthwestGround.Root);var rs=day.notes.player.GetComponentsInChildren<Renderer>(true);var states=rs.Select(r=>r.enabled).ToArray();foreach(var r in rs)r.enabled=false;root.SetActive(false);Capture("before");root.SetActive(true);Capture("after");for(int i=0;i<rs.Length;i++)rs[i].enabled=states[i];stage=2;}
  if(stage==2&&EditorApplication.timeSinceStartup-began>6){lines.Add("RuntimeErrors="+errors);Require(errors==0,"Có lỗi runtime");End(true);}
 }catch(Exception ex){lines.Add(ex.ToString());End(false);}}
 static void End(bool ok){lines.Add("Passed="+ok);File.WriteAllLines(IslandSouthwestGround.Report+"/Play.txt",lines);SessionState.SetBool(Key+".OK",ok);EditorApplication.ExitPlaymode();}
 static void Capture(string label){var go=new GameObject("Camera QA Tây Nam");var cam=go.AddComponent<Camera>();cam.CopyFrom(day.atmosphere.playerView);cam.enabled=false;cam.cullingMask=~0;cam.fieldOfView=48;cam.transform.position=new Vector3(-38,12,-34);cam.transform.LookAt(new Vector3(-29,6,-23));cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;var rt=RenderTexture.GetTemporary(1500,1000,24);cam.targetTexture=rt;cam.Render();var old=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(1500,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1500,1000),0,0);tex.Apply();File.WriteAllBytes(IslandSouthwestGround.Report+"/"+label+".png",tex.EncodeToPNG());RenderTexture.active=old;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.Destroy(go);Object.Destroy(tex);}
}
