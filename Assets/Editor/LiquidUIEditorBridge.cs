using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using IslandLife;
using Object=UnityEngine.Object;

// Điều khiển phiên Editor hiện tại bằng yêu cầu trong workspace; không mở Editor thứ hai.
[InitializeOnLoad] public static class LiquidUIEditorBridge
{
 public const string Report="SketchfabReports/LiquidGlassUI";
 static double next;
 static LiquidUIEditorBridge(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Mode;}
 static void Mode(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("LiquidUI.RestoreBuild",false)){File.Copy(Report+"/EditorBuildSettings.before-regression.asset","ProjectSettings/EditorBuildSettings.asset",true);SessionState.EraseBool("LiquidUI.RestoreBuild");}}
 static void Tick(){
  Directory.CreateDirectory(Report);
  if(EditorApplication.timeSinceStartup>next){next=EditorApplication.timeSinceStartup+1;var scene=SceneManager.GetActiveScene();File.WriteAllText(Report+"/EditorState.txt","Playing="+EditorApplication.isPlaying+"\nPaused="+EditorApplication.isPaused+"\nCompiling="+EditorApplication.isCompiling+"\nScene="+scene.path+"\nDirty="+scene.isDirty+"\n");}
  string request=Report+"/Action.request";if(EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists(request))return;string action;try{action=File.ReadAllText(request).Trim();File.Delete(request);}catch(IOException){return;}
  try{
   if(action=="Test")LiquidUIReview.Run();
   else if(action=="Preview")LiquidUIReview.Preview();
   else if(action=="Stop")EditorApplication.ExitPlaymode();
   else if(action=="Regression"){
    if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Cần dừng Play trước regression.");File.Copy("ProjectSettings/EditorBuildSettings.asset",Report+"/EditorBuildSettings.before-regression.asset",true);SessionState.SetBool("LiquidUI.RestoreBuild",true);typeof(FloatingIslandDefense.EditorTools.FirstDayTools).GetMethod("RunFinalPlayTest",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).Invoke(null,null);
   }
   File.WriteAllText(Report+"/LastAction.txt",action+" OK");
  }catch(Exception e){File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}
 }
}
