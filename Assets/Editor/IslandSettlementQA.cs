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
using IslandSurvival.Player;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using Object = UnityEngine.Object;

// Integration QA for the actual main scene. Never creates a demo scene or changes the real save.
[InitializeOnLoad] public static class IslandSettlementQA
{
    const string Key="IslandLife.Settlement.QA", Suffix=".settlement-qa", Report="SketchfabReports/SettlementRevision";
    static double start;
    static int stage, districtIndex, errors, walked;
    static FirstDay day;
    static IslandSettlementRevision revision;
    static CharacterController capsule;
    static PlayerController controller;
    static readonly List<string> log=new List<string>();
    struct Lot {public Vector2 center,right,forward,half;}
    static IslandSettlementQA(){EditorApplication.playModeStateChanged+=Mode;}
    public static void Run()
    {
        Need(!EditorApplication.isPlayingOrWillChangePlaymode,"Need Edit Mode");
        Need(Object.FindAnyObjectByType<IslandSettlementRevision>()!=null,"Build settlements first");
        Directory.CreateDirectory(Report);
        SessionState.SetString(Key+".Save",PlayerPrefs.GetString(FirstDay.FinalSaveKey,""));
        SessionState.SetBool(Key+".Had",PlayerPrefs.HasKey(FirstDay.FinalSaveKey));
        SessionState.SetString(Key+".Suffix",SessionState.GetString("IslandLife.Final.SaveSuffix",""));
        SessionState.SetBool(Key+".OldTest",SessionState.GetBool("IslandLife.Final.PlayTest",false));
        SessionState.SetString(Key+".Residents",Residents());
        SessionState.SetBool("IslandLife.Final.PlayTest",false);
        SessionState.SetString("IslandLife.Final.SaveSuffix",Suffix);
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    static string Residents()=>string.Join("\n",Object.FindObjectsByType<IssumResident>().OrderBy(r=>r.identity).Select(r=>r.identity+"|"+r.displayName+"|"+r.job+"|"+(r.home!=null?r.home.name+":"+r.home.position:"none")));
    static void Mode(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){stage=districtIndex=errors=walked=0;start=EditorApplication.timeSinceStartup;log.Clear();Application.logMessageReceived+=Observe;EditorApplication.update+=Tick;Application.runInBackground=true;}
        if(state==PlayModeStateChange.ExitingPlayMode){Application.logMessageReceived-=Observe;EditorApplication.update-=Tick;PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey+Suffix);if(SessionState.GetBool(Key+".Had",false))PlayerPrefs.SetString(FirstDay.FinalSaveKey,SessionState.GetString(Key+".Save",""));else PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey);PlayerPrefs.Save();}
        if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetString("IslandLife.Final.SaveSuffix",SessionState.GetString(Key+".Suffix",""));SessionState.SetBool("IslandLife.Final.PlayTest",SessionState.GetBool(Key+".OldTest",false));SessionState.EraseBool(Key);}
    }
    static void Observe(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert){errors++;log.Add(message+" | "+stack);}}
    static void Need(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    static Vector3 Feet=>capsule.transform.TransformPoint(capsule.center)-Vector3.up*capsule.height*.5f;
    static void Place(Vector3 feet){capsule.enabled=false;capsule.transform.position+=feet-Feet;capsule.enabled=true;Physics.SyncTransforms();}
    static float Flat(Vector3 a,Vector3 b)=>Vector3.ProjectOnPlane(a-b,Vector3.up).magnitude;
    static bool Walk(Vector3 goal,int limit=260)
    {
        for(int i=0;i<limit;i++)
        {
            var d=Vector3.ProjectOnPlane(goal-Feet,Vector3.up);
            if(d.magnitude<.060f&&Mathf.Abs(goal.y-Feet.y)<.14f)return true;
            capsule.Move(Vector3.ClampMagnitude(d,.026f)+Vector3.down*.012f);
        }
        return Flat(goal,Feet)<.065f&&Mathf.Abs(goal.y-Feet.y)<.14f;
    }
    static Transform Marker(Transform house,string name)=>house.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==name);
    static Bounds BoundsOf(Transform t)
    {
        var rs=t.GetComponentsInChildren<Renderer>().Where(r=>r.enabled&&!(r is ParticleSystemRenderer)).ToArray();Need(rs.Length>0,"Empty visible structure "+t.name);var b=rs[0].bounds;foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);return b;
    }
    static Lot Footprint(Transform home)
    {
        var points=new List<Vector3>();foreach(var f in home.GetComponentsInChildren<MeshFilter>()){var r=f.GetComponent<MeshRenderer>();if(r==null||!r.enabled||f.sharedMesh==null||f.name.StartsWith("COL_")||f.name.Contains("Móng")||f.name.Contains("Approach")||f.name.Contains("Foundation"))continue;var b=f.sharedMesh.bounds;for(int k=0;k<8;k++)points.Add(home.InverseTransformPoint(f.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1)))));}
        Need(points.Count>0,"No house geometry "+home.name);float minX=points.Min(p=>p.x),maxX=points.Max(p=>p.x),minZ=points.Min(p=>p.z),maxZ=points.Max(p=>p.z);var c=home.TransformPoint(new Vector3((minX+maxX)*.5f,0,(minZ+maxZ)*.5f));return new Lot{center=new Vector2(c.x,c.z),right=new Vector2(home.right.x,home.right.z),forward=new Vector2(home.forward.x,home.forward.z),half=new Vector2((maxX-minX)*home.lossyScale.x*.5f,(maxZ-minZ)*home.lossyScale.z*.5f)};
    }
    static bool Overlap(Lot a,Lot b)
    {
        var d=b.center-a.center;foreach(var axis in new[]{a.right,a.forward,b.right,b.forward}){float ar=a.half.x*Mathf.Abs(Vector2.Dot(a.right,axis))+a.half.y*Mathf.Abs(Vector2.Dot(a.forward,axis));float br=b.half.x*Mathf.Abs(Vector2.Dot(b.right,axis))+b.half.y*Mathf.Abs(Vector2.Dot(b.forward,axis));if(Mathf.Abs(Vector2.Dot(d,axis))>=ar+br-.025f)return false;}return true;
    }
    static string Design(Transform house)=>string.Join("|",house.GetComponentsInChildren<MeshFilter>().Where(f=>f.sharedMesh!=null&&f.GetComponent<MeshRenderer>()!=null&&f.GetComponent<MeshRenderer>().enabled&&!f.name.Contains("Fitted")&&!f.name.Contains("Approach")&&!f.name.Contains("Foundation")).Select(f=>f.sharedMesh.name).Distinct().OrderBy(n=>n));
    static NavMeshQueryFilter Filter(IslandSettlementRevision.District district)=>new NavMeshQueryFilter{agentTypeID=district.navigation.agentTypeID,areaMask=NavMesh.AllAreas};
    static Vector3 OnNav(Vector3 point,NavMeshQueryFilter filter,float radius=.55f)
    {Need(NavMesh.SamplePosition(point,out var hit,radius,filter)&&Mathf.Abs(hit.position.y-point.y)<.35f,"No nearby walkable ground at "+point);return hit.position;}
    static void CheckDistrict(IslandSettlementRevision.District d)
    {
        Need(d!=null&&d.root!=null&&d.homes!=null&&d.homes.Length>=50,"Fewer than50 actual homes in "+d?.name);
        Need(d.navigation!=null&&d.navigation.navMeshData!=null&&d.ground!=null&&d.ground.Length>0,"Missing navigation/terrain "+d.name);
        var filter=Filter(d);var arrival=OnNav(d.arrival,filter,.7f);var path=new NavMeshPath();var lots=new List<Lot>();var designs=new HashSet<string>();var heights=new List<float>();
        var input=day.notes.player.GetComponent<IssumDoorInteraction>();
        foreach(var home in d.homes)
        {
            Need(home!=null&&home.gameObject.activeInHierarchy,"Inactive registered house "+d.name);
            Transform outside=Marker(home,"DoorOutside"),threshold=Marker(home,"DoorThreshold"),room=Marker(home,"RoomCenter");var door=home.GetComponentInChildren<IssumDoor>();
            Need(outside!=null&&threshold!=null&&room!=null&&door!=null&&door.first!=null&&door.firstBlocker!=null,"Home lacks usable physical doorway/interior: "+home.name);
            Need(input!=null&&input.doors.Contains(door),"Home door not registered with player interaction: "+home.name);
            Need(Flat(door.threshold,threshold.position)<.04f&&Mathf.Abs(door.threshold.y-threshold.position.y)<.04f,"Door world threshold stale: "+home.name);
            Need(Vector3.Dot(Vector3.ProjectOnPlane(outside.position-threshold.position,Vector3.up).normalized,door.outward.normalized)>.95f,"Door outward points inside: "+home.name);
            var target=OnNav(outside.position,filter);Need(NavMesh.CalculatePath(arrival,target,filter,path)&&path.status==NavMeshPathStatus.PathComplete,"Unreachable home from arrival: "+d.name+" / "+home.name);Need(NavMesh.CalculatePath(target,arrival,filter,path)&&path.status==NavMeshPathStatus.PathComplete,"No return path from "+home.name);
            var lot=Footprint(home);foreach(var previous in lots)Need(!Overlap(lot,previous),"House geometry overlaps another lot: "+d.name+" / "+home.name);lots.Add(lot);designs.Add(Design(home));heights.Add(BoundsOf(home).size.y);
            foreach(var renderer in home.GetComponentsInChildren<MeshRenderer>())if(renderer.enabled)foreach(var mat in renderer.sharedMaterials)Need(mat!=null&&mat.shader!=null&&mat.shader.isSupported&&!ShaderUtil.ShaderHasError(mat.shader),"Broken house material "+home.name);
        }
        Need(designs.Count>=6,"Too few actual house geometry designs: "+d.name+" count="+designs.Count);
        var radii=d.homes.Select(h=>Flat(h.position,d.center)).ToArray();float mean=radii.Average(),variance=radii.Select(r=>(r-mean)*(r-mean)).Average();Need(Mathf.Sqrt(variance)/Mathf.Max(.1f,mean)>.12f,"Homes still form a narrow ring: "+d.name);
        Need(d.homes.Select(h=>Mathf.RoundToInt(h.eulerAngles.y/10)).Distinct().Count()>=8,"Homes have too few facing directions: "+d.name);
        Need(d.landmark!=null&&d.landmark.gameObject.activeInHierarchy,"Castle landmark missing "+d.name);Need(BoundsOf(d.landmark).size.y>1.7f,"Landmark does not read above homes: "+d.name);
        var landmarkOutside=Marker(d.landmark,"ServicePoint")??Marker(d.landmark,"DoorOutside");Need(landmarkOutside!=null,"Castle approach marker missing "+d.name);var landmarkTarget=OnNav(landmarkOutside.position,filter,.75f);Need(NavMesh.CalculatePath(arrival,landmarkTarget,filter,path)&&path.status==NavMeshPathStatus.PathComplete,"Castle is unreachable "+d.name);
        var selected=new HashSet<string>();int tested=0;foreach(var h in d.homes){if(!selected.Add(Design(h)))continue;CheckPhysicalHome(h,d.name);if(++tested>=6)break;}
        var visualCenter=d.center;foreach(var ground in d.ground)if(ground!=null&&ground.Raycast(new Ray(new Vector3(d.center.x,65,d.center.z),Vector3.down),out var at,90))visualCenter.y=Mathf.Max(visualCenter.y,at.point.y);
        Photo("District-"+d.index,visualCenter+new Vector3(34,29,-40),visualCenter+Vector3.up*.8f);
        var street=d.homes[0];var eye=Marker(street,"DoorOutside").position+street.right*.38f+Vector3.up*.45f;Photo("Street-"+d.index,eye,d.landmark.position+Vector3.up*.9f);
        for(int attempt=0;attempt<16;attempt++){float angle=(attempt%2==0?1:-1)*(attempt/2)*12;var offset=Quaternion.AngleAxis(angle,Vector3.up)*(-d.landmark.forward*6+d.landmark.right*2);var view=d.landmark.position+offset;foreach(var ground in d.ground)if(ground!=null&&ground.Raycast(new Ray(view+Vector3.up*30,Vector3.down),out var hit,60))view.y=hit.point.y+1.1f;if(Physics.CheckSphere(view,.18f,~(1<<2),QueryTriggerInteraction.Ignore))continue;Photo("Landmark-"+d.index,view,d.landmark.position+Vector3.up*1.5f);break;}
        log.Add("PASS "+d.name+": homes="+d.homes.Length+" geometry designs="+designs.Count+"; all outside paths bidirectional; no lot overlaps; castle accessible; physical home styles="+tested+"; radial dispersion="+(Mathf.Sqrt(variance)/mean).ToString("F2"));
    }
    static void CheckPhysicalHome(Transform home,string district,IssumDoor existingDoor=null)
    {
        Transform outside=Marker(home,"DoorOutside"),threshold=Marker(home,"DoorThreshold"),room=Marker(home,"RoomCenter");var door=existingDoor!=null?existingDoor:home.GetComponentInChildren<IssumDoor>();
        if(door.IsOpen){Need(door.TryToggle(null),"Cannot close sample door");door.Advance(1);Physics.SyncTransforms();}
        Place(outside.position+Vector3.up*.01f);var insideDoor=threshold.position-door.outward*.18f;
        bool passedClosed=Walk(insideDoor,120);Need(!passedClosed,"Closed door does not block capsule: "+district+" / "+home.name);
        Place(outside.position+Vector3.up*.01f);Need(door.TryToggle(null),"Cannot open "+home.name);door.Advance(1);Physics.SyncTransforms();
        Need(Walk(insideDoor),"Capsule cannot cross open doorway: "+district+" / "+home.name+" feet="+Feet+" goal="+insideDoor);
        Need(Walk(room.position),"Interior aisle blocked: "+district+" / "+home.name+" feet="+Feet+" goal="+room.position);
        Need(Walk(insideDoor)&&Walk(outside.position),"Capsule cannot exit home: "+district+" / "+home.name);
        Need(door.TryToggle(null),"Cannot close after exit "+home.name);door.Advance(1);Physics.SyncTransforms();walked++;
    }
    static void Tick()
    {
        try
        {
            double elapsed=EditorApplication.timeSinceStartup-start;Need(elapsed<180,"Settlement QA timed out");
            if(stage==0)
            {
                if(elapsed<2)return;day=Object.FindAnyObjectByType<FirstDay>();Need(day!=null,"Missing FirstDay");typeof(FirstDay).GetMethod("StartFinalGame",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(day,new object[]{false});day.atmosphere.townClock.currentMinute=600;revision=Object.FindAnyObjectByType<IslandSettlementRevision>();Need(revision!=null&&revision.districts.Length==6,"Missing six settlements");controller=day.notes.player.GetComponent<PlayerController>();controller.enabled=false;capsule=controller.GetComponent<CharacterController>();stage=1;return;
            }
            if(stage==1)
            {
                if(districtIndex<revision.districts.Length){CheckDistrict(revision.districts[districtIndex++]);return;}
                Need(Object.FindObjectsByType<IssumResident>().Length==100&&Residents()==SessionState.GetString(Key+".Residents",""),"Original NPC identity/home/job changed during Play");Need(Object.FindObjectsByType<IslandSlumWorker>().Length==6,"Old Japanese workers missing");Need(Object.FindObjectsByType<IslandDistrictWorker>().Length==12,"Expansion workers missing");
                var japanese=Object.FindAnyObjectByType<JapaneseIslandRevision>();Need(japanese!=null&&japanese.houses.Length==54&&japanese.newIslandDoors.Length==54,"Old54 Japanese homes missing after relayout");
                for(int i=0;i<3;i++)CheckPhysicalHome(japanese.houses[i],"Japanese original district",japanese.newIslandDoors[i]);log.Add("PASS three reused original Japanese house designs retain working doors and walkable interiors after organic relocation");Need(PlayerPrefs.GetString(FirstDay.FinalSaveKey,"")==SessionState.GetString(Key+".Save",""),"User save changed");Need(errors==0,"Runtime errors="+errors);log.Add("PASS actual capsule opened, entered, used interior, exited and closed "+walked+" varied homes; original100NPC/6Japanese workers/12district workers retained; user save untouched");End(true);
            }
        }
        catch(Exception ex){log.Add(ex.ToString());End(false);}
    }
    static void Photo(string name,Vector3 eye,Vector3 target)
    {
        var node=new GameObject("QA temporary settlement capture");var camera=node.AddComponent<Camera>();camera.nearClipPlane=.015f;camera.farClipPlane=300;camera.fieldOfView=58;camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));var rt=RenderTexture.GetTemporary(1280,800,24);var prior=RenderTexture.active;
        try{camera.targetTexture=rt;RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=rt});RenderTexture.active=rt;var pixels=new Texture2D(1280,800,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,1280,800),0,0);pixels.Apply();File.WriteAllBytes(Report+"/"+name+".png",pixels.EncodeToPNG());Object.DestroyImmediate(pixels);}finally{RenderTexture.active=prior;camera.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(node);}
    }
    static void End(bool passed){log.Add("Passed="+passed+"; RuntimeErrors="+errors);File.WriteAllLines(Report+"/Play.txt",log);EditorApplication.ExitPlaymode();}
}
