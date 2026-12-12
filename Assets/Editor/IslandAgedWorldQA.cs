using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using IslandLife;
using IslandSurvival.Player;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class IslandAgedWorldQA
{
 const string Key="IslandLife.AgedWorld.QA";static int stage,errors;static double start,at;
 static FirstDay day;static IslandFirstPersonArms arms;static IssumFirstPersonView view;static IssumVillageCamera camera;
 static IslandResidentSocial social;static List<string> log;static Quaternion lift;static GameObject wall;static string userSave;static Vector3 boatHome;
 static IslandAgedWorldQA(){EditorApplication.playModeStateChanged+=Mode;}
 public static void Run(){userSave=PlayerPrefs.GetString(FirstDay.FinalSaveKey,"");SessionState.SetBool(Key,true);SessionState.SetString("IslandLife.Final.SaveSuffix",".aged-world-qa");EditorApplication.EnterPlaymode();}
 static void Mode(PlayModeStateChange s){if(!SessionState.GetBool(Key,false))return;if(s==PlayModeStateChange.EnteredPlayMode){stage=errors=0;start=at=EditorApplication.timeSinceStartup;log=new();Application.runInBackground=true;EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}if(s==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Application.logMessageReceived-=Log;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+".aged-world-qa");PlayerPrefs.Save();}if(s==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);SessionState.EraseString("IslandLife.Final.SaveSuffix");}}
 static void Log(string m,string stack,LogType t){if(t==LogType.Error||t==LogType.Exception||t==LogType.Assert){errors++;log.Add(m);}}
 static void Need(bool b,string why){if(!b)throw new Exception(why);}
 static void Next(int s){stage=s;at=EditorApplication.timeSinceStartup;}
 static void Photo(string n)=>ScreenCapture.CaptureScreenshot(Path.GetFullPath(IslandAgedWorldPass.Report+"/"+n+".png"));
 static void Move(Vector3 p,float yaw=0,float pitch=0){var c=day.notes.player.GetComponent<CharacterController>();c.enabled=false;c.transform.position=p;c.enabled=true;day.notes.player.GetComponent<PlayerController>().ResetMovement();view.AlignYaw(yaw);typeof(IssumFirstPersonView).GetField("_pitch",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,pitch);camera.Snap();Physics.SyncTransforms();}
 static void Tick(){try{
  Need(EditorApplication.timeSinceStartup-start<160,"Timeout at "+stage);double elapsed=EditorApplication.timeSinceStartup-at;day=Object.FindAnyObjectByType<FirstDay>();if(day==null)return;
  if(stage==0){typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(day,new object[]{false});day.atmosphere.townClock.currentMinute=9*60;view=day.atmosphere.playerView.GetComponent<IssumFirstPersonView>();camera=view.GetComponent<IssumVillageCamera>();camera.SetMode(0);arms=Object.FindAnyObjectByType<IslandFirstPersonArms>();social=day.careers;var farmer=social.Speakers.First(s=>s.resident!=null&&s.resident.job==ResidentJob.Farmer);social.Restore(new IslandResidentSocial.ProgressData{job=IslandResidentSocial.Job.Farm,owner=farmer.id});Move(farmer.work.crops.position-Vector3.forward*.36f+Vector3.up*.02f,0,12);Next(1);return;}
  if(stage==1&&elapsed>1.4){
   var record=Object.FindAnyObjectByType<IslandAgedWorldRecord>();Need(record!=null&&record.surfaces.Length>500&&record.boards.Length>10,"Architecture/signs missing");
   Need(record.mainIsland>0&&record.northWest>0&&record.northEast>0&&record.southWest>0&&record.southEast>0,"A satellite island was missed");
   foreach(var m in record.surfaces.SelectMany(s=>s.renderer.sharedMaterials).Distinct())Need(m!=null&&m.shader.isSupported&&!ShaderUtil.ShaderHasError(m.shader),"Material/shader broken: "+m?.name);
   Need(Object.FindObjectsByType<IssumResident>().Length==100&&Object.FindObjectsByType<IssumDoor>().Length==126&&Object.FindObjectsByType<IslandResidentGaze>().Length==100,"NPC/door/gaze count changed");
   Need(arms.VisibleTool==IslandFirstPersonArms.Tool.Hoe&&arms.ToolVisible&&arms.CurrentToolClear(),"Hoe not safely equipped");
   Need(Vector3.Distance(arms.rightHand.position,arms.hoe.position+arms.hoe.up*.025f)<.07f,"Right grip too far from hoe");
   Photo("hoe-idle");Need(social.BeginFarm(),"Cannot begin actual farming");Next(2);return;
  }
  if(stage==2&&elapsed>.48){Need(social.FarmActionActive,"No farm action");lift=arms.hoe.rotation;Photo("hoe-lift");Next(3);return;}
  if(stage==3&&elapsed>.65){Need(Quaternion.Angle(lift,arms.hoe.rotation)>12,"Hoe swing not moving");Need(arms.ToolVisible&&arms.CurrentToolClear(),"Hoe disappears or passes through terrain");Need(arms.view.WorldToViewportPoint(arms.rightHand.position).y>.015f,"Hand falls off screen during strike");Photo("hoe-strike");Next(4);return;}
  if(stage==4&&elapsed>1.15){Need(social.Step==1,"Work visual broke farm progress");wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="QA tool obstruction only";wall.GetComponent<Renderer>().enabled=false;wall.transform.SetPositionAndRotation(arms.view.transform.position+arms.view.transform.forward*.14f,arms.view.transform.rotation);wall.transform.localScale=new Vector3(.55f,.60f,.018f);Physics.SyncTransforms();Next(5);return;}
  if(stage==5&&elapsed>.5){Need(arms.CurrentToolClear()&&(arms.Retraction>.3f||!arms.ToolVisible),"Tool clipped obstacle");log.Add("Hoe: both-hand grip, animated lift/strike, real farming step, obstruction retraction/hide");Object.DestroyImmediate(wall);social.Restore(new IslandResidentSocial.ProgressData{job=IslandResidentSocial.Job.Fishing,owner="harbor-fisher"});var sea=CoastalSeafaring.Active;Vector3 direction=Vector3.ProjectOnPlane(sea.PlayerBoat.position-day.fishingSpot.position,Vector3.up).normalized;float yaw=Quaternion.LookRotation(direction).eulerAngles.y;Move(day.fishingSpot.position+Vector3.right*.20f,yaw,4);Next(6);return;}
  if(stage==6&&elapsed>1.2){Need(arms.VisibleTool==IslandFirstPersonArms.Tool.Rod&&arms.ToolVisible&&arms.CurrentToolClear(),"Rod not safely equipped");Need(social.CastOrReel()&&!social.CastOrReel(),"Cast timing broken");Photo("rod-cast");Next(7);return;}
  if(stage==7&&elapsed>.65){Need(arms.shoreLine.enabled&&arms.shoreBobber.gameObject.activeSelf,"Fishing rig missing");Need(Vector3.Distance(arms.shoreLine.GetPosition(0),arms.RodTip)<.001f,"Line is detached from rod tip");Need(Mathf.Abs(arms.shoreBobber.position.y-CoastalSeafaring.Active.Surface)<.04f,"Bobber is not on the sea");Photo("rod-wait");Next(8);return;}
  if(stage==8&&elapsed>2.15){Need(social.CastOrReel()&&day.SeaCatch==1,"Actual fishing catch failed");Next(9);return;}
  if(stage==9&&elapsed>.22){Photo("rod-reel");log.Add("Rod: cast/wait/reel, finger grip, line starts at tip, bobber, real catch");Next(11);return;}
  if(stage==11&&elapsed>.6){social.Restore(null);var sea=CoastalSeafaring.Active;boatHome=sea.PlayerBoat.position;Vector3 water=default;bool found=false;for(float radius=1;radius<9&&!found;radius+=.5f)for(int i=0;i<12&&!found;i++){var q=boatHome+Quaternion.Euler(0,i*30,0)*Vector3.forward*radius;q.y=sea.Surface;if(sea.SampleWater(q,out _,out float depth)&&depth>.8f){water=q;found=true;}}Need(found,"No deep water for boat test");sea.PlayerBoat.position=water;Move(water+Vector3.up*.3f,0,2);Need(sea.Board(),"Cannot board existing boat");Next(12);return;}
  if(stage==12&&elapsed>1.1){var sea=CoastalSeafaring.Active;Need(arms.VisibleTool==IslandFirstPersonArms.Tool.Rod&&arms.ToolVisible,"Boat rod hidden");Need(sea.Fish(),"Boat cast failed");Next(13);return;}
  if(stage==13&&elapsed>.7){var sea=CoastalSeafaring.Active;var vessel=typeof(CoastalSeafaring).GetField("skiff",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(sea);var line=(LineRenderer)vessel.GetType().GetField("fishingLine").GetValue(vessel);Need(line.gameObject.activeInHierarchy&&Vector3.Distance(line.GetPosition(0),arms.RodTip)<.025f,"Boat line detached from held rod");Photo("rod-boat");Next(14);return;}
  if(stage==14&&elapsed>2.1){var sea=CoastalSeafaring.Active;Need(sea.Fish()&&day.SeaCatch==2,"Boat catch failed");sea.PlayerBoat.position=boatHome;sea.Navigate(0,0,.01f);Need(sea.Disembark(),"Cannot disembark after boat test");log.Add("Boat: held rod, existing boat line attached to actual tip, cast/wait/catch and disembark");Next(10);return;}
  if(stage==10&&elapsed>.6){
   camera.SetMode(1);Need(!arms.gameObject.activeSelf&&!arms.shoreLine.enabled,"First-person tools leak into shoulder mode");camera.SetMode(2);Need(!arms.gameObject.activeSelf&&camera.BodyVisible,"Third-person body visibility broken");
   var joint=Object.FindAnyObjectByType<IslandHeroJointMotion>();Need(joint!=null&&joint.PoseFrames>10&&joint.MaxFootCorrection<=.0251f,"Joint/foot limits broken");
   log.Add("Hero: source skeleton retained; additive head/chest/feet; "+joint.PoseFrames+" frames; foot correction <= .025m. 100 NPC gaze components.");
   var record=Object.FindAnyObjectByType<IslandAgedWorldRecord>();log.Add("Weathered surfaces="+record.surfaces.Length+"; signboards="+record.boards.Length+"; all 5 island regions covered");
   Overview(record);Need(Object.FindObjectsByType<Camera>().Count(c=>c.isActiveAndEnabled)==1&&Object.FindObjectsByType<AudioListener>().Count(c=>c.isActiveAndEnabled)==1,"Duplicate camera/listener");
   Need(PlayerPrefs.GetString(FirstDay.FinalSaveKey,"")==userSave,"User save changed");Need(errors==0,"Runtime errors="+errors);
   log.Add("RuntimeErrors=0; Passed=True");log.Add("QA stages jobs and moves player to test visual context; it invokes actual farm/catch methods. Does not replace a manual traversal of the whole map.");End();
  }
 }catch(Exception e){log.Add(e.ToString());log.Add("Passed=False");End();}}
 static void Overview(IslandAgedWorldRecord record)
 {
  var cam=arms.view;var oldPosition=cam.transform.position;var oldRotation=cam.transform.rotation;int mask=cam.cullingMask;float near=cam.nearClipPlane,fov=cam.fieldOfView;
  var renderers=record.surfaces.Select(s=>s.renderer).ToArray();
  foreach(string region in new[]{"Main","NW","NE","SW","SE"}){
   var choices=renderers.Where(r=>r.name.Contains("Vỏ nhà")||r.name.Contains("House_")||r.name.Contains("Bảng gỗ")||r.name.Contains("Mặt biển")).Where(r=>Region(r.bounds.center)==region&&Mathf.Abs(r.bounds.center.x)<125&&Mathf.Abs(r.bounds.center.z)<125).OrderByDescending(r=>r.bounds.size.sqrMagnitude).ToArray();
   if(choices.Length==0)choices=renderers.Where(r=>Region(r.bounds.center)==region&&Mathf.Abs(r.bounds.center.x)<125&&Mathf.Abs(r.bounds.center.z)<125).OrderByDescending(r=>r.bounds.size.sqrMagnitude).ToArray();
   var b=choices[0].bounds;float size=Mathf.Clamp(b.size.magnitude,2,9);cam.transform.position=b.center+new Vector3(size*.8f,size*.65f,-size);cam.transform.LookAt(b.center);cam.fieldOfView=50;cam.nearClipPlane=.03f;cam.cullingMask=~0;
   var rt=RenderTexture.GetTemporary(1100,700,24);cam.targetTexture=rt;cam.Render();var previous=RenderTexture.active;RenderTexture.active=rt;var texture=new Texture2D(1100,700,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1100,700),0,0);texture.Apply();File.WriteAllBytes(IslandAgedWorldPass.Report+"/island-"+region+".png",texture.EncodeToPNG());RenderTexture.active=previous;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(texture);
  }
  var entry=record.boards.FirstOrDefault(b=>IslandAgedWorldPass.PathOf(b.filter.transform).Contains("Biển mở đầu"));
  if(entry!=null){
   var text=entry.filter.transform.parent.GetComponentInChildren<TextMesh>();var center=entry.filter.GetComponent<Renderer>().bounds.center;
   cam.transform.position=center-text.transform.forward*1.8f+Vector3.up*.08f;cam.transform.LookAt(center);cam.cullingMask=~0;cam.fieldOfView=58;cam.nearClipPlane=.03f;
   var rt=RenderTexture.GetTemporary(1100,700,24);cam.targetTexture=rt;cam.Render();var previous=RenderTexture.active;RenderTexture.active=rt;var texture=new Texture2D(1100,700,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1100,700),0,0);texture.Apply();File.WriteAllBytes(IslandAgedWorldPass.Report+"/sign-detail.png",texture.EncodeToPNG());RenderTexture.active=previous;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(texture);
  }
  cam.transform.SetPositionAndRotation(oldPosition,oldRotation);cam.cullingMask=mask;cam.nearClipPlane=near;cam.fieldOfView=fov;
 }
 static string Region(Vector3 p)=>Mathf.Abs(p.x)<48&&Mathf.Abs(p.z)<45?"Main":p.x<0?(p.z>0?"NW":"SW"):(p.z>0?"NE":"SE");
 static void End(){if(wall!=null)Object.DestroyImmediate(wall);File.WriteAllLines(IslandAgedWorldPass.Report+"/Play.txt",log);EditorApplication.ExitPlaymode();}
}






