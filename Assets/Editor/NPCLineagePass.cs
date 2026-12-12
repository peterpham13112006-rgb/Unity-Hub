using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using IslandSurvival.Player;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class NPCLineagePass
{
 public const string Art="Assets/IslandLifeFinal/NPCLineage",Report="SketchfabReports/NPCLineage",Root="Island Life • Cư dân cùng tộc";
 static NPCLineagePass(){EditorApplication.update+=Poll;}
 static void Poll(){string path=Report+"/Action.request";if(!File.Exists(path)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;string action;try{action=File.ReadAllText(path).Trim();File.Delete(path);}catch(IOException){return;}try{if(action=="Survey")Survey();else if(action=="Install")Install();else if(action=="Test")NPCLineageQA.Run();else throw new Exception("Unknown NPC action "+action);File.WriteAllText(Report+"/Result.txt",action+" OK "+DateTime.Now.ToString("HH:mm:ss"));}catch(Exception e){File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}}
 public static string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
 public static string HeroFingerprint(){var hero=Object.FindObjectsByType<IslandBlenderAvatar>().Single(a=>a.player!=null);return EditorJsonUtility.ToJson(hero)+"\n"+string.Join("\n",hero.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r=>r.name+"|"+AssetDatabase.GetAssetPath(r.sharedMesh)+"|"+string.Join(",",r.sharedMaterials.Select(AssetDatabase.GetAssetPath))));}
 public static void Survey(){Directory.CreateDirectory(Report);File.WriteAllLines(Report+"/UnitySurvey.txt",Object.FindObjectsByType<IslandBlenderAvatar>().Select(a=>PathOf(a.transform)+" | player="+(a.player!=null)+" | bones="+a.GetComponentsInChildren<Transform>().Count()+" | "+string.Join(" ; ",a.GetComponentsInChildren<SkinnedMeshRenderer>().Select(s=>s.name+":"+s.sharedMesh.vertexCount+" bones="+s.bones.Length))));}
 static readonly Dictionary<string,Material> materials=new();
 static readonly Color[] skinTint={new(.88f,.85f,.81f),new(.97f,.94f,.91f),new(1.04f,1.01f,.96f),new(.92f,.88f,.80f),new(.82f,.77f,.69f),new(1.02f,.94f,.84f)};
 static readonly Color[] hairTint={new(.18f,.13f,.09f),new(.38f,.24f,.12f),new(.67f,.42f,.22f),new(.92f,.80f,.52f),new(.56f,.54f,.48f),new(.88f,.86f,.78f)};
 static string Semantic(string name){name=name.ToLowerInvariant();return name.Contains("skin")?"Skin":name.Contains("shirt")||name.Contains("cloth")?"Cloth":name.Contains("trousers")?"Trousers":name.Contains("leather")?"Leather":name.Contains("canvas")?"Canvas":name.Contains("hair")?"Hair":name.Contains("scarf")?"Scarf":name.Contains("brass")||name.Contains("metal")?"Metal":name.Contains("ivory")?"Ivory":name.Contains("eye")?"Eye":name;}
 static Material MaterialFor(Material source,Material[] previous,int person,int tone,int family,ResidentJob job){
  bool face=source.name.StartsWith("Mt_");string kind=Semantic(source.name);int slot=face?(source.name.Contains("Hairs")||source.name.Contains("Eyebrow")?person%6:tone):kind=="Skin"?tone:person;
  string key=(face?source.name:kind)+"-"+slot;
  if(materials.TryGetValue(key,out var found))return found;
  if(face){string raw=source.name.Split('.')[0];var original=AssetDatabase.LoadAssetAtPath<Material>("Assets/IslandLifeFinal/HeroLink/Materials/"+raw+".mat");if(original==null)throw new Exception("Missing hero facial material "+raw);found=new Material(original){name=key,enableInstancing=true};found.SetFloat("_Smoothness",raw.Contains("Eye_Inner")?.50f:raw.Contains("Hairs")?.18f:.23f);
   if(raw.Contains("Face_SoftEdge"))found.SetColor("_BaseColor",skinTint[tone]);
   if(raw.Contains("Hairs")||raw.Contains("Eyebrow"))found.SetColor("_BaseColor",hairTint[person%6]);
   if(raw.Contains("Eye_Inner")){Color[] eyes={Color.white,new(1,.92f,.73f),new(.78f,.99f,.90f)};found.SetColor("_BaseColor",eyes[family%3]);}
  }else{
   var original=previous.FirstOrDefault(m=>m!=null&&Semantic(m.name)==kind);found=original!=null?new Material(original):new Material(Shader.Find("Universal Render Pipeline/Lit"));found.name=key;found.enableInstancing=true;
   if(kind=="Skin"){found.SetColor("_BaseColor",new Color(.70f,.51f,.34f)*skinTint[tone]);found.SetTexture("_BaseMap",null);found.SetTexture("_BumpMap",null);found.DisableKeyword("_NORMALMAP");found.SetFloat("_Smoothness",.23f);}
   else if(kind=="Eye")found.SetColor("_BaseColor",new Color(.025f,.029f,.024f));
   else if(kind=="Metal"){found.SetColor("_BaseColor",new Color(.45f,.41f,.28f));found.SetFloat("_Metallic",.58f);found.SetFloat("_Smoothness",.32f);}
   else{if(original==null){Color c=kind=="Hair"?hairTint[person%6]:kind=="Cloth"?Color.HSVToRGB(Mathf.Repeat(person*.618034f,1),.28f,.41f):new Color(.29f,.25f,.19f);found.SetColor("_BaseColor",c);}found.SetFloat("_Smoothness",.12f);if(found.HasProperty("_BumpScale"))found.SetFloat("_BumpScale",.13f);}
  }
  AssetDatabase.CreateAsset(found,Art+"/Materials/"+key+".mat");materials[key]=found;return found;
 }
 static void Assign(SkinnedMeshRenderer target,SkinnedMeshRenderer template,Dictionary<string,Transform> bones,Material[] previous,int i,int tone,int family,ResidentJob job){
  target.sharedMesh=template.sharedMesh;target.bones=template.bones.Select(b=>bones.TryGetValue(b.name,out var match)?match:throw new Exception("Missing existing NPC bone "+b.name)).ToArray();target.rootBone=bones[template.rootBone.name];target.localBounds=template.localBounds;target.sharedMaterials=template.sharedMaterials.Select(m=>MaterialFor(m,previous,i,tone,family,job)).ToArray();target.shadowCastingMode=ShadowCastingMode.On;target.receiveShadows=true;
  if(target.bones.Length!=target.sharedMesh.bindposes.Length||target.bones.Any(b=>b==null))throw new Exception("Invalid preserved skin "+target.name);
 }
 static bool Named(SkinnedMeshRenderer r,string name)=>r.name.Split('.')[0]==name||r.name.StartsWith(name+"_");
 static void Install(){
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty||!File.Exists(Report+"/BackupPath.txt"))throw new Exception("Need saved main scene and backup");if(Object.FindAnyObjectByType<IslandNPCLineageRecord>()!=null)throw new Exception("NPC lineage already installed");
  Directory.CreateDirectory(Art+"/Materials");AssetDatabase.Refresh();materials.Clear();var sources=new Dictionary<bool,GameObject>();
  foreach(bool female in new[]{false,true}){string path=Art+"/Models/Elf"+(female?"Female":"Male")+".fbx";var importer=(ModelImporter)AssetImporter.GetAtPath(path);if(importer==null)throw new Exception("Missing Blender model "+path);importer.animationType=ModelImporterAnimationType.Generic;importer.importAnimation=false;importer.optimizeGameObjects=false;importer.importBlendShapes=true;importer.SaveAndReimport();sources[female]=AssetDatabase.LoadAssetAtPath<GameObject>(path);}
  string before=NPCVarietyPass.Fingerprint(),heroBefore=HeroFingerprint();int colliders=Object.FindObjectsByType<Collider>().Length;var root=new GameObject(Root);var record=root.AddComponent<IslandNPCLineageRecord>();record.residentFingerprint=before;record.heroFingerprint=heroBefore;record.colliders=colliders;record.residents=Object.FindObjectsByType<IssumResident>().Length;record.doors=Object.FindObjectsByType<IssumDoor>().Length;var entries=new List<IslandNPCLineageRecord.Entry>();int male=0,femaleCount=0;
  var avatars=Object.FindObjectsByType<IslandBlenderAvatar>().Where(a=>a.player==null).OrderBy(a=>PathOf(a.transform)).ToArray();
  for(int i=0;i<avatars.Length;i++){
   var a=avatars[i];bool female=a.name.Contains("VillagerFemale");int family=(female?femaleCount++:male++)%8,tone=i%6;var resident=a.GetComponentInParent<IssumResident>();var job=resident!=null?resident.job:ResidentJob.Resident;var skins=a.GetComponentsInChildren<SkinnedMeshRenderer>();var high=skins.First(s=>s.name.EndsWith("_Body"));var low=skins.First(s=>s.name.EndsWith("_Body_LOD1"));var personality=a.GetComponentInChildren<IslandResidentPersonality>();var wardrobe=personality!=null?personality.GetComponent<SkinnedMeshRenderer>():null;var allPrevious=skins.SelectMany(s=>s.sharedMaterials).Distinct().ToArray();var bones=a.GetComponentsInChildren<Transform>().GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());var templates=sources[female].GetComponentsInChildren<SkinnedMeshRenderer>();
   var e=new IslandNPCLineageRecord.Entry{avatar=a,identity=resident!=null?resident.identity:PathOf(a.transform),female=female,family=family,tone=tone,originalBody=high.sharedMesh,originalLowBody=low.sharedMesh,originalBodyMaterials=high.sharedMaterials,originalLowMaterials=low.sharedMaterials,originalWardrobe=wardrobe?.sharedMesh,originalWardrobeMaterials=wardrobe?.sharedMaterials,wardrobeWasEnabled=wardrobe!=null&&wardrobe.enabled};
   Assign(high,templates.Single(s=>Named(s,"NPCBody_High")),bones,allPrevious,i,tone,family,job);Assign(low,templates.Single(s=>Named(s,"NPCBody_Low")),bones,allPrevious,i,tone,family,job);
   if(wardrobe!=null){var template=templates.FirstOrDefault(s=>Named(s,"NPCWardrobe_"+personality.wardrobe));if(template!=null)Assign(wardrobe,template,bones,allPrevious,i,tone,family,job);else wardrobe.enabled=false;EditorUtility.SetDirty(wardrobe);}
   var group=new GameObject("Ngoại hình cùng tộc • "+i.ToString("D3"));group.transform.SetParent(a.transform,false);var heads=new List<SkinnedMeshRenderer>();
   foreach(string level in new[]{"High","Low"}){var go=new GameObject("Gương mặt • "+level);go.transform.SetParent(group.transform,false);var skin=go.AddComponent<SkinnedMeshRenderer>();Assign(skin,templates.Single(s=>Named(s,"NPCHead_"+family+"_"+level)),bones,allPrevious,i,tone,family,job);heads.Add(skin);}
   var expression=group.AddComponent<IslandNPCExpression>();expression.faces=heads.ToArray();expression.seed=i;expression.viewer=Object.FindObjectsByType<IslandBlenderAvatar>().Single(h=>h.player!=null).player.transform;e.heads=heads.ToArray();
   var lod=a.GetComponent<LODGroup>();var levels=lod.GetLODs();var highRs=levels[0].renderers.Where(r=>r!=null&&r!=low&&!(r.name.Contains("Hat"))&&(r!=wardrobe||wardrobe.enabled)).Concat(new[]{heads[0]}).Distinct().ToArray();var lowRs=levels[levels.Length-1].renderers.Where(r=>r!=null&&r!=high&&!(r.name.Contains("Hat"))&&(r!=wardrobe||wardrobe.enabled)).Concat(new[]{heads[1]}).Distinct().ToArray();lod.SetLODs(new[]{new LOD(.11f,highRs),new LOD(.009f,lowRs)});lod.RecalculateBounds();EditorUtility.SetDirty(lod);EditorUtility.SetDirty(high);EditorUtility.SetDirty(low);PrefabUtility.RecordPrefabInstancePropertyModifications(high);PrefabUtility.RecordPrefabInstancePropertyModifications(low);entries.Add(e);
  }
  record.entries=entries.ToArray();if(before!=NPCVarietyPass.Fingerprint()||heroBefore!=HeroFingerprint()||colliders!=Object.FindObjectsByType<Collider>().Length)throw new Exception("Unexpected gameplay or hero change; not saving");
  AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllLines(Report+"/Install.txt",new[]{"Avatars="+entries.Count+"; Male="+male+"; Female="+femaleCount+"; FaceFamilies=16; LODs=2; Expressions="+entries.Count,"NPCs="+record.residents+"; Doors="+record.doors+"; Original skeleton/controller/AI/physics/hero unchanged=True; sharedMaterials="+materials.Count}.Concat(entries.Select(e=>e.identity+" | "+(e.female?"Female":"Male")+" | Face="+e.family+" Tone="+e.tone)));
 }
}
