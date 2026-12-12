using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using IslandSurvival.Player;
using FloatingIslandDefense.Residents;
using FloatingIslandDefense;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class NPCVarietyPass
{
 public const string Report="SketchfabReports/NPCVariety",Art="Assets/IslandLifeFinal/NPCVariety";
 static Dictionary<string,Material> cache=new();
 static NPCVarietyPass(){EditorApplication.update+=Poll;}
 static void Poll(){var p=Report+"/Action.request";if(!File.Exists(p)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;string action;try{action=File.ReadAllText(p).Trim();File.Delete(p);}catch(IOException){return;}try{if(action=="Reload")EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");if(action=="Install")Install();if(action=="Refine")Refine();if(action=="Test")NPCVarietyQA.Run();File.WriteAllText(Report+"/Result.txt",action+" OK");}catch(Exception e){File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}}
 public static string Fingerprint()=>string.Join("\n",Object.FindObjectsByType<IssumResident>().OrderBy(r=>r.identity).Select(r=>EditorJsonUtility.ToJson(r)+"|"+EditorJsonUtility.ToJson(r.agent)+"|"+r.transform.position));
 static Material WardrobeMaterial(Material original,int i,ResidentJob job){
  string n=original.name;bool skin=n.Contains("Skin"),hair=n.Contains("Hair"),shirt=n.Contains("Shirt")||n=="Cloth",leather=n.Contains("Leather"),pants=n.Contains("Trousers"),scarf=n.Contains("Scarf");
  int slot=skin||hair?i%12:shirt?i:i%16;string kind=skin?"Skin":hair?"Hair":shirt?"Cloth":pants?"Trousers":leather?"Leather":scarf?"Scarf":n.Contains("Ivory")?"Ivory":n.Contains("Eye")?"Eye":n.Contains("Brass")||n=="Metal"?"Metal":"Canvas";
  string key=kind+"-"+slot+"-"+(shirt?(int)job:0);if(cache.TryGetValue(key,out var got))return got;
  string path=Art+"/Materials/"+key+".mat";got=AssetDatabase.LoadAssetAtPath<Material>(path);if(got!=null)return cache[key]=got;
  got=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=key,enableInstancing=true};
  Color color;float h=Mathf.Repeat(i*.618034f,1),s=.25f,v=.42f;
  if(shirt){h=job==ResidentJob.Guard?.59f+(i%3)*.018f:job==ResidentJob.Farmer?.20f+(i%6)*.015f:job==ResidentJob.Carrier?.055f+(i%4)*.013f:job==ResidentJob.Merchant?.94f+(i%8)*.026f:h;s=.28f+(i%4)*.075f;v=.36f+(i%7)*.038f;}
  color=Color.HSVToRGB(h,s,v);
  if(skin)color=Color.Lerp(new Color(.31f,.18f,.12f),new Color(.80f,.62f,.46f),(i%12)/11f);
  if(hair){Color[] colors={new(.055f,.035f,.025f),new(.18f,.09f,.035f),new(.33f,.18f,.065f),new(.47f,.38f,.20f),new(.29f,.28f,.25f),new(.60f,.57f,.49f)};color=colors[i%6];}
  if(pants||leather||kind=="Canvas")color=Color.HSVToRGB(.045f+(i%5)*.026f,.24f+(i%3)*.09f,.20f+(i%8)*.025f);
  if(n.Contains("Ivory"))color=new Color(.83f,.79f,.69f);if(kind=="Eye")color=new Color(.025f,.029f,.024f);
  if(kind=="Metal")color=new Color(.46f,.40f,.24f);
  got.SetColor("_BaseColor",color);got.SetFloat("_Smoothness",skin?.24f:kind=="Metal"?.4f:.12f);got.SetFloat("_Metallic",kind=="Metal"?.65f:0);got.SetFloat("_Cull",0);
  if(shirt||pants||leather||kind=="Canvas"||scarf){string tex=leather?"WornLeather":shirt&&i%4==0?"PlaidCloth":"WornCanvas";got.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/IslandLifeFinal/SurvivalVisual/Textures/"+tex+".png"));got.SetTextureScale("_BaseMap",Vector2.one*(tex=="PlaidCloth"?3:7));got.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/IslandLifeFinal/SurvivalVisual/Textures/FabricNormal.png"));got.SetFloat("_BumpScale",.18f);got.EnableKeyword("_NORMALMAP");}
  AssetDatabase.CreateAsset(got,path);return cache[key]=got;
 }
 public static void Refine(){
  cache.Clear();foreach(var p in Object.FindObjectsByType<IslandResidentPersonality>()){var a=p.avatar;foreach(var skin in a.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s=>s.transform!=p.transform)){var src=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(skin.sharedMesh));if(src==null)continue;var original=src.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(s=>s.name==skin.name);if(original==null)continue;skin.sharedMaterials=original.sharedMaterials.Select(m=>WardrobeMaterial(m,p.appearanceId,p.resident.job)).ToArray();PrefabUtility.RecordPrefabInstancePropertyModifications(skin);}
  if(p.resident.job==ResidentJob.Resident&&p.appearanceId%3==0){var src=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/"+(a.name.Contains("VillagerFemale")?"VillagerFemale":"ExplorerMale")+"Wardrobe.fbx");var template=src.GetComponentsInChildren<SkinnedMeshRenderer>().Single(s=>s.name.StartsWith("Wardrobe_3"));var skin=p.GetComponent<SkinnedMeshRenderer>();var bones=a.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name,t=>t);skin.sharedMesh=template.sharedMesh;skin.bones=template.bones.Select(b=>bones[b.name]).ToArray();skin.rootBone=bones[template.rootBone.name];skin.sharedMaterials=template.sharedMaterials.Select(m=>WardrobeMaterial(m,p.appearanceId,p.resident.job)).ToArray();skin.localBounds=template.localBounds;p.wardrobe=3;} }
  AssetDatabase.SaveAssets();var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllText(Report+"/Refined.txt","Semantic material slots mapped from source FBX, 6 wardrobe profiles in use; materials="+cache.Count);
 }
 static void Install(){
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.isDirty||scene.path!="Assets/Scenes/IslandLifeFinal.unity")throw new Exception("Cần scene chính đã lưu.");if(Object.FindObjectsByType<IslandResidentPersonality>().Length>0)throw new Exception("NPC đã được nâng cấp; tránh cài lặp.");if(!File.Exists(Report+"/BackupPath.txt"))throw new Exception("Thiếu backup.");
  Directory.CreateDirectory(Art+"/Materials");cache.Clear();var before=Fingerprint();var hero=Object.FindObjectsByType<IslandBlenderAvatar>().Single(a=>a.player!=null);string heroBefore=EditorJsonUtility.ToJson(hero);
  var residents=Object.FindObjectsByType<IssumResident>().OrderBy(r=>r.identity).ToArray();if(residents.Length!=100)throw new Exception("Sai số cư dân");var records=new List<string>();
  for(int i=0;i<residents.Length;i++){
   var r=residents[i];var a=r.GetComponentsInChildren<IslandBlenderAvatar>().Single();bool female=a.name.Contains("VillagerFemale");int outfit=r.job==ResidentJob.Farmer?0:r.job==ResidentJob.Merchant?1:r.job==ResidentJob.Guard?2:r.job==ResidentJob.Carrier?3:4+i%2;
   var bones=a.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name,t=>t);
   var source=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/"+(female?"VillagerFemale":"ExplorerMale")+"Wardrobe.fbx");var template=source.GetComponentsInChildren<SkinnedMeshRenderer>().Single(s=>s.name.StartsWith("Wardrobe_"+outfit));
   var group=new GameObject("Cá tính cư dân • "+i.ToString("D3"));group.transform.SetParent(a.transform,false);var clothing=group.AddComponent<SkinnedMeshRenderer>();clothing.sharedMesh=template.sharedMesh;clothing.bones=template.bones.Select(b=>bones[b.name]).ToArray();clothing.rootBone=bones[template.rootBone.name];clothing.sharedMaterials=template.sharedMaterials.Select(m=>WardrobeMaterial(m,i,r.job)).ToArray();clothing.localBounds=template.localBounds;clothing.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
   foreach(var s in a.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s=>s!=clothing)){s.sharedMaterials=s.sharedMaterials.Select(m=>WardrobeMaterial(m,i,r.job)).ToArray();if(s.name.Contains("Hat"))s.enabled=false;if(s.name.Contains("Pack"))s.enabled=r.job==ResidentJob.Carrier||i%9==0;PrefabUtility.RecordPrefabInstancePropertyModifications(s);}
   // Scale the visual only about its existing foot origin; navigation capsule stays untouched.
   float width=.90f+(i%9)*.025f,height=.96f+(i%7)*.012f;a.transform.localScale=Vector3.Scale(a.transform.localScale,new Vector3(width,height,.94f+(i%5)*.024f));PrefabUtility.RecordPrefabInstancePropertyModifications(a.transform);
   var personality=group.AddComponent<IslandResidentPersonality>();personality.avatar=a;personality.resident=r;personality.appearanceId=i;personality.wardrobe=outfit;personality.gaitRate=.88f+(i%13)*.02f;personality.phase=Mathf.Repeat(i*.618034f,1);personality.faceWidth=.92f+(i%7)*.025f;
   var lod=a.GetComponent<LODGroup>();var levels=lod.GetLODs();for(int k=0;k<levels.Length;k++)levels[k].renderers=levels[k].renderers.Where(x=>x!=null&&(!x.name.Contains("Hat"))&&(!x.name.Contains("Pack")||r.job==ResidentJob.Carrier||i%9==0)).Concat(new Renderer[]{clothing}).ToArray();lod.SetLODs(levels);lod.RecalculateBounds();
   records.Add(i+" | "+r.displayName+" | "+r.job+" | "+(female?"Female":"Male")+" | Outfit="+outfit+" | Width="+width+" | Height="+height+" | Gait="+personality.gaitRate);
  }
  if(before!=Fingerprint()||heroBefore!=EditorJsonUtility.ToJson(hero)||Object.FindObjectsByType<IssumDoor>().Length!=126)throw new Exception("Gameplay/hero thay đổi ngoài phạm vi.");
  AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllLines(Report+"/Residents.txt",records);File.WriteAllText(Report+"/Install.txt","Residents=100; UniqueAppearanceIDs=100; WardrobeProfiles=6; GenderModels=2; Materials="+cache.Count+"\nNPC data, NavMesh settings, schedules, hero and doors unchanged=True\n");
 }
}


