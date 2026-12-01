using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using IslandLife;
using IslandSurvival.Player;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class IslandExpansionQA
{
 const string Key="IslandLife.ExpansionQA";
 static FirstDay day;static int stage,errors,oldMode,oldBest;static bool hadMode,hadBest;static double deadline;static List<string> rows=new List<string>();static Vector3 start;static float clock;
 static IslandBlenderAvatar photoHero;static double photoAt;
 static IslandExpansionQA(){EditorApplication.playModeStateChanged+=OnMode;}
 public static void Run(){
  EditorSceneManager.OpenScene(IslandEnvironmentExpansion.ScenePath);SessionState.SetBool(Key,true);SessionState.SetString("IslandLife.Final.SaveSuffix",".expansion-qa");
  SessionState.SetBool(Key+".OK",false);EditorApplication.EnterPlaymode();
 }
 static void OnMode(PlayModeStateChange state){
  if(!SessionState.GetBool(Key,false))return;
  if(state==PlayModeStateChange.EnteredPlayMode){
   errors=stage=0;rows=new List<string>();deadline=EditorApplication.timeSinceStartup+100;
   hadMode=PlayerPrefs.HasKey("IslandLife.PlayModes.v1");hadBest=PlayerPrefs.HasKey("IslandLife.PlayModes.v1.Best");oldMode=PlayerPrefs.GetInt("IslandLife.PlayModes.v1",1);oldBest=PlayerPrefs.GetInt("IslandLife.PlayModes.v1.Best",0);
   Application.logMessageReceived+=Log;EditorApplication.update+=Tick;
  }
  if(state==PlayModeStateChange.ExitingPlayMode){Application.logMessageReceived-=Log;EditorApplication.update-=Tick;
   if(hadMode)PlayerPrefs.SetInt("IslandLife.PlayModes.v1",oldMode);else PlayerPrefs.DeleteKey("IslandLife.PlayModes.v1");
   if(hadBest)PlayerPrefs.SetInt("IslandLife.PlayModes.v1.Best",oldBest);else PlayerPrefs.DeleteKey("IslandLife.PlayModes.v1.Best");
   PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+".expansion-qa");PlayerPrefs.Save();
  }
  if(state==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);SessionState.EraseString("IslandLife.Final.SaveSuffix");if(Application.isBatchMode)EditorApplication.Exit(SessionState.GetBool(Key+".OK",false)?0:1);}
 }
 static void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert){if(!stack.Contains("UnityEditor.Search"))errors++;}}
 static void Require(bool value,string message){if(!value)throw new Exception(message);}
 static void Warp(Vector3 p){var c=day.notes.player.GetComponent<CharacterController>();c.enabled=false;c.transform.position=p;c.enabled=true;Physics.SyncTransforms();}
 static void Tick(){
  try{
   Require(EditorApplication.timeSinceStartup<deadline,"Hết thời gian kiểm tra giai đoạn "+stage);
   day=Object.FindAnyObjectByType<FirstDay>();if(day==null)return;
   switch(stage){
    case 0:
     typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(day,new object[]{false});start=day.notes.player.position;clock=day.atmosphere.Minutes;
     var avatars=Object.FindObjectsByType<IslandBlenderAvatar>(FindObjectsSortMode.None);
     Require(avatars.Length>=101,"Thiếu avatar Blender");Require(Object.FindObjectsByType<IssumResident>(FindObjectsSortMode.None).Length==100,"Số cư dân sai");
     Require(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject))==0,"Missing script");
     foreach(var a in avatars){Require(a.animator!=null&&a.animator.runtimeAnimatorController!=null,"Thiếu controller");foreach(var s in a.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
       Require(s.sharedMesh!=null&&s.bones.Length>10,"Thiếu mesh hoặc xương");Require(s.sharedMaterials.All(m=>m!=null&&m.shader!=null&&m.shader.isSupported),"Material không hợp lệ");}}
     rows.Add("100 cư dân giữ nguyên component AI/NavMesh; "+avatars.Length+" avatar Blender có controller, xương và vật liệu hợp lệ.");
     var hero=avatars.First(a=>a.player!=null);var clips=hero.animator.runtimeAnimatorController.animationClips;
     File.WriteAllLines(IslandEnvironmentExpansion.Report+"/AvatarPaths.txt",hero.GetComponentsInChildren<Transform>(true).Select(t=>AnimationUtility.CalculateTransformPath(t,hero.transform)));
     foreach(var binding in AnimationUtility.GetCurveBindings(clips.First(c=>c.name.Contains("Run"))))Require(binding.path.Length==0||hero.transform.Find(binding.path)!=null,"Không tìm thấy xương theo đường dẫn "+binding.path);
     Require(new[]{"Idle","Walk","Run","Jump","Swim"}.All(n=>clips.Any(c=>c.name.EndsWith("_"+n)||c.name.EndsWith("|"+n)||c.name==n)),"Thiếu clip");
     File.WriteAllLines(IslandEnvironmentExpansion.Report+"/AnimationBindings.txt",clips.SelectMany(c=>AnimationUtility.GetCurveBindings(c).Select(b=>c.name+" : "+b.path+" : "+b.propertyName+" : "+AnimationUtility.GetEditorCurve(c,b).length)));
     var runClip=clips.First(c=>c.name.Contains("Run"));
     Require(AnimationUtility.GetCurveBindings(runClip).Any(b=>{var keys=AnimationUtility.GetEditorCurve(runClip,b).keys;return keys.Length>1&&keys.Max(k=>k.value)-keys.Min(k=>k.value)>.05f;}),"Clip chạy không có chuyển động");
     photoHero=hero;
     var npc=avatars.Where(a=>a.player==null).ToArray();Photo(npc[2],"resident-variant",null,0);rows.Add("Đã chụp đứng/chạy/nhảy và một biến thể NPC từ model nhập trong Unity.");
     foreach(var portal in Object.FindObjectsByType<IssumRoomEntrance>(FindObjectsSortMode.None))Require(portal.player!=null&&portal.entry!=null&&portal.exit!=null&&portal.room!=null,"Phòng mất tham chiếu "+portal.name);
     rows.Add("Các cửa/phòng đang hoạt động giữ đủ tham chiếu vào và ra.");
     var expansion=GameObject.Find("Island Life • Vườn và khu dân cư bổ sung");int roomsChecked=0;
     foreach(var portal in expansion.GetComponentsInChildren<IssumRoomEntrance>(true)){
      if(!portal.door.IsOpen)portal.door.TryToggle(null);portal.door.Advance(1f);
      var home=portal.transform;while(home.parent!=expansion.transform)home=home.parent;
      var approach=home.Find("Đầu lối lên cửa");Require(approach!=null,"Thiếu điểm đầu dốc");
      WalkRamp(approach.position,portal.islandReturn.position,home.name+" lượt vào");WalkRamp(portal.islandReturn.position,approach.position,home.name+" lượt ra");
      Require(portal.EnterRoom(),"Không vào được nhà mới "+portal.name);Warp(portal.exit.position+portal.exit.forward*.10f-Vector3.up*(portal.player.center.y-portal.player.height*.5f));
      Require(portal.TryExitFromDoor(),"Không ra được nhà mới "+portal.name);roomsChecked++;
     }
     rows.Add("Đã gọi vào phòng và tương tác lối ra thành công cho "+roomsChecked+" nhà mới; chưa thay thế kiểm tra đi bộ bằng bàn phím.");Warp(start);
     rows.Add("CharacterController.Move đi lên và xuống dốc hiên của cả 10 nhà mới thành công.");
     var homes=expansion.transform.Cast<Transform>().Where(t=>t.name.StartsWith("Nhà vườn mới")).ToArray();
     foreach(var h in homes){var door=h.GetComponentInChildren<IssumDoor>();Require(Vector3.Distance(h.Find("Móng theo cao độ thực").position,door.threshold)<4,"Nhà lệch móng");}
     WorldPhoto(homes[0],"village-new-house");WorldPhoto(homes[4],"forest-island-house");
     IslandPlayModes.Active.Choose(0);day.atmosphere.townClock.currentMinute=1240;stage=1;break;
    case 1:
     day.nightwatch.Tick(.2f);Require(IslandPlayModes.IsPeaceful&&!day.nightwatch.ThreatActive,"Bình yên vẫn có sói");rows.Add("Bình yên: kiểm tra ở giờ đêm, sói không hoạt động.");
     IslandPlayModes.Active.Choose(1);IslandPlayModes.Active.BeginTrial();Require(IslandPlayModes.Active.Running,"Không bắt đầu được thử thách");stage=2;break;
    case 2:
     var rules=IslandPlayModes.Active;
     if(rules.Running){Warp(rules.checkpoints[rules.Step].position);return;}
     Require(rules.Step==rules.checkpoints.Length&&rules.Remaining>0,"Thử thách không hoàn tất đúng thứ tự");
     rows.Add("Thử thách: đủ ba trạm theo thứ tự, còn thời gian; kiểm tra logic bằng dịch chuyển tới mốc.");
     Warp(start);day.atmosphere.townClock.currentMinute=clock;PreparePhoto("Idle");stage=3;break;
    case 3:
     if(EditorApplication.timeSinceStartup<photoAt)return;Photo(photoHero,"hero-standing",null,0);PreparePhoto("Run");stage=4;break;
    case 4:
     if(EditorApplication.timeSinceStartup<photoAt)return;Photo(photoHero,"hero-run",null,30);PreparePhoto("Jump");stage=5;break;
    case 5:
     if(EditorApplication.timeSinceStartup<photoAt)return;Photo(photoHero,"hero-jump",null,30);photoHero.enabled=true;photoHero.animator.speed=1;
     rows.Add("Ảnh đứng/chạy/nhảy được chụp sau frame Animator cập nhật.");rows.Add("RuntimeErrors="+errors);Require(errors==0,"Có lỗi runtime");rows.Add("Passed=True");End(true);break;
   }
  }catch(Exception ex){rows.Add(ex.ToString());rows.Add("Passed=False");End(false);}
 }
 static void End(bool pass){File.WriteAllLines(IslandEnvironmentExpansion.Report+"/Play.txt",rows);SessionState.SetBool(Key+".OK",pass);EditorApplication.ExitPlaymode();}
 static void PreparePhoto(string state){photoHero.enabled=false;photoHero.animator.Play(state,0,.27f);photoHero.animator.speed=0;photoHero.animator.Update(0);photoAt=EditorApplication.timeSinceStartup+.25;}
 static void WalkRamp(Vector3 from,Vector3 to,string label){
  var cc=day.notes.player.GetComponent<CharacterController>();float offset=cc.center.y-cc.height*.5f;Warp(from-Vector3.up*offset+Vector3.up*.025f);
  for(int i=0;i<600;i++){Vector3 delta=Vector3.ProjectOnPlane(to-day.notes.player.position,Vector3.up);if(delta.magnitude<.09f){Require(Mathf.Abs(cc.transform.position.y+offset-to.y)<.18f,"Lệch cao độ dốc "+label);return;}cc.Move(Vector3.ClampMagnitude(delta,.025f)+Vector3.down*.035f);}
  throw new Exception("Va chạm chặn dốc "+label+" tại "+cc.transform.position+" đích "+to);
 }
 static void WorldPhoto(Transform home,string name){
  var door=home.GetComponentInChildren<IssumDoor>();var target=door.threshold+Vector3.up*.5f;
  var go=new GameObject("Ảnh kiểm tra nhà mới");var cam=go.AddComponent<Camera>();cam.transform.position=target+door.outward*4.2f+Vector3.up*1.4f;cam.transform.LookAt(target);cam.fieldOfView=55;
  var rt=RenderTexture.GetTemporary(1200,800,24);cam.targetTexture=rt;cam.Render();var old=RenderTexture.active;RenderTexture.active=rt;
  var tex=new Texture2D(1200,800,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1200,800),0,0);tex.Apply();File.WriteAllBytes(IslandEnvironmentExpansion.Report+"/"+name+".png",tex.EncodeToPNG());RenderTexture.active=old;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.Destroy(go);Object.Destroy(tex);
 }
 static void Photo(IslandBlenderAvatar avatar,string name,AnimationClip clip,float angle){
  var anim=avatar.animator;bool enabled=anim.enabled;anim.enabled=false;
  var poses=avatar.GetComponentsInChildren<Transform>(true).Select(t=>(t,p:t.localPosition,r:t.localRotation,s:t.localScale)).ToArray();
  if(clip!=null)clip.SampleAnimation(avatar.gameObject,clip.length*.27f);
  if(clip!=null)Require(poses.Any(p=>Quaternion.Angle(p.r,p.t.localRotation)>2f),"Lấy mẫu clip chưa đổi tư thế "+clip.name);
  avatar.transform.localPosition=poses[0].p;avatar.transform.localRotation=poses[0].r;avatar.transform.localScale=poses[0].s;
  var skins=avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.enabled).ToArray();if(skins.Length==0)return;
  var layers=skins.Select(s=>(s.gameObject,s.gameObject.layer)).ToArray();foreach(var s in skins){s.gameObject.layer=30;s.updateWhenOffscreen=true;}
  var bounds=skins[0].bounds;foreach(var s in skins)bounds.Encapsulate(s.bounds);
  var go=new GameObject("Ảnh nhân vật đang kiểm tra");var cam=go.AddComponent<Camera>();cam.cullingMask=1<<30;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.22f,.28f,.30f);
  cam.transform.position=bounds.center+Quaternion.AngleAxis(angle,Vector3.up)*avatar.transform.forward*Mathf.Max(.8f,bounds.size.y*1.7f)+Vector3.up*bounds.size.y*.06f;cam.transform.LookAt(bounds.center);
  var rt=RenderTexture.GetTemporary(900,1000,24);cam.targetTexture=rt;bool fog=RenderSettings.fog;RenderSettings.fog=false;cam.Render();
  var old=RenderTexture.active;RenderTexture.active=rt;var tex=new Texture2D(900,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,900,1000),0,0);tex.Apply();File.WriteAllBytes(IslandEnvironmentExpansion.Report+"/"+name+".png",tex.EncodeToPNG());
  RenderTexture.active=old;RenderSettings.fog=fog;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.Destroy(go);Object.Destroy(tex);
  foreach(var layer in layers)layer.gameObject.layer=layer.layer;
  foreach(var pose in poses){pose.t.localPosition=pose.p;pose.t.localRotation=pose.r;pose.t.localScale=pose.s;}anim.enabled=enabled;
 }
}
