using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using IslandLife;
using IslandLife.UI;
using IslandSurvival.Player;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using Object = UnityEngine.Object;

// Runs only against the saved main scene, under an isolated save suffix.
[InitializeOnLoad] public static class IslandTransitMissionQA
{
    const string Report="SketchfabReports/IslandTransitFix", Key="IslandLife.TransitMission.QA", Suffix=".transit-mission-qa";
    static int stage, region, errors, restriction, initialVisited;
    static double start, at;
    static FirstDay day;
    static CoastalFieldNotes notes;
    static IslandExpeditionContracts contracts;
    static IslandWorldMap map;
    static CharacterController capsule;
    static string initialStory;
    static float oldScale, initialMinute;
    static CursorLockMode oldCursor;
    static bool oldVisible;
    static readonly List<string> log=new();
    static IslandExpeditionContracts.ProgressData frozen;
    static string frozenJson;
    static GameObject forestSign;

    static IslandTransitMissionQA(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=Mode;}
    static void Poll()
    {
        var request=Report+"/QA.request";
        if(!File.Exists(request)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        File.Delete(request);
        try{Run();}catch(Exception e){Directory.CreateDirectory(Report);File.WriteAllText(Report+"/QAFailure.txt",e.ToString());Debug.LogException(e);}
    }
    public static void Run()
    {
        Need(!EditorApplication.isPlayingOrWillChangePlaymode,"Need Edit Mode");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        Need(scene.path=="Assets/Scenes/IslandLifeFinal.unity"&&!scene.isDirty,"Need saved original main scene");
        Directory.CreateDirectory(Report);
        SessionState.SetString(Key+".Save",PlayerPrefs.GetString(FirstDay.FinalSaveKey,""));
        SessionState.SetBool(Key+".Had",PlayerPrefs.HasKey(FirstDay.FinalSaveKey));
        SessionState.SetString(Key+".Suffix",SessionState.GetString("IslandLife.Final.SaveSuffix",""));
        SessionState.SetBool(Key+".OldTest",SessionState.GetBool("IslandLife.Final.PlayTest",false));
        SessionState.SetBool("IslandLife.Final.PlayTest",false);
        SessionState.SetString("IslandLife.Final.SaveSuffix",Suffix);
        SessionState.SetBool(Key,true);
        EditorApplication.ExecuteMenuItem("Window/General/Game");
        EditorApplication.EnterPlaymode();
    }
    static void Mode(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){stage=region=restriction=errors=0;start=at=EditorApplication.timeSinceStartup;log.Clear();Application.logMessageReceived+=Observe;EditorApplication.update+=Tick;Application.runInBackground=true;}
        if(state==PlayModeStateChange.ExitingPlayMode){Application.logMessageReceived-=Observe;EditorApplication.update-=Tick;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+Suffix);if(SessionState.GetBool(Key+".Had",false))PlayerPrefs.SetString(FirstDay.FinalSaveKey,SessionState.GetString(Key+".Save",""));else PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey);PlayerPrefs.Save();}
        if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetString("IslandLife.Final.SaveSuffix",SessionState.GetString(Key+".Suffix",""));SessionState.SetBool("IslandLife.Final.PlayTest",SessionState.GetBool(Key+".OldTest",false));SessionState.EraseBool(Key);}
    }
    static void Observe(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert){errors++;log.Add(message+" | "+stack);}}
    static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    static object Call(string method,params object[] args)=>typeof(FirstDay).GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(day,args);
    static void Screen(string name)=>ScreenCapture.CaptureScreenshot(Path.GetFullPath(Report+"/"+name+".png"));
    static void Next(int value){stage=value;at=EditorApplication.timeSinceStartup;}
    static string Story()=>day.State+"|"+day.Collected+"|"+notes.Coins;
    static void At(Vector3 point){capsule.enabled=false;notes.player.position=point+Vector3.up*.02f;capsule.enabled=true;Physics.SyncTransforms();contracts.RefreshRegion();day.RefreshIslandMission();}
    static void Refresh(){contracts.RefreshRegion();day.RefreshIslandMission();}
    static bool Approach(Transform point,Func<bool> action)
    {
        for(int i=0;i<12;i++){float a=i*Mathf.PI/6;var p=point.position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.52f;if(!NavMesh.SamplePosition(p,out var hit,.22f,NavMesh.AllAreas)||Mathf.Abs(hit.position.y-point.position.y)>.20f)continue;At(hit.position);if(action())return true;}return false;
    }
    static void CheckContext(int expected,bool annex)
    {
        Refresh();
        Need(IslandRegionContext.RegionFor(notes.player.position)==expected,"Physical region wrong at "+notes.player.position+" expected="+expected);
        Need(contracts.CurrentRegion==expected&&day.LocalMissionRegion==expected,"HUD region did not follow arrival: "+expected);
        if(expected>0||annex)
        {
            Need(contracts.ShowsLocalMission,"Local task not persistently visible on island "+expected);
            Need(!string.IsNullOrEmpty(day.LocalMissionTitle)&&!string.IsNullOrEmpty(day.LocalMissionText),"Local HUD has empty labels "+expected);
            Need(day.LocalMissionObjective!=null&&day.Objective==day.LocalMissionObjective,"Primary target not local "+expected);
            Need(day.Objective!=day.guide&&!day.LocalMissionText.Contains("Gặp trưởng làng"),"Issum story leaked into foreign/local annex HUD "+expected);
            Need(map.HasWaypoint&&Vector3.Distance(map.Waypoint,day.LocalMissionObjective.position)<.025f,"Waypoint did not follow local task "+expected);
            map.RebuildRoute();Need((map.HasWalkingRoute||Vector3.Distance(notes.player.position,day.LocalMissionObjective.position)<.65f)&&!map.RequiresBoat,"Local task did not get a walking route/arrival "+expected+" / "+map.RouteSummary);
        }
        else { Need(day.State==FirstDay.Chapter.Welcome&&day.Objective==day.guide,"Original Issum story was not restored on return");Need(map.HasWaypoint&&Vector3.Distance(map.Waypoint,day.guide.position)<.025f,"Original Issum route did not resume on return"); }
        Need(Story()==initialStory,"Island switch changed original quest/currency");
        Need(day.Visited>=initialVisited,"Island switch lost original discovery progress");
    }
    static void ShowGameScreen(string value)
    {
        var type=typeof(FirstDay).GetNestedType("ScreenMode",BindingFlags.NonPublic);
        Call("ShowScreen",Enum.Parse(type,value));
    }
    static void CheckSavedForest(float expectedRemaining=100)
    {
        Need(contracts.ActiveRegion==1&&contracts.CurrentStepIndex==2&&contracts.Cargo==3,"Forest suspended contract step/cargo was not restored");
        Need(contracts.Remaining<=expectedRemaining+.01f&&contracts.Remaining>=expectedRemaining-1.5f,"Forest timed contract counted down while away: "+contracts.Remaining);
        Need(contracts.CurrentContractIndex(1)==2,"Forest completed chain reset");
    }
    static void Tick()
    {
        try
        {
            double elapsed=EditorApplication.timeSinceStartup-at;
            Need(EditorApplication.timeSinceStartup-start<150,"Transit QA timeout stage="+stage);
            if(stage==0)
            {
                if(elapsed<2)return;day=Object.FindAnyObjectByType<FirstDay>();notes=day!=null?day.notes:null;Need(day!=null&&notes!=null,"Missing FirstDay/notes");
                Need(!notes.OpenIslandPicker(),"Picker opened over biography/title");
                Call("StartFinalGame",false);initialMinute=day.atmosphere.townClock.currentMinute;day.atmosphere.townClock.currentMinute=600;
                notes.player.GetComponent<PlayerController>().enabled=false;capsule=notes.player.GetComponent<CharacterController>();contracts=day.GetComponent<IslandExpeditionContracts>();map=Object.FindAnyObjectByType<IslandWorldMap>();
                Need(contracts!=null&&map!=null&&notes.landingPoints.Length==6,"Six islands/map/contracts missing");Need(notes.Travel(0),"Cannot reset to original port");Refresh();initialStory=Story();initialVisited=day.Visited;Next(1);return;
            }
            if(stage==1&&elapsed>.2)
            {
                oldScale=Time.timeScale;oldCursor=Cursor.lockState;oldVisible=Cursor.visible;
                Need(notes.OpenIslandPicker()&&notes.IsIslandPickerOpen,"Picker cannot open outdoors");
                Need(Time.timeScale==0&&Cursor.lockState==CursorLockMode.None&&Cursor.visible&&CoastalFieldNotes.BlocksGameplayInput,"Picker did not pause/unlock/block gameplay");
                Need(!map.Open(),"World map opened over travel picker");if(region==0)Screen("Island-picker");Next(2);return;
            }
            if(stage==2&&elapsed>.2)
            {
                int target=(region+1)%6;Need(notes.SelectIsland(target),"Picker destination failed "+target);Need(!notes.IsIslandPickerOpen,"Picker remained open after travel");Need(Time.timeScale==oldScale&&Cursor.lockState==oldCursor&&Cursor.visible==oldVisible,"Picker did not restore cursor/time");Need(Vector3.Distance(notes.player.position,notes.landingPoints[target].position)<.05f,"Travel did not land at destination");Refresh();Need(IslandRegionContext.RegionFor(notes.player.position)==target&&contracts.CurrentRegion==target,"Arrival event did not refresh physical region");Next(3);return;
            }
            if(stage==3&&elapsed>.3)
            {
                int target=(region+1)%6;CheckContext(target,false);if(target==1)Screen("Forest-HUD-at-port");log.Add("PASS destination "+target+" picker selection, original port HUD/objective and local route");
                if(++region<6){Next(1);return;}region=0;Next(4);return;
            }
            if(stage==4&&elapsed>.15)
            {
                At(contracts.regions[region].basePoint.position);CheckContext(region,true);if(region==0){Need(notes.Travel(0),"Cannot return from annex0 to original Issum");CheckContext(0,false);log.Add("PASS same-region annex0 to original Issum switches objective and automatic route");}if(region==1)Screen("Forest-HUD-in-town");log.Add("PASS annex "+region+" context follows walking/position change without boat event");if(++region<6){Next(4);return;}Next(5);return;
            }
            if(stage==5&&elapsed>.15)
            {
                At(contracts.regions[1].basePoint.position);var completed=new int[6];completed[1]=2;
                contracts.Restore(new IslandExpeditionContracts.ProgressData{version=1,completedByRegion=completed,activeRegion=1,step=2,cargo=3,remaining=100});Refresh();CheckSavedForest();Need(contracts.Saved.version>=2,"Legacy contract save was not migrated");
                day.SaveCareerProgress();var stored=Call("ReadFinal");Need(stored!=null,"Full profile not saved");Call("RestoreFinal",stored);Refresh();CheckSavedForest();
                frozen=contracts.Saved;frozenJson=JsonUtility.ToJson(frozen);Need(notes.Travel(2),"Cannot leave forest");Refresh();Need(contracts.CurrentRegion==2&&contracts.ActiveRegion!=1,"Forest active task still owns foreign HUD");contracts.TickDeadline(50);Need(contracts.CurrentContractIndex(1)==2,"Leaving island reset completed chain");
                Need(Approach(contracts.regions[2].basePoint,()=>contracts.Accept(2)),"Cannot accept a mine task while forest task is suspended");var step=contracts.CurrentStep;Need(step!=null&&Approach(step.point,()=>contracts.Interact())&&contracts.TickWork(step.duration),"Mine work cannot progress independently");Need(contracts.CurrentStepIndex==1,"Mine work step not recorded");
                day.SaveCareerProgress();stored=Call("ReadFinal");Call("RestoreFinal",stored);Refresh();Need(contracts.ActiveRegion==2&&contracts.CurrentStepIndex==1,"Mine slot lost on full save/reload");
                Need(notes.Travel(1),"Cannot return to forest");Refresh();CheckSavedForest();Need(JsonUtility.ToJson(frozen)==frozenJson,"Saved suspended slots share live mutable state");
                day.SaveCareerProgress();stored=Call("ReadFinal");Need(notes.Travel(2),"Cannot revisit mine");Refresh();Need(contracts.ActiveRegion==2&&contracts.CurrentStepIndex==1,"Mine slot did not resume");contracts.CancelActive();Need(!contracts.HasActiveContract,"Mine cancel failed");Need(notes.Travel(1),"Cannot return after mine cancel");Refresh();CheckSavedForest();Call("RestoreFinal",stored);Refresh();CheckSavedForest();
                log.Add("PASS v1 migration, independent island slots, cargo/step/remaining preserved, deadline paused away, full profile reload, cancellation isolation and deep saved copies");Next(6);return;
            }
            if(stage==6&&elapsed>.2)
            {
                if(restriction==0){Need(notes.OpenIslandPicker(),"Picker cannot reopen");notes.CloseIslandPicker();Need(!notes.IsIslandPickerOpen&&Time.timeScale==1&&Cursor.lockState==CursorLockMode.Locked,"Close API did not restore gameplay");restriction++;Next(6);return;}
                if(restriction==1){Need(map.Open(),"Map cannot open normally");Need(!notes.OpenIslandPicker(),"Picker opened over map");map.Close();restriction++;Next(6);return;}
                if(restriction==2){ShowGameScreen("Paused");Need(!notes.OpenIslandPicker(),"Picker opened during pause");ShowGameScreen("Playing");restriction++;Next(6);return;}
                if(restriction==3){var houses=Object.FindAnyObjectByType<IslandSettlementRevision>();Need(houses!=null,"No physical homes");At(houses.districts[0].homes[0].Find("RoomCenter").position);Need(!notes.OpenIslandPicker(),"Picker opened inside a physical house");restriction++;Next(6);return;}
                var portal=Object.FindObjectsByType<IssumRoomEntrance>().First(p=>p.player==capsule&&p.room!=null&&p.entry!=null);if(!portal.door.IsOpen){Need(portal.door.TryToggle(null),"Portal door cannot open");portal.door.Advance(1);Physics.SyncTransforms();}Need(portal.EnterRoom(),"Legacy interior cannot enter");Need(!notes.OpenIslandPicker(),"Picker opened inside legacy portal room");Need(portal.ReturnToIsland(),"Legacy interior cannot exit");
                var views=day.atmosphere.playerView.GetComponent<IssumVillageCamera>();Need(views!=null,"Missing three camera modes");var first=views.Current;var seen=new HashSet<IssumVillageCamera.Mode>();for(int i=0;i<3;i++){views.NextMode();seen.Add(views.Current);}Need(seen.Count==3&&views.Current==first,"Three camera modes changed");
                log.Add("PASS picker close, cursor/time, title/pause/map and two types of house restrictions; three camera modes retained. API paths tested, hardware RMB/G events are not synthesized.");CheckSigns();Next(7);return;
            }
            if(stage==7&&elapsed>.2)
            {
                Need(Story()==initialStory&&day.Visited>=initialVisited,"Original story/currency/discovery progress changed by regional mission test");Need(Object.FindObjectsByType<IssumResident>().Length==100,"Original NPC count changed");Need(PlayerPrefs.GetString(FirstDay.FinalSaveKey,"")==SessionState.GetString(Key+".Save",""),"Real user save changed");Need(Object.FindObjectsByType<Camera>().Count(c=>c.isActiveAndEnabled)==1,"Extra runtime camera");Need(errors==0,"Runtime errors="+errors);log.Add("PASS original story, currency, 100 residents and real user save retained; one active camera");End(true);
            }
        }
        catch(Exception ex){log.Add(ex.ToString());End(false);}
    }
    static void CheckSigns()
    {
        var boards=Object.FindObjectsByType<Transform>().Where(t=>t.name=="Bảng hợp đồng • U / F7").ToArray();Need(boards.Length==6,"Expected six contract boards, found "+boards.Length);
        foreach(var board in boards)
        {
            var front=board.Find("Mặt trước • chữ đúng chiều");var back=board.Find("Mặt sau • chữ đúng chiều");Need(front!=null&&back!=null,"Board lacks separately authored front/back");Need(Vector3.Dot(front.forward,back.forward)<-.999f,"Board faces not opposite");
            var body=board.Find("Ván nền kín • chặn chữ mặt sau");Need(body!=null&&body.GetComponent<MeshRenderer>()!=null,"Opaque backing missing");var material=body.GetComponent<MeshRenderer>().sharedMaterial;Need(material!=null&&material.shader.isSupported&&material.renderQueue<2500,"Board does not occlude mirrored rear glyphs");
            foreach(string name in new[]{"Tên đảo","Tên khu","Phím tương tác"})
            {
                var a=front.Find(name).GetComponent<TextMesh>();var b=back.Find(name).GetComponent<TextMesh>();Need(a!=null&&b!=null&&a.text==b.text&&!string.IsNullOrEmpty(a.text),"Board labels differ/empty");
                foreach(var text in new[]{a,b}){Need(text.transform.localToWorldMatrix.determinant>0&&Quaternion.Angle(text.transform.localRotation,Quaternion.identity)<.01f,"Text mirrored by negative scale/rotation");var renderer=text.GetComponent<MeshRenderer>();Need(renderer.sharedMaterial!=null&&renderer.sharedMaterial.shader.isSupported,"Sign text shader unsupported");}
                Need(board.InverseTransformPoint(a.transform.position).z<-.035f&&board.InverseTransformPoint(b.transform.position).z>.035f,"Labels placed on wrong sides of opaque board");
            }
            if(front.Find("Tên đảo").GetComponent<TextMesh>().text.IndexOf("Rừng",StringComparison.OrdinalIgnoreCase)>=0)forestSign=board.gameObject;
        }
        Need(forestSign!=null,"Forest sign not found");var t=forestSign.transform;var target=t.TransformPoint(new Vector3(0,.61f,0));Photo("Forest-sign-front",target-t.forward*1.65f,target);Photo("Forest-sign-back",target+t.forward*1.65f,target);log.Add("PASS six opaque boards with independently oriented, matching front/back text; positive transform determinants and supported materials; actual forest front/back captures");
    }
    static void Photo(string name,Vector3 eye,Vector3 target)
    {
        var node=new GameObject("Transient transit QA capture");var camera=node.AddComponent<Camera>();camera.enabled=false;camera.nearClipPlane=.015f;camera.farClipPlane=150;camera.fieldOfView=42;camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));var rt=RenderTexture.GetTemporary(1280,800,24);var before=RenderTexture.active;
        try{camera.targetTexture=rt;RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=rt});RenderTexture.active=rt;var pixels=new Texture2D(1280,800,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,1280,800),0,0);pixels.Apply();File.WriteAllBytes(Report+"/"+name+".png",pixels.EncodeToPNG());Object.DestroyImmediate(pixels);}finally{RenderTexture.active=before;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(node);}
    }
    static void End(bool pass)
    {
        if(notes!=null&&notes.IsIslandPickerOpen)notes.CloseIslandPicker();if(map!=null&&IslandWorldMap.IsOpen)map.Close();Time.timeScale=1;
        log.Add("Passed="+pass+"; RuntimeErrors="+errors+"; profile isolated; picker selection exercised via its public UI action API");File.WriteAllLines(Report+"/Play.txt",log);EditorApplication.ExitPlaymode();
    }
}
