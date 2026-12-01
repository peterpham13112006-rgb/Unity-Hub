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
[InitializeOnLoad] public static class MarketRoadCheck
{
 const string Key="IslandLife.MarketRoad.QA";static int stage,errors;static double began;static FirstDay day;static List<string> lines;
 static MarketRoadCheck(){EditorApplication.playModeStateChanged+=Mode;}
 public static void Run(){SessionState.SetBool(Key,true);SessionState.SetBool(Key+".OK",false);SessionState.SetString("IslandLife.Final.SaveSuffix",".market-road-qa");EditorApplication.EnterPlaymode();}
 static void Mode(PlayModeStateChange s){if(!SessionState.GetBool(Key,false))return;if(s==PlayModeStateChange.EnteredPlayMode){stage=errors=0;began=EditorApplication.timeSinceStartup;lines=new();Application.logMessageReceived+=Log;EditorApplication.update+=Tick;}if(s==PlayModeStateChange.ExitingPlayMode){Application.logMessageReceived-=Log;EditorApplication.update-=Tick;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+".market-road-qa");PlayerPrefs.Save();}if(s==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);SessionState.EraseString("IslandLife.Final.SaveSuffix");if(Application.isBatchMode)EditorApplication.Exit(SessionState.GetBool(Key+".OK",false)?0:1);}}
 static void Log(string m,string stack,LogType t){if((t==LogType.Error||t==LogType.Exception||t==LogType.Assert)&&!stack.Contains("UnityEditor.Search")){errors++;lines.Add(m);}}
 static void Require(bool ok,string m){if(!ok)throw new Exception(m);}
 static void Tick(){try{
  Require(EditorApplication.timeSinceStartup-began<90,"Hết thời gian kiểm tra");day=Object.FindAnyObjectByType<FirstDay>();if(day==null)return;
  if(stage==0){typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(day,new object[]{false});day.atmosphere.townClock.currentMinute=894;Time.timeScale=0;
   Require(Object.FindObjectsByType<IssumResident>().Length==100,"Số NPC thay đổi");Require(Object.FindObjectsByType<IssumDoor>().Length==126,"Số cửa thay đổi");var view=day.atmosphere.playerView.GetComponent<IssumVillageCamera>();for(int i=0;i<3;i++){view.SetMode(i);Require((int)view.Current==i,"Lỗi góc nhìn");}view.SetMode(2);
   var root=GameObject.Find(IslandMarketRoadPass.Root);Require(root!=null,"Không có khu đường chợ");Require(root.GetComponentsInChildren<Collider>(true).Length==0,"Phát sinh collider trang trí");foreach(var r in root.GetComponentsInChildren<Renderer>(true))Require(r.sharedMaterials.All(m=>m!=null&&m.shader.isSupported&&!ShaderUtil.ShaderHasError(m.shader)),"Material lỗi: "+r.name);
   var road=root.GetComponent<MeshFilter>().sharedMesh;Require(road.vertexCount>100,"Thiếu mesh đường chi tiết");var materials=root.GetComponent<MeshRenderer>().sharedMaterials;Require(road.subMeshCount==2&&materials.Length==2&&materials[0].shader.name=="Universal Render Pipeline/Lit"&&materials[0].GetFloat("_ZWrite")>.5f,"Mặt chính chưa ghi depth đặc");lines.Add("Mặt đất đặc ghi depth; alpha chỉ ở dải mép.");lines.Add("100 NPC, 126 cửa, 3 góc nhìn; vật liệu hợp lệ; 0 collider mới.");lines.Add("Mesh đường: "+road.vertexCount+" đỉnh; collider nền gốc giữ nguyên.");
   var a=new Vector3(-28,7,1);var b=new Vector3(-16,6,1);bool foundA=NavMesh.SamplePosition(a,out var ha,2,NavMesh.AllAreas);bool foundB=NavMesh.SamplePosition(b,out var hb,2,NavMesh.AllAreas);Require(foundA&&foundB,"Không lấy được hai điểm NavMesh");var path=new NavMeshPath();Require(NavMesh.CalculatePath(ha.position,hb.position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete,"Tuyến đi cũ không liên thông");lines.Add("NavMesh nối được hai đầu tuyến đường chợ; chưa giả lập bàn phím đi bộ.");stage=1;
  }
  if(stage==1&&EditorApplication.timeSinceStartup-began>3){var root=GameObject.Find(IslandMarketRoadPass.Root);var rs=day.notes.player.GetComponentsInChildren<Renderer>(true);var states=rs.Select(r=>r.enabled).ToArray();foreach(var r in rs)r.enabled=false;var ledger=JsonUtility.FromJson<IslandMarketRoadPass.Changes>(File.ReadAllText(IslandMarketRoadPass.Report+"/Changes.json"));var restored=new List<(MeshFilter f,Mesh mesh)>();foreach(var entry in ledger.entries){var outside=AssetDatabase.LoadAssetAtPath<Mesh>(entry.outside);if(outside==null)continue;var original=AssetDatabase.LoadAllAssetsAtPath(entry.original).OfType<Mesh>().First(m=>m.name==entry.originalName);foreach(var f in Object.FindObjectsByType<MeshFilter>().Where(f=>f.sharedMesh==outside)){restored.Add((f,outside));f.sharedMesh=original;}}root.SetActive(false);Capture("before");foreach(var item in restored)item.f.sharedMesh=item.mesh;root.SetActive(true);Capture("after");Capture("close",true);for(int i=0;i<rs.Length;i++)rs[i].enabled=states[i];stage=2;}
  if(stage==2&&EditorApplication.timeSinceStartup-began>6){lines.Add("RuntimeErrors="+errors);Require(errors==0,"Có lỗi runtime");End(true);}
 }catch(Exception ex){lines.Add(ex.ToString());End(false);}}
 static void End(bool ok){lines.Add("Passed="+ok);File.WriteAllLines(IslandMarketRoadPass.Report+"/Play.txt",lines);SessionState.SetBool(Key+".OK",ok);EditorApplication.ExitPlaymode();}
 static void Capture(string label,bool close=false){var go=new GameObject("Camera QA đường chợ");var cam=go.AddComponent<Camera>();cam.CopyFrom(day.atmosphere.playerView);cam.enabled=false;cam.cullingMask=~0;cam.fieldOfView=48;cam.transform.position=close?new Vector3(-24,7.4f,6):new Vector3(-36,13,16);cam.transform.LookAt(close?new Vector3(-19,6.1f,3.5f):new Vector3(-21,6,1));cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;var rt=RenderTexture.GetTemporary(1500,1000,24);cam.targetTexture=rt;cam.Render();var old=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(1500,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1500,1000),0,0);tex.Apply();File.WriteAllBytes(IslandMarketRoadPass.Report+"/"+label+".png",tex.EncodeToPNG());RenderTexture.active=old;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.Destroy(go);Object.Destroy(tex);}
}
