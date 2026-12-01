using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Animations;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using IslandLife;
using Object=UnityEngine.Object;
public static class VisualUpgrade
{
 const string Folder="Assets/IslandLifeFinal/VisualUpgrade";
 public static void GroundModel(){
  EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");
  var night=Object.FindAnyObjectByType<IssumNightwatch>();
  var visual=night.wolfVisual.animator;
  var idle=visual.runtimeAnimatorController.animationClips.First(c=>c.name.Contains("Idle"));
  idle.SampleAnimation(visual.gameObject,0);
  var skins=visual.GetComponentsInChildren<SkinnedMeshRenderer>();
  var bounds=skins[0].bounds;foreach(var s in skins)bounds.Encapsulate(s.bounds);
  visual.transform.position+=Vector3.up*(night.wolf.transform.position.y-bounds.min.y+.006f);
  EditorSceneManager.MarkSceneDirty(night.gameObject.scene);EditorSceneManager.SaveScene(night.gameObject.scene);
 }
 public static void Build(){
  EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");
  string gen=Folder+"/Pass-"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
  Directory.CreateDirectory(gen); AssetDatabase.Refresh();
  var night=Object.FindAnyObjectByType<IssumNightwatch>();
  var day=night.day;
  var path=AssetDatabase.FindAssets("t:Model",new[]{"Assets/WolfNew"}).Select(AssetDatabase.GUIDToAssetPath).First();
  var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
  var actor=night.wolf.transform;
  foreach(Transform part in actor)part.gameObject.SetActive(false);
  night.paws=Array.Empty<Transform>();
  var visual=(GameObject)PrefabUtility.InstantiatePrefab(model,actor);
  visual.name="WolfNew • Hình sói";
  foreach(var light in visual.GetComponentsInChildren<Light>(true))light.gameObject.SetActive(false);
  foreach(var mesh in visual.GetComponentsInChildren<MeshRenderer>(true))mesh.gameObject.SetActive(false);
  var skins=visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
  foreach(var skin in skins){skin.updateWhenOffscreen=true;skin.sharedMaterials=skin.sharedMaterials.Select(m=>Convert(m,gen)).ToArray();}
  var bounds=skins[0].bounds;foreach(var skin in skins)bounds.Encapsulate(skin.bounds);
  float scale=.64f/Mathf.Max(bounds.size.x,bounds.size.z);
  visual.transform.localScale*=scale;
  var head=visual.GetComponentsInChildren<Transform>().First(t=>t.name=="Kopf");
  Vector3 dir=Vector3.ProjectOnPlane(head.position-skins[0].bounds.center,Vector3.up);
  if(dir.sqrMagnitude>1e-10f)visual.transform.rotation=Quaternion.FromToRotation(dir.normalized,actor.forward)*visual.transform.rotation;
  bounds=skins[0].bounds;foreach(var skin in skins)bounds.Encapsulate(skin.bounds);
  visual.transform.position+=new Vector3(actor.position.x-bounds.center.x,actor.position.y-bounds.min.y,actor.position.z-bounds.center.z);
  var animator=visual.GetComponent<Animator>();if(animator==null)animator=visual.AddComponent<Animator>();
  animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
  var avatar=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();if(avatar!=null)animator.avatar=avatar;
  var clips=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).ToArray();
  var controller=AnimatorController.CreateAnimatorControllerAtPath(gen+"/Wolf.controller");
  controller.AddParameter("Speed",AnimatorControllerParameterType.Float);
  controller.AddParameter("Attack",AnimatorControllerParameterType.Trigger);
  var sm=controller.layers[0].stateMachine;
  var idle=sm.AddState("Idle");idle.motion=clips.First(c=>c.name.Contains("Idle"));
  var run=sm.AddState("Run");run.motion=clips.First(c=>c.name.Contains("Run"));
  var walk=sm.AddState("Walk");walk.motion=clips.First(c=>c.name.Contains("walk"));
  Loop(idle.motion as AnimationClip);Loop(run.motion as AnimationClip);Loop(walk.motion as AnimationClip);
  Transition(idle,walk,"Speed",AnimatorConditionMode.Greater,.06f);
  Transition(walk,idle,"Speed",AnimatorConditionMode.Less,.06f);
  Transition(walk,run,"Speed",AnimatorConditionMode.Greater,.65f);
  Transition(run,walk,"Speed",AnimatorConditionMode.Less,.65f);
  var attack=new AnimationClip{name="Attack • Hàm và đầu"};
  clips.First(c=>c.name.Contains("Idle")).SampleAnimation(visual,0);
  foreach(var bone in visual.GetComponentsInChildren<Transform>().Where(t=>t.name=="Kopf"||t.name=="Unterkiefer")){
   string bp=AnimationUtility.CalculateTransformPath(bone,visual.transform);
   float x=bone.localEulerAngles.x;
   attack.SetCurve(bp,typeof(Transform),"localEulerAnglesRaw.x",new AnimationCurve(
    new Keyframe(0,x),new Keyframe(.18f,x+(bone.name=="Kopf"?-18:29)),new Keyframe(.34f,x+(bone.name=="Kopf"?12:-8)),new Keyframe(.6f,x)));
  }
  AssetDatabase.CreateAsset(attack,gen+"/Attack.anim");
  var bite=sm.AddState("Attack");bite.motion=attack;
  var enter=sm.AddAnyStateTransition(bite);enter.AddCondition(AnimatorConditionMode.If,0,"Attack");enter.duration=.08f;enter.canTransitionToSelf=false;
  var leave=bite.AddTransition(idle);leave.hasExitTime=true;leave.exitTime=.95f;leave.duration=.13f;
  sm.defaultState=idle;animator.runtimeAnimatorController=controller;
  night.wolfVisual=actor.gameObject.AddComponent<IssumWolfVisual>();night.wolfVisual.agent=night.wolf;night.wolfVisual.animator=animator;
  day.atmosphere.warmCoastalLighting=true;
  day.atmosphere.playerView.GetUniversalAdditionalCameraData().renderPostProcessing=true;
  // Model nhân vật có rig và chuyển động sẵn, chỉ làm mượt normal của mesh bản sao.
  var player=day.notes.player;
  int smooth=0;
  foreach(var skin in player.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
   if(skin.sharedMesh==null)continue;
   var copy=Object.Instantiate(skin.sharedMesh);copy.name=skin.sharedMesh.name+" Smooth";
   var normals=copy.normals;var verts=copy.vertices;
   if(normals.Length!=verts.Length)continue;
   var groups=Enumerable.Range(0,verts.Length).GroupBy(i=>new Vector3Int(Mathf.RoundToInt(verts[i].x*100000),Mathf.RoundToInt(verts[i].y*100000),Mathf.RoundToInt(verts[i].z*100000)));
   foreach(var g in groups){Vector3 n=Vector3.zero;foreach(int i in g)n+=normals[i];n.Normalize();foreach(int i in g)normals[i]=n;}
   copy.normals=normals;AssetDatabase.CreateAsset(copy,gen+"/Player-"+smooth+++".asset");skin.sharedMesh=copy;
   PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
  }
  EditorUtility.SetDirty(night);EditorUtility.SetDirty(day.atmosphere);
  AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(night.gameObject.scene);
  Directory.CreateDirectory("SketchfabReports/VisualUpgrade");
  File.WriteAllLines("SketchfabReports/VisualUpgrade/Build.txt",new[]{"Assets: "+gen,"Model: "+path,"Scale: "+scale,"Clips: "+string.Join(", ",clips.Select(c=>c.name)),"Player smooth meshes: "+smooth});
 }
 static void Transition(AnimatorState a,AnimatorState b,string p,AnimatorConditionMode mode,float value){var t=a.AddTransition(b);t.duration=.14f;t.hasExitTime=false;t.AddCondition(mode,value,p);}
 static void Loop(AnimationClip clip){var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=true;AnimationUtility.SetAnimationClipSettings(clip,settings);}
 static Material Convert(Material source,string gen){
  string name=source==null?"Wolf":source.name;
  string asset=gen+"/"+name+".mat";var loaded=AssetDatabase.LoadAssetAtPath<Material>(asset);if(loaded!=null)return loaded;
  var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name+" URP"};
  string tex=name.Contains("fur")?"fella3_Kopie_7.png":name.Contains("eyes")?"eyes_reflection.jpg":"wolf_col_5.jpg";
  mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/WolfNew/textures/"+tex));
  mat.SetFloat("_Smoothness",.24f);mat.SetFloat("_Cull",0);
  if(name.Contains("fur")){
   mat.SetFloat("_AlphaClip",1);mat.SetFloat("_Cutoff",.45f);mat.EnableKeyword("_ALPHATEST_ON");mat.renderQueue=2450;
  }
  AssetDatabase.CreateAsset(mat,asset);return mat;
 }
 public static void Survey(){
  AssetDatabase.Refresh();
  string path=AssetDatabase.FindAssets("t:Model",new[]{"Assets/WolfNew"}).Select(AssetDatabase.GUIDToAssetPath).First();
  var importer=(ModelImporter)AssetImporter.GetAtPath(path);
  importer.animationType=ModelImporterAnimationType.Generic; importer.importAnimation=true; importer.SaveAndReimport();
  EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");
  var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
  var item=Object.Instantiate(model);
  var lines=item.GetComponentsInChildren<Renderer>().Select(r=>$"Renderer {r.name} {r.bounds.size} mats {string.Join(",",r.sharedMaterials.Select(m=>m==null?"null":m.name))}").ToList();
  lines.AddRange(AssetDatabase.LoadAllAssetsAtPath(path).Select(a=>$"Asset {a.GetType().Name} {a.name}"));
  lines.AddRange(item.GetComponentsInChildren<Transform>().Where(t=>t.name.ToLower().Contains("leg")||t.name.ToLower().Contains("head")).Select(t=>"Bone "+t.name));
  Directory.CreateDirectory("SketchfabReports/VisualUpgrade"); File.WriteAllLines("SketchfabReports/VisualUpgrade/Survey.txt",lines);
 }
}
