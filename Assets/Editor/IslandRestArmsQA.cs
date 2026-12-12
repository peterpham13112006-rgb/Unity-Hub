using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using IslandLife;
using IslandSurvival.Player;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class IslandRestArmsQA
{
 const string Key="IslandLife.RestArms.QA";static int stage,errors,lastFrame;static double at,start;
 static FirstDay day;static PlayerController player;static CharacterController capsule;static IssumVillageCamera camera;static IslandFirstPersonArms arms;
 static bool fixture,run;static Vector3 origin;static List<string> log;static float walkHeight;
 static IslandRestArmsQA(){EditorApplication.playModeStateChanged+=Mode;}
 public static void Run(){SessionState.SetBool(Key,true);SessionState.SetString("IslandLife.Final.SaveSuffix",".rest-arms-qa");EditorApplication.EnterPlaymode();}
 static void Mode(PlayModeStateChange s){if(!SessionState.GetBool(Key,false))return;if(s==PlayModeStateChange.EnteredPlayMode){stage=errors=0;lastFrame=-1;fixture=run=false;start=at=EditorApplication.timeSinceStartup;log=new();Application.runInBackground=true;EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}if(s==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Application.logMessageReceived-=Log;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+".rest-arms-qa");PlayerPrefs.Save();}if(s==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);SessionState.EraseString("IslandLife.Final.SaveSuffix");}}
 static void Log(string m,string stack,LogType t){if(t==LogType.Error||t==LogType.Exception||t==LogType.Assert){errors++;log.Add(m);}}
 static void Need(bool b,string why){if(!b)throw new Exception(why);}
 static void Next(int n){stage=n;at=EditorApplication.timeSinceStartup;}
 static void Property(string name,object value)=>typeof(PlayerController).GetField("<"+name+">k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(player,value);
 static void Fixture(bool active,bool sprint=false){fixture=active;run=sprint;player.enabled=!active;if(!active){player.ResetMovement();Property("CurrentPlanarSpeed",0f);}}
 static void Photo(string n)=>ScreenCapture.CaptureScreenshot(Path.GetFullPath(IslandAgedWorldPass.Report+"/"+n+".png"));
 static void Tick(){try{
  Need(EditorApplication.timeSinceStartup-start<75,"Timeout "+stage);if(Time.frameCount==lastFrame)return;lastFrame=Time.frameCount;
  day=Object.FindAnyObjectByType<FirstDay>();if(day==null)return;double elapsed=EditorApplication.timeSinceStartup-at;
  if(fixture){float dt=Mathf.Min(Time.deltaTime,.04f),speed=run?1.05f:.55f;Vector3 before=player.transform.position;capsule.Move(player.transform.forward*speed*dt-Vector3.up*.002f);float actual=Vector3.ProjectOnPlane(player.transform.position-before,Vector3.up).magnitude/Mathf.Max(.001f,dt);Property("IsMoving",actual>.06f);Property("IsRunning",run&&actual>.06f);Property("CurrentPlanarSpeed",actual);}
  if(stage==0){typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(day,new object[]{false});day.atmosphere.townClock.currentMinute=9*60;player=day.notes.player.GetComponent<PlayerController>();capsule=player.GetComponent<CharacterController>();camera=day.atmosphere.playerView.GetComponent<IssumVillageCamera>();camera.SetMode(0);camera.EquipShovel(false);arms=Object.FindAnyObjectByType<IslandFirstPersonArms>();origin=player.transform.position;Next(1);return;}
  if(stage==1&&elapsed>.8){Need(!arms.HandsShown&&arms.MovementPresentation<.02f,"Hands extend at rest");Photo("hands-rest");Fixture(true);Next(2);return;}
  if(stage==2&&elapsed>.65&&Mathf.Sin(Time.time*7)>.72f){Need(arms.HandsShown&&arms.MovementPresentation>.75f,"Walk swing missing");Need(Vector3.Distance(origin,player.transform.position)>.10f,"Fixture did not move through real controller");Need(Mathf.Abs(arms.view.transform.InverseTransformPoint(arms.leftHand.position).z-arms.view.transform.InverseTransformPoint(arms.rightHand.position).z)>.02f,"Both hands remain extended together");walkHeight=arms.view.transform.InverseTransformPoint(arms.leftHand.position).y;Photo("hands-walk");Next(3);return;}
  if(stage==3&&elapsed>.4){Fixture(false);Next(4);return;}
  if(stage==4&&elapsed>.8){Need(!arms.HandsShown&&arms.MovementPresentation<.02f,"Hands do not lower after stopping");Photo("hands-stop");Fixture(true,true);Next(5);return;}
  if(stage==5&&elapsed>.7&&Mathf.Sin(Time.time*11)>.72f){Need(arms.HandsShown&&arms.MovementPresentation>.75f,"Run swing missing");Need(arms.view.transform.InverseTransformPoint(arms.leftHand.position).y>walkHeight-.025f,"Run arm pose invalid");Photo("hands-run");Next(6);return;}
  if(stage==6&&elapsed>.5){Fixture(false);camera.SetMode(1);Need(!arms.gameObject.activeSelf,"Hands in shoulder view");camera.SetMode(2);Need(!arms.gameObject.activeSelf,"Hands in third person");camera.SetMode(0);Next(7);return;}
  if(stage==7&&elapsed>.8){
   Need(!arms.HandsShown,"Camera switch restores extended hands");
   var design=Object.FindAnyObjectByType<IslandSignDesign>();Need(design!=null&&design.entries.Length>=21,"Sign typography missing");
   foreach(var board in Object.FindAnyObjectByType<IslandAgedWorldRecord>().boards)Need(board.filter.sharedMesh.name=="FramedWeatheredSign"&&board.filter.sharedMesh.subMeshCount==4,"New framed board geometry missing");
   foreach(var e in design.entries){var r=e.labels[e.canonical].GetComponent<Renderer>();Need(r.sharedMaterial.shader.name=="IslandLife/World Label Paint"&&r.sharedMaterial.shader.isSupported,"World lettering shader missing: "+e.labels[e.canonical].name+" active="+r.gameObject.activeInHierarchy+" shader="+r.sharedMaterial?.shader?.name);Need(!ShaderUtil.ShaderHasError(r.sharedMaterial.shader),"Lettering shader error");}
   Need(errors==0,"Runtime errors="+errors);log.Add("Rest: hands lowered and hidden; walk: alternate swings; stop: lower again; run: stronger swing; G modes retained.");
   log.Add("Movement fixture drives the existing CharacterController and sets locomotion state for visual testing; it does not simulate keyboard input.");
   log.Add("21 framed signboards and depth-tested title/subtitle labels present; RuntimeErrors=0; Passed=True");End();
  }
 }catch(Exception e){log.Add(e.ToString());log.Add("Passed=False");End();}}
 static void End(){if(player!=null&&fixture)Fixture(false);File.WriteAllLines(IslandAgedWorldPass.Report+"/RestPlay.txt",log);EditorApplication.ExitPlaymode();}
}

