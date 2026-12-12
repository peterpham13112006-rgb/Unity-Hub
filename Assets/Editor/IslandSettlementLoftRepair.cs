using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FloatingIslandDefense;
using IslandLife;
using IslandSurvival.Player;
using Object=UnityEngine.Object;

// A focused correction for the five residential prefabs with a usable upper loft.
[InitializeOnLoad]public static class IslandSettlementLoftRepair
{
    const string Report="SketchfabReports/SettlementRevision",Key="IslandLife.SettlementLoftQA",Suffix=".settlement-loft-qa";
    static readonly string[] Kinds={"SailmakersLoft","SmithsTownhouse","MillersLoft","ArchivistsTower","MachiyaTownhome"};
    static int stage,errors;static double start;static FirstDay day;static List<string> log=new();
    static IslandSettlementLoftRepair(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=Mode;}
    static void Need(bool condition,string message){if(!condition)throw new Exception(message);}
    static void Poll()
    {
        var p=Report+"/LoftAction.request";
        if(!File.Exists(p)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        string action=File.ReadAllText(p).Trim();File.Delete(p);
        try{if(action=="Repair")Repair();else if(action=="Clearance")Clearance();else if(action=="Test")Run();else throw new Exception(action);File.WriteAllText(Report+"/LoftResult.txt",action+" OK "+DateTime.Now);}
        catch(Exception e){File.WriteAllText(Report+"/LoftFailure.txt",e.ToString());Debug.LogException(e);}
    }
    static string DoorIds()=>string.Join("\n",Object.FindObjectsByType<IssumDoor>(FindObjectsInactive.Include).Select(d=>GlobalObjectId.GetGlobalObjectIdSlow(d).ToString()).OrderBy(s=>s));
    static void Backup(string path,string root)
    {string target=root+"/"+path;Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(path,target,true);if(File.Exists(path+".meta"))File.Copy(path+".meta",target+".meta",true);}
    static void Repair()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();Need(scene.path=="Assets/Scenes/IslandLifeFinal.unity"&&!scene.isDirty,"Need saved main scene");
        var paths=Kinds.Select(kind=>AssetDatabase.FindAssets(kind+" t:Prefab",new[]{"Assets/IslandLifeFinal/ArchipelagoExpansion/Settlement/ResidentialArchitecture"}).Select(AssetDatabase.GUIDToAssetPath).Single(p=>Path.GetFileNameWithoutExtension(p)==kind)).ToArray();
        string backup="Backups/SettlementLoft-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(backup);Backup(scene.path,backup);
        string doorIds=DoorIds();var rows=new List<string>{"Backup="+Path.GetFullPath(backup)};
        for(int index=0;index<Kinds.Length;index++)
        {
            string kind=Kinds[index],path=paths[index];Backup(path,backup);var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                float width=IslandSettlementArchitecture.Footprint(kind).x-.50f,depth=IslandSettlementArchitecture.Footprint(kind).y-1;const float floor=.03f;
                float back=depth*.5f-.06f,oldMax=(width-.12f)*.5f,low=floor+.73f,high=floor+.76f,z0=back-.30f,z1=back;
                var floorCollider=root.GetComponentsInChildren<BoxCollider>(true).SingleOrDefault(c=>Mathf.Abs(c.size.y-.03f)<.0001f&&Mathf.Abs(c.size.z-.30f)<.0001f&&Mathf.Abs(c.transform.localPosition.y-(floor+.745f))<.0001f&&Mathf.Abs(c.size.x-(width-.12f))<.0001f);
                if(floorCollider==null){Need(root.transform.Find("Loft rear landing")!=null,"No original or repaired loft floor: "+kind);rows.Add(kind+" already repaired");continue;}
                var mesh=root.GetComponentsInChildren<MeshFilter>().Select(f=>f.sharedMesh).First(m=>m!=null&&AssetDatabase.GetAssetPath(m).EndsWith(kind+"-JI_Wood_Cedar.asset",StringComparison.Ordinal));
                string meshPath=AssetDatabase.GetAssetPath(mesh);Backup(meshPath,backup);var vertices=mesh.vertices;int changed=0;
                for(int i=0;i<vertices.Length;i++)
                    if(Mathf.Abs(vertices[i].x-oldMax)<.0001f&&(Mathf.Abs(vertices[i].y-low)<.0001f||Mathf.Abs(vertices[i].y-high)<.0001f)&&(Mathf.Abs(vertices[i].z-z0)<.0001f||Mathf.Abs(vertices[i].z-z1)<.0001f))
                    {vertices[i].x-=.42f;changed++;}
                Need(changed==12,"Unexpected loft mesh corner count "+kind+" "+changed);mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
                var p=floorCollider.transform.localPosition;p.x=-.21f;floorCollider.transform.localPosition=p;var size=floorCollider.size;size.x-=.42f;floorCollider.size=size;
                var landing=GameObject.CreatePrimitive(PrimitiveType.Cube);landing.name="Loft rear landing";landing.transform.SetParent(root.transform,false);landing.transform.localPosition=new Vector3(0,floor+.745f,back-.05f);landing.transform.localScale=new Vector3(width-.12f,.03f,.10f);landing.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/IslandLifeFinal/JapaneseIsland/Materials/JI_Wood_Cedar.mat");landing.isStatic=true;
                foreach(var item in new[]{("StairBottom",new Vector3(width*.5f-.23f,floor+.01f,-depth*.5f+.13f)),("StairTop",new Vector3(width*.5f-.23f,floor+.765f,back-.08f)),("LoftLanding",new Vector3(-.21f,floor+.765f,back-.15f))})
                {var marker=new GameObject(item.Item1).transform;marker.SetParent(root.transform,false);marker.localPosition=item.Item2;}
                var lod=root.GetComponent<LODGroup>();if(lod!=null){var levels=lod.GetLODs();if(levels.Length>0){levels[0].renderers=levels[0].renderers.Concat(new[]{landing.GetComponent<Renderer>()}).ToArray();lod.SetLODs(levels);lod.RecalculateBounds();}}
                PrefabUtility.SaveAsPrefabAsset(root,path);rows.Add(kind+" 12 mesh corners + one collider narrowed; stair lane open; rear landing+markers added");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();Need(doorIds==DoorIds(),"Existing scene door IDs changed");EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        rows.Add("Passed=True; all original and new scene Door IDs unchanged; 5 cached prefab meshes corrected without replacing instances");File.WriteAllLines(Report+"/LoftRepair.txt",rows);
    }
    static void Run()
    {
        SessionState.SetString(Key+".Save",PlayerPrefs.GetString(FirstDay.FinalSaveKey,""));SessionState.SetBool(Key+".Had",PlayerPrefs.HasKey(FirstDay.FinalSaveKey));SessionState.SetString(Key+".Suffix",SessionState.GetString("IslandLife.Final.SaveSuffix",""));SessionState.SetBool(Key+".OldTest",SessionState.GetBool("IslandLife.Final.PlayTest",false));
        SessionState.SetBool("IslandLife.Final.PlayTest",false);SessionState.SetString("IslandLife.Final.SaveSuffix",Suffix);SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
    }
    static void Clearance()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();Need(!scene.isDirty,"Need saved scene");string ids=DoorIds();string backup="Backups/SettlementLoft-clearance-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Backup(scene.path,backup);var rows=new List<string>{"Backup="+Path.GetFullPath(backup)};
        foreach(string kind in Kinds)
        {
            string path="Assets/IslandLifeFinal/ArchipelagoExpansion/Settlement/ResidentialArchitecture/"+kind+".prefab";Backup(path,backup);var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                float width=IslandSettlementArchitecture.Footprint(kind).x-.50f,depth=IslandSettlementArchitecture.Footprint(kind).y-1,back=depth*.5f-.06f;const float floor=.03f;var c=root.GetComponentsInChildren<BoxCollider>().Single(x=>Mathf.Abs(x.size.y-.03f)<.0001f&&Mathf.Abs(x.size.z-.30f)<.0001f&&Mathf.Abs(x.transform.localPosition.x+.21f)<.0001f&&Mathf.Abs(x.size.x-(width-.54f))<.0001f);
                var mesh=root.GetComponentsInChildren<MeshFilter>().Select(f=>f.sharedMesh).First(m=>m!=null&&AssetDatabase.GetAssetPath(m).EndsWith(kind+"-JI_Wood_Cedar.asset",StringComparison.Ordinal));Backup(AssetDatabase.GetAssetPath(mesh),backup);var v=mesh.vertices;int changed=0;
                for(int i=0;i<v.Length;i++)if(Mathf.Abs(v[i].x-(width*.5f-.48f))<.0001f&&(Mathf.Abs(v[i].y-(floor+.73f))<.0001f||Mathf.Abs(v[i].y-(floor+.76f))<.0001f)&&(Mathf.Abs(v[i].z-(back-.30f))<.0001f||Mathf.Abs(v[i].z-back)<.0001f)){v[i].x+=.13f;changed++;}
                Need(changed==12,"Clearance vertex count "+kind+" "+changed);mesh.vertices=v;mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);var p=c.transform.localPosition;p.x=-.145f;c.transform.localPosition=p;var size=c.size;size.x=width-.41f;c.size=size;
                var top=root.transform.Find("StairTop");p=top.localPosition;p.z=back-.13f;top.localPosition=p;PrefabUtility.SaveAsPrefabAsset(root,path);rows.Add(kind+" left loft joins stair edge; .120m centerline wall clearance; top waypoint moved inward");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        AssetDatabase.SaveAssets();Need(ids==DoorIds(),"Door IDs changed in clearance correction");EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);rows.Add("Passed=True; Door IDs unchanged");File.WriteAllLines(Report+"/LoftClearance.txt",rows);
    }
    static void Mode(PlayModeStateChange mode)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(mode==PlayModeStateChange.EnteredPlayMode){stage=errors=0;start=EditorApplication.timeSinceStartup;log.Clear();EditorApplication.update+=Tick;Application.logMessageReceived+=Log;Application.runInBackground=true;}
        if(mode==PlayModeStateChange.ExitingPlayMode){EditorApplication.update-=Tick;Application.logMessageReceived-=Log;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+Suffix);if(SessionState.GetBool(Key+".Had",false))PlayerPrefs.SetString(FirstDay.FinalSaveKey,SessionState.GetString(Key+".Save",""));else PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey);PlayerPrefs.Save();}
        if(mode==PlayModeStateChange.EnteredEditMode){SessionState.SetString("IslandLife.Final.SaveSuffix",SessionState.GetString(Key+".Suffix",""));SessionState.SetBool("IslandLife.Final.PlayTest",SessionState.GetBool(Key+".OldTest",false));SessionState.EraseBool(Key);}
    }
    static void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert){errors++;log.Add(message);}}
    static void At(Vector3 p){var cc=day.notes.player.GetComponent<CharacterController>();cc.enabled=false;day.notes.player.position=p+Vector3.up*.012f;cc.enabled=true;Physics.SyncTransforms();cc.Move(Vector3.down*.08f);}
    static void Walk(CharacterController cc,Vector3 goal,string label)
    {
        int count=0;while(Vector3.ProjectOnPlane(goal-day.notes.player.position,Vector3.up).magnitude>.022f&&count++<800)
        {var axis=Vector3.ProjectOnPlane(goal-day.notes.player.position,Vector3.up);cc.Move(Vector3.ClampMagnitude(axis,.013f)+Vector3.down*.009f);}
        if(count>=800){var b=cc.bounds;var hits=Physics.OverlapCapsule(new Vector3(b.center.x,b.min.y+cc.radius,b.center.z),new Vector3(b.center.x,b.max.y-cc.radius,b.center.z),cc.radius+.035f,~0,QueryTriggerInteraction.Ignore);log.Add("Blocked contacts: "+string.Join(";",hits.Where(c=>c!=cc).Select(c=>c.name+" parent="+(c.transform.parent!=null?c.transform.parent.name:"none")+" bounds="+c.bounds)));}Need(count<800,"Capsule blocked "+label+" at="+day.notes.player.position+" target="+goal);
    }
    static void Tick()
    {
        try
        {
            Need(EditorApplication.timeSinceStartup-start<100,"Loft QA timeout");
            if(stage==0){if(EditorApplication.timeSinceStartup-start<2)return;day=Object.FindAnyObjectByType<FirstDay>();Need(day!=null,"No FirstDay");typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(day,new object[]{false});day.atmosphere.townClock.currentMinute=600;day.notes.player.GetComponent<PlayerController>().enabled=false;stage=1;return;}
            if(stage!=1)return;
            var revision=Object.FindAnyObjectByType<IslandSettlementRevision>();Need(revision!=null,"No settlements");var homes=revision.districts.SelectMany(d=>d.homes).ToArray();var cc=day.notes.player.GetComponent<CharacterController>();
            foreach(string kind in Kinds)
            {
                var home=homes.First(t=>t.name.EndsWith("• "+kind,StringComparison.Ordinal));var outside=home.Find("DoorOutside");var door=home.GetComponentInChildren<IssumDoor>();
                At(outside.position);if(!door.IsOpen){Need(door.TryToggle(cc),"Door cannot open "+kind);door.Advance(1);}Physics.SyncTransforms();
                Walk(cc,home.Find("RoomCenter").position,kind+" ground room");
                float width=IslandSettlementArchitecture.Footprint(kind).x-.50f,depth=IslandSettlementArchitecture.Footprint(kind).y-1;const float floor=.03f;float run=(depth-.24f)/13,back=depth*.5f-.06f;
                var bottom=home.Find("StairBottom");var loft=home.Find("LoftLanding");Need(bottom!=null&&loft!=null,"Missing repaired markers "+kind);
                var route=new List<Vector3>{bottom.position};for(int i=0;i<13;i++)route.Add(home.TransformPoint(new Vector3(width*.5f-.23f,floor+(i+1)*(.76f/13),Mathf.Min(-depth*.5f+.17f+(i+.5f)*run,back-.13f))));
                route.Add(home.TransformPoint(new Vector3(width*.5f-.23f,floor+.765f,back-.13f)));route.Add(home.TransformPoint(new Vector3(-.21f,floor+.765f,back-.13f)));route.Add(loft.position);
                foreach(var p in route)Walk(cc,p,kind+" ascent");float localUp=home.InverseTransformPoint(day.notes.player.position).y;Need(Mathf.Abs(localUp-(floor+.76f))<.055f,"Did not reach actual loft height "+kind+" "+localUp);
                foreach(var p in route.AsEnumerable().Reverse())Walk(cc,p,kind+" descent");Walk(cc,home.Find("RoomCenter").position,kind+" return ground");float localDown=home.InverseTransformPoint(day.notes.player.position).y;Need(Mathf.Abs(localDown-floor)<.06f,"Did not descend to ground "+kind+" "+localDown);
                Walk(cc,outside.position,kind+" exit");log.Add("PASS "+kind+" native door + CharacterController 13 steps up/down + loft crossing + exit; feetUp="+localUp.ToString("F3")+" feetDown="+localDown.ToString("F3"));
            }
            Need(errors==0,"RuntimeErrors="+errors);End(true);
        }
        catch(Exception e){log.Add(e.ToString());End(false);}
    }
    static void End(bool passed){log.Add("Passed="+passed+"; RuntimeErrors="+errors+"; original user save preserved");File.WriteAllLines(Report+"/LoftPlay.txt",log);EditorApplication.ExitPlaymode();}
}
