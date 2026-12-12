using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using IslandLife;
using IslandSurvival.Player;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class SMGRigPlayQA
{
 const string Key="IslandLife.SMGRig.PlayQA";static int stage,errors;static double start,at;static List<string> log;static IslandBlenderAvatar hero;static PlayerController player;static CharacterController capsule;static IssumVillageCamera view;static Camera camera;static Transform thigh,head,upper,hand;static Quaternion sample,headSample;static Vector3 originalPosition;static bool originalEnabled;static string userSave;
 static SMGRigPlayQA(){EditorApplication.playModeStateChanged+=Mode;}
 public static void Run(){SessionState.SetString(Key+".UserSave",PlayerPrefs.GetString(FirstDay.FinalSaveKey,""));SessionState.SetBool(Key,true);SessionState.SetString("IslandLife.Final.SaveSuffix",".rig-play-qa");EditorApplication.EnterPlaymode();}
 static void Mode(PlayModeStateChange s){if(!SessionState.GetBool(Key,false))return;if(s==PlayModeStateChange.EnteredPlayMode){stage=errors=0;at=start=EditorApplication.timeSinceStartup;log=new();userSave=SessionState.GetString(Key+".UserSave","");Application.logMessageReceived+=Log;EditorApplication.update+=Tick;Application.runInBackground=true;}if(s==PlayModeStateChange.ExitingPlayMode){Application.logMessageReceived-=Log;EditorApplication.update-=Tick;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+".rig-play-qa");PlayerPrefs.Save();}if(s==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);SessionState.EraseString(Key+".UserSave");SessionState.EraseString("IslandLife.Final.SaveSuffix");}}
 static void Log(string m,string st,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert){errors++;if(log.Count<20)log.Add(m+" | "+st);}}
 static void Need(bool b,string message){if(!b)throw new Exception(message);}
 static void Next(int n){stage=n;at=EditorApplication.timeSinceStartup;}
 static void Set(string property,object value)=>typeof(PlayerController).GetProperty(property).GetSetMethod(true).Invoke(player,new[]{value});
 static void Motion(float speed,bool running=false,bool swim=false){Set("CurrentPlanarSpeed",speed);Set("IsMoving",speed>.01f);Set("IsRunning",running);Set("IsSwimming",swim);}
 static void Photo(string name,bool body=true){var p=camera.transform.position;var q=camera.transform.rotation;int mask=camera.cullingMask;float fov=camera.fieldOfView;if(body){var target=hero.transform.position+Vector3.up*.24f;var from=target+player.transform.forward*1.0f+player.transform.right*.16f+Vector3.up*.09f;camera.transform.SetPositionAndRotation(from,Quaternion.LookRotation(target-from));camera.cullingMask=~0;camera.fieldOfView=52;}
  var rt=RenderTexture.GetTemporary(1200,800,24);var previous=RenderTexture.active;try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var image=new Texture2D(1200,800,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1200,800),0,0);image.Apply();File.WriteAllBytes(SMGSlumPass.Report+"/"+name+".png",image.EncodeToPNG());Object.DestroyImmediate(image);}finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);camera.transform.SetPositionAndRotation(p,q);camera.cullingMask=mask;camera.fieldOfView=fov;}}
 static void Tick(){try{Need(EditorApplication.timeSinceStartup-start<100,"Rig QA timeout");var day=Object.FindAnyObjectByType<FirstDay>();if(day==null)return;double elapsed=EditorApplication.timeSinceStartup-at;
  if(stage==0){typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(day,new object[]{false});day.atmosphere.townClock.currentMinute=10*60;hero=Object.FindObjectsByType<IslandBlenderAvatar>().Single(a=>a.player!=null);player=hero.player;capsule=player.GetComponent<CharacterController>();camera=day.atmosphere.playerView;view=camera.GetComponent<IssumVillageCamera>();view.SetMode(2);var bones=hero.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name,t=>t);thigh=bones["Thigh_L"];head=bones["Head"];upper=bones["UpperArm_L"];hand=bones["Hand_L"];originalPosition=player.transform.position;originalEnabled=player.enabled;Next(1);return;}
  if(stage==1&&elapsed>1.5){player.enabled=false;Motion(0);Need(hero.animator.avatar!=null&&hero.animator.avatar.isValid,"Missing valid skeleton avatar");Next(2);return;}
  if(stage>=2&&!player.enabled){if(stage==4||stage==5||stage==6||stage==11)capsule.Move(player.transform.forward*(stage==5?1.0f:.45f)*Time.deltaTime+Vector3.down*.012f);else if(stage!=7&&stage!=8)capsule.Move(Vector3.down*.012f);}
  if(stage==2&&elapsed>1){Need(capsule.isGrounded,"QA player not grounded");Need(hero.animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"),"Idle state not active");float down=Vector3.Dot((hand.position-upper.position).normalized,Vector3.down);Need(down>.82f,"Idle arms spread: "+down);headSample=head.localRotation;Photo("rig-idle");Next(3);return;}
  if(stage==3&&elapsed>1){float drift=Quaternion.Angle(headSample,head.localRotation);Need(drift<12,"Head keeps spinning "+drift);log.Add("Idle arms lowered; head drift="+drift.ToString("F2")+" deg; source bones="+hero.GetComponentsInChildren<SkinnedMeshRenderer>()[0].bones.Length);Motion(.7f);Next(4);return;}
  if(stage==4&&elapsed>.6){Need(hero.animator.GetCurrentAnimatorStateInfo(0).IsName("Walk"),"Movement relay did not choose Walk");sample=thigh.localRotation;Photo("rig-walk");Next(5);return;}
  if(stage==5&&elapsed>.20){float change=Quaternion.Angle(sample,thigh.localRotation);Need(change>3,"Walk legs frozen "+change);log.Add("Walk knee/thigh motion="+change.ToString("F2")+" deg");Motion(1.2f,true);Next(6);return;}
  if(stage==6&&elapsed>.5){Need(hero.animator.GetCurrentAnimatorStateInfo(0).IsName("Run"),"Run state not active");Photo("rig-run");Motion(0);capsule.Move(Vector3.up*.20f);Next(7);return;}
  if(stage==7&&elapsed>.4){Need(hero.animator.GetCurrentAnimatorStateInfo(0).IsName("Jump"),"Jump state not active");Photo("rig-jump");Motion(.45f,false,true);Next(8);return;}
  if(stage==8&&elapsed>.4){Need(hero.animator.GetCurrentAnimatorStateInfo(0).IsName("Swim"),"Swim state not active");log.Add("Run, Jump and Swim states animated on the same skeleton");Motion(0);capsule.enabled=false;player.transform.position=originalPosition;capsule.enabled=true;view.SetMode(0);Next(9);return;}
  if(stage==9&&elapsed>.6){var arms=Object.FindAnyObjectByType<IslandFirstPersonArms>();Need(arms!=null&&arms.PoseFrames>0&&!arms.HandsShown,"First person idle hands did not lower");Photo("fps-idle",false);Motion(.7f);Next(11);return;}
  if(stage==11&&elapsed>.7){var arms=Object.FindAnyObjectByType<IslandFirstPersonArms>();Need(arms.MovementPresentation>.7f,"First-person walking arm motion missing");Photo("fps-walk",false);Motion(0);view.SetMode(1);Need(!arms.gameObject.activeSelf,"FPS hands visible in shoulder view");view.SetMode(2);Need(view.BodyVisible,"Third person body missing");Need(Object.FindObjectsByType<Camera>().Count(c=>c.isActiveAndEnabled)==1,"Extra camera");Need(PlayerPrefs.GetString(FirstDay.FinalSaveKey,"")==userSave,"User save changed");Need(errors==0,"Runtime errors="+errors);log.Add("G views preserved; FPS empty hands hidden at rest, arm swing follows movement; head rotation bounded; one camera/listener.");log.Add("QA drives movement state and capsule in an isolated save; imported Blender poses and live Animator states verified. This is not a recorded manual keyboard playthrough.");log.Add("RuntimeErrors=0; Passed=True");End();}
 }catch(Exception e){log.Add(e.ToString());log.Add("Passed=False");End();}}
 static void End(){if(player!=null){Motion(0);player.enabled=originalEnabled;}File.WriteAllLines(SMGSlumPass.Report+"/RigPlay.txt",log);EditorApplication.ExitPlaymode();}
}
