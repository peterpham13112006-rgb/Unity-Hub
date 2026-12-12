using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using IslandLife;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using IslandSurvival.Player;
using Object = UnityEngine.Object;

// Explicit read-only audit of the actual production scene, including dormant interiors.
[InitializeOnLoad] public static class IslandProductionAudit
{
    const string Report="SketchfabReports/MinimalMetersNightAudit";
    static IslandProductionAudit(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        string request=Report+"/Audit.request";
        if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        string action;try{action=File.ReadAllText(request).Trim();File.Delete(request);}catch(IOException){return;}
        try{if(action!="Inspect")throw new Exception("Unknown audit action "+action);Inspect();}
        catch(Exception e){Directory.CreateDirectory(Report);File.WriteAllText(Report+"/AuditFailure.txt",e.ToString());Debug.LogException(e);}
    }
    static string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
    static bool Finite(float n)=>!float.IsNaN(n)&&!float.IsInfinity(n);
    static bool Finite(Vector3 p)=>Finite(p.x)&&Finite(p.y)&&Finite(p.z);
    public static void Inspect()
    {
        var scene=SceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty)throw new Exception("Need saved production scene");
        Directory.CreateDirectory(Report);
        var nodes=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
        var missing=new List<string>();var render=new List<string>();var rig=new List<string>();var lod=new List<string>();var invalid=new List<string>();
        int missingActive=0,missingTotal=0,renderActive=0,rigActive=0;
        var materialChecks=new Dictionary<Material,string>();
        foreach(var t in nodes)
        {
            var go=t.gameObject;bool active=go.activeInHierarchy;int absent=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            if(absent>0){missingTotal+=absent;if(active)missingActive+=absent;missing.Add(active+"|"+absent+"|"+PathOf(t)+"|Prefab="+PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go));}
            if(!Finite(t.position)||!Finite(t.lossyScale))invalid.Add(active+"|NonfiniteTransform|"+PathOf(t));
            foreach(var r in go.GetComponents<Renderer>())
            {
                bool visible=active&&r.enabled;
                foreach(var m in r.sharedMaterials)
                {
                    string error;
                    if(m==null)error="NullMaterial";
                    else if(!materialChecks.TryGetValue(m,out error))
                    {error=m.shader==null?"MissingShader":!m.shader.isSupported?"UnsupportedShader":ShaderUtil.ShaderHasError(m.shader)?"ShaderCompileError":null;materialChecks.Add(m,error);}
                    if(error!=null){render.Add(visible+"|"+error+"|"+PathOf(t));if(visible)renderActive++;}
                }
                if(r is MeshRenderer&&go.GetComponent<TextMesh>()==null)
                {
                    var f=go.GetComponent<MeshFilter>();
                    if(f==null||f.sharedMesh==null){render.Add(visible+"|MissingMesh|"+PathOf(t));if(visible)renderActive++;}
                }
                if(r is SkinnedMeshRenderer skin)
                {
                    string error=skin.sharedMesh==null?"MissingSkinnedMesh":skin.sharedMesh.bindposeCount>0&&(skin.bones.Length!=skin.sharedMesh.bindposeCount||skin.bones.Any(b=>b==null))?"InvalidSkinBones":null;
                    if(error!=null){rig.Add(visible+"|"+error+"|"+PathOf(t)+"|Bones="+skin.bones.Length+" Bindposes="+(skin.sharedMesh!=null?skin.sharedMesh.bindposeCount:0));if(visible)rigActive++;}
                }
            }
        }
        var owners=new Dictionary<Renderer,List<LODGroup>>();
        foreach(var g in nodes.SelectMany(t=>t.GetComponents<LODGroup>()))foreach(var level in g.GetLODs())foreach(var renderer in level.renderers)
        {
            if(renderer==null){lod.Add(g.gameObject.activeInHierarchy+"|NullLODRenderer|"+PathOf(g.transform));continue;}
            if(!owners.TryGetValue(renderer,out var groups))owners[renderer]=groups=new List<LODGroup>();if(!groups.Contains(g))groups.Add(g);
        }
        foreach(var pair in owners.Where(p=>p.Value.Count>1))lod.Add(pair.Key.gameObject.activeInHierarchy+"|MultipleLODOwners|"+PathOf(pair.Key.transform)+"|"+string.Join(";",pair.Value.Select(g=>PathOf(g.transform))));
        var day=Object.FindAnyObjectByType<FirstDay>();var gaps=Object.FindAnyObjectByType<IslandGapLandscapeRecord>();
        var essentials=new List<string>();
        if(day==null)essentials.Add("Missing FirstDay");else
        {
            if(day.notes==null||day.notes.player==null)essentials.Add("Missing player/field notes");
            if(day.atmosphere==null||day.atmosphere.playerView==null||day.atmosphere.sun==null)essentials.Add("Missing camera/atmosphere/directional light");
            if(day.atmosphere!=null&&day.atmosphere.townClock==null)essentials.Add("Missing resident/world clock");
            if(day.minimap==null||day.minimap.island==null||day.minimap.player==null)essentials.Add("Missing minimap texture/player");
            if(day.guide==null||day.dockmaster==null||day.fishingTeacher==null||day.fishMerchant==null||day.fishingSpot==null)essentials.Add("Missing original mission target");
            if(day.beacon==null||day.beaconLight==null||day.deliveredShipment==null||day.treasureChest==null)essentials.Add("Missing original mission state object");
            if(day.cargo==null||day.cargo.Length==0||day.cargo.Any(t=>t==null))essentials.Add("Missing cargo targets");
            if(day.discoveries==null||day.discoveries.Length==0||day.discoveries.Any(t=>t==null)||day.discoveryNames==null||day.discoveryNames.Length!=day.discoveries.Length)essentials.Add("Missing discovery targets/names");
            if(day.notes!=null&&(day.notes.landingPoints==null||day.notes.destinations==null||day.notes.landingPoints.Length!=day.notes.destinations.Length||day.notes.landingPoints.Length<6||day.notes.landingPoints.Any(t=>t==null)))essentials.Add("Missing travel destinations/landing points");
            if(day.notes!=null&&day.notes.player!=null)
            {
                var actor=day.notes.player.GetComponent<PlayerController>();var capsule=day.notes.player.GetComponent<CharacterController>();
                var input=day.notes.player.GetComponent<IssumDoorInteraction>();
                if(actor==null||!actor.firstPersonControls||capsule==null)essentials.Add("Missing production player/controller mode");
                if(input==null||input.view==null||input.capsule!=capsule||input.doors==null)essentials.Add("Missing door interaction references");
                else foreach(var door in Object.FindObjectsByType<IssumDoor>().Where(d=>d.isActiveAndEnabled))if(!input.doors.Contains(door))essentials.Add("Unregistered active door "+PathOf(door.transform));
            }
            var contracts=day.GetComponent<IslandExpeditionContracts>();if(contracts==null||contracts.regions==null||contracts.regions.Length!=6)essentials.Add("Missing six island contract regions");
            else foreach(var region in contracts.regions)
            {
                if(region==null){essentials.Add("Null contract region");continue;}
                if(region.basePoint==null)essentials.Add("Missing contract board "+region.name);
                if(region.contracts==null||region.contracts.Length==0){essentials.Add("Missing contracts "+region.name);continue;}
                foreach(var c in region.contracts)
                {
                    if(c==null||c.steps==null||c.steps.Length==0){essentials.Add("Invalid contract steps "+region.name);continue;}
                    foreach(var step in c.steps)if(step==null||step.point==null)essentials.Add("Missing contract point "+region.name+"/"+(step!=null?step.label:"null"));
                }
            }
        }
        foreach(var door in Object.FindObjectsByType<IssumDoor>().Where(d=>d.isActiveAndEnabled))
        {
            if(door.first==null||door.firstBlocker==null||door.targetZone==null||door.second!=null&&door.secondBlocker==null)essentials.Add("Invalid functional door references "+PathOf(door.transform));
            if(!Finite(door.threshold)||!Finite(door.outward)||door.outward.sqrMagnitude<.001f)essentials.Add("Invalid functional door placement "+PathOf(door.transform));
        }
        foreach(var portal in Object.FindObjectsByType<IssumRoomEntrance>().Where(p=>p.isActiveAndEnabled))
            if(portal.door==null||portal.player==null||portal.entry==null||portal.exit==null||portal.islandReturn==null||portal.room==null)essentials.Add("Invalid room portal references "+PathOf(portal.transform));
        foreach(var resident in Object.FindObjectsByType<IssumResident>().Where(r=>r.isActiveAndEnabled))
        {
            if(string.IsNullOrWhiteSpace(resident.identity)||resident.agent==null||resident.motion==null||resident.home==null||resident.work==null||resident.social==null)essentials.Add("Invalid resident functional references "+PathOf(resident.transform));
            var motion=resident.motion;
            if(motion!=null&&(motion.body==null||motion.leftHip==null||motion.rightHip==null||motion.leftKnee==null||motion.rightKnee==null||motion.leftFoot==null||motion.rightFoot==null||!Finite(motion.bodyHeight)||motion.bodyHeight<=0))essentials.Add("Invalid resident motion references "+PathOf(resident.transform));
        }
        foreach(var work in Object.FindObjectsByType<IslandResidentWork>().Where(w=>w.isActiveAndEnabled))
        {
            if(work.resident==null||work.avatar==null||work.avatar.animator==null){essentials.Add("Invalid resident work references "+PathOf(work.transform));continue;}
            var bones=new HashSet<string>(work.avatar.GetComponentsInChildren<Transform>(true).Select(t=>t.name));
            if(new[]{"Chest","UpperArm_L","Forearm_L","Hand_L","UpperArm_R","Forearm_R","Hand_R"}.Any(name=>!bones.Contains(name)))essentials.Add("Missing required resident work bones "+PathOf(work.transform));
        }
        foreach(var worker in Object.FindObjectsByType<IslandDistrictWorker>().Where(w=>w.isActiveAndEnabled))
            if(worker.agent==null||worker.avatar==null||worker.avatar.animator==null||worker.stations==null||worker.stations.Length==0||worker.stations.Any(t=>t==null))essentials.Add("Invalid district worker references "+PathOf(worker.transform));
        foreach(var worker in Object.FindObjectsByType<IslandSlumWorker>().Where(w=>w.isActiveAndEnabled))
            if(worker.agent==null||worker.avatar==null||worker.village==null||worker.village.stations==null||worker.village.stations.Length==0||worker.village.stations.Any(t=>t==null))essentials.Add("Invalid Slum worker references "+PathOf(worker.transform));
        if(gaps==null||gaps.navigationFingerprint!=IslandGapLandscapePass.NavFingerprint())essentials.Add("Landscape record/navigation fingerprint mismatch");
        var cameras=nodes.SelectMany(t=>t.GetComponents<Camera>()).Where(c=>c.isActiveAndEnabled).ToArray();
        var listeners=nodes.SelectMany(t=>t.GetComponents<AudioListener>()).Where(c=>c.isActiveAndEnabled).ToArray();
        if(cameras.Length!=1||listeners.Length!=1)essentials.Add("Active cameras/listeners "+cameras.Length+"/"+listeners.Length);
        File.WriteAllLines(Report+"/MissingScripts.txt",missing);File.WriteAllLines(Report+"/RenderIssues.txt",render);File.WriteAllLines(Report+"/RigIssues.txt",rig);File.WriteAllLines(Report+"/LODIssues.txt",lod);File.WriteAllLines(Report+"/InvalidTransforms.txt",invalid);File.WriteAllLines(Report+"/EssentialReferences.txt",essentials);
        File.WriteAllLines(Report+"/Audit.txt",new[]{"Read-only saved production scene audit "+DateTime.Now.ToString("O"),"Scene="+scene.path,"Objects="+nodes.Length,"MissingScripts total="+missingTotal+" active="+missingActive,"RenderIssues total="+render.Count+" active="+renderActive,"RigIssues total="+rig.Count+" active="+rigActive,"LODIssues="+lod.Count,"InvalidTransforms="+invalid.Count,"EssentialReferenceIssues="+essentials.Count,"ActiveCameras="+cameras.Length+" ActiveListeners="+listeners.Length,"Doors="+Object.FindObjectsByType<IssumDoor>().Length+" IssumResidents="+Object.FindObjectsByType<IssumResident>().Length+" DistrictWorkers="+Object.FindObjectsByType<IslandDistrictWorker>().Length,"SceneUnchanged="+!scene.isDirty,"No scene/object/source changes performed."});
    }
}
