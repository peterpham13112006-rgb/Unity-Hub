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
public static class EastShorePlayCheck
{
 const string Key="IslandLife.EastShore.QA";
 static double began;static int stage,errors;static FirstDay day;static List<string> lines=new();
 static EastShorePlayCheck(){EditorApplication.playModeStateChanged+=Mode;}
 public static void Run(){SessionState.SetBool(Key,true);SessionState.SetBool(Key+".OK",false);SessionState.SetString("IslandLife.Final.SaveSuffix",".east-shore-qa");EditorApplication.EnterPlaymode();}
 static void Mode(PlayModeStateChange state){if(!SessionState.GetBool(Key,false))return;
  if(state==PlayModeStateChange.EnteredPlayMode){stage=errors=0;lines=new();began=EditorApplication.timeSinceStartup;EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}
  if(state==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Application.logMessageReceived-=Log;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+".east-shore-qa");PlayerPrefs.Save();}
  if(state==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);SessionState.EraseString("IslandLife.Final.SaveSuffix");if(Application.isBatchMode)EditorApplication.Exit(SessionState.GetBool(Key+".OK",false)?0:1);}
 }
 static void Log(string message,string stack,LogType type){if((type==LogType.Error||type==LogType.Exception||type==LogType.Assert)&&!stack.Contains("UnityEditor.Search")){errors++;lines.Add(message);}}
 static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
 static Vector3 At(float x,float z){var hits=Physics.RaycastAll(new Vector3(x,25,z),Vector3.down,30,~0,QueryTriggerInteraction.Ignore).Where(h=>h.collider is MeshCollider m&&m.sharedMesh!=null&&(m.sharedMesh.name.StartsWith("Coastline ")||m.sharedMesh.name.StartsWith("mff_island_")||m.name=="Issum • Đảo chính")).OrderByDescending(h=>h.point.y).ToArray();if(hits.Length==0)throw new Exception("Thiếu mặt đất tại "+x+","+z);return hits[0].point;}
 static void Warp(Vector3 feet){var cc=day.notes.player.GetComponent<CharacterController>();cc.enabled=false;cc.transform.position=feet-Vector3.up*(cc.center.y-cc.height*.5f)+Vector3.up*.01f;cc.enabled=true;Physics.SyncTransforms();}
 static void Walk(bool reverse){
  float first=reverse?76:54,last=reverse?54:76;Warp(At(first,-9+Mathf.Sin((first-55)*.22f)*1.1f));var cc=day.notes.player.GetComponent<CharacterController>();var controller=cc.GetComponent<PlayerController>();bool wasEnabled=controller.enabled;controller.enabled=false;float maxStep=0;
  for(int i=0;i<1900;i++){
   var current=cc.transform.position;float x=Mathf.MoveTowards(current.x,last,.10f);float z=-9+Mathf.Sin((x-55)*.22f)*1.1f;var delta=new Vector3(x-current.x,0,z-current.z);
   if(Mathf.Abs(current.x-last)<.08f){var ground=At(current.x,current.z);Require(Mathf.Abs(current.y+cc.center.y-cc.height*.5f-ground.y)<.15f,"Lệch khỏi nền khi đi bờ Đông");controller.enabled=wasEnabled;lines.Add((reverse?"Đi về":"Đi ra")+": qua chỗ nối và hết đoạn; maxVerticalStep="+maxStep.ToString("F4"));Require(maxStep<.16f,"Bậc nhảy cao ở chỗ nối");return;}
   cc.Move(Vector3.ClampMagnitude(delta,.025f)+Vector3.down*.035f);maxStep=Mathf.Max(maxStep,Mathf.Abs(cc.transform.position.y-current.y));
  }
  controller.enabled=wasEnabled;throw new Exception("Kẹt trên đường nối tại "+cc.transform.position);
 }
 static void Tick(){try{
  Require(EditorApplication.timeSinceStartup-began<90,"Hết thời gian kiểm tra");day=Object.FindAnyObjectByType<FirstDay>();if(day==null)return;
  if(stage==0){typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(day,new object[]{false});day.atmosphere.townClock.currentMinute=894;Time.timeScale=0;
   var camera=day.atmosphere.playerView.GetComponent<IssumVillageCamera>();Require(camera!=null,"Thiếu camera ba chế độ");for(int i=0;i<3;i++){camera.SetMode(i);Require((int)camera.Current==i,"Lỗi đổi góc nhìn");}camera.SetMode(2);
   Require(Object.FindObjectsByType<IssumResident>().Length==100,"Số NPC đổi");Require(Object.FindObjectsByType<IssumDoor>().Length==126,"Số cửa đổi");
   var root=GameObject.Find(IslandEastShoreExpansion.RootName);Require(root!=null,"Không có đất nối thêm");var floor=root.GetComponentsInChildren<MeshCollider>().Single(c=>c.sharedMesh.name=="Coastline East Meadow");
   var tracked=(MeshCollider[])typeof(CoastalSeafaring).GetField("ground",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(CoastalSeafaring.Active);Require(tracked.Contains(floor),"Hệ bơi/thuyền chưa nhận đất mới");
   foreach(var renderer in root.GetComponentsInChildren<Renderer>().Where(r=>r.enabled))Require(renderer.sharedMaterials.All(m=>m!=null&&m.shader.isSupported&&!ShaderUtil.ShaderHasError(m.shader)),"Material không hợp lệ "+renderer.name);
   var pixel=day.minimap.PositionFor(new Vector3(70,0,-9));var color=day.minimap.island.GetPixelBilinear(pixel.x,1-pixel.y);Require(color.g>color.b,"Minimap chưa có đất mới hoặc sai trục");
   lines.Add("100 NPC, 126 cửa; ba góc nhìn hợp lệ; vật liệu hợp lệ; bơi/thuyền nhận collider mới; minimap khớp phần đất mới.");Walk(false);Walk(true);Warp(At(70,-9+Mathf.Sin(15*.22f)*1.1f));stage=1;
  }
  if(stage==1&&EditorApplication.timeSinceStartup-began>3){
   var root=GameObject.Find(IslandEastShoreExpansion.RootName);var renderers=day.notes.player.GetComponentsInChildren<Renderer>(true);var states=renderers.Select(r=>r.enabled).ToArray();foreach(var r in renderers)r.enabled=false;
   root.SetActive(false);Capture("east-before",new Vector3(101,25,13),new Vector3(64,5.7f,-9));root.SetActive(true);Capture("east-after",new Vector3(101,25,13),new Vector3(64,5.7f,-9));for(int i=0;i<renderers.Length;i++)renderers[i].enabled=states[i];
   Capture("east-walk",new Vector3(82,8.6f,-5.5f),new Vector3(66,5.9f,-10));stage=2;
  }
  if(stage==2&&EditorApplication.timeSinceStartup-began>6){lines.Add("RuntimeErrors="+errors);Require(errors==0,"Có lỗi runtime");lines.Add("Passed=True");End(true);}
 }catch(Exception ex){lines.Add(ex.ToString());lines.Add("Passed=False");End(false);}}
 static void End(bool ok){File.WriteAllLines(IslandEastShoreExpansion.Report+"/EastPlay.txt",lines);SessionState.SetBool(Key+".OK",ok);EditorApplication.ExitPlaymode();}
 static void Capture(string name,Vector3 eye,Vector3 target){
  var go=new GameObject("Camera QA bờ Đông");var cam=go.AddComponent<Camera>();cam.CopyFrom(day.atmosphere.playerView);cam.enabled=false;cam.cullingMask=~0;cam.fieldOfView=52;cam.transform.position=eye;cam.transform.LookAt(target);cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;
  var rt=RenderTexture.GetTemporary(1500,1000,24);cam.targetTexture=rt;cam.Render();var previous=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(1500,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1500,1000),0,0);tex.Apply();File.WriteAllBytes(IslandEastShoreExpansion.Report+"/"+name+".png",tex.EncodeToPNG());RenderTexture.active=previous;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.Destroy(go);Object.Destroy(tex);
 }
}
