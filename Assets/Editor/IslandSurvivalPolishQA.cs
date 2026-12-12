using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using IslandLife;
using IslandLife.UI;
using IslandSurvival.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Explicit Test requests only. Uses the saved production scene and restores the caller's profile/mode.
[InitializeOnLoad] public static class IslandSurvivalPolishQA
{
    const string Report="SketchfabReports/SurvivalPolish", Key="IslandLife.SurvivalPolish.QA", Suffix=".survival-polish-qa", ModeKey="IslandLife.PlayModes.v1";
    static readonly List<string> log=new();
    static readonly List<Vector3> path=new(64), markers=new(32);
    static FirstDay day; static CoastalFieldNotes notes; static IslandWorldMap map; static IslandMissionTrail trail;
    static IslandNightPack pack; static IssumNightwatch watch; static IslandExpeditionContracts contracts;
    static IslandResidentSocial careers; static IslandPlayModes modes; static IslandSettlementRevision settlement;
    static IslandArchipelagoExpansion expansion; static CharacterController capsule; static PlayerController motion;
    static int stage, region, jobIndex, hideIndex, errors, lastFrame, biteBefore, deathBefore;
    static double started, at; static float travelledBefore, healthBefore;
    static bool finished, observedAnimation, observedVelocity; static string storyBefore;
    static Vector3 outdoor, manualPin; static IssumDoor shelterDoor; static Transform shelterHome;
    static readonly Dictionary<Animator,float> animationStart=new();

    static IslandSurvivalPolishQA(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=Mode;}
    static void Poll()
    {
        string file=Report+"/QA.request";
        if(!File.Exists(file)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        if(File.ReadAllText(file).Trim()!="Test")return;
        File.Delete(file);
        try{Run();}catch(Exception ex){Directory.CreateDirectory(Report);File.WriteAllText(Report+"/QAFailure.txt",ex.ToString());Debug.LogException(ex);}
    }
    public static void Run()
    {
        Need(!EditorApplication.isPlayingOrWillChangePlaymode,"Need Edit Mode");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        Need(scene.path=="Assets/Scenes/IslandLifeFinal.unity"&&!scene.isDirty,"Need saved production main scene");
        Directory.CreateDirectory(Report);Snapshot("Real",FirstDay.FinalSaveKey);Snapshot("Isolated",FirstDay.FinalSaveKey+Suffix);
        SessionState.SetString(Key+".Suffix",SessionState.GetString("IslandLife.Final.SaveSuffix",""));
        SessionState.SetBool(Key+".OldTest",SessionState.GetBool("IslandLife.Final.PlayTest",false));
        SessionState.SetBool(Key+".HadMode",PlayerPrefs.HasKey(ModeKey));SessionState.SetInt(Key+".Mode",PlayerPrefs.GetInt(ModeKey,1));
        SessionState.SetBool(Key+".Background",Application.runInBackground);SessionState.SetBool(Key+".Finished",false);
        var editorDay=Object.FindAnyObjectByType<FirstDay>();
        if(editorDay!=null){SessionState.SetString(Key+".Position",JsonUtility.ToJson(new Position{point=editorDay.notes.player.position}));SessionState.SetFloat(Key+".Minute",editorDay.atmosphere.Minutes);}
        PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+Suffix);SessionState.SetBool("IslandLife.Final.PlayTest",false);
        SessionState.SetString("IslandLife.Final.SaveSuffix",Suffix);SessionState.SetBool(Key,true);
        EditorApplication.ExecuteMenuItem("Window/General/Game");EditorApplication.EnterPlaymode();
    }
    [Serializable] sealed class Position { public Vector3 point; }
    static void Snapshot(string label,string prefs){SessionState.SetBool(Key+"."+label+"Had",PlayerPrefs.HasKey(prefs));SessionState.SetString(Key+"."+label,PlayerPrefs.GetString(prefs,""));}
    static void RestorePrefs(string label,string prefs){if(SessionState.GetBool(Key+"."+label+"Had",false))PlayerPrefs.SetString(prefs,SessionState.GetString(Key+"."+label,""));else PlayerPrefs.DeleteKey(prefs);}
    static void Mode(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode)
        {stage=region=jobIndex=hideIndex=errors=0;lastFrame=-1;finished=false;started=at=EditorApplication.timeSinceStartup;log.Clear();Application.logMessageReceived+=Observe;EditorApplication.update+=Tick;Application.runInBackground=true;}
        if(state==PlayModeStateChange.ExitingPlayMode)
        {
            EditorApplication.update-=Tick;Application.logMessageReceived-=Observe;
            RestorePrefs("Real",FirstDay.FinalSaveKey);RestorePrefs("Isolated",FirstDay.FinalSaveKey+Suffix);
            if(SessionState.GetBool(Key+".HadMode",false))PlayerPrefs.SetInt(ModeKey,SessionState.GetInt(Key+".Mode",1));else PlayerPrefs.DeleteKey(ModeKey);
            PlayerPrefs.Save();Application.runInBackground=SessionState.GetBool(Key+".Background",false);
            if(!finished)File.AppendAllText(Report+"/Play.txt","\nInterrupted before completion; profile restoration still applied.\n");
        }
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetString("IslandLife.Final.SaveSuffix",SessionState.GetString(Key+".Suffix",""));
            SessionState.SetBool("IslandLife.Final.PlayTest",SessionState.GetBool(Key+".OldTest",false));
            var editorDay=Object.FindAnyObjectByType<FirstDay>();bool stateRestored=true;
            string position=SessionState.GetString(Key+".Position","");
            if(editorDay!=null&&!string.IsNullOrEmpty(position))stateRestored=Vector3.Distance(editorDay.notes.player.position,JsonUtility.FromJson<Position>(position).point)<.001f&&Mathf.Abs(editorDay.atmosphere.Minutes-SessionState.GetFloat(Key+".Minute",0))<.001f;
            File.WriteAllText(Report+"/Restoration.txt","EditorPlaying="+EditorApplication.isPlaying+"\nOriginalEditorPlayerAndClockRestored="+stateRestored+"\nSaveSuffixRestored="+(SessionState.GetString("IslandLife.Final.SaveSuffix","")==SessionState.GetString(Key+".Suffix",""))+"\nRealProfileRestored="+PrefsMatch("Real",FirstDay.FinalSaveKey)+"\nPlayModePreferenceRestored="+(PlayerPrefs.HasKey(ModeKey)==SessionState.GetBool(Key+".HadMode",false)&&PlayerPrefs.GetInt(ModeKey,1)==SessionState.GetInt(Key+".Mode",1))+"\n");
            SessionState.EraseBool(Key);
        }
    }
    static bool PrefsMatch(string label,string prefs)=>PlayerPrefs.HasKey(prefs)==SessionState.GetBool(Key+"."+label+"Had",false)&&PlayerPrefs.GetString(prefs,"")==SessionState.GetString(Key+"."+label,"");
    static void Observe(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert){errors++;log.Add(message+" | "+stack);}}
    static void Need(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    static object Call(string name,params object[] args)=>typeof(FirstDay).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(day,args);
    static void Next(int value){stage=value;at=EditorApplication.timeSinceStartup;lastFrame=-1;}
    static void Playing(){Time.timeScale=1;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
    static void At(Vector3 point){capsule.enabled=false;notes.player.position=point+Vector3.up*.012f;capsule.enabled=true;Physics.SyncTransforms();contracts.RefreshRegion();day.RefreshIslandMission();}
    static void Clock(float minute){day.atmosphere.townClock.currentMinute=minute;}
    static void Health(float value){var saved=watch.Saved;saved.health=value;watch.Restore(saved);}
    static void ScreenMode(string name){var type=typeof(FirstDay).GetNestedType("ScreenMode",BindingFlags.NonPublic);Call("ShowScreen",Enum.Parse(type,name));}
    static bool Approach(Transform target,Func<bool> action)
    {
        for(int i=0;i<16;i++){float a=i*Mathf.PI/8;var p=target.position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.48f;if(!NavMesh.SamplePosition(p,out var hit,.25f,NavMesh.AllAreas)||Mathf.Abs(hit.position.y-target.position.y)>.3f)continue;At(hit.position);if(action())return true;}return false;
    }
    static void TrailCheck(bool expectBoat)
    {
        map.RebuildRoute();trail.RefreshVisuals();bool boat,arrived;map.CopyCurrentWalkingLeg(path,out var target,out boat,out arrived);
        Need(boat==expectBoat&&trail.LeadsToBoat==boat,"Trail boat context differs from route");
        Need(path.Count>0||arrived,"No complete local NavMesh leg: "+map.RouteSummary);
        Need(Vector3.Distance(trail.CurrentTarget,target)<.02f,"Trail target is not first walking-leg end");
        trail.CopyVisibleMarkerPositions(markers);Need(markers.Count==trail.VisibleMarkerCount&&markers.Count<=32,"Marker pool/count invalid");
        float length=0;for(int i=1;i<path.Count;i++)length+=Vector3.Distance(path[i-1],path[i]);
        if(length>1.5f)Need(markers.Count>0,"Reachable route lacks ground markers, length="+length);
        int playerRegion=IslandRegionContext.RegionFor(notes.player.position);bool differentRegion=false;
        foreach(var p in markers)if(IslandRegionContext.RegionFor(p)!=playerRegion)differentRegion=true;
        int expectedPreview=Mathf.Min(trail.markerLimit,Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(length,trail.previewDistance)-.65f)/trail.spacing)+1));
        if(differentRegion||markers.Count<expectedPreview*.6f)TraceTrailGround(playerRegion,expectedPreview);
        var filter=new NavMeshQueryFilter{agentTypeID=watch.wolf.agentTypeID,areaMask=NavMesh.AllAreas};
        foreach(var p in markers)
        {
            Need(PlanarDistanceToPath(p,path)<.17f,"Marker left the actual first NavMesh corridor: "+p);
            Need(NavMesh.SamplePosition(p,out var nav,.22f,filter)&&Mathf.Abs(nav.position.y-p.y)<.17f&&Vector3.ProjectOnPlane(nav.position-p,Vector3.up).sqrMagnitude<.0256f,"Marker height is not on the real walkable NavMesh surface: "+p.ToString("F3"));
            Need(Physics.RaycastAll(p+Vector3.up*.08f,Vector3.down,.25f,~(1<<2),QueryTriggerInteraction.Ignore).Any(h=>!(h.collider is CharacterController)&&h.collider.GetComponentInParent<NavMeshAgent>()==null&&h.normal.y>.45f&&Mathf.Abs(p.y-h.point.y)<.06f),"Marker has no physical ground immediately beneath it: "+p.ToString("F3"));
            Need(p.y>5.2f,"Marker rendered at sea level");Need(IslandRegionContext.RegionFor(p)==playerRegion,"Marker region differs from player: marker="+p.ToString("F3")+" region="+IslandRegionContext.RegionFor(p)+" player="+notes.player.position.ToString("F3")+" region="+playerRegion+" boat="+boat+"; inspect DIAG route/ground before classifying a sea crossing");
        }
        log.Add("PASS trail region="+IslandRegionContext.RegionFor(notes.player.position)+" corners="+path.Count+" markers="+markers.Count+" boat="+boat+" length="+length.ToString("F2"));
    }
    static float PlanarDistanceToPath(Vector3 point,List<Vector3> corners)
    {point.y=0;float best=float.MaxValue;for(int i=1;i<corners.Count;i++){var a=corners[i-1];a.y=0;var b=corners[i];b.y=0;var d=b-a;float t=Mathf.Clamp01(Vector3.Dot(point-a,d)/Mathf.Max(.00001f,d.sqrMagnitude));best=Mathf.Min(best,Vector3.Distance(point,a+d*t));}return best;}
    static void TraceTrailGround(int playerRegion,int expectedPreview)
    {
        log.Add("DIAG route player="+notes.player.position.ToString("F3")+" region="+playerRegion+" target="+trail.CurrentTarget.ToString("F3")+" waypoint="+map.Waypoint.ToString("F3")+" markers="+markers.Count+" previewExpected="+expectedPreview);
        for(int i=0;i<path.Count;i++)log.Add("DIAG corner "+i+"="+path[i].ToString("F3")+" region="+IslandRegionContext.RegionFor(path[i]));
        foreach(var marker in markers)log.Add("DIAG marker="+marker.ToString("F3")+" region="+IslandRegionContext.RegionFor(marker)+" pathPlanarGap="+PlanarDistanceToPath(marker,path).ToString("F3"));
        var filter=new NavMeshQueryFilter{agentTypeID=watch.wolf.agentTypeID,areaMask=NavMesh.AllAreas};float travelled=0,next=.65f;
        for(int segment=1;segment<path.Count&&next<=trail.previewDistance;segment++)
        {
            var a=path[segment-1];var b=path[segment];float length=Vector3.Distance(a,b);if(length<.001f)continue;
            while(next<=travelled+length&&next<=trail.previewDistance)
            {
                var point=Vector3.Lerp(a,b,(next-travelled)/length);bool nav=NavMesh.SamplePosition(point,out var navHit,1.2f,filter);
                var physical=Physics.RaycastAll(point+Vector3.up*3,Vector3.down,7,~(1<<2),QueryTriggerInteraction.Ignore).Where(h=>!(h.collider is CharacterController)&&h.collider.GetComponentInParent<NavMeshAgent>()==null&&h.normal.y>.45f).OrderBy(h=>Mathf.Abs(h.point.y-point.y)).Take(3);
                string hits=string.Join(" | ",physical.Select(h=>h.collider.name+" y="+h.point.y.ToString("F3")+" dy="+(h.point.y-point.y).ToString("F3")+" normalY="+h.normal.y.ToString("F2")));
                log.Add("DIAG sample distance="+next.ToString("F2")+" cornerLerp="+point.ToString("F3")+" nav="+(nav?navHit.position.ToString("F3"):"none")+" navDeltaY="+(nav?(navHit.position.y-point.y).ToString("F3"):"n/a")+" surfaces="+hits);next+=trail.spacing;
            }
            travelled+=length;
        }
    }
    static void Hidden(string reason){trail.RefreshVisuals();Need(trail.VisibleMarkerCount==0&&!trail.BeaconVisible,"Trail not hidden during "+reason);log.Add("PASS trail hidden: "+reason);}
    static void Tick()
    {
        try
        {
            double elapsed=EditorApplication.timeSinceStartup-at;Need(EditorApplication.timeSinceStartup-started<240,"QA timeout stage="+stage+" region="+region);
            if(stage==0)
            {
                if(elapsed<2)return;day=Object.FindAnyObjectByType<FirstDay>();Need(day!=null,"No FirstDay");notes=day.notes;Call("StartFinalGame",false);Playing();Clock(600);
                map=Object.FindAnyObjectByType<IslandWorldMap>();trail=Object.FindAnyObjectByType<IslandMissionTrail>();pack=Object.FindAnyObjectByType<IslandNightPack>();watch=day.nightwatch;contracts=day.GetComponent<IslandExpeditionContracts>();careers=day.careers;modes=Object.FindAnyObjectByType<IslandPlayModes>();settlement=Object.FindAnyObjectByType<IslandSettlementRevision>();expansion=Object.FindAnyObjectByType<IslandArchipelagoExpansion>();
                Need(map!=null&&trail!=null&&pack!=null&&watch!=null&&watch.nightPack==pack&&trail.day==day&&trail.worldMap==map,"Production additions not installed/bound");Need(contracts!=null&&careers!=null&&modes!=null&&settlement!=null&&settlement.districts.Length==6&&expansion!=null,"Missing six-island gameplay");
                capsule=notes.player.GetComponent<CharacterController>();motion=notes.player.GetComponent<PlayerController>();motion.enabled=false;modes.Choose(1);pack.Clear();storyBefore=day.State+"|"+day.Collected;Need(notes.Travel(0),"Cannot travel to original island");Next(1);return;
            }
            if(stage==1&&elapsed>.3)
            {
                Playing();Need(notes.Travel(region),"Travel failed "+region);At(notes.landingPoints[region].position);Next(2);return;
            }
            if(stage==2&&elapsed>.4)
            {
                contracts.RefreshRegion();Need(day.Objective!=null&&map.HasWaypoint&&(map.Waypoint-day.Objective.position).sqrMagnitude<.04f,"Island mission did not acquire route "+region);TrailCheck(false);if(region==1)Capture("Mission-trail-HUD");
                if(++region<6){Next(1);return;}region=0;Need(notes.Travel(0),"Return to Issum failed");Next(3);return;
            }
            if(stage==3&&elapsed>.4)
            {
                Clock(600);Playing();careers.CancelJob();contracts.CancelActive();var job=(IslandResidentSocial.Job)(jobIndex+1);
                var candidates=careers.Speakers.Where(s=>job==IslandResidentSocial.Job.Farm?s.resident!=null&&s.resident.job==ResidentJob.Farmer&&s.work?.crops!=null:job==IslandResidentSocial.Job.Delivery?s.market:s.fisher).ToArray();bool accepted=false;
                foreach(var speaker in candidates){if(!Approach(speaker.point,()=>careers.Open(speaker.id)))continue;accepted=careers.Accept(job);careers.Close();if(accepted)break;}
                Need(accepted,"No reachable NPC accepted job "+job);Next(4);return;
            }
            if(stage==4&&elapsed>.4)
            {
                Playing();contracts.RefreshRegion();Need(careers.ActiveJob!=IslandResidentSocial.Job.None&&day.Objective==careers.Objective,"Accepted career job not primary objective");Need((map.Waypoint-day.Objective.position).sqrMagnitude<.04f,"Accepted career target missing from map");
                if(careers.ActiveJob==IslandResidentSocial.Job.Fishing)Need(day.Objective==day.fishingSpot,"Fishing route points to giver before catching fish");
                var saved=careers.Saved;careers.Restore(saved);contracts.RefreshRegion();Need(day.Objective==careers.Objective,"Career route lost after save-data restore");log.Add("PASS actual dialogue acceptance and restored objective for "+careers.ActiveJob);
                if(careers.ActiveJob==IslandResidentSocial.Job.Fishing){saved.step=2;careers.Restore(saved);contracts.RefreshRegion();Need(day.Objective==careers.Find(saved.owner).point,"Completed fishing save does not route to giver");log.Add("PASS restored two-catch fishing state routes to giver; no synthetic catch/reward claimed");}
                careers.CancelJob();if(++jobIndex<3){Next(3);return;}At(contracts.regions[1].basePoint.position);Next(5);return;
            }
            if(stage==5&&elapsed>.4)
            {
                Need(Approach(contracts.regions[1].basePoint,()=>contracts.Accept(1)),"Cannot accept forest contract");var first=contracts.CurrentStep;Need(first!=null&&day.Objective==first.point,"Contract action is not primary objective");Need(Approach(first.point,()=>contracts.Interact())&&contracts.TickWork(first.duration),"Actual contract work did not finish");
                var expected=contracts.Objective;Need(day.Objective==expected&&(map.Waypoint-expected.position).sqrMagnitude<.04f,"Next work stage did not update guidance");day.SaveCareerProgress();var saved=Call("ReadFinal");Need(saved!=null,"Profile was not saved");Call("RestoreFinal",saved);contracts.RefreshRegion();Need(day.Objective==contracts.Objective,"Contract route lost on full save/reload");contracts.CancelActive();contracts.RefreshRegion();Need(day.Objective==contracts.regions[1].basePoint,"Cancelled mission did not return to board");
                At(notes.landingPoints[1].position);manualPin=notes.landingPoints[1].position;map.SetWaypoint(manualPin,"QA manual destination");Next(6);return;
            }
            if(stage==6&&elapsed>.7)
            {
                contracts.RefreshRegion();Need(map.HasWaypoint&&(map.Waypoint-manualPin).sqrMagnitude<.001f&&map.SelectedName=="QA manual destination","Automatic refresh overwrote manual waypoint");
                map.SetWaypoint(contracts.regions[3].basePoint.position,"QA destination across the sea");TrailCheck(true);Need(Vector3.Distance(trail.CurrentTarget,map.Waypoint)>3,"Cross-island trail skips departure dock");Capture("Boat-route-first-leg");Next(7);return;
            }
            if(stage==7&&elapsed>.3)
            {
                Playing();
                if(hideIndex==0){Need(notes.OpenIslandPicker(),"Cannot open picker");Hidden("island picker");notes.CloseIslandPicker();}
                else if(hideIndex==1){Need(map.Open(),"Cannot open map");Hidden("world map");map.Close();}
                else if(hideIndex==2){ScreenMode("Paused");Hidden("pause");ScreenMode("Playing");}
                else if(hideIndex==3){Need(careers.OpenBag(),"Cannot open social bag");Hidden("social UI");careers.Close();}
                else {shelterHome=settlement.districts[1].homes.First(h=>h!=null&&h.Find("RoomCenter")!=null&&h.GetComponentInChildren<IssumDoor>()!=null);shelterDoor=shelterHome.GetComponentInChildren<IssumDoor>();At(shelterHome.Find("RoomCenter").position);Need(notes.IsInsidePhysicalHome(),"Native home not detected");Hidden("native home");Next(8);return;}
                hideIndex++;Next(7);return;
            }
            if(stage==8&&elapsed>.3)
            {
                Playing();At(notes.landingPoints[1].position);map.SetWaypoint(new Vector3(420,5.05f,420),"QA empty sea target");map.RebuildRoute();trail.RefreshVisuals();Need(!map.HasWalkingRoute&&trail.VisibleMarkerCount==0&&!trail.BeaconVisible,"Unreachable sea target produced arrows");
                log.Add("PASS accept/work/reload/cancel, manual-pin preservation, boat first leg and unreachable-water rejection");Clock(1260);region=0;Next(10);return;
            }
            if(stage==10&&elapsed>.3)
            {
                Playing();Clock(1260);Health(watch.MaxHealth);pack.Clear();watch.Tick(.016f);Need(FindPackSpot(region),"No production pack spawn on island "+region);outdoor=notes.player.position;travelledBefore=pack.Travelled;observedAnimation=observedVelocity=false;animationStart.Clear();
                foreach(var agent in pack.Agents.Where(a=>a!=null&&a.gameObject.activeSelf)){Need(agent.enabled&&agent.isOnNavMesh,"Active hunter off NavMesh");var visual=agent.GetComponentInChildren<IssumWolfVisual>();Need(visual!=null&&visual.animator!=null&&visual.animator.runtimeAnimatorController!=null,"Hunter lacks supplied rig/animation controller");animationStart[visual.animator]=visual.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;}
                Need(pack.CurrentIsland==region&&pack.ActiveCount>0,"Pack context wrong "+region);Next(11);return;
            }
            if(stage==11)
            {
                if(lastFrame==Time.frameCount)return;lastFrame=Time.frameCount;
                foreach(var agent in pack.Agents.Where(a=>a!=null&&a.gameObject.activeSelf&&a.enabled&&a.isOnNavMesh))
                {if(agent.velocity.magnitude>.04f)observedVelocity=true;var animator=agent.GetComponentInChildren<IssumWolfVisual>()?.animator;if(animator!=null&&animationStart.TryGetValue(animator,out var before)&&Mathf.Abs(animator.GetCurrentAnimatorStateInfo(0).normalizedTime-before)>.02f&&animator.GetFloat("Speed")>.025f)observedAnimation=true;}
                if(elapsed<2.2)return;Need(pack.ActiveCount>0&&pack.Travelled-travelledBefore>.08f&&observedVelocity&&observedAnimation,"No real chase/animated movement island="+region+" travel="+(pack.Travelled-travelledBefore)+" velocity="+observedVelocity+" animation="+observedAnimation);
                log.Add("PASS night island="+region+" agents="+pack.ActiveCount+" actual movement="+(pack.Travelled-travelledBefore).ToString("F2")+"m velocity+animated Speed observed");
                if(region==1)Photo("Forest-night-pack",outdoor+new Vector3(2.7f,2.2f,-3.2f),outdoor+Vector3.up*.25f);
                if(++region<6){Next(10);return;}biteBefore=pack.Bites;healthBefore=watch.Health;Next(12);return;
            }
            if(stage==12)
            {
                Need(elapsed<18,"Hunters failed to reach and bite player");if(pack.Bites==biteBefore)return;Need(watch.Health<healthBefore,"Actual bite did not reduce Nightwatch health");log.Add("PASS actual attack reduced health "+healthBefore+" -> "+watch.Health+" bites="+pack.Bites);Health(1);deathBefore=pack.DeathsObserved;Next(13);return;
            }
            if(stage==13)
            {
                Need(elapsed<14,"Lethal saved-health fixture was not followed by actual bite/respawn");if(pack.DeathsObserved==deathBefore)return;
                Need(!watch.IsDark&&pack.ActiveCount==0&&Vector3.Distance(notes.player.position,watch.wakePoint.position)<.16f&&watch.Health>1,"Production lethal callback failed dawn/wake/health/pack cleanup");
                log.Add("PASS real lethal bite uses production callback, morning respawn, restored health, pack cleared. Health=1 was loaded through watch.Restore solely to bound test time.");Next(14);return;
            }
            if(stage==14&&elapsed>.4)
            {
                Playing();Clock(1260);Health(watch.MaxHealth);pack.Clear();Need(FindPackSpot(1),"Cannot repopulate forest for shelter test");
                if(shelterDoor.IsMoving)shelterDoor.Advance(1);if(shelterDoor.IsOpen){Need(shelterDoor.TryToggle(null),"Cannot close native door");shelterDoor.Advance(1);}Physics.SyncTransforms();
                Need(shelterDoor.firstBlocker!=null&&shelterDoor.firstBlocker.enabled,"Closed door physical blocker missing");var blocker=shelterDoor.firstBlocker;Vector3 axis=shelterDoor.outward.normalized;var center=blocker.bounds.center;
                Need(blocker.Raycast(new Ray(center+axis, -axis),out var blocked,2),"Closed native door does not physically intercept bite line");
                At(shelterHome.Find("RoomCenter").position);Need(pack.PlayerSheltered&&!shelterDoor.IsOpen,"Closed native home does not grant shelter");healthBefore=watch.Health;biteBefore=pack.Bites;Hidden("closed native shelter");Next(15);return;
            }
            if(stage==15&&elapsed>2)
            {
                Need(watch.Health>=healthBefore-.001f&&pack.Bites==biteBefore,"Hunters bit player inside closed native home");log.Add("PASS native closed home shelter: two seconds without health loss or bite; actual door collider intercepts strike ray");
                At(outdoor);Clock(600);Next(16);return;
            }
            if(stage==16&&elapsed>.4)
            {
                Need(pack.ActiveCount==0&&!watch.ThreatActive,"Daylight did not clear hunters");Clock(1260);Health(watch.MaxHealth);Need(FindPackSpot(2),"Cannot populate for Peaceful cleanup");Need(pack.ActiveCount>0,"No hunters before mode switch");modes.Choose(0);Next(17);return;
            }
            if(stage==17&&elapsed>.4)
            {
                Need(pack.ActiveCount==0&&!watch.ThreatActive,"Peaceful did not clear hunters");log.Add("PASS dawn/daylight and Peaceful remove the actual NavMesh pack");
                Need(day.State+"|"+day.Collected==storyBefore,"QA changed original story progress");Need(PrefsMatch("Real",FirstDay.FinalSaveKey),"Real user profile changed");Need(errors==0,"Runtime errors="+errors);Need(Object.FindObjectsByType<Camera>().Count(c=>c.isActiveAndEnabled)==1,"Extra active gameplay camera");Need(Object.FindObjectsByType<IssumResident>().Length==100,"Original resident population changed");End(true);return;
            }
        }
        catch(Exception ex){log.Add(ex.ToString());if(day!=null)Capture("Failure-stage-"+stage);End(false);}
    }
    static bool FindPackSpot(int island)
    {
        var district=settlement.districts[island];var candidates=new List<Vector3>(district.street);candidates.Insert(0,district.arrival);
        for(int r=4;r<=16;r+=4)for(int k=0;k<16;k++){float a=k*Mathf.PI/8;candidates.Add(district.center+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r));}
        var query=new NavMeshQueryFilter{agentTypeID=watch.wolf.agentTypeID,areaMask=NavMesh.AllAreas};
        foreach(var candidate in candidates)
        {
            var desired=candidate;if(expansion.districts[island].terrain.Raycast(new Ray(candidate+Vector3.up*40,Vector3.down),out var ground,80))desired=ground.point;
            if(!NavMesh.SamplePosition(desired,out var hit,.65f,query)||Mathf.Abs(hit.position.y-desired.y)>1.2f||IslandRegionContext.RegionFor(hit.position+Vector3.up*.02f)!=island||pack.IsSheltered(hit.position))continue;
            pack.Clear();At(hit.position);if(pack.PopulateForQA())return true;
        }
        return false;
    }
    static void Capture(string name)=>ScreenCapture.CaptureScreenshot(Path.GetFullPath(Report+"/"+name+".png"));
    static void Photo(string name,Vector3 eye,Vector3 target)
    {
        var node=new GameObject("Transient survival QA capture");var camera=node.AddComponent<Camera>();camera.enabled=false;camera.nearClipPlane=.015f;camera.farClipPlane=160;camera.fieldOfView=48;camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));var rt=RenderTexture.GetTemporary(1280,800,24);var previous=RenderTexture.active;Texture2D pixels=null;
        try{camera.targetTexture=rt;RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=rt});RenderTexture.active=rt;pixels=new Texture2D(1280,800,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,1280,800),0,0);pixels.Apply();File.WriteAllBytes(Report+"/"+name+".png",pixels.EncodeToPNG());}
        finally{if(pixels!=null)Object.DestroyImmediate(pixels);camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(node);}
    }
    static void End(bool pass)
    {
        if(finished)return;finished=true;SessionState.SetBool(Key+".Finished",true);
        try{if(notes!=null&&notes.IsIslandPickerOpen)notes.CloseIslandPicker();if(map!=null&&IslandWorldMap.IsOpen)map.Close();if(careers!=null&&careers.IsOpen)careers.Close();if(pack!=null)pack.Clear();Time.timeScale=1;}
        finally{log.Add("Passed="+pass+"; RuntimeErrors="+errors+"; stage="+stage+"; APIs exercise real scene/NavMesh/rigs, no hardware input synthesized; player/clock/scene revert on ExitPlayMode.");File.WriteAllLines(Report+"/Play.txt",log);EditorApplication.ExitPlaymode();}
    }
}
