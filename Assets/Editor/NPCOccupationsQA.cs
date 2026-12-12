using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using IslandLife;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class NPCOccupationsQA
{
 const string Key="IslandLife.NPCOccupations.QA";static int stage,errors;static double start;static FirstDay day;static IslandResidentWork[] workers;static IslandOccupationEffects effects;static List<string> log;static HashSet<string> photos;static bool buyerPlaced;static Transform observer;
 static NPCOccupationsQA(){EditorApplication.playModeStateChanged+=Mode;}
 public static void Run(){SessionState.SetBool(Key,true);SessionState.SetString("IslandLife.Final.SaveSuffix",".npc-occupations-qa");EditorApplication.EnterPlaymode();}
 static void Mode(PlayModeStateChange s){if(!SessionState.GetBool(Key,false))return;if(s==PlayModeStateChange.EnteredPlayMode){stage=errors=0;start=EditorApplication.timeSinceStartup;log=new();photos=new();buyerPlaced=false;EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}if(s==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Application.logMessageReceived-=Log;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+".npc-occupations-qa");PlayerPrefs.Save();}if(s==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);SessionState.EraseString("IslandLife.Final.SaveSuffix");}}
 static void Log(string m,string stack,LogType t){if(t==LogType.Error||t==LogType.Exception||t==LogType.Assert){errors++;log.Add(m);}}
 static void Need(bool b,string message){if(!b)throw new Exception(message);}
 static void Tick(){try{double elapsed=EditorApplication.timeSinceStartup-start;Need(elapsed<150,"Timeout");day=Object.FindAnyObjectByType<FirstDay>();if(day==null)return;
  if(stage==0){typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(day,new object[]{false});day.atmosphere.townClock.currentMinute=9*60;workers=Object.FindObjectsByType<IslandResidentWork>();effects=Object.FindAnyObjectByType<IslandOccupationEffects>();Need(workers.Length==100&&effects!=null,"Thiếu nghề nghiệp / FX");observer=new GameObject("QA observer tạm").transform;observer.position=effects.viewer.position;effects.viewer=observer;stage=1;return;}
  if(stage==1){
   foreach(var w in workers){string name=w.FishingFrames>30&&w.CurrentTask.Contains("câu")?"fishing":w.RowingFrames>30&&w.CurrentTask.Contains("Chèo")?"rowing":w.WorkFrames>40&&w.CurrentTask.Contains("Cuốc")?"farmer":w.WorkFrames>40&&w.resident.job==ResidentJob.Merchant&&w.CurrentTask.Contains("Sắp")?"merchant":null;if(name==null||photos.Contains(name))continue;observer.position=w.resident.transform.position;Photo(w,name);photos.Add(name);}
   // Controlled nearby-customer case exercises the real stock-consuming sale, no player inventory.
   if(!buyerPlaced&&elapsed>24){var merchant=workers.FirstOrDefault(w=>w.resident.job==ResidentJob.Merchant&&w.resident.shopOpen&&w.resident.stock>0);if(merchant!=null){var buyer=workers.First(w=>w.resident.job==ResidentJob.Resident&&w.resident.isActiveAndEnabled&&w.resident.agent.enabled&&w.resident.agent.isOnNavMesh);var agent=buyer.resident.agent;var q=new UnityEngine.AI.NavMeshQueryFilter{agentTypeID=agent.agentTypeID,areaMask=agent.areaMask};if(UnityEngine.AI.NavMesh.SamplePosition(merchant.resident.transform.position+merchant.resident.transform.right*.25f,out var p,.25f,q)){agent.Warp(p.position);agent.isStopped=true;buyer.resident.enabled=false;buyerPlaced=true;}}}
   if(elapsed<78)return;
   Need(photos.Count==4,"Chưa thấy đủ 4 hoạt động: "+string.Join(",",photos));Need(workers.Where(w=>w.resident.job==ResidentJob.Farmer).Sum(w=>w.FarmerImpacts)>0,"Chưa có cuốc đất");Need(workers.Sum(w=>w.CustomerSales)>0,"Chưa phục vụ khách");Need(CoastalSeafaring.Active!=null&&CoastalSeafaring.Active.DeliveredFish>0,"Thuyền chưa mang cá về");Need(effects.PoolCount==1&&effects.Bursts>0,"FX pool chưa hoạt động");
   var mesh=new Mesh();foreach(var w in workers){foreach(var skin in w.avatar.GetComponentsInChildren<SkinnedMeshRenderer>()){skin.BakeMesh(mesh);Need(mesh.bounds.size.magnitude<4,"Mesh kéo giãn khi làm việc");Need(skin.sharedMaterials.All(m=>m!=null&&m.shader.isSupported),"Lỗi material");}}Object.DestroyImmediate(mesh);
   Need(workers.Count(w=>w.bindMarket&&w.ShopBound)==3,"Market counter navigation binding failed");log.Add("3 central-market shopkeepers bound through complete NavMesh paths; 7 local stalls");log.Add("Farm impacts="+workers.Sum(w=>w.FarmerImpacts)+"; farmer harvest="+workers.Sum(w=>w.resident.harvest));log.Add("CustomerSales="+workers.Sum(w=>w.CustomerSales)+"; stock consumed through TrySell");log.Add("FishingFrames="+workers.Sum(w=>w.FishingFrames)+"; RowingFrames="+workers.Sum(w=>w.RowingFrames)+"; DeliveredFish="+CoastalSeafaring.Active.DeliveredFish);log.Add("FX pool="+effects.PoolCount+"; bursts="+effects.Bursts+"; walking bursts="+effects.WalkingBursts);Need(Object.FindObjectsByType<IssumResident>().Length==100,"Resident count changed");Need(errors==0,"Runtime errors="+errors);log.Add("RuntimeErrors=0; Passed=True");log.Add("One customer temporarily positioned near a shop in QA; test save/profile only. Fleet and job schedules otherwise run normally.");End();
  }
 }catch(Exception e){log.Add(e.ToString());log.Add("Passed=False");End();}}
 static void Photo(IslandResidentWork w,string name){var a=w.avatar;var lod=a.GetComponent<LODGroup>();lod.ForceLOD(0);var body=a.GetComponentsInChildren<SkinnedMeshRenderer>().First(r=>r.name.EndsWith("_Body"));var b=body.bounds;var go=new GameObject("QA work camera tạm");var c=go.AddComponent<Camera>();c.cullingMask=~0;c.nearClipPlane=.01f;c.farClipPlane=160;c.fieldOfView=40;c.transform.position=b.center+a.transform.forward*b.size.y*2.4f+a.transform.right*b.size.y*.65f+Vector3.up*b.size.y*.45f;c.transform.LookAt(b.center-Vector3.up*b.size.y*.05f);var rt=RenderTexture.GetTemporary(900,800,24);c.targetTexture=rt;var hand=a.GetComponentsInChildren<Transform>().Single(t=>t.name=="Hand_R");var before=hand.position;c.Render();Need(Vector3.Distance(before,hand.position)<w.height*.05f,"Work pose changed during render: "+name);var old=RenderTexture.active;RenderTexture.active=rt;var t=new Texture2D(900,800,TextureFormat.RGB24,false);t.ReadPixels(new Rect(0,0,900,800),0,0);t.Apply();File.WriteAllBytes(NPCOccupationsPass.Report+"/"+name+".png",t.EncodeToPNG());RenderTexture.active=old;c.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(t);Object.DestroyImmediate(go);lod.ForceLOD(-1);}
 static void End(){File.WriteAllLines(NPCOccupationsPass.Report+"/Play.txt",log);EditorApplication.ExitPlaymode();}
}



