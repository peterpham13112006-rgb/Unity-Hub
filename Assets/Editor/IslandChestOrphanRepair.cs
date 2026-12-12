using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Explicit Preview/Apply only. These seven art copies were authored without gameplay
// behaviours/colliders; their unresolved legacy StorageChest slots survived that strip.
// Exact YAML surgery preserves every other serialized block and stable object ID.
[InitializeOnLoad] public static class IslandChestOrphanRepair
{
    const string Report="SketchfabReports/MinimalMetersNightAudit";
    const string ScenePath="Assets/Scenes/IslandLifeFinal.unity";
    const string PrefabPath="Assets/Resources/Art/Props/StorageChest_Base.prefab";
    const string BuildSource="Assets/Editor/IslandOpenWorldBuild.cs";
    const string SourceBackup="Backups/ChestOrphanSource-20261209_202720_679";
    const string StorageClass="Assembly-CSharp::IslandSurvival.Building.StorageChest";
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
    static readonly Regex Header=new Regex(@"^--- !u!(\d+) &(-?\d+)[^\r\n]*(?:\r?\n)",RegexOptions.Multiline);
    static readonly Target[] SceneTargets={
        new Target("307885519","307885521"),new Target("590697894","590697896"),
        new Target("639832732","639832734"),new Target("885358211","885358213"),
        new Target("905367716","905367718"),new Target("1743954657","1743954659"),
        new Target("1930505640","1930505642")};
    static readonly Target[] PrefabTargets={new Target("8617382843470286566","575541845015151018")};
    sealed class Target {public string owner,component;public Target(string owner,string component){this.owner=owner;this.component=component;}}
    sealed class Block {public string id;public int kind,start,length;}
    sealed class Edit {public int start,length;}
    sealed class Candidate {public byte[] original,bytes;public string beforeHash,afterHash;public int protectedBlocks;public List<string> proof=new List<string>();}
    [Serializable] sealed class Plan
    {
        public int version=1;
        public string created,sceneHash,prefabHash,sceneCandidateHash,prefabCandidateHash,buildSourceHash;
    }
    static IslandChestOrphanRepair(){EditorApplication.update+=Poll;}
    static void Need(bool value,string reason){if(!value)throw new InvalidOperationException(reason);}
    static void Poll()
    {
        string request=Report+"/ChestRepair.request";
        if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        string action;try{action=File.ReadAllText(request).Trim();File.Delete(request);}catch(IOException){return;}
        try{if(action=="Preview")Preview();else if(action=="Apply")Apply();else throw new Exception("Unknown chest repair action "+action);}
        catch(Exception ex){Directory.CreateDirectory(Report);File.WriteAllText(Report+"/ChestRepairFailure.txt",ex.ToString());Debug.LogException(ex);}
    }
    static void CleanScene()
    {
        Need(!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating,"Need stable Edit Mode");
        var scene=SceneManager.GetActiveScene();
        Need(scene.path==ScenePath&&!scene.isDirty&&SceneManager.sceneCount==1,"Need only the clean saved production scene open");
        Need(PrefabStageUtility.GetCurrentPrefabStage()==null,"Close Prefab Mode before chest repair");
    }
    static string Hash(byte[] data){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");}
    static string FileHash(string path)=>Hash(File.ReadAllBytes(path));
    static List<Block> Blocks(string text)
    {
        var matches=Header.Matches(text);var blocks=new List<Block>(matches.Count);
        for(int i=0;i<matches.Count;i++){var m=matches[i];blocks.Add(new Block{id=m.Groups[2].Value,kind=int.Parse(m.Groups[1].Value),start=m.Index,length=(i+1<matches.Count?matches[i+1].Index:text.Length)-m.Index});}
        Need(blocks.Select(b=>b.id).Distinct().Count()==blocks.Count,"Duplicate YAML object IDs");return blocks;
    }
    static string Text(string text,Block block)=>text.Substring(block.start,block.length);
    static Match OwnerEntry(string block,string component)
    {
        var matches=Regex.Matches(block,@"^  - component: \{fileID: "+Regex.Escape(component)+@"\}\r?\n",RegexOptions.Multiline);
        Need(matches.Count==1,"Expected exactly one owning component entry for "+component);return matches[0];
    }
    static Candidate Build(string path,Target[] targets,bool prefab)
    {
        var result=new Candidate{original=File.ReadAllBytes(path)};string original=Utf8.GetString(result.original);
        var before=Blocks(original);var byId=before.ToDictionary(b=>b.id);var edits=new List<Edit>();var removed=new HashSet<string>(targets.Select(t=>t.component));var owners=targets.ToDictionary(t=>t.owner,t=>t.component);
        Need(before.Count(b=>b.kind==114&&Text(original,b).Contains("m_EditorClassIdentifier: "+StorageClass)&&Regex.IsMatch(Text(original,b),@"^  m_Script: \{fileID: 0\}\r?$",RegexOptions.Multiline))==targets.Length,"Unexpected StorageChest orphan count in "+path);
        foreach(var target in targets)
        {
            Need(byId.TryGetValue(target.owner,out var owner)&&owner.kind==1,"Missing expected chest GameObject "+target.owner);
            Need(byId.TryGetValue(target.component,out var block)&&block.kind==114,"Missing expected chest component "+target.component);
            string body=Text(original,block),go=Text(original,owner);
            Need(Regex.IsMatch(body,@"^  m_GameObject: \{fileID: "+target.owner+@"\}\r?$",RegexOptions.Multiline),"Chest owner mismatch "+target.component);
            Need(Regex.IsMatch(body,@"^  m_Script: \{fileID: 0\}\r?$",RegexOptions.Multiline)&&body.Contains("m_EditorClassIdentifier: "+StorageClass),"Target is not the known unresolved StorageChest "+target.component);
            Need(Regex.IsMatch(go,@"^  m_Name: StorageChest_Base"+(prefab?"":@"\(Clone\)")+@"\r?$",RegexOptions.Multiline),"Chest object name mismatch "+target.owner);
            var payload=body.Substring(body.IndexOf("  m_EditorClassIdentifier:",StringComparison.Ordinal));payload=payload.Substring(payload.IndexOf('\n')+1);
            Need(prefab?Regex.Replace(payload,@"\s","")=="slots:[]lidTransform:{fileID:0}isOpen:0":string.IsNullOrWhiteSpace(payload),"Unexpected gameplay payload; refusing to discard "+target.component);
            Need(Regex.Matches(original,@"fileID: "+Regex.Escape(target.component)+@"(?=[,}\s])").Count==1,"External reference to orphan "+target.component);
            var entry=OwnerEntry(go,target.component);edits.Add(new Edit{start=block.start,length=block.length});edits.Add(new Edit{start=owner.start+entry.Index,length=entry.Length});
            result.proof.Add("REMOVE component="+target.component+" owner="+target.owner+" type="+StorageClass+" MonoScript=fileID:0 externalReferences=0 payload="+(prefab?"empty slots/null lid/closed":"none"));
        }
        var builder=new StringBuilder(original);foreach(var edit in edits.OrderByDescending(e=>e.start))builder.Remove(edit.start,edit.length);string candidate=builder.ToString();
        var after=Blocks(candidate);var afterById=after.ToDictionary(b=>b.id);
        Need(after.Count==before.Count-targets.Length,"Unexpected YAML block count change");
        foreach(var block in before)
        {
            if(removed.Contains(block.id)){Need(!afterById.ContainsKey(block.id),"Orphan block still exists");continue;}
            Need(afterById.TryGetValue(block.id,out var next)&&next.kind==block.kind,"Protected block ID/type changed "+block.id);
            if(owners.TryGetValue(block.id,out var component))
            {
                string expected=Text(original,block);var entry=OwnerEntry(expected,component);expected=expected.Remove(entry.Index,entry.Length);
                Need(string.Equals(expected,Text(candidate,next),StringComparison.Ordinal),"Affected GameObject changed beyond component list "+block.id);
            }
            else Need(block.length==next.length&&string.CompareOrdinal(original,block.start,candidate,next.start,block.length)==0,"Protected YAML data changed "+block.id);
            result.protectedBlocks++;
        }
        Need(string.CompareOrdinal(original,0,candidate,0,before[0].start)==0,"YAML preamble changed");
        foreach(var target in targets)Need(!Regex.IsMatch(candidate,@"fileID: "+Regex.Escape(target.component)+@"(?=[,}\s])"),"Dangling reference after removal");
        result.bytes=Utf8.GetBytes(candidate);result.beforeHash=Hash(result.original);result.afterHash=Hash(result.bytes);
        result.proof.Add("PASS "+result.protectedBlocks+" remaining serialized blocks retain IDs and exact bytes; only known owning m_Component entries differ.");
        result.proof.Add("Protected geometry/material/collider/door/NPC/quest/navigation/transform data unchanged; UTF8 preamble/newlines preserved.");
        return result;
    }
    static void ValidateLoadedTargets()
    {
        var scene=SceneManager.GetActiveScene();var objects=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
        var expected=new HashSet<string>(SceneTargets.Select(t=>t.owner));int missing=0,matched=0;
        foreach(var node in objects)
        {
            int count=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject);if(count==0)continue;missing+=count;
            var id=GlobalObjectId.GetGlobalObjectIdSlow(node.gameObject).targetObjectId.ToString();
            Need(expected.Contains(id)&&count==1&&node.name=="StorageChest_Base(Clone)","Unexpected missing-script owner in loaded scene: "+node.name+" id="+id);matched++;
        }
        Need(missing==7&&matched==7,"Loaded scene missing-script inventory is not the expected seven art copies");
    }
    public static void Preview()
    {
        CleanScene();ValidateLoadedTargets();Directory.CreateDirectory(Report);
        var scene=Build(ScenePath,SceneTargets,false);var prefab=Build(PrefabPath,PrefabTargets,true);
        var plan=new Plan{created=DateTime.Now.ToString("O"),sceneHash=scene.beforeHash,prefabHash=prefab.beforeHash,sceneCandidateHash=scene.afterHash,prefabCandidateHash=prefab.afterHash,buildSourceHash=FileHash(BuildSource)};
        File.WriteAllText(Report+"/ChestRepairPlan.json",JsonUtility.ToJson(plan,true));
        File.WriteAllLines(Report+"/ChestRepairPreview.txt",new[]{"READ ONLY Preview "+plan.created,"SceneSHA256="+plan.sceneHash,"PrefabSHA256="+plan.prefabHash,"CandidateSceneSHA256="+plan.sceneCandidateHash,"CandidatePrefabSHA256="+plan.prefabCandidateHash,"No file/scene/object mutation performed; Apply requires exact unchanged Preview hashes.","Source provenance: IslandOpenWorldBuild.Place deliberately strips gameplay behaviours and colliders; region functionality uses separate target Transforms.","Legacy BuildingSystem adds StorageChest at runtime when building; no functional runtime component is removed.","Recurrence fix backup="+SourceBackup}.Concat(scene.proof).Concat(prefab.proof));
    }
    static string Backup()
    {
        string backup="Backups/ChestOrphans-"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");Directory.CreateDirectory(backup);
        foreach(var path in new[]{ScenePath,ScenePath+".meta",PrefabPath,PrefabPath+".meta",BuildSource,BuildSource+".meta"})
        {string destination=Path.Combine(backup,path);Directory.CreateDirectory(Path.GetDirectoryName(destination));File.Copy(path,destination,false);}
        return backup;
    }
    static void ReplaceBytes(string path,byte[] bytes)
    {
        string temporary=path+".chestrepair.tmp";Need(!File.Exists(temporary),"Unexpected existing repair temporary file "+temporary);
        try{File.WriteAllBytes(temporary,bytes);File.Replace(temporary,path,null);}finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
    static void Reload()
    {
        AssetDatabase.ImportAsset(PrefabPath,ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(ScenePath,ImportAssetOptions.ForceUpdate);
        EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
    }
    public static void Apply()
    {
        CleanScene();ValidateLoadedTargets();Need(File.Exists(Report+"/ChestRepairPlan.json"),"Preview required before Apply");
        var plan=JsonUtility.FromJson<Plan>(File.ReadAllText(Report+"/ChestRepairPlan.json"));Need(plan!=null&&plan.version==1,"Invalid Preview plan");
        Need(FileHash(ScenePath)==plan.sceneHash&&FileHash(PrefabPath)==plan.prefabHash&&FileHash(BuildSource)==plan.buildSourceHash,"Files changed since Preview; run Preview again");
        var scene=Build(ScenePath,SceneTargets,false);var prefab=Build(PrefabPath,PrefabTargets,true);
        Need(scene.afterHash==plan.sceneCandidateHash&&prefab.afterHash==plan.prefabCandidateHash,"Candidate differs from Preview");
        string backup=Backup();File.WriteAllText(Report+"/ChestRepairBackup.txt",backup);
        bool attempted=false;
        try
        {
            // Both candidates and all preservation guards are complete before either file changes.
            Need(FileHash(ScenePath)==plan.sceneHash&&FileHash(PrefabPath)==plan.prefabHash,"Files changed while preparing backup");
            attempted=true;ReplaceBytes(PrefabPath,prefab.bytes);ReplaceBytes(ScenePath,scene.bytes);Reload();
            Need(FileHash(ScenePath)==scene.afterHash&&FileHash(PrefabPath)==prefab.afterHash,"Saved files differ from the exact validated candidates");
            var loaded=SceneManager.GetActiveScene();Need(!loaded.isDirty,"Reloaded scene is dirty");
            int missing=loaded.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));Need(missing==0,"Missing scripts remain after exact cleanup");
            File.WriteAllLines(Report+"/ChestRepairApply.txt",new[]{"PASS Apply "+DateTime.Now.ToString("O"),"Backup="+backup,"SceneSHA256="+scene.afterHash,"PrefabSHA256="+prefab.afterHash,"RemovedSceneOrphans=7 RemovedSourcePrefabOrphans=1 RemainingSceneMissingScripts="+missing,"SceneDirty="+loaded.isDirty,"Every other serialized block remains byte-for-byte identical, including IDs, geometry/materials/colliders/doors/NPCs/quest references/navigation."}.Concat(scene.proof).Concat(prefab.proof));
        }
        catch
        {
            if(attempted){ReplaceBytes(PrefabPath,prefab.original);ReplaceBytes(ScenePath,scene.original);Reload();File.WriteAllText(Report+"/ChestRepairRollback.txt","Original scene/prefab bytes restored after failed Apply. SceneSHA256="+FileHash(ScenePath)+" PrefabSHA256="+FileHash(PrefabPath));}
            throw;
        }
    }
}
