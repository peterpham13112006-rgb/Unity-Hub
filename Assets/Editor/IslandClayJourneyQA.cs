using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using FloatingIslandDefense;
using IslandLife;
using IslandLife.UI;
using IslandSurvival.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Explicit production-scene test only. There is no authoring, synthetic keyboard input, or NavMesh baking.
[InitializeOnLoad] public static class IslandClayJourneyQA
{
    const string Report="SketchfabReports/ClayRoute", Key="IslandLife.ClayJourney.QA", Suffix=".clay-journey-qa";
    const string ScenePath="Assets/Scenes/IslandLifeFinal.unity", ArrowKey="IslandLife.MissionTrail.DirectionArrows.v1";
    static readonly List<string> log=new();
    static FirstDay day; static IslandClayJourney route; static IssumPotteryTrade trade;
    static CharacterController capsule; static PlayerController motion;
    static double started,stageAt; static int stage,errors,jumps,moves; static bool finished;
    static Vector3 oceanPosition,oceanScale; static float oceanSurface,vertical;
    [Serializable] sealed class Preference { public string key,value; public bool had,integer; public int number; }
    [Serializable] sealed class Snapshot
    {
        public Preference[] prefs; public Vector3 player; public Quaternion rotation; public float minute,timeScale;
        public string suffix,sceneHash,buildHash,structure,clayID; public bool oldTest,background,cursorVisible;
        public int cursorLock;
    }
    static IslandClayJourneyQA(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=Mode;}
    static void Poll()
    {
        string request=Report+"/QA.request";
        if(!File.Exists(request)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        string action;try{action=File.ReadAllText(request).Trim();if(action.Length==0)return;File.Delete(request);}catch(IOException){return;}
        try{Need(action=="Test","Expected Test");Run();}catch(Exception e){Directory.CreateDirectory(Report);File.WriteAllText(Report+"/QAFailure.txt",e.ToString());Debug.LogException(e);}
    }
    static string FileHash(string path){if(!File.Exists(path))return "absent";using var hash=SHA256.Create();return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-","");}
    static void Need(bool okay,string why){if(!okay)throw new InvalidOperationException(why);}
    static object Call(object target,string name,params object[] args)=>target.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Invoke(target,args);
    static T Find<T>() where T:Component=>Object.FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single(c=>c.gameObject.scene.path==ScenePath);
    public static void Run()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        Need(scene.path==ScenePath&&!scene.isDirty&&!EditorApplication.isPlayingOrWillChangePlaymode,"Need saved production scene in Edit Mode");
        RecoverFailedPreferences(); // Recover the prior failed test snapshot before a new snapshot can replace it.
        var saved=Find<IslandClayJourney>();Need(saved.transform.childCount==3&&saved.bridge!=null&&saved.hut!=null&&saved.notePoint!=null&&saved.steppingStones.Length>=3,"Install the actual three clay-route clusters first");
        string clayID=GlobalObjectId.GetGlobalObjectIdSlow(saved.pottery.clayBank).ToString();Need(clayID==saved.originalClayGlobalId,"Original clay point identity changed");
        var source=saved.day;string suffix=SessionState.GetString("IslandLife.Final.SaveSuffix","");
        var prefs=new List<Preference>();
        foreach(string key in new[]{FirstDay.FinalSaveKey,FirstDay.FinalSaveKey+Suffix}.Distinct())prefs.Add(new Preference{key=key,had=PlayerPrefs.HasKey(key),value=PlayerPrefs.GetString(key,"")});
        foreach(string key in new[]{ArrowKey,ArrowKey+suffix,ArrowKey+Suffix}.Distinct())prefs.Add(new Preference{key=key,had=PlayerPrefs.HasKey(key),integer=true,number=PlayerPrefs.GetInt(key,1)});
        var snapshot=new Snapshot{prefs=prefs.ToArray(),player=source.notes.player.position,rotation=source.notes.player.rotation,minute=source.atmosphere.Minutes,timeScale=Time.timeScale,suffix=suffix,oldTest=SessionState.GetBool("IslandLife.Final.PlayTest",false),background=Application.runInBackground,cursorVisible=Cursor.visible,cursorLock=(int)Cursor.lockState,sceneHash=FileHash(ScenePath),buildHash=FileHash("ProjectSettings/EditorBuildSettings.asset"),structure=JsonUtility.ToJson(IslandGroundReadabilityQA.CaptureStructure()),clayID=clayID};
        Directory.CreateDirectory(Report);SessionState.SetString(Key+".Snapshot",JsonUtility.ToJson(snapshot));
        PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+Suffix);SessionState.SetString("IslandLife.Final.SaveSuffix",Suffix);SessionState.SetBool("IslandLife.Final.PlayTest",false);SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    static Snapshot Saved()=>JsonUtility.FromJson<Snapshot>(SessionState.GetString(Key+".Snapshot",""));
    static void RestorePreferences(Snapshot s)
    {
        foreach(var p in s.prefs){if(!p.had)PlayerPrefs.DeleteKey(p.key);else if(p.integer)PlayerPrefs.SetInt(p.key,p.number);else PlayerPrefs.SetString(p.key,p.value);}PlayerPrefs.Save();
    }
    static bool PreferencesMatch(Snapshot s)=>s.prefs.All(p=>PlayerPrefs.HasKey(p.key)==p.had&&(!p.had||(p.integer?PlayerPrefs.GetInt(p.key)==p.number:PlayerPrefs.GetString(p.key)==p.value)));
    static string ValueHash(string value){using var hash=SHA256.Create();return BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value??""))).Replace("-","");}
    static string[] PreferenceDiagnostics(Snapshot s)=>s.prefs.Select(p=>
    {
        bool had=PlayerPrefs.HasKey(p.key);
        string expected=!p.had?"<missing>":p.integer?p.number.ToString(System.Globalization.CultureInfo.InvariantCulture):p.value;
        string actual=!had?"<missing>":p.integer?PlayerPrefs.GetInt(p.key).ToString(System.Globalization.CultureInfo.InvariantCulture):PlayerPrefs.GetString(p.key);
        return "key="+p.key+"; expectedHad="+p.had+"; actualHad="+had+"; expectedValueSHA256="+ValueHash(expected)+"; actualValueSHA256="+ValueHash(actual);
    }).ToArray();
    static void RecoverFailedPreferences()
    {
        if(SessionState.GetBool(Key,false))return;
        string json=SessionState.GetString(Key+".Snapshot","");
        string restoration=Report+"/QARestoration.txt",play=Report+"/QAPlay.txt";
        if(json.Length==0||!File.Exists(restoration)||!File.Exists(play)||!File.ReadAllText(restoration).Contains("RealAndPriorIsolatedProfilesAndArrowPreferencesRestored=False")||!File.ReadAllText(play).Contains("Passed=False"))return;
        string token=ValueHash(json);
        if(SessionState.GetString(Key+".RecoveredFailedSnapshot","")==token)return;
        var previous=JsonUtility.FromJson<Snapshot>(json);Need(previous!=null&&previous.prefs!=null,"Prior failed preference snapshot is malformed; preserve it for review");
        var diagnostics=new List<string>{"One-time recovery of the prior failed QA's protected preferences before taking a new snapshot.","SnapshotSHA256="+token,"Before recovery:"};
        diagnostics.AddRange(PreferenceDiagnostics(previous));RestorePreferences(previous);diagnostics.Add("After recovery:");diagnostics.AddRange(PreferenceDiagnostics(previous));
        bool okay=PreferencesMatch(previous);diagnostics.Add("Recovered="+okay);Directory.CreateDirectory(Report);File.WriteAllLines(Report+"/QAPriorFailedPreferenceRecovery.txt",diagnostics);
        Need(okay,"Prior failed QA preferences could not be restored; original snapshot retained");SessionState.SetString(Key+".RecoveredFailedSnapshot",token);
    }
    static void Mode(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){stage=errors=jumps=moves=0;finished=false;started=stageAt=EditorApplication.timeSinceStartup;log.Clear();Application.logMessageReceived+=Observe;EditorApplication.update+=Tick;Application.runInBackground=true;}
        if(state==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Application.logMessageReceived-=Observe;var s=Saved();RestorePreferences(s);Application.runInBackground=s.background;Time.timeScale=s.timeScale;Cursor.lockState=(CursorLockMode)s.cursorLock;Cursor.visible=s.cursorVisible;if(!finished)File.AppendAllText(Report+"/QAPlay.txt","\nInterrupted; protected profiles/preferences restored; Passed=False\n");}
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            var s=Saved();
            // FirstDay.OnDisable can save after ExitingPlayMode observers. Restore again once all runtime objects are gone.
            var lateDiagnostics=PreferenceDiagnostics(s);RestorePreferences(s);
            if(!PreferencesMatch(s))File.WriteAllLines(Report+"/QAPreferenceMismatch.txt",PreferenceDiagnostics(s));
            else File.WriteAllLines(Report+"/QAPreferenceRestorationDiagnostics.txt",new[]{"Before final Edit Mode restoration:"}.Concat(lateDiagnostics).Concat(new[]{"After final Edit Mode restoration:"}).Concat(PreferenceDiagnostics(s)));
            SessionState.SetString("IslandLife.Final.SaveSuffix",s.suffix);SessionState.SetBool("IslandLife.Final.PlayTest",s.oldTest);Cursor.lockState=(CursorLockMode)s.cursorLock;Cursor.visible=s.cursorVisible;
            var original=Find<FirstDay>();var current=IslandGroundReadabilityQA.CaptureStructure();
            bool pose=Vector3.Distance(original.notes.player.position,s.player)<.0001f&&Quaternion.Angle(original.notes.player.rotation,s.rotation)<.001f&&Mathf.Abs(original.atmosphere.Minutes-s.minute)<.0001f;
            bool scene=FileHash(ScenePath)==s.sceneHash,build=FileHash("ProjectSettings/EditorBuildSettings.asset")==s.buildHash,profiles=PreferencesMatch(s),structure=JsonUtility.ToJson(current)==s.structure;
            File.WriteAllLines(Report+"/QARestoration.txt",new[]{"EditorPlaying="+EditorApplication.isPlaying,"SceneDirty="+UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty,"RealAndPriorIsolatedProfilesAndArrowPreferencesRestored="+profiles,"SaveSuffixAndTestFlagRestored="+(SessionState.GetString("IslandLife.Final.SaveSuffix","")==s.suffix&&SessionState.GetBool("IslandLife.Final.PlayTest",false)==s.oldTest),"EditorPlayerClockRestored="+pose,"CursorRestored="+(Cursor.lockState==(CursorLockMode)s.cursorLock&&Cursor.visible==s.cursorVisible),"SerializedSceneFileUnchanged="+scene,"BuildSettingsUnchanged="+build,"SavedSceneStructureUnchanged="+structure,"Passed="+(scene&&build&&profiles&&pose&&structure)});
            SessionState.EraseBool(Key);
        }
    }
    static void Observe(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert){errors++;log.Add(message+"\n"+stack);}}
    static Vector3 Feet=>capsule.transform.TransformPoint(capsule.center-Vector3.up*capsule.height*.5f);
    static float Flat(Vector3 a,Vector3 b)=>Vector3.ProjectOnPlane(a-b,Vector3.up).magnitude;
    static void PlaceFixture(Vector3 feet)
    {
        capsule.enabled=false;capsule.transform.position+=feet+Vector3.up*.006f-Feet;capsule.enabled=true;Physics.SyncTransforms();vertical=-2;
    }
    static void Tide(float minute){day.atmosphere.townClock.currentMinute=minute;route.UpdateWaterVisuals();}
    static bool CrossingSupport(Vector3 baseGoal,out RaycastHit support)
    {
        support=default;
        if(Feet.y<baseGoal.y)return false;
        foreach(var hit in Physics.RaycastAll(Feet+Vector3.up*.035f,Vector3.down,.135f,~(1<<2),QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance))
        {
            if(hit.transform.IsChildOf(capsule.transform)||hit.normal.y<.65f||Mathf.Abs(hit.point.y-Feet.y)>.10f)continue;
            bool bridge=route.bridge!=null&&hit.transform.IsChildOf(route.bridge);
            bool stone=route.steppingStones.Any(t=>t!=null&&hit.transform.IsChildOf(t));
            if(!bridge&&!stone)continue;
            support=hit;return true;
        }
        return false;
    }
    static void Walk(Vector3[] points,string label,bool jump)
    {
        Need(points.Length>=2,"Missing "+label);PlaceFixture(points[0]);int count=moves;float worst=0;
        for(int p=1;p<points.Length;p++)
        {
            var goal=points[p];bool launched=false,airborne=false;float startY=Feet.y;int ticks=0;float dt=1f/90f;
            float speed=Mathf.Max(.25f,jump?motion.runSpeed:motion.walkSpeed);int limit=Mathf.CeilToInt(Flat(Feet,goal)/speed/dt)*3+450;
            while(ticks++<limit)
            {
                float distance=Flat(Feet,goal);
                if(distance<.045f&&capsule.isGrounded)
                {
                    if(Mathf.Abs(Feet.y-goal.y)<.11f)break;
                    if(CrossingSupport(goal,out var support))
                    {
                        log.Add("SUPPORT "+label+" point="+p+" reached actual bridge/stone tread="+support.collider.name+" feet="+Feet+" above base terrain goal="+goal);
                        break;
                    }
                }
                if(capsule.isGrounded&&vertical<0)vertical=-2;
                float flight=2*Mathf.Sqrt(2*motion.firstPersonJumpHeight/Mathf.Max(.1f,Mathf.Abs(motion.gravity)));
                if(jump&&capsule.isGrounded&&(distance<Mathf.Max(.40f,speed*flight*.78f)||goal.y-Feet.y>capsule.stepOffset))
                {
                    if(launched&&airborne){jumps++;airborne=false;}
                    vertical=Mathf.Sqrt(2*Mathf.Abs(motion.gravity)*motion.firstPersonJumpHeight);launched=true;startY=Feet.y;
                }
                vertical+=motion.gravity*dt;
                var direction=Vector3.ProjectOnPlane(goal-Feet,Vector3.up);var step=Vector3.ClampMagnitude(direction,speed*dt);
                capsule.Move(step+Vector3.up*(vertical*dt));moves++;
                if(Feet.y>startY+.025f)airborne=true;
                if(route.TrySample(Feet,out _,out float depth))worst=Mathf.Max(worst,depth);
                Need(Feet.y>route.minimumBed-.4f,"Fell below authored physical route "+label+" point="+p);
            }
            if(ticks>=limit)
            {
                string blockers=string.Join(";",Physics.OverlapCapsule(Feet+Vector3.up*.08f,Feet+Vector3.up*.38f,capsule.radius+.015f,~(1<<2),QueryTriggerInteraction.Ignore).Where(c=>c!=capsule).Select(c=>c.name+"@"+c.bounds));
                log.Add("BLOCKED "+label+" point="+p+" feet="+Feet+" goal="+goal+" colliders="+blockers);
                Photo("Blocked-"+label,Feet+new Vector3(.7f,.6f,-.7f),Feet+Vector3.up*.15f);
                throw new InvalidOperationException("Actual CharacterController could not finish "+label+" point "+p);
            }
            if(launched&&airborne)jumps++;
        }
        Need(!jump||jumps>0,"No observed real CC jump arc");
        log.Add("PASS physical "+label+": "+(points.Length-1)+" successive waypoint segments, "+(moves-count)+" CC.Move steps; max local water depth="+worst+"; no teleport between route points");
    }
    static void StructuralAndWater()
    {
        Need(route.transform.childCount==3&&trade.clayJourney==route&&route.notePoint.GetComponentsInParent<Transform>().Contains(route.hut),"Production route references incomplete");
        Need(route.levelPosts.Length==2&&route.steppingStones.Length>=3&&route.ground.Length>=12,"Missing physical crossing or ground registry");
        foreach(var renderer in route.GetComponentsInChildren<MeshRenderer>())foreach(var material in renderer.sharedMaterials)Need(material!=null&&material.shader!=null&&material.shader.isSupported&&!ShaderUtil.ShaderHasError(material.shader),"Invalid route material: "+renderer.name);
        var coast=CoastalSeafaring.Active;Need(coast!=null,"Existing coastal water query missing");oceanSurface=coast.Surface;
        var ocean=day.atmosphere.transform.Find("Animated ocean");if(ocean!=null){oceanPosition=ocean.position;oceanScale=ocean.localScale;}
        float low=route.WaterLevelAt(990),high=route.WaterLevelAt(810);Need(Mathf.Abs(low-route.lowWater)<.001f&&Mathf.Abs(high-route.highWater)<.001f,"Local tide extrema not deterministic");
        float maximum=0;int wet=0;
        foreach(float minute in new[]{990f,810f})
        {
            Tide(minute);
            for(int i=1;i<route.tidalCenterline.Length;i++)for(float t=0;t<=1;t+=.05f)
            {
                var p=Vector3.Lerp(route.tidalCenterline[i-1],route.tidalCenterline[i],t);if(!route.GroundAt(p,out var h))continue;
                if(!route.TrySample(h.point,out float level,out float depth))continue;
                Need(Mathf.Abs(level-route.WaterLevel)<.0001f,"Bounded water query mismatches visible level");maximum=Mathf.Max(maximum,depth);if(depth>.04f)wet++;
                coast.SampleWater(h.point,out var sampled,out _);Need(Mathf.Abs(sampled-level)<.001f,"Player water sampling falls through to global ocean inside owned shoal");
            }
        }
        Need(wet>0&&maximum<=.29f,"Local shoal should be wadeable; depth="+maximum);
        Need(!route.TrySample(route.fork+Vector3.right*30,out _,out _),"Tide escaped bounded corridor");
        Need(Mathf.Abs(coast.Surface-oceanSurface)<.0001f,"Local tide changed global ocean surface");
        if(ocean!=null)Need(ocean.position==oceanPosition&&ocean.localScale==oceanScale,"Local tide moved/rescaled global ocean");
        log.Add("PASS bounded low/high tide="+low+"/"+high+"; maximum wading="+maximum+"; global ocean unchanged");
    }
    static void SetTrade(IssumPotteryTrade.ProgressData value)=>Call(trade,"Restore",value);
    static bool Interact(Transform at)=>(bool)Call(day,"InteractFinal",at);
    static void ApproachFixture(Transform point)
    {
        // Separate interaction fixture only. Route traversal above never uses these teleports.
        for(int n=0;n<16;n++)
        {
            float a=n*Mathf.PI/8;var p=point.position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.36f;
            if(!route.GroundAt(p,out var h))continue;PlaceFixture(h.point);
            if(trade.FindTarget(day.notes.player.position,day.notes.Coins,out var target,out _)&&target==point)return;
        }
        throw new InvalidOperationException("No physical F interaction approach for "+point.name);
    }
    static void NoteAndTracking()
    {
        SetTrade(default);PlaceFixture(route.hut.position-route.hut.forward*.20f);
        if(!route.CanReadNote(day.notes.player.position))ApproachFixture(route.notePoint);
        Need(route.CanReadNote(day.notes.player.position),"Visible hut note is blocked from actual player");
        var previous=trade.Saved;int coins=day.notes.Coins;Need(Interact(route.notePoint)&&route.NoteRead,"Existing F interaction dispatcher cannot read visible note");
        var noted=trade.Saved;noted.watchNoteRead=false;Need(JsonUtility.ToJson(noted)==JsonUtility.ToJson(previous)&&day.notes.Coins==coins,"Reading note changed inventory/reward/unlock state");
        Call(day,"SaveFinal");var saved=Call(day,"ReadFinal");Call(day,"RestoreFinal",saved);Need(route.NoteRead,"Note-read bool did not survive full game save roundtrip");
        var legacy=JsonUtility.FromJson<IssumPotteryTrade.ProgressData>("{\"completed\":0,\"active\":true,\"clay\":1}");Need(!legacy.watchNoteRead,"Legacy profile acquired note-read flag");
        Photo("Hill-Hut-Note",route.hut.position-route.hut.forward*.85f+Vector3.up*.43f,route.notePoint.position);
        var quests=day.GetComponent<IslandExpeditionContracts>();Need(quests!=null,"Existing island contracts missing");quests.Restore(null);if(day.careers!=null)day.careers.Restore(null);
        SetTrade(new IssumPotteryTrade.ProgressData{active=true,tracked=true,watchNoteRead=true});PlaceFixture(route.fork);quests.RefreshRegion();
        Need(day.HasTrackedPotteryMission&&day.Objective==trade.clayBank&&!day.HasLocalIslandMission,"Passive island offer obscures active tracked pottery");
        quests.Restore(new IslandExpeditionContracts.ProgressData{activeRegion=5,completedByRegion=new int[quests.regions.Length],step=0,remaining=150});quests.RefreshRegion();
        Need(quests.HasActiveContract&&day.Objective==quests.Objective,"Pottery overrides an active island contract");quests.Restore(null);
        if(day.careers!=null)
        {
            var speakers=(IEnumerable)typeof(IslandResidentSocial).GetField("speakers",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(day.careers);
            var options=speakers.Cast<IslandResidentSocial.Speaker>().Where(s=>s.point!=null).Take(2).ToArray();Need(options.Length==2,"Missing existing career speakers");
            day.careers.Restore(new IslandResidentSocial.ProgressData{job=IslandResidentSocial.Job.Delivery,owner=options[0].id,recipient=options[1].id});
            Need(day.careers.ActiveJob!=IslandResidentSocial.Job.None&&day.Objective==day.careers.Objective,"Pottery overrides an active career");day.careers.Restore(null);
        }
        log.Add("PASS actual F dispatcher, visible note, bool-only note progress/full save+legacy migration; pottery beats passive offer while active contract/career retain priority");
    }
    static void GuidanceAndPhotos()
    {
        var trail=Find<IslandMissionTrail>();var map=Find<IslandWorldMap>();var hud=Find<IslandMissionDistanceHUD>();
        PlaceFixture(route.fork);map.SetWaypoint(trade.clayBank.position,"Vỉa sét Bến Đông");map.RebuildRoute();
        trail.SetDirectionArrows(true,false);trail.RefreshVisuals();var goal=map.Waypoint;
        trail.SetDirectionArrows(false,true);hud.RefreshDisplay();Need(!trail.DirectionArrowsVisible&&trail.VisibleMarkerCount==0,"F8 action left direction arrows visible");
        Need(map.HasWaypoint&&map.Waypoint==goal&&trail.BeaconVisible&&hud.Visible&&hud.DistanceText.Length>0,"F8 hid waypoint/beacon/metres");
        var views=day.atmosphere.playerView.GetComponent<IssumVillageCamera>();Need(views!=null,"Three G camera modes missing");for(int i=0;i<3;i++){views.SetMode(i);Need((int)views.Current==i,"G camera mode failed");}views.SetMode(0);
        var fps=day.atmosphere.playerView.GetComponent<IssumFirstPersonView>();float eye=Mathf.Clamp((day.notes.player.TransformPoint(fps.eyeLocalPosition)-Feet).y,.25f,.5f);
        foreach(float minute in new[]{990f,810f}){Tide(minute);Photo(minute==990?"Fork-Low-ArrowsOff":"Fork-High-ArrowsOff",route.fork+Vector3.up*eye,route.bridge.position+Vector3.up*.03f);}
        Photo("Stone-Wet-Detail",route.steppingStones[2].position+new Vector3(.45f,.32f,-.45f),route.steppingStones[2].position-Vector3.up*.035f);
        log.Add("PASS F8 handler API hides only directional arrows; beacon, metres, waypoint and three G modes retained. Screenshots use actual micro-scale eye. Hardware key events are not synthesized.");
    }
    static void Tick()
    {
        try
        {
            Need(EditorApplication.timeSinceStartup-started<180,"Clay QA timeout stage="+stage);
            if(stage==0)
            {
                if(EditorApplication.timeSinceStartup-started<1)return;
                day=Find<FirstDay>();route=Find<IslandClayJourney>();trade=day.potteryTrade;capsule=day.notes.player.GetComponent<CharacterController>();motion=day.notes.player.GetComponent<PlayerController>();
                Call(day,"StartFinalGame",false);motion.enabled=false;Time.timeScale=1;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
                StructuralAndWater();Tide(990);Walk(route.coastRoute,"Low-Coast",false);Tide(810);Walk(route.hillRoute,"High-Hill",false);
                var high=new List<Vector3>{route.fork,route.coastRoute[1],route.steppingStones[0].position,route.bridge.position-route.bridge.forward*.48f,route.bridge.position+route.bridge.forward*.48f};high.AddRange(route.steppingStones.Skip(1).Select(s=>s.position));high.Add(route.rejoin);
                Walk(high.ToArray(),"High-Bridge-Stones",true);NoteAndTracking();GuidanceAndPhotos();
                SetTrade(new IssumPotteryTrade.ProgressData{watchNoteRead=true});ApproachFixture(trade.board);Need(Interact(trade.board)&&trade.Needed==2&&trade.Pay==24,"Original first pottery order changed");
                ApproachFixture(trade.clayBank);Need(Interact(trade.clayBank)&&trade.Saved.clay==1,"Original clay F point no longer gathers one unit");stage=1;stageAt=EditorApplication.timeSinceStartup;return;
            }
            if(stage==1)
            {
                if(EditorApplication.timeSinceStartup-stageAt<.55)return;
                Need(Interact(trade.clayBank)&&trade.Saved.clay==2,"Second original gather failed after cooldown");ApproachFixture(trade.kiln);Need(Interact(trade.kiln)&&trade.Saved.baking==2&&Mathf.Abs(trade.Saved.bakeRemaining-3)<.01f,"Original kiln recipe/time changed");
                object[] args={3f,0,""};Need((bool)Call(trade,"Tick",args)&&((int)args[1])==8&&trade.Saved.fired==2,"First-bake reward changed");Call(day,"RewardCoins",8,true);int paid=day.notes.Coins;
                ApproachFixture(trade.harbor);Need(Interact(trade.harbor)&&day.notes.Coins-paid==24&&trade.Saved.completed==1,"Original pottery delivery/pay changed");paid=day.notes.Coins;Need(!Interact(trade.harbor)&&day.notes.Coins==paid,"Duplicate pottery reward");
                Need(IssumPotteryTrade.UpgradePrice==22&&IssumPotteryTrade.SampleReward==8,"Original pottery constants changed");
                log.Add("PASS original clay identity/F gather, two-unit first recipe,3s kiln,8 sample reward,24 first delivery,22 upgrade; repeated F cannot pay twice");IslandGroundReadabilityQA.CaptureFinalGroundViews(day);Need(errors==0,"Runtime errors="+errors);End(true);
            }
        }
        catch(Exception e){log.Add(e.ToString());End(false);}
    }
    static void Photo(string name,Vector3 eye,Vector3 target)
    {
        var camera=day.atmosphere.playerView;var p=camera.transform.position;var q=camera.transform.rotation;float fov=camera.fieldOfView,near=camera.nearClipPlane;var prior=camera.targetTexture;var active=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(1280,800,24);Texture2D image=null;
        try{camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));camera.fieldOfView=58;camera.nearClipPlane=.012f;camera.targetTexture=rt;RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=rt});RenderTexture.active=rt;image=new Texture2D(1280,800,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,800),0,0);image.Apply();File.WriteAllBytes(Report+"/QA-"+name+".png",image.EncodeToPNG());}
        finally{if(image!=null)Object.DestroyImmediate(image);camera.targetTexture=prior;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);camera.transform.SetPositionAndRotation(p,q);camera.fieldOfView=fov;camera.nearClipPlane=near;}
    }
    static void End(bool passed){if(finished)return;finished=true;log.Add("Passed="+passed+"; RuntimeErrors="+errors+"; CCMoveSteps="+moves+"; ObservedJumpArcs="+jumps+"; Stage="+stage+". Physical route tests use actual production CC.Move integration; interaction/key handlers are invoked through production APIs; no hardware-input or FPS claim.");File.WriteAllLines(Report+"/QAPlay.txt",log);EditorApplication.ExitPlaymode();}
}
