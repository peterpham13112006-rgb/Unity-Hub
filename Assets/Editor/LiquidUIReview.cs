using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using IslandLife;
using IslandLife.UI;
using FloatingIslandDefense;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class LiquidUIReview
{
 const string Key="IslandLife.LiquidUI.QA";static int stage,errors;static double start,at;static FirstDay day;static IslandWorldMap map;static List<string> lines;static bool preview;
 static LiquidUIReview(){EditorApplication.playModeStateChanged+=Mode;}
 public static void Run(){Begin(false);}public static void Preview(){Begin(true);}
 static void Begin(bool manual){if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Cần Edit Mode trước khi kiểm tra.");if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="IslandLifeFinal")throw new Exception("Cần IslandLifeFinal hiện tại.");SessionState.SetBool(Key,true);SessionState.SetBool(Key+".Preview",manual);SessionState.SetString("IslandLife.Final.SaveSuffix",".liquid-ui-qa");EditorApplication.ExecuteMenuItem("Window/General/Game");EditorApplication.EnterPlaymode();}
 static void Mode(PlayModeStateChange state){if(!SessionState.GetBool(Key,false))return;if(state==PlayModeStateChange.EnteredPlayMode){stage=errors=0;start=at=EditorApplication.timeSinceStartup;preview=SessionState.GetBool(Key+".Preview",false);lines=new();Application.logMessageReceived+=Log;EditorApplication.update+=Tick;}if(state==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Application.logMessageReceived-=Log;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+".liquid-ui-qa");PlayerPrefs.Save();}if(state==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);SessionState.EraseString("IslandLife.Final.SaveSuffix");}}
 static void Log(string m,string stack,LogType t){if((t==LogType.Error||t==LogType.Exception||t==LogType.Assert)&&!stack.Contains("UnityEditor.Search")){errors++;lines.Add(m);}}
 static void Require(bool value,string message){if(!value)throw new Exception(message);}
 static void Call(string name,params object[] args)=>typeof(FirstDay).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(day,args);
 static void Screen(string name){var field=typeof(FirstDay).GetField("screenMode",BindingFlags.Instance|BindingFlags.NonPublic);Call("ShowScreen",Enum.Parse(field.FieldType,name));}
 static void Capture(string name){ScreenCapture.CaptureScreenshot(Path.GetFullPath(LiquidUIEditorBridge.Report+"/"+name+".png"));}
 static void Next(int value){stage=value;at=EditorApplication.timeSinceStartup;}
 static void Tick(){try{
  Require(EditorApplication.timeSinceStartup-start<100,"Hết thời gian kiểm tra UI");day=Object.FindAnyObjectByType<FirstDay>();if(day==null)return;double wait=EditorApplication.timeSinceStartup-at;
  if(stage==0){Call("StartFinalGame",false);Call("EnsureFinalInterface");map=IslandWorldMap.Active;Require(map!=null,"Thiếu bản đồ lớn");day.atmosphere.townClock.currentMinute=540;Screen("Paused");Next(1);return;}
  if(stage==1&&wait>3){Require(IslandLiquidChrome.For(day.atmosphere.playerView).CapturedFrames>2,"Chưa có nền blur thật");Require(Time.timeScale==0&&Cursor.lockState==CursorLockMode.None,"Pause không đúng input");Capture("pause");lines.Add("Pause: nền kính capture thật, Timescale=0, chuột thả.");if(preview){EditorApplication.update-=Tick;File.WriteAllText(LiquidUIEditorBridge.Report+"/Preview.txt","Ready: đang Pause trong profile riêng để bấm thử.");return;}Next(2);return;}
  if(stage==2&&wait>1){Call("SaveFinal");Call("OpenFinalSettings");Next(3);return;}
  if(stage==3&&wait>.8){Capture("settings");Screen("Paused");Require(map.Open(),"Không mở được map từ Pause");Require(Time.timeScale==0,"Map không pause");Next(4);return;}
  if(stage==4&&wait>1){Require(map.MarkerCountForLayer(IslandWorldMap.MapLayer.Residents)==100,"Map thiếu 100 cư dân");Require(map.MarkerCountForLayer(IslandWorldMap.MapLayer.Docks)==5,"Map thiếu 5 bến");Require(map.MarkerCountForLayer(IslandWorldMap.MapLayer.Quest)>0,"Map thiếu nhiệm vụ");map.SetFilter(IslandWorldMap.MapLayer.Residents,true);Require(map.GetFilter(IslandWorldMap.MapLayer.Residents),"Lọc cư dân hỏng");map.SetZoom(2);Require(Mathf.Approximately(map.Zoom,2),"Zoom hỏng");map.CenterOnPlayer();map.ResetView();Require(map.TryMapPoint(map.ScreenForWorld(day.notes.player.position),out var converted),"Không chọn được tọa độ trên map");Require(Vector2.Distance(new Vector2(converted.x,converted.z),new Vector2(day.notes.player.position.x,day.notes.player.position.z))<.1f,"Map đổi sai trục tọa độ");map.SetWaypoint(day.notes.landingPoints[1].position,"Bến Đảo Rừng");Require(map.HasWaypoint,"Không đánh dấu được");Capture("world-map");lines.Add("Map: 100 NPC, 5 bến, nhiệm vụ; filter/zoom/center/đổi tọa độ/waypoint đạt.");Next(5);return;}
  if(stage==5&&wait>1){map.Close();Require(Time.timeScale==0&&Cursor.lockState==CursorLockMode.None,"Đóng map không trả Pause");Screen("Playing");float scale=Time.timeScale;var cursor=Cursor.lockState;Require(map.Open(),"Không mở map khi đang chơi");map.ClearWaypoint();Require(!map.HasWaypoint,"Không xóa được waypoint");map.Close();Require(Time.timeScale==scale&&Cursor.lockState==cursor,"Đóng map không trả gameplay/cursor");Screen("Paused");lines.Add("Mở/đóng từ Playing và Paused giữ đúng thời gian/cursor; save/settings còn handler gốc.");Next(6);return;}
  if(stage==6&&wait>1){Require(Object.FindObjectsByType<FloatingIslandDefense.Residents.IssumResident>().Length==100,"Số NPC đổi");Require(Object.FindObjectsByType<IssumDoor>().Length==126,"Số cửa đổi");Require(errors==0,"Có lỗi runtime");lines.Add("RuntimeErrors="+errors);lines.Add("Passed=True");End();}
 }catch(Exception e){lines.Add(e.ToString());lines.Add("Passed=False");End();}}
 static void End(){File.WriteAllLines(LiquidUIEditorBridge.Report+"/Play.txt",lines);EditorApplication.ExitPlaymode();}
}
