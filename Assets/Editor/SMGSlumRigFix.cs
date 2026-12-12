using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using IslandSurvival.Player;
using Object=UnityEngine.Object;

public static partial class SMGSlumPass
{
 static void ClearResolvedConsole(){typeof(EditorApplication).Assembly.GetType("UnityEditor.LogEntries").GetMethod("Clear",BindingFlags.Public|BindingFlags.Static).Invoke(null,null);}
 static void FixRig(){Guard();EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.None;EditorSettings.enterPlayModeOptionsEnabled=false;string checkpoint="Backups/SMG-rig-before-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(checkpoint);File.Copy("Assets/Scenes/IslandLifeFinal.unity",checkpoint+"/IslandLifeFinal.unity");
  if(!AssetDatabase.IsValidFolder(Art+"/Avatars"))AssetDatabase.CreateFolder(Art,"Avatars");var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(Report+"/Manifest.json"));var avatars=new Dictionary<string,Avatar>();var lines=new List<string>();
  foreach(var info in manifest.characters){string path=Art+"/Prefabs/"+info.key+".prefab";var go=PrefabUtility.LoadPrefabContents(path);try{var built=AvatarBuilder.BuildGenericAvatar(go,string.Empty);if(!built.isValid)throw new Exception("Invalid source skeleton "+info.key);built.name=info.key+" • rig nguồn";string ap=Art+"/Avatars/"+info.key+".asset";var saved=AssetDatabase.LoadAssetAtPath<Avatar>(ap);if(saved==null){saved=built;AssetDatabase.CreateAsset(saved,ap);}else{EditorUtility.CopySerialized(built,saved);Object.DestroyImmediate(built);EditorUtility.SetDirty(saved);}avatars[info.key]=saved;var animator=go.GetComponent<Animator>();animator.avatar=saved;PrefabUtility.SaveAsPrefabAsset(go,path);
    var clips=AssetDatabase.LoadAllAssetsAtPath(Art+"/Models/"+info.key+".fbx").OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).ToArray();var idle=clips.Single(c=>c.name.EndsWith("_Idle"));idle.SampleAnimation(go,0);var bones=go.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name,t=>t);float left=Vector3.Dot((bones["Hand_L"].position-bones["UpperArm_L"].position).normalized,-go.transform.up),right=Vector3.Dot((bones["Hand_R"].position-bones["UpperArm_R"].position).normalized,-go.transform.up);var walk=clips.Single(c=>c.name.EndsWith("_Walk"));walk.SampleAnimation(go,walk.length*.12f);var knee=bones["Shin_L"].localRotation;walk.SampleAnimation(go,walk.length*.62f);float stride=Quaternion.Angle(knee,bones["Shin_L"].localRotation);lines.Add(info.key+" AvatarValid="+saved.isValid+" IdleDown="+left.ToString("F3")+"/"+right.ToString("F3")+" KneeMotion="+stride.ToString("F2"));
   }finally{PrefabUtility.UnloadPrefabContents(go);}}
  int count=0;foreach(var relay in Object.FindObjectsByType<IslandBlenderAvatar>()){var animator=relay.animator;string key=animator.runtimeAnimatorController.name;if(!avatars.TryGetValue(key,out var avatar))throw new Exception("Unknown active model "+key);animator.avatar=avatar;EditorUtility.SetDirty(animator);count++;}
  Save();lines.Add("AssignedGenericAvatars="+count+"; EnterPlayOptionsEnabled="+EditorSettings.enterPlayModeOptionsEnabled+"; EnterPlayOptions="+EditorSettings.enterPlayModeOptions);File.WriteAllLines(Report+"/RigFix.txt",lines);
 }
 static void RigAudit(){Guard();EditorSettings.enterPlayModeOptionsEnabled=false;var lines=new List<string>();var hero=Object.FindObjectsByType<IslandBlenderAvatar>().Single(a=>a.player!=null);lines.Add("HERO "+hero.name);foreach(var a in hero.GetComponentsInChildren<Animator>(true))lines.Add("ANIMATOR "+AnimationUtility.CalculateTransformPath(a.transform,hero.transform)+" Avatar="+a.avatar+" Controller="+a.runtimeAnimatorController);foreach(var t in hero.GetComponentsInChildren<Transform>().Take(28))lines.Add("JOINT "+AnimationUtility.CalculateTransformPath(t,hero.transform));var clips=AssetDatabase.LoadAllAssetsAtPath(Art+"/Models/SMG4.fbx").OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).ToArray();foreach(var clip in clips){lines.Add("CLIP "+clip.name+" length="+clip.length+" curves="+AnimationUtility.GetCurveBindings(clip).Length);foreach(var b in AnimationUtility.GetCurveBindings(clip).Take(15)){var curve=AnimationUtility.GetEditorCurve(clip,b);lines.Add(b.path+" | "+b.propertyName+" | first="+curve.keys[0].value+" last="+curve.keys[curve.keys.Length-1].value);}}
  File.WriteAllLines(Report+"/RigAudit.txt",lines);
 }
}
