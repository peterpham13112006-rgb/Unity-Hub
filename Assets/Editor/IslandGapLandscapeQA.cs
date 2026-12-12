using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using IslandLife;
using IslandSurvival.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Tests only the saved production scene, with an isolated save and the existing player/worker for collision checks.
[InitializeOnLoad] public static class IslandGapLandscapeQA
{
    const string Report="SketchfabReports/GapLandscape",Key="IslandLife.GapLandscape.QA",Suffix=".gap-landscape-qa";
    static readonly List<string> log=new();static readonly List<Vector3> protectedPoints=new();static readonly List<Segment> protectedRoads=new();
    static readonly RaycastHit[] rayHits=new RaycastHit[64];
    [Serializable]struct Segment{public Vector3 a,b;public float width;}
    [Serializable]sealed class Protection{public Vector3[] points;public Segment[] roads;}
    sealed class Surface{public MeshCollider collider;public Color[] colors;public int[] triangles;public bool colored,soil;}
    static Surface[] surfaces;
    static FirstDay day;static IslandGapLandscapeRecord record;static IslandSettlementRevision settlement;static IslandExpeditionContracts quests;
    static MeshCollider[] ground;static CharacterController capsule;static PlayerController motion;static IslandDistrictWorker driven;static NavMeshAgent drivenAgent;
    static CapsuleCollider testedTrunk;static Vector3 actorStart,actorGoal,oldAgentPosition;static NavMeshPath detour;
    static int stage,errors,region,lastFrame,movementFrames;static double start,at;static float moved,minTreeDistance;static bool finished,driverWasEnabled;
    [Serializable]sealed class Pose{public Vector3 point;public float minute;}
    static IslandGapLandscapeQA(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=Mode;}
    static void Poll()
    {
        string request=Report+"/QA.request";if(!File.Exists(request)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(File.ReadAllText(request).Trim()!="Test")return;File.Delete(request);try{Run();}catch(Exception ex){Directory.CreateDirectory(Report);File.WriteAllText(Report+"/QAFailure.txt",ex.ToString());Debug.LogException(ex);}
    }
    public static void Run()
    {
        Need(!EditorApplication.isPlayingOrWillChangePlaymode,"Need Edit Mode");var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();Need(scene.path=="Assets/Scenes/IslandLifeFinal.unity"&&!scene.isDirty,"Need saved original main scene");
        var saved=Object.FindAnyObjectByType<IslandGapLandscapeRecord>();Need(saved!=null&&saved.areas.Length==6&&saved.anchors.Length>600,"Reviewed additive scenery record missing");
        Need(saved.navigationFingerprint==IslandGapLandscapePass.NavFingerprint(),"Original baked navigation file fingerprint changed");
        Need(Object.FindObjectsByType<Collider>().Length==saved.originalColliderCount+saved.treeColliders.Length,"Unexpected saved collider changes");
        Need(Object.FindObjectsByType<IssumDoor>().Length==saved.originalDoorCount&&Object.FindObjectsByType<IssumResident>().Length==saved.originalResidents,"Saved doors/residents changed");
        day=Object.FindAnyObjectByType<FirstDay>();settlement=Object.FindAnyObjectByType<IslandSettlementRevision>();quests=day.GetComponent<IslandExpeditionContracts>();BuildProtection();
        SessionState.SetString(Key+".Protection",JsonUtility.ToJson(new Protection{points=protectedPoints.ToArray(),roads=protectedRoads.ToArray()}));
        Directory.CreateDirectory(Report);Snapshot("Real",FirstDay.FinalSaveKey);Snapshot("Isolated",FirstDay.FinalSaveKey+Suffix);SessionState.SetString(Key+".NPC",Residents());
        SessionState.SetString(Key+".Suffix",SessionState.GetString("IslandLife.Final.SaveSuffix",""));SessionState.SetBool(Key+".OldTest",SessionState.GetBool("IslandLife.Final.PlayTest",false));SessionState.SetBool(Key+".Background",Application.runInBackground);
        var original=Object.FindAnyObjectByType<FirstDay>();if(original!=null)SessionState.SetString(Key+".Pose",JsonUtility.ToJson(new Pose{point=original.notes.player.position,minute=original.atmosphere.Minutes}));
        PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+Suffix);SessionState.SetString("IslandLife.Final.SaveSuffix",Suffix);SessionState.SetBool("IslandLife.Final.PlayTest",false);SessionState.SetBool(Key,true);EditorApplication.ExecuteMenuItem("Window/General/Game");EditorApplication.EnterPlaymode();
    }
    static void Snapshot(string label,string key){SessionState.SetBool(Key+label+"Had",PlayerPrefs.HasKey(key));SessionState.SetString(Key+label,PlayerPrefs.GetString(key,""));}
    static bool Match(string label,string key)=>PlayerPrefs.HasKey(key)==SessionState.GetBool(Key+label+"Had",false)&&PlayerPrefs.GetString(key,"")==SessionState.GetString(Key+label,"");
    static void Restore(string label,string key){if(SessionState.GetBool(Key+label+"Had",false))PlayerPrefs.SetString(key,SessionState.GetString(Key+label,""));else PlayerPrefs.DeleteKey(key);}
    static void Mode(PlayModeStateChange value)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(value==PlayModeStateChange.EnteredPlayMode){stage=errors=region=movementFrames=0;lastFrame=-1;finished=false;start=at=EditorApplication.timeSinceStartup;log.Clear();Application.logMessageReceived+=Observe;EditorApplication.update+=Tick;Application.runInBackground=true;}
        if(value==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Application.logMessageReceived-=Observe;Restore("Real",FirstDay.FinalSaveKey);Restore("Isolated",FirstDay.FinalSaveKey+Suffix);PlayerPrefs.Save();Application.runInBackground=SessionState.GetBool(Key+".Background",false);if(!finished)File.AppendAllText(Report+"/Play.txt","\nInterrupted; profiles restored.\n");}
        if(value==PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetString("IslandLife.Final.SaveSuffix",SessionState.GetString(Key+".Suffix",""));SessionState.SetBool("IslandLife.Final.PlayTest",SessionState.GetBool(Key+".OldTest",false));
            var original=Object.FindAnyObjectByType<FirstDay>();bool pose=true;string json=SessionState.GetString(Key+".Pose","");if(original!=null&&!string.IsNullOrEmpty(json)){var p=JsonUtility.FromJson<Pose>(json);pose=Vector3.Distance(p.point,original.notes.player.position)<.001f&&Mathf.Abs(p.minute-original.atmosphere.Minutes)<.001f;}
            File.WriteAllText(Report+"/Restoration.txt","EditorPlaying="+EditorApplication.isPlaying+"\nRealProfileRestored="+Match("Real",FirstDay.FinalSaveKey)+"\nPreviousIsolatedProfileRestored="+Match("Isolated",FirstDay.FinalSaveKey+Suffix)+"\nEditorPlayerAndClockRestored="+pose+"\nSerializedNPCJobHomeWorkAssignmentsRestored="+(Residents()==SessionState.GetString(Key+".NPC",""))+"\nSaveSuffixRestored="+(SessionState.GetString("IslandLife.Final.SaveSuffix","")==SessionState.GetString(Key+".Suffix",""))+"\n");SessionState.EraseBool(Key);
        }
    }
    static void Observe(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert){errors++;log.Add(message+" | "+stack);}}
    static void Need(bool condition,string reason){if(!condition)throw new InvalidOperationException(reason);}
    static string PathOf(Transform t)=>t==null?"-":t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
    static string Residents()=>string.Join("\n",Object.FindObjectsByType<IssumResident>().OrderBy(r=>r.identity).Select(r=>r.identity+"|"+r.job+"|"+PathOf(r.home)+"|"+PathOf(r.work)));
    static void Next(int value){stage=value;at=EditorApplication.timeSinceStartup;File.WriteAllText(Report+"/QAState.txt","Stage="+stage+" Region="+region+" Time="+DateTime.Now);}
    static void Playing(){Time.timeScale=1;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
    static Vector3 Feet=>capsule.transform.TransformPoint(capsule.center)-Vector3.up*capsule.height*.5f;
    static void Place(Vector3 feet){capsule.enabled=false;capsule.transform.position+=feet-Feet;capsule.enabled=true;Physics.SyncTransforms();}
    static float Flat(Vector3 a,Vector3 b)=>Vector3.ProjectOnPlane(a-b,Vector3.up).magnitude;
    static float SegmentDistance(Vector3 point,Vector3 a,Vector3 b){var d=Vector3.ProjectOnPlane(b-a,Vector3.up);float t=Mathf.Clamp01(Vector3.Dot(Vector3.ProjectOnPlane(point-a,Vector3.up),d)/Mathf.Max(.00001f,d.sqrMagnitude));return Vector3.ProjectOnPlane(point-a-d*t,Vector3.up).magnitude;}
    static void Add(Transform t){if(t!=null)protectedPoints.Add(t.position);}
    static void BuildProtection()
    {
        protectedPoints.Clear();protectedRoads.Clear();var expansion=Object.FindAnyObjectByType<IslandArchipelagoExpansion>();
        foreach(var d in expansion.districts){protectedRoads.Add(new Segment{a=d.originalLanding,b=new Vector3(d.center.x,6.38f,d.center.z),width=1.2f});foreach(var t in d.stations)Add(t);}
        foreach(var d in settlement.districts){for(int i=1;i<d.street.Length;i++)if(Flat(d.street[i-1],d.street[i])<6.5f)protectedRoads.Add(new Segment{a=d.street[i-1],b=d.street[i],width=.88f});foreach(var h in d.homes)Add(h.Find("DoorOutside"));if(d.landmark!=null)Add(d.landmark.Find("ServicePoint"));}
        foreach(var door in Object.FindObjectsByType<IssumDoor>()){protectedPoints.Add(door.threshold);protectedRoads.Add(new Segment{a=door.threshold,b=door.threshold+Vector3.ProjectOnPlane(door.outward,Vector3.up).normalized*1.7f,width=.85f});}
        Add(day.guide);Add(day.dockmaster);Add(day.beacon);Add(day.fishingTeacher);Add(day.fishMerchant);Add(day.fishingSpot);foreach(var t in day.cargo??Array.Empty<Transform>())Add(t);foreach(var t in day.discoveries??Array.Empty<Transform>())Add(t);foreach(var t in day.notes.landingPoints)Add(t);
        if(day.nightwatch!=null){Add(day.nightwatch.bed);Add(day.nightwatch.wakePoint);foreach(var l in day.nightwatch.lanterns)Add(l.point);}
        foreach(var q in quests.regions){Add(q.basePoint);foreach(var c in q.contracts)foreach(var s in c.steps)Add(s.point);}
        foreach(var resident in Object.FindObjectsByType<IssumResident>()){Add(resident.home);Add(resident.work);}
    }
    static bool GroundAt(Vector3 p,out Vector3 point,out Vector3 normal)
    {
        point=p;normal=Vector3.up;float top=float.NegativeInfinity;
        foreach(var floor in ground)
        {
            var bounds=floor.bounds;if(p.x<bounds.min.x||p.x>bounds.max.x||p.z<bounds.min.z||p.z>bounds.max.z)continue;
            if(floor.Raycast(new Ray(new Vector3(p.x,70,p.z),Vector3.down),out var hit,90)&&hit.point.y>top){top=hit.point.y;point=hit.point;normal=hit.normal;}
        }
        return top>float.NegativeInfinity;
    }
    static bool PaintedRoad(Vector3 p)
    {
        float top=float.NegativeInfinity;bool road=false;
        foreach(var surface in surfaces)
        {
            var floor=surface.collider;var bounds=floor.bounds;if(p.x<bounds.min.x||p.x>bounds.max.x||p.z<bounds.min.z||p.z>bounds.max.z)continue;
            if(!floor.Raycast(new Ray(new Vector3(p.x,70,p.z),Vector3.down),out var hit,90)||hit.point.y<5.35f||hit.point.y>30||hit.point.y<top+.0001f)continue;
            top=hit.point.y;road=surface.soil;int index=hit.triangleIndex*3;
            if(surface.colored&&index>=0&&index+2<surface.triangles.Length)
            {int a=surface.triangles[index],b=surface.triangles[index+1],c=surface.triangles[index+2];if(a<surface.colors.Length&&b<surface.colors.Length&&c<surface.colors.Length)road=(surface.colors[a].r+surface.colors[b].r+surface.colors[c].r)/3>.28f;}
        }
        return road;
    }
    static void CheckAnchors()
    {
        // Use saved Editor work targets. The existing merchant may legitimately rebind its counter in Start.
        var protection=JsonUtility.FromJson<Protection>(SessionState.GetString(Key+".Protection",""));Need(protection!=null,"Missing original protection snapshot");protectedPoints.Clear();protectedPoints.AddRange(protection.points);protectedRoads.Clear();protectedRoads.AddRange(protection.roads);
        int treeIndex=0;float minimumTarget=float.PositiveInfinity,minimumRoad=float.PositiveInfinity;
        foreach(var anchor in record.anchors)
        {
            Need(anchor!=null&&anchor.region>=0&&anchor.region<6&&anchor.radius>0&&anchor.height>0,"Bad anchor metadata");
            Need(GroundAt(anchor.point,out var point,out var normal)&&Mathf.Abs(point.y-anchor.point.y)<.025f&&normal.y>.84f,"Floating/underwater/steep anchor "+anchor.kind+" at "+anchor.point);
            bool tree=anchor.kind=="tree"||anchor.kind=="bamboo";float radius=tree?.9f:anchor.radius;
            foreach(var target in protectedPoints)if(Mathf.Abs(anchor.point.y-target.y)<2){float gap=Flat(anchor.point,target)-(1.45f+radius);minimumTarget=Mathf.Min(minimumTarget,gap);Need(gap>-.012f,"Scenery covers protected door/quest/work target: "+anchor.kind+" at "+anchor.point+" target="+target+" clearance="+gap);}
            float roadRadius=tree?Mathf.Max(record.treeBounds[treeIndex].extents.x,record.treeBounds[treeIndex].extents.z):anchor.radius;
            foreach(var route in protectedRoads)if(Mathf.Abs(anchor.point.y-Mathf.Lerp(route.a.y,route.b.y,.5f))<5){float gap=SegmentDistance(anchor.point,route.a,route.b)-(route.width+roadRadius);minimumRoad=Mathf.Min(minimumRoad,gap);Need(gap>-.012f,"Scenery extends into protected street/door approach: "+anchor.kind+" at "+anchor.point+" clearance="+gap);}
            float edge=.65f+roadRadius;foreach(var offset in new[]{Vector3.zero,Vector3.right*edge,Vector3.left*edge,Vector3.forward*edge,Vector3.back*edge})Need(!PaintedRoad(anchor.point+offset),"Scenery extends over an original painted ground path "+anchor.kind+" at "+anchor.point);
            if(tree)treeIndex++;
        }
        Need(treeIndex==record.treeColliders.Length,"Tree anchor/collider count differs");
        foreach(var area in record.areas)
        {
            var local=record.anchors.Where(a=>a.region==area.region).ToArray();Need(area.patches>=10&&local.Count(a=>a.kind!="tree"&&a.kind!="bamboo")>=100,"Region lacks safe visual detail "+area.name);
            int count=0,oldCount=0;
            for(int i=0;i<record.originalSurveyPoints.Length;i++)if(record.originalSurveyRegions[i]==area.region)
            {
                var p=record.originalSurveyPoints[i];bool covered=local.Any(a=>Mathf.Abs(a.point.y-p.y)<.65f&&Flat(a.point,p)<Mathf.Min(.35f,a.radius)+.70f);
                if(covered){count++;if(!record.originalSurveyAnnex[i])oldCount++;}
            }
            Need(count==area.coveredCells&&oldCount==area.originalCoveredCells,"Coverage count not supported by actual placed anchors "+area.name);log.Add("PASS "+area.name+" patches="+area.patches+" trees="+area.trees+" anchors="+local.Length+" audited cells near actual details="+count+"/"+area.surveyCells+" original land="+oldCount+"/"+area.originalSurveyCells);
        }
        log.Add("PASS every "+record.anchors.Length+" anchor grounded; protected road/door/quest/workspace margins; minimum extra target margin="+minimumTarget.ToString("F3")+" road margin="+minimumRoad.ToString("F3"));
    }
    static void CheckRenderingAndTrees()
    {
        var renderers=record.GetComponentsInChildren<MeshRenderer>();Need(renderers.Length>0,"No visible new scenery");var owners=new Dictionary<Renderer,int>();
        foreach(var group in record.GetComponentsInChildren<LODGroup>())
        {
            Need(group.enabled,"Disabled new LODGroup");var levels=group.GetLODs();Need(levels.Length>0&&levels.All(l=>l.renderers.Length>0&&l.renderers.All(r=>r!=null)),"Empty LOD renderers");
            foreach(var r in levels.SelectMany(l=>l.renderers).Distinct()){owners.TryGetValue(r,out int n);owners[r]=n+1;}
        }
        foreach(var renderer in renderers)
        {
            Need(renderer.enabled&&renderer.GetComponent<MeshFilter>()?.sharedMesh!=null,"Missing scenery mesh");Need(owners.TryGetValue(renderer,out int n)&&n==1,"Renderer belongs to zero/multiple LODGroups "+PathOf(renderer.transform));
            foreach(var material in renderer.sharedMaterials)Need(material!=null&&material.shader!=null&&material.shader.isSupported&&!ShaderUtil.ShaderHasError(material.shader),"Broken scenery material "+renderer.name);
        }
        Need(record.treeColliders.Length>0&&record.treeColliders.Length<=46&&record.treeColliders.Length==record.treeCarvers.Length&&record.treeColliders.Length==record.treeBounds.Length,"Unexpected physical trunk/carver totals");
        Need(record.GetComponentsInChildren<Collider>().Length==record.treeColliders.Length,"Low decorative grass/flowers have physical colliders");
        for(int i=0;i<record.treeColliders.Length;i++)
        {
            var trunk=record.treeColliders[i];var carve=record.treeCarvers[i];Need(trunk!=null&&trunk.enabled&&!trunk.isTrigger&&trunk.radius>=.044f&&trunk.radius<=.076f&&trunk.height>=.49f&&trunk.height<=.86f,"Invalid sparse trunk "+i);
            // Unity's obstacle inspector displays capsule full height as 2*m_Extents.y.
            // In this installed 6000.6 SDK the public height getter returns the stored half extent.
            float fullHeight=float.NaN;Vector3 nativeExtents=Vector3.zero;
            if(carve!=null)
            {
                using(var serialized=new SerializedObject(carve))
                {var extents=serialized.FindProperty("m_Extents");if(extents!=null){nativeExtents=extents.vector3Value;fullHeight=2*Mathf.Abs(nativeExtents.y);}}
            }
            float bottom=carve!=null?carve.center.y-fullHeight*.5f:float.NaN,top=carve!=null?carve.center.y+fullHeight*.5f:float.NaN;
            float trunkBottom=trunk.center.y-trunk.height*.5f,trunkTop=trunk.center.y+trunk.height*.5f;
            bool matched=carve!=null&&carve.enabled&&carve.carving&&carve.carveOnlyStationary&&carve.shape==NavMeshObstacleShape.Capsule&&carve.radius>=trunk.radius-.0001f&&nativeExtents.x>=trunk.radius-.0001f&&nativeExtents.z>=trunk.radius-.0001f&&float.IsFinite(fullHeight)&&Mathf.Abs(fullHeight-trunk.height)<.001f&&Vector3.Distance(carve.center,trunk.center)<.001f&&Mathf.Abs(bottom-trunkBottom)<.001f&&Mathf.Abs(top-trunkTop)<.001f;
            if(!matched)
            {
                log.Add("DIAG trunk "+i+" path="+PathOf(trunk.transform)+" enabled="+trunk.enabled+" active="+trunk.gameObject.activeInHierarchy+" radius="+trunk.radius.ToString("F6")+" height="+trunk.height.ToString("F6")+" center="+trunk.center.ToString("F6")+" position="+trunk.transform.position.ToString("F6")+" rotation="+trunk.transform.eulerAngles.ToString("F3")+" scale="+trunk.transform.lossyScale.ToString("F6"));
                log.Add(carve==null?"DIAG carver "+i+" NULL":"DIAG carver "+i+" path="+PathOf(carve.transform)+" enabled="+carve.enabled+" active="+carve.gameObject.activeInHierarchy+" carving="+carve.carving+" carveOnlyStationary="+carve.carveOnlyStationary+" shape="+carve.shape+" radius="+carve.radius.ToString("F6")+" heightGetter="+carve.height.ToString("F6")+" nativeExtents="+nativeExtents.ToString("F6")+" fullHeight="+fullHeight.ToString("F6")+" bottom/top="+bottom+"/"+top+" trunkBottom/top="+trunkBottom+"/"+trunkTop+" center="+carve.center.ToString("F6")+" stationarySeconds="+carve.carvingTimeToStationary+" moveThreshold="+carve.carvingMoveThreshold+" position="+carve.transform.position.ToString("F6")+" rotation="+carve.transform.eulerAngles.ToString("F3")+" scale="+carve.transform.lossyScale.ToString("F6"));
            }
            Need(matched,"Trunk lacks matching stationary carver "+i+"; see actual component diagnostics above");
            Need(Vector3.Dot(trunk.transform.up,Vector3.up)>.999f&&carve.transform==trunk.transform,"Tree trunk tilted or carver not aligned "+i);
            for(int j=0;j<i;j++){Need(!record.treeBounds[i].Intersects(record.treeBounds[j]),"New tree crowns overlap "+i+" / "+j);Need(Flat(trunk.transform.position,record.treeColliders[j].transform.position)>3.08f,"Tree trunks no longer sparse "+i+" / "+j);}
        }
        log.Add("PASS supported materials, exactly one LOD controller per renderer, "+record.treeColliders.Length+" thin physical trunks/stationary carvers; no crown overlaps and no ground-cover collisions");
    }
    static NavMeshQueryFilter Filter=>new NavMeshQueryFilter{agentTypeID=settlement.districts[0].navigation.agentTypeID,areaMask=NavMesh.AllAreas};
    static Vector3 Nav(Vector3 p,float radius=.6f){Need(NavMesh.SamplePosition(p,out var hit,radius,Filter)&&Mathf.Abs(hit.position.y-p.y)<.4f,"No nearby walkable ground "+p);return hit.position;}
    static void CheckPaths()
    {
        var path=new NavMeshPath();int homes=0,steps=0;
        foreach(var district in settlement.districts)
        {
            var arrival=Nav(district.arrival,.8f);
            foreach(var home in district.homes){var outside=home.Find("DoorOutside");Need(outside!=null,"Missing home entrance");var target=Nav(outside.position);Need(NavMesh.CalculatePath(arrival,target,Filter,path)&&path.status==NavMeshPathStatus.PathComplete,"New carving blocks home "+district.name+" / "+home.name);homes++;}
            var contract=quests.regions[district.index];var camp=Nav(contract.basePoint.position);
            Need(NavMesh.CalculatePath(arrival,camp,Filter,path)&&path.status==NavMeshPathStatus.PathComplete,"Carving blocks job board "+district.name);
            foreach(var mission in contract.contracts)foreach(var step in mission.steps){var target=Nav(step.point.position);Need(NavMesh.CalculatePath(camp,target,Filter,path)&&path.status==NavMeshPathStatus.PathComplete,"Carving blocks contract step "+district.name+" / "+step.label);steps++;}
        }
        Need(homes==300&&steps>=60,"Missing house/quest route checks");log.Add("PASS after stationary carving: all "+homes+" home entrances and all "+steps+" contract work-step points reachable on actual NavMesh");
    }
    static void CheckResidents()
    {
        Need(Object.FindObjectsByType<IssumResident>().Length==100&&Object.FindObjectsByType<IslandSlumWorker>().Length==6&&Object.FindObjectsByType<IslandDistrictWorker>().Length==12,"Existing100+6+12 populations changed");
        var expected=SessionState.GetString(Key+".NPC","").Split('\n').Select(line=>line.Split('|')).ToDictionary(p=>p[0]);
        foreach(var resident in Object.FindObjectsByType<IssumResident>())
        {
            Need(expected.TryGetValue(resident.identity,out var values)&&values[1]==resident.job.ToString()&&values[2]==PathOf(resident.home),"Existing resident identity/job/home changed "+resident.identity);
            if(values[3]!=PathOf(resident.work)){var work=resident.GetComponentInChildren<IslandResidentWork>();Need(resident.job==ResidentJob.Merchant&&work!=null&&work.ShopBound&&resident.work!=null&&resident.work.name.StartsWith("Điểm bán hàng tại chợ •"),"Unexpected workplace change "+resident.identity);}
        }
        log.Add("PASS 100 Issum +6 Slum +12 district workers retained; original identity/job/home and work assignment preserved except existing merchant BindShop runtime binding");
    }
    static bool ChooseTreeDetour()
    {
        var workers=Object.FindObjectsByType<IslandDistrictWorker>().Where(w=>w.agent!=null&&w.agent.enabled&&w.agent.isOnNavMesh&&w.agent.updatePosition).ToArray();if(workers.Length==0)return false;
        foreach(var trunk in record.treeColliders)for(int i=0;i<8;i++)
        {
            float a=i*Mathf.PI/4;var axis=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var center=trunk.transform.position;
            if(!GroundAt(center+axis*.80f,out var sideA,out _)||!GroundAt(center-axis*.80f,out var sideB,out _)||Mathf.Abs(sideA.y-sideB.y)>.16f)continue;
            if(!NavMesh.SamplePosition(sideA,out var p,.18f,Filter)||!NavMesh.SamplePosition(sideB,out var q,.18f,Filter)||Flat(p.position,sideA)>.10f||Flat(q.position,sideB)>.10f)continue;
            var path=new NavMeshPath();if(!NavMesh.CalculatePath(p.position,q.position,Filter,path)||path.status!=NavMeshPathStatus.PathComplete||path.corners.Length<3)continue;
            float min=float.PositiveInfinity;for(int k=1;k<path.corners.Length;k++)min=Mathf.Min(min,SegmentDistance(center,path.corners[k-1],path.corners[k]));if(min<trunk.radius+.025f)continue;
            int overlap=Physics.OverlapCapsuleNonAlloc(p.position+Vector3.up*.12f,p.position+Vector3.up*.34f,.10f,new Collider[12],~(1<<2),QueryTriggerInteraction.Ignore);if(overlap>0)continue;
            testedTrunk=trunk;actorStart=p.position;actorGoal=q.position;detour=path;driven=workers.OrderBy(w=>(w.transform.position-center).sqrMagnitude).First();drivenAgent=driven.agent;return true;
        }
        return false;
    }
    static void PhysicalTrunkCheck()
    {
        Place(actorStart);var axis=Vector3.ProjectOnPlane(actorGoal-actorStart,Vector3.up).normalized;int sides=0;
        Need(testedTrunk.Raycast(new Ray(actorStart+Vector3.up*.22f,axis),out _,1.7f),"Selected physical trunk does not intercept crossing ray");
        for(int i=0;i<80;i++){var flags=capsule.Move(axis*.025f+Vector3.down*.010f);if((flags&CollisionFlags.Sides)!=0)sides++;}
        float d=Flat(Feet,testedTrunk.transform.position);Need(sides>0&&d>testedTrunk.radius+capsule.radius*.55f&&Flat(Feet,actorGoal)>.22f,"Real CharacterController passed through trunk, sideFlags="+sides+" distance="+d);
        log.Add("PASS actual CharacterController crossing attempt blocked by new trunk; side collision frames="+sides+" remaining to opposite side="+Flat(Feet,actorGoal).ToString("F2"));
        Place(day.notes.landingPoints[0].position);
    }
    static void Tick()
    {
        try
        {
            double elapsed=EditorApplication.timeSinceStartup-at;Need(EditorApplication.timeSinceStartup-start<150,"Landscape QA timeout stage="+stage);
            if(stage==0)
            {
                if(elapsed<2)return;day=Object.FindAnyObjectByType<FirstDay>();Need(day!=null,"Missing FirstDay");typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(day,new object[]{false});Playing();day.atmosphere.townClock.currentMinute=600;
                record=Object.FindAnyObjectByType<IslandGapLandscapeRecord>();settlement=Object.FindAnyObjectByType<IslandSettlementRevision>();quests=day.GetComponent<IslandExpeditionContracts>();Need(record!=null&&settlement!=null&&quests!=null,"Missing real world record");
                capsule=day.notes.player.GetComponent<CharacterController>();motion=day.notes.player.GetComponent<PlayerController>();motion.enabled=false;ground=Object.FindObjectsByType<MeshCollider>().Where(c=>c.enabled&&c.sharedMesh!=null&&IslandRegionContext.IsGroundSurface(c)).ToArray();Need(ground.Length>=12,"Missing original physical land");
                var expansion=Object.FindAnyObjectByType<IslandArchipelagoExpansion>();var annexes=new HashSet<MeshCollider>(expansion.districts.Select(d=>d.terrain));
                surfaces=ground.Select(c=>{var renderer=c.GetComponent<Renderer>();var material=renderer!=null?renderer.sharedMaterial:null;return new Surface{collider=c,colors=c.sharedMesh.colors,triangles=c.sharedMesh.triangles,colored=annexes.Contains(c)||c.name=="Đường nối liên tục • có collider thật"||material!=null&&material.HasProperty("_UseColor")&&material.GetFloat("_UseColor")>.5f,soil=material!=null&&material.HasProperty("_GroundMode")&&material.GetFloat("_GroundMode")<.5f};}).ToArray();Next(1);return;
            }
            if(stage==1&&elapsed>.7){CheckAnchors();CheckRenderingAndTrees();CheckPaths();CheckResidents();Need(ChooseTreeDetour(),"No physical tree with a complete curved NavMesh detour fixture");PhysicalTrunkCheck();driverWasEnabled=driven.enabled;oldAgentPosition=driven.transform.position;driven.enabled=false;Need(drivenAgent.Warp(actorStart)&&drivenAgent.SetPath(detour),"Cannot drive existing worker along tree detour");drivenAgent.isStopped=false;moved=0;minTreeDistance=float.PositiveInfinity;actorStart=driven.transform.position;Next(2);return;}
            if(stage==2)
            {
                if(lastFrame==Time.frameCount)return;lastFrame=Time.frameCount;float distance=Flat(driven.transform.position,testedTrunk.transform.position);minTreeDistance=Mathf.Min(minTreeDistance,distance);moved+=Vector3.Distance(driven.transform.position,actorStart);actorStart=driven.transform.position;if(drivenAgent.velocity.sqrMagnitude>.001f)movementFrames++;
                float bodyClearance=testedTrunk.radius+drivenAgent.radius*.85f;
                Need(distance>=bodyClearance-.006f,"Existing AI body intersected trunk: centerDistance="+distance.ToString("F4")+" required="+bodyClearance.ToString("F4")+" trunkRadius="+testedTrunk.radius+" agentRadius="+drivenAgent.radius);
                if(Flat(driven.transform.position,actorGoal)>.17f){Need(elapsed<12,"Existing AI did not complete carved tree detour; remaining="+Flat(driven.transform.position,actorGoal));return;}
                Need(moved>.9f&&movementFrames>3,"No actual multi-frame NavMesh AI movement around trunk");log.Add("PASS actual existing worker traversed carved detour "+moved.ToString("F2")+"m over "+movementFrames+" moving frames; nearest tree center="+minTreeDistance.ToString("F3"));drivenAgent.ResetPath();drivenAgent.Warp(oldAgentPosition);driven.enabled=driverWasEnabled;driven=null;Next(3);return;
            }
            if(stage==3&&elapsed>.3)
            {
                if(region==0)day.atmosphere.playerView.GetComponent<IssumVillageCamera>().SetMode(2);
                var local=record.anchors.Where(a=>a.region==region&&a.kind!="tree"&&a.kind!="bamboo").ToArray();var garden=local.OrderByDescending(a=>local.Count(b=>Flat(a.point,b.point)<1.5f)).First();
                Photo("Garden-"+region,garden.point+Vector3.up*.08f,1.65f,.78f);
                var tree=record.anchors.FirstOrDefault(a=>a.region==region&&(a.kind=="tree"||a.kind=="bamboo"));var target=tree!=null?tree.point+Vector3.up*.7f:garden.point+Vector3.up*.25f;Photo("Grove-street-"+region,target,4.6f,1.6f);
                if(++region<6){Next(3);return;}Next(4);return;
            }
            if(stage==4&&elapsed>.3)
            {
                var views=day.atmosphere.playerView.GetComponent<IssumVillageCamera>();var seen=new HashSet<IssumVillageCamera.Mode>();for(int i=0;i<3;i++){views.NextMode();seen.Add(views.Current);}Need(seen.Count==3,"Three G view modes changed");Need(Object.FindObjectsByType<Camera>().Count(c=>c.isActiveAndEnabled)==1&&Object.FindObjectsByType<AudioListener>().Count(l=>l.isActiveAndEnabled)==1,"Extra active camera/listener");Need(IslandGapLandscapePass.NavFingerprint()==record.navigationFingerprint,"Original baked NavMesh file changed during Play");Need(Match("Real",FirstDay.FinalSaveKey),"Real user save changed");Need(errors==0,"Runtime errors="+errors);End(true);
            }
        }
        catch(Exception ex){log.Add(ex.ToString());End(false);}
    }
    static void Photo(string name,Vector3 target,float radius,float eyeHeight)
    {
        var camera=day.atmosphere.playerView;var oldPosition=camera.transform.position;var oldRotation=camera.transform.rotation;float fov=camera.fieldOfView,near=camera.nearClipPlane;var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
        Vector3 chosen=target+new Vector3(-radius,eyeHeight,-radius);float best=float.PositiveInfinity;
        for(int i=0;i<12;i++)
        {
            float a=i*Mathf.PI/6;var candidate=target+new Vector3(Mathf.Cos(a)*radius,eyeHeight,Mathf.Sin(a)*radius);if(GroundAt(candidate,out var floor,out _))candidate.y=Mathf.Max(candidate.y,floor.y+.38f);
            if(Physics.CheckSphere(candidate,.075f,~(1<<2),QueryTriggerInteraction.Ignore))continue;var delta=target-candidate;int count=Physics.RaycastNonAlloc(candidate,delta.normalized,rayHits,delta.magnitude-.10f,~(1<<2),QueryTriggerInteraction.Ignore);float score=count*10+i*.01f;if(score<best){best=score;chosen=candidate;}
        }
        var rt=RenderTexture.GetTemporary(1280,800,24);Texture2D pixels=null;
        try{camera.fieldOfView=55;camera.nearClipPlane=.015f;camera.transform.SetPositionAndRotation(chosen,Quaternion.LookRotation(target-chosen));camera.targetTexture=rt;RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=rt});RenderTexture.active=rt;pixels=new Texture2D(1280,800,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,1280,800),0,0);pixels.Apply();File.WriteAllBytes(Report+"/"+name+".png",pixels.EncodeToPNG());}
        finally{if(pixels!=null)Object.DestroyImmediate(pixels);camera.targetTexture=oldTarget;RenderTexture.active=oldActive;RenderTexture.ReleaseTemporary(rt);camera.transform.SetPositionAndRotation(oldPosition,oldRotation);camera.fieldOfView=fov;camera.nearClipPlane=near;}
    }
    static void End(bool passed)
    {
        if(finished)return;finished=true;try{if(driven!=null){drivenAgent.ResetPath();drivenAgent.Warp(oldAgentPosition);driven.enabled=driverWasEnabled;}Time.timeScale=1;}
        finally{log.Add("Passed="+passed+"; RuntimeErrors="+errors+"; Stage="+stage+"; tests use saved main scene and original player/worker. No synthetic hardware input; runtime player/worker/camera poses revert on exit.");File.WriteAllLines(Report+"/Play.txt",log);EditorApplication.ExitPlaymode();}
    }
}
