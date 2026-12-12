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
using Object = UnityEngine.Object;

// Explicit request only. Tests the saved main scene under an isolated profile, with native route/camera/door APIs.
[InitializeOnLoad] public static class IslandMissionDistanceQA
{
    const string Report="SketchfabReports/SceneryGapPolish", Key="IslandLife.MissionDistance.QA", Suffix=".mission-distance-qa";
    static readonly List<string> log=new(); static readonly List<Vector3> leg=new();
    static FirstDay day;static CoastalFieldNotes notes;static IslandWorldMap map;static IslandMissionDistanceHUD hud;
    static IslandExpeditionContracts contracts;static IslandResidentSocial careers;static IslandSettlementRevision settlement;
    static CharacterController capsule;static PlayerController motion;static IssumVillageCamera views;static IssumFirstPersonView firstPerson;static Camera camera;
    static int stage,region,viewIndex,jobIndex,hideIndex,errors;static double started,at;static bool finished,layoutOnly;
    static string beforeStory;static float beforeDistance;static Vector3 manualPin;static Quaternion facing;
    static Transform testHome;static IssumDoor testDoor;
    [Serializable] sealed class Position{public Vector3 point;public float minute;}
    static IslandMissionDistanceQA(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=Mode;}
    static void Poll()
    {
        string request=Report+"/HUDQA.request";
        if(!File.Exists(request)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        string action;
        // A request may still be held by its writer or an external scanner. Retry on the next editor tick.
        try{action=File.ReadAllText(request).Trim();if(action!="Test"&&action!="Layout")return;File.Delete(request);}
        catch(IOException){return;}
        try{if(action=="Layout")RunLayout();else Run();}catch(Exception ex){Directory.CreateDirectory(Report);File.WriteAllText(Report+(action=="Layout"?"/HUDLayoutQAFailure.txt":"/HUDQAFailure.txt"),ex.ToString());Debug.LogException(ex);}
    }
    public static void Run()=>Begin(false);
    public static void RunLayout()=>Begin(true);
    static void Begin(bool onlyLayout)
    {
        Need(!EditorApplication.isPlayingOrWillChangePlaymode,"Need Edit Mode");var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        Need(scene.path=="Assets/Scenes/IslandLifeFinal.unity"&&!scene.isDirty,"Need saved production main scene");Directory.CreateDirectory(Report);
        SessionState.SetBool(Key+".Layout",onlyLayout);
        Snapshot("Real",FirstDay.FinalSaveKey);Snapshot("Isolated",FirstDay.FinalSaveKey+Suffix);
        SessionState.SetString(Key+".Suffix",SessionState.GetString("IslandLife.Final.SaveSuffix",""));
        SessionState.SetBool(Key+".OldTest",SessionState.GetBool("IslandLife.Final.PlayTest",false));SessionState.SetBool(Key+".Background",Application.runInBackground);
        var editorDay=Object.FindAnyObjectByType<FirstDay>(FindObjectsInactive.Include);
        if(editorDay!=null)SessionState.SetString(Key+".Position",JsonUtility.ToJson(new Position{point=editorDay.notes.player.position,minute=editorDay.atmosphere.Minutes}));
        PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+Suffix);SessionState.SetString("IslandLife.Final.SaveSuffix",Suffix);SessionState.SetBool("IslandLife.Final.PlayTest",false);SessionState.SetBool(Key,true);
        EditorApplication.ExecuteMenuItem("Window/General/Game");EditorApplication.EnterPlaymode();
    }
    static void Snapshot(string tag,string prefs){SessionState.SetBool(Key+tag+"Had",PlayerPrefs.HasKey(prefs));SessionState.SetString(Key+tag,PlayerPrefs.GetString(prefs,""));}
    static void Restore(string tag,string prefs){if(SessionState.GetBool(Key+tag+"Had",false))PlayerPrefs.SetString(prefs,SessionState.GetString(Key+tag,""));else PlayerPrefs.DeleteKey(prefs);}
    static bool Matches(string tag,string prefs)=>PlayerPrefs.HasKey(prefs)==SessionState.GetBool(Key+tag+"Had",false)&&PlayerPrefs.GetString(prefs,"")==SessionState.GetString(Key+tag,"");
    static void Mode(PlayModeStateChange value)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(value==PlayModeStateChange.EnteredPlayMode){stage=region=viewIndex=jobIndex=hideIndex=errors=0;finished=false;layoutOnly=SessionState.GetBool(Key+".Layout",false);started=at=EditorApplication.timeSinceStartup;log.Clear();Application.logMessageReceived+=Observe;EditorApplication.update+=Tick;Application.runInBackground=true;}
        if(value==PlayModeStateChange.ExitingPlayMode)
        {
            EditorApplication.update-=Tick;Application.logMessageReceived-=Observe;Restore("Real",FirstDay.FinalSaveKey);Restore("Isolated",FirstDay.FinalSaveKey+Suffix);PlayerPrefs.Save();Application.runInBackground=SessionState.GetBool(Key+".Background",false);
            if(!finished)File.AppendAllText(Report+(layoutOnly?"/HUDLayout.txt":"/HUDPlay.txt"),"\nInterrupted; profile restoration still applied.\n");
        }
        if(value==PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetString("IslandLife.Final.SaveSuffix",SessionState.GetString(Key+".Suffix",""));SessionState.SetBool("IslandLife.Final.PlayTest",SessionState.GetBool(Key+".OldTest",false));
            var editorDay=Object.FindAnyObjectByType<FirstDay>(FindObjectsInactive.Include);bool pose=true;string json=SessionState.GetString(Key+".Position","");
            if(editorDay!=null&&!string.IsNullOrEmpty(json)){var p=JsonUtility.FromJson<Position>(json);pose=Vector3.Distance(p.point,editorDay.notes.player.position)<.001f&&Mathf.Abs(p.minute-editorDay.atmosphere.Minutes)<.001f;}
            File.WriteAllText(Report+(SessionState.GetBool(Key+".Layout",false)?"/HUDLayoutRestoration.txt":"/HUDRestoration.txt"),"EditorPlaying="+EditorApplication.isPlaying+"\nRealProfileRestored="+Matches("Real",FirstDay.FinalSaveKey)+"\nPreviousIsolatedProfileRestored="+Matches("Isolated",FirstDay.FinalSaveKey+Suffix)+"\nEditorPlayerAndClockRestored="+pose+"\nSaveSuffixRestored="+(SessionState.GetString("IslandLife.Final.SaveSuffix","")==SessionState.GetString(Key+".Suffix",""))+"\n");SessionState.EraseBool(Key);SessionState.EraseBool(Key+".Layout");
        }
    }
    static void Observe(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert){errors++;log.Add(message+" | "+stack);}}
    static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    static object Call(string method,params object[] args)=>typeof(FirstDay).GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(day,args);
    static void Next(int value){stage=value;at=EditorApplication.timeSinceStartup;File.WriteAllText(Report+"/HUDQAState.txt","Stage="+stage+" Region="+region+" Time="+DateTime.Now);}
    static void Playing(){Time.timeScale=1;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
    static void At(Vector3 point){capsule.enabled=false;notes.player.position=point+Vector3.up*.012f;capsule.enabled=true;Physics.SyncTransforms();contracts.RefreshRegion();day.RefreshIslandMission();}
    static void Capture(string label)=>ScreenCapture.CaptureScreenshot(Path.GetFullPath(Report+"/"+label+".png"));
    static void Refresh(){Playing();contracts.RefreshRegion();day.RefreshIslandMission();hud.RefreshDisplay();}
    static bool Approach(Transform target,Func<bool> action)
    {
        for(int i=0;i<16;i++){float a=i*Mathf.PI/8;var point=target.position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.48f;if(!NavMesh.SamplePosition(point,out var hit,.25f,NavMesh.AllAreas)||Mathf.Abs(hit.position.y-target.position.y)>.3f)continue;At(hit.position);if(action())return true;}return false;
    }
    static Vector3 VerifiedSeaPoint()
    {
        var land=Object.FindObjectsByType<MeshCollider>().Where(c=>c.enabled&&c.sharedMesh!=null&&IslandRegionContext.IsGroundSurface(c)).ToArray();
        foreach(var p in new[]{new Vector3(0,5.05f,110),new Vector3(0,5.05f,140),new Vector3(-160,5.05f,130),new Vector3(180,5.05f,130),new Vector3(0,5.05f,-195)})
        {
            bool ground=land.Any(c=>c.Raycast(new Ray(new Vector3(p.x,70,p.z),Vector3.down),out _,100));
            if(!ground&&!NavMesh.SamplePosition(p,out _,1f,NavMesh.AllAreas))return p;
        }
        throw new InvalidOperationException("No reviewed deep-sea fixture without registered land or NavMesh within1m");
    }
    static void CheckHUD()
    {
        hud.RefreshDisplay();Need(hud.Visible,"HUD missing stage="+stage+" region="+region+" route="+map.RouteSummary);Need(hud.DistanceText==Mathf.RoundToInt(Vector3.Distance(notes.player.position,hud.WorldTarget))+" m","Wrong displayed metres");
        Need(Mathf.Abs(hud.DistanceMetres-Vector3.Distance(notes.player.position,hud.WorldTarget))<.001f,"Distance detached from real player/target");
        float scale=Mathf.Clamp(Screen.height/850f,.78f,1.25f);
        var rect=hud.ScreenRect;Need(rect.width>0&&rect.height>0&&rect.width<=140*scale&&rect.height<=36*scale,"Metres must occupy a compact single text line, not a card: "+rect);
        Need(rect.xMin>=0&&rect.yMin>=0&&rect.xMax<=Screen.width+.1f&&rect.yMax<=Screen.height+.1f,"Metres out of viewport "+Screen.width+"x"+Screen.height+" "+rect);
        var mini=IssumMinimap.Layout(Screen.width,Screen.height);Need(!rect.Overlaps(mini),"HUD overlays minimap");
        float railWidth=Mathf.Max(mini.width+55*scale,285);
        Need(!rect.Overlaps(new Rect(Screen.width-railWidth,0,railWidth,mini.yMax+185*scale)),"Metres overlap minimap or route rail");
        Need(!rect.Overlaps(new Rect(0,Screen.height-320*scale,390*scale,320*scale)),"Metres overlap quest HUD");
        float width=Mathf.Min(300,Screen.width*.85f);
        var interaction=new Rect((Screen.width-width)*.5f,Screen.height*.5f+28,width,38);
        var reserved=new Rect(interaction.x-12*scale,interaction.y-12*scale,interaction.width+24*scale,interaction.height+24*scale);
        Need(!rect.Overlaps(reserved),"HUD overlaps existing interaction banner or its padded clearance: HUD="+rect+" banner="+interaction);
        Need(IslandMissionDistanceHUD.ReplacesWorldMarker(day),"Legacy world label suppression not owned by active HUD");
    }
    static void Tick()
    {
        try
        {
            double elapsed=EditorApplication.timeSinceStartup-at;Need(EditorApplication.timeSinceStartup-started<180,"HUD QA timeout stage="+stage);
            if(stage==0)
            {
                if(elapsed<2)return;day=Object.FindAnyObjectByType<FirstDay>();Need(day!=null,"Missing FirstDay");notes=day.notes;Call("StartFinalGame",false);Playing();day.atmosphere.townClock.currentMinute=600;
                hud=Object.FindAnyObjectByType<IslandMissionDistanceHUD>();map=Object.FindAnyObjectByType<IslandWorldMap>();contracts=day.GetComponent<IslandExpeditionContracts>();careers=day.careers;settlement=Object.FindAnyObjectByType<IslandSettlementRevision>();
                Need(hud!=null&&hud.day==day&&map!=null&&contracts!=null&&careers!=null&&settlement!=null,"HUD or production systems not installed");capsule=notes.player.GetComponent<CharacterController>();motion=notes.player.GetComponent<PlayerController>();motion.enabled=false;
                camera=day.atmosphere.playerView;views=camera.GetComponent<IssumVillageCamera>();firstPerson=camera.GetComponent<IssumFirstPersonView>();Need(views!=null&&firstPerson!=null,"Original camera modes missing");beforeStory=day.State+"|"+day.Collected+"|"+notes.Coins;log.Add("VIEWPORT "+Screen.width+"x"+Screen.height+"; compact metres-only HUD, no panel/title/hint/icon");Need(notes.Travel(0),"Cannot travel to Issum");Next(layoutOnly?3:1);return;
            }
            if(stage==1&&elapsed>.3){Need(notes.Travel(region),"Cannot land "+region);Next(2);return;}
            if(stage==2&&elapsed>.35)
            {
                Refresh();CheckHUD();Need(hud.FollowingMission&&!hud.BoatLeg,"Local mission route ownership wrong "+region);Need(Vector3.Distance(hud.WorldTarget,day.Objective.position)<1.25f,"HUD does not point to current local step");log.Add("PASS region="+region+" target="+hud.DestinationLabel+" metres="+hud.DistanceText+" edge="+hud.EdgeIndicator);
                if(region==1)Capture("HUD-Forest-objective-metres");if(++region<6){Next(1);return;}Need(notes.Travel(0),"Cannot return for camera test");Next(3);return;
            }
            if(stage==3&&elapsed>.35){views.SetMode(viewIndex);Next(4);return;}
            if(stage==4&&elapsed>.35)
            {
                Refresh();CheckHUD();Need((int)views.Current==viewIndex,"Camera mode changed unexpectedly");Need(Object.FindObjectsByType<Camera>().Count(c=>c.isActiveAndEnabled)==1,"HUD added an active camera");Capture("HUD-view-"+viewIndex);log.Add("PASS actual camera mode "+views.Label+" compact metres text, viewport/minimap/quest/interaction clearance; dock interaction active="+day.ClaimsInput+" rect="+hud.ScreenRect);if(++viewIndex<3){Next(3);return;}views.SetMode(0);Next(layoutOnly?17:5);return;
            }
            if(stage==5&&elapsed>.35)
            {
                Refresh();CheckHUD();beforeDistance=hud.DistanceMetres;var flat=Vector3.ProjectOnPlane(hud.WorldTarget-notes.player.position,Vector3.up).normalized;
                Need(beforeDistance>2&&flat.sqrMagnitude>.1f,"Distance fixture too close");for(int i=0;i<24;i++)capsule.Move(flat*.035f-Vector3.up*.010f);Physics.SyncTransforms();Next(6);return;
            }
            if(stage==6&&elapsed>.25)
            {
                Refresh();CheckHUD();Need(hud.DistanceMetres<beforeDistance-.10f,"Displayed metres did not decrease after real CharacterController movement");log.Add("PASS actual CharacterController movement decreased metres "+beforeDistance.ToString("F2")+" -> "+hud.DistanceMetres.ToString("F2"));Next(7);return;
            }
            if(stage==7&&elapsed>.3)
            {
                careers.CancelJob();contracts.CancelActive();var job=(IslandResidentSocial.Job)(jobIndex+1);bool accepted=false;
                foreach(var speaker in careers.Speakers.Where(s=>job==IslandResidentSocial.Job.Farm?s.resident!=null&&s.resident.job==ResidentJob.Farmer&&s.work?.crops!=null:job==IslandResidentSocial.Job.Delivery?s.market:s.fisher))
                {if(!Approach(speaker.point,()=>careers.Open(speaker.id)))continue;accepted=careers.Accept(job);careers.Close();if(accepted)break;}
                Need(accepted,"No real NPC accepted "+job);Next(8);return;
            }
            if(stage==8&&elapsed>.35)
            {
                Refresh();CheckHUD();Need(hud.FollowingMission&&day.HasTrackedCareerMission&&day.Objective==careers.Objective,"Career HUD does not follow accepted job");Need(Vector3.Distance(hud.WorldTarget,careers.Objective.position)<1.3f,"Career destination wrong");log.Add("PASS actual dialogue job "+careers.ActiveJob+" -> "+hud.DestinationLabel+" / "+hud.DistanceText);careers.CancelJob();if(++jobIndex<3){Next(7);return;}At(contracts.regions[1].basePoint.position);Next(9);return;
            }
            if(stage==9&&elapsed>.3)
            {
                Need(Approach(contracts.regions[1].basePoint,()=>contracts.Accept(1)),"Cannot accept forest contract");var first=contracts.CurrentStep;Need(first!=null,"No first work step");Need(Approach(first.point,()=>contracts.Interact())&&contracts.TickWork(first.duration),"Native contract work did not advance");Refresh();CheckHUD();Need(Vector3.Distance(hud.WorldTarget,contracts.Objective.position)<1.3f,"HUD did not advance to next contract work target");day.SaveCareerProgress();var saved=Call("ReadFinal");Call("RestoreFinal",saved);Refresh();CheckHUD();Need(hud.FollowingMission,"HUD lost contract route after full save/reload");contracts.CancelActive();Next(10);return;
            }
            if(stage==10&&elapsed>.3)
            {
                At(notes.landingPoints[1].position);bool found=false;var path=new NavMeshPath();
                foreach(var p in settlement.districts[1].street)
                {
                    if((p-day.Objective.position).sqrMagnitude<4||(p-notes.player.position).sqrMagnitude<4||!NavMesh.SamplePosition(p,out var point,.35f,NavMesh.AllAreas))continue;
                    if(!NavMesh.CalculatePath(notes.player.position,point.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete)continue;
                    manualPin=point.position;found=true;break;
                }
                Need(found,"No separate reachable manual pin fixture on forest streets");map.SetWaypoint(manualPin,"QA manual destination");Next(11);return;
            }
            if(stage==11&&elapsed>.6)
            {
                Refresh();CheckHUD();Need(!hud.FollowingMission&&map.SelectedName=="QA manual destination"&&(map.Waypoint-manualPin).sqrMagnitude<.001f,"HUD overwrote manual selection");
                map.SetWaypoint(contracts.regions[3].basePoint.position,"QA island across sea");Refresh();CheckHUD();map.CopyCurrentWalkingLeg(leg,out var dock,out var boat,out var arrived);
                Need(boat&&hud.BoatLeg&&Vector3.Distance(hud.WorldTarget,dock)<.02f&&Vector3.Distance(hud.WorldTarget,map.Waypoint)>3,"Cross-island HUD skips local departure dock");Need(hud.DestinationLabel=="Bến đổi đảo","Cross-island label misleading");Capture("HUD-local-dock-before-sea");log.Add("PASS work-stage/full reload/manual pin and explicit local-dock metres before sea");Next(12);return;
            }
            if(stage==12&&elapsed>.35)
            {
                Playing();
                if(hideIndex==0){Need(notes.OpenIslandPicker(),"Picker failed");hud.RefreshDisplay();Need(!hud.Visible,"HUD not hidden in island picker");notes.CloseIslandPicker();}
                else if(hideIndex==1){Need(map.Open(),"Map failed");hud.RefreshDisplay();Need(!hud.Visible,"HUD not hidden over world map");map.Close();}
                else if(hideIndex==2){var screen=typeof(FirstDay).GetNestedType("ScreenMode",BindingFlags.NonPublic);Call("ShowScreen",Enum.Parse(screen,"Paused"));hud.RefreshDisplay();Need(!hud.Visible,"HUD not hidden in pause");Call("ShowScreen",Enum.Parse(screen,"Playing"));}
                else if(hideIndex==3){Need(careers.OpenBag(),"Social bag failed");hud.RefreshDisplay();Need(!hud.Visible,"HUD not hidden in social menu");careers.Close();}
                else
                {
                    testHome=settlement.districts[1].homes.First(h=>h!=null&&h.Find("RoomCenter")!=null&&h.GetComponentInChildren<IssumDoor>()!=null);testDoor=testHome.GetComponentInChildren<IssumDoor>();At(testHome.Find("RoomCenter").position);hud.RefreshDisplay();Need(!hud.Visible&&notes.IsInsidePhysicalHome(),"HUD not hidden inside native home");Next(13);return;
                }
                hideIndex++;Next(12);return;
            }
            if(stage==13&&elapsed>.35)
            {
                At(notes.landingPoints[1].position);var sea=VerifiedSeaPoint();Need(!NavMesh.SamplePosition(sea,out _,1f,NavMesh.AllAreas),"Deep-sea fixture unexpectedly has NavMesh");map.SetWaypoint(sea,"QA verified deep-sea target");map.RebuildRoute();hud.RefreshDisplay();
                log.Add("DIAG verified sea fixture="+sea+" player="+notes.player.position+" waypoint="+map.Waypoint+" route="+map.RouteSummary+" walking="+map.HasWalkingRoute+" boat="+map.RequiresBoat+" HUDVisible="+hud.Visible+" HUDTarget="+hud.WorldTarget);
                Need(!map.HasWalkingRoute&&!hud.Visible,"Verified unreachable deep-sea point created a walking HUD instruction");log.Add("PASS picker/map/pause/social/home hiding and verified deep-sea rejection (no registered ground or NavMesh within1m)");
                At(testDoor.threshold+testDoor.outward.normalized*.95f);if(testDoor.IsMoving)testDoor.Advance(1);if(testDoor.IsOpen){Need(testDoor.TryToggle(null),"Cannot close test door");testDoor.Advance(1);}Physics.SyncTransforms();Next(14);return;
            }
            if(stage==14&&elapsed>.35)
            {
                map.SetWaypoint(testHome.Find("RoomCenter").position,"QA room behind actual door");views.enabled=false;firstPerson.enabled=false;Playing();camera.transform.position=testDoor.threshold+testDoor.outward.normalized*.95f+Vector3.up*.29f;
                camera.transform.rotation=Quaternion.LookRotation(testHome.Find("RoomCenter").position+Vector3.up*.48f-camera.transform.position);hud.RefreshDisplay();CheckHUD();Need(hud.Occluded&&hud.EdgeIndicator,"Existing closed door/wall did not move metres into the safe compass area");Capture("HUD-occluded-goal-direction");log.Add("PASS actual native house door/wall occlusion keeps compact metres in the safe compass area");Next(15);return;
            }
            if(stage==15&&elapsed>.35)
            {
                Playing();camera.transform.position=notes.player.position+Vector3.up*.36f;facing=Quaternion.LookRotation(hud.WorldTarget+Vector3.up*.48f-camera.transform.position);camera.transform.rotation=facing*Quaternion.Euler(0,-75,0);hud.RefreshDisplay();CheckHUD();Need(hud.EdgeIndicator&&hud.ArrowDirection.x>0&&hud.ScreenRect.center.x>Screen.width*.5f,"Off-screen right destination has wrong metre-text position or bearing");Capture("HUD-offscreen-right-metres");Next(16);return;
            }
            if(stage==16&&elapsed>.35)
            {
                Playing();camera.transform.rotation=facing*Quaternion.Euler(-12,180,0);hud.RefreshDisplay();CheckHUD();Need(hud.EdgeIndicator,"Behind-camera objective disappeared");var behind=camera.transform.InverseTransformPoint(hud.WorldTarget+Vector3.up*.48f);Need(behind.z<0&&behind.y>0,"Behind-camera regression fixture must be behind and elevated in camera space");Need(hud.ArrowDirection.y>.95f&&Mathf.Abs(hud.ArrowDirection.x)<.10f,"180-degree rear bearing must point back/down, not up with camera elevation");Need(hud.ScreenRect.center.y>Screen.height*.5f,"Rear target metre text must stay in the lower safe area");Need(hud.GuidanceText.Contains("phía sau"),"Rear target metadata missing");Capture("HUD-behind-camera-metres");log.Add("PASS off-screen right and behind/elevated-camera destination retain compact metres; rear target text stays in the lower safe area with bearing metadata preserved");Next(17);return;
            }
            if(stage==17&&elapsed>.4)
            {
                firstPerson.enabled=true;views.enabled=true;views.SetMode(0);Playing();Need(day.State+"|"+day.Collected+"|"+notes.Coins==beforeStory,"HUD checks changed original story/currency");Need(Matches("Real",FirstDay.FinalSaveKey),"Real save changed");Need(Object.FindObjectsByType<IssumResident>().Length==100,"Original NPC population changed");Need(Object.FindObjectsByType<Camera>().Count(c=>c.isActiveAndEnabled)==1,"Extra runtime camera");Need(errors==0,"Runtime errors="+errors);End(true);
            }
        }
        catch(Exception ex){log.Add(ex.ToString());End(false);}
    }
    static void End(bool passed)
    {
        if(finished)return;finished=true;
        try{if(notes!=null&&notes.IsIslandPickerOpen)notes.CloseIslandPicker();if(map!=null&&IslandWorldMap.IsOpen)map.Close();if(careers!=null&&careers.IsOpen)careers.Close();Time.timeScale=1;}
        finally{log.Add("Passed="+passed+"; RuntimeErrors="+errors+"; Stage="+stage+"; "+(layoutOnly?"layout-only checks use the saved scene and three native dock camera modes, with compact text and minimap/quest/interaction clearance;":"tests use actual scene/routes/camera modes and CharacterController with compact text bounds;")+" no hardware input synthesized. Camera pose overrides are runtime-only for direction/occlusion fixtures.");File.WriteAllLines(Report+(layoutOnly?"/HUDLayout.txt":"/HUDPlay.txt"),log);EditorApplication.ExitPlaymode();}
    }
}

