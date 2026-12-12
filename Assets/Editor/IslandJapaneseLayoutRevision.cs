using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Unity.AI.Navigation;
using IslandLife;
using FloatingIslandDefense;
using Object = UnityEngine.Object;

// Reuses the 54 real Japanese homes and their existing physical door components.
// Called explicitly by the settlement pass; no automatic scene mutation or own bridge.
public static class IslandJapaneseLayoutRevision
{
    struct Lot { public Vector2 center, right, forward, half; }
    struct Lane { public Vector3 a, b; public float width; }
    static readonly List<Lane> lanes = new List<Lane>();
    static readonly List<Lane> approaches = new List<Lane>();
    static MeshCollider[] terrain;
    static readonly Vector2 center = new Vector2(91, -10);
    const string MaterialRoot = "Assets/IslandLifeFinal/JapaneseIsland/Materials/";
    public static Transform[] Homes { get; private set; } = Array.Empty<Transform>();
    public static Vector3[] Entrances { get; private set; } = Array.Empty<Vector3>();

    static Transform Marker(Transform t, string name) => t.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
    static void Need(bool ok, string message) { if (!ok) throw new InvalidOperationException("Japanese organic layout: " + message); }
    static Transform Node(Transform p, string label) { var t = new GameObject(label).transform; t.SetParent(p, false); return t; }
    static bool Ground(Vector3 p, out Vector3 result)
    {
        result = p; float y = -100;
        foreach (var c in terrain)
            if (c != null && c.enabled && c.gameObject.activeInHierarchy && c.Raycast(new Ray(new Vector3(p.x, 65, p.z), Vector3.down), out var h, 90) && h.normal.y > .70f && h.point.y > y) { y = h.point.y; result = h.point; }
        return y > 5.05f;
    }
    static Lot Footprint(Transform house, float margin = .12f)
    {
        var points = new List<Vector3>();
        foreach (var f in house.GetComponentsInChildren<MeshFilter>())
        {
            var r = f.GetComponent<MeshRenderer>();
            if (r == null || !r.enabled || f.sharedMesh == null || f.name.StartsWith("COL_") || f.name.Contains("Móng") || f.name.Contains("Lối") || f.name.Contains("Footing")) continue;
            var b = f.sharedMesh.bounds;
            for (int k = 0; k < 8; k++) points.Add(house.InverseTransformPoint(f.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)))));
        }
        Need(points.Count > 0, "empty house geometry " + house.name);
        var min = new Vector3(points.Min(p => p.x), 0, points.Min(p => p.z));
        var max = new Vector3(points.Max(p => p.x), 0, points.Max(p => p.z));
        var c = house.TransformPoint((min + max) * .5f);
        return new Lot { center = new Vector2(c.x, c.z), right = new Vector2(house.right.x, house.right.z), forward = new Vector2(house.forward.x, house.forward.z), half = new Vector2((max.x-min.x)*house.lossyScale.x*.5f+margin,(max.z-min.z)*house.lossyScale.z*.5f+margin) };
    }
    static bool Overlap(Lot a, Lot b)
    {
        var delta = b.center - a.center;
        foreach (var axis in new[] { a.right, a.forward, b.right, b.forward })
        {
            float ar = a.half.x*Mathf.Abs(Vector2.Dot(a.right,axis))+a.half.y*Mathf.Abs(Vector2.Dot(a.forward,axis));
            float br = b.half.x*Mathf.Abs(Vector2.Dot(b.right,axis))+b.half.y*Mathf.Abs(Vector2.Dot(b.forward,axis));
            if (Mathf.Abs(Vector2.Dot(delta, axis)) >= ar + br) return false;
        }
        return true;
    }
    static float Distance(Lot lot, Vector3 p)
    {
        var d = new Vector2(p.x,p.z)-lot.center;
        float x = Mathf.Max(0,Mathf.Abs(Vector2.Dot(d,lot.right))-lot.half.x), z = Mathf.Max(0,Mathf.Abs(Vector2.Dot(d,lot.forward))-lot.half.y);
        return Mathf.Sqrt(x*x+z*z);
    }
    static bool Clashes(Lot lot, Lane road)
    {
        int n = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(road.a,road.b)/.22f));
        for (int i=0;i<=n;i++) if (Distance(lot,Vector3.Lerp(road.a,road.b,i/(float)n)) < road.width*.5f+.10f) return true;
        return false;
    }
    static Vector3 Nearest(Vector3 p, out float distance)
    {
        distance = float.PositiveInfinity; Vector3 best = p;
        foreach (var lane in lanes)
        {
            var a = lane.a; var axis = lane.b-a; var delta=p-a; axis.y=delta.y=0;
            var q=a+axis*Mathf.Clamp01(Vector3.Dot(delta,axis)/axis.sqrMagnitude);
            float d=Vector3.ProjectOnPlane(p-q,Vector3.up).magnitude;
            if(d<distance){distance=d;best=q;}
        }
        return best;
    }
    static void Roads()
    {
        lanes.Clear(); approaches.Clear();
        Vector3 Main(float x) => new Vector3(x,6,-10+Mathf.Sin((x-73)*.19f)*1.25f);
        for (int i=0;i<36;i++) lanes.Add(new Lane { a=Main(73+i*1.07f),b=Main(73+(i+1)*1.07f),width=1.05f });
        foreach(float x in new[]{80.3f,88.5f,98.4f})
        {
            Vector3 Branch(float z)=>new Vector3(x+Mathf.Sin((z+24)*.22f+x)*1.05f,6,z);
            for(int i=0;i<27;i++)lanes.Add(new Lane{a=Branch(-25+i*1.1f),b=Branch(-25+(i+1)*1.1f),width=.74f});
        }
    }
    static void FitSupport(Transform house, IssumDoor door, string folder, int index)
    {
        foreach (var t in house.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Lối lên bậc hiên bám đất"||t.name=="Lối bậc hiên • phố Nhật"||t.name=="Móng đá theo bờ • phố Nhật").ToArray()) t.gameObject.SetActive(false);
        var floor=house.GetComponentsInChildren<MeshCollider>().FirstOrDefault(c=>c.name=="COL_Floor"&&c.sharedMesh!=null);
        if(floor!=null)
        {
            var b=floor.sharedMesh.bounds;var points=new List<Vector3>();for(int k=0;k<8;k++)points.Add(floor.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1))));
            float top=points.Min(p=>p.y)+.015f,low=top;foreach(var p in points)if(Ground(p,out var g))low=Mathf.Min(low,g.y-.025f);
            if(top-low>.025f){var node=GameObject.CreatePrimitive(PrimitiveType.Cube);node.name="Móng mới theo ô đất tự nhiên";Object.DestroyImmediate(node.GetComponent<Collider>());node.transform.SetParent(house,false);var local=points.Select(house.InverseTransformPoint).ToArray();node.transform.localPosition=new Vector3((local.Min(p=>p.x)+local.Max(p=>p.x))*.5f,(top+low)*.5f-house.position.y,(local.Min(p=>p.z)+local.Max(p=>p.z))*.5f);node.transform.localPosition=new Vector3(node.transform.localPosition.x,(top+low-2*house.position.y)*.5f/house.lossyScale.y,node.transform.localPosition.z);node.transform.localScale=new Vector3(local.Max(p=>p.x)-local.Min(p=>p.x),(top-low)/house.lossyScale.y,local.Max(p=>p.z)-local.Min(p=>p.z));node.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot+"JI_Stone_Gray.mat");node.isStatic=true;}
        }
        float sc=house.lossyScale.x;var end=door.threshold+door.outward*(1.73f*sc)+Vector3.up*(-.155f*sc+.004f);
        if(Ground(end+door.outward*.1f,out var g0)&&end.y-g0.y>.045f)
        {
            var start=end+door.outward*Mathf.Max(.45f,(end.y-g0.y)*3f);Need(Ground(start,out var ground),"ramp has no ground");start.y=ground.y+.006f;
            var node=Node(house,"Lối mới nối hiên vào ngõ");var side=Vector3.Cross(Vector3.up,end-start).normalized*.22f;var mesh=new Mesh{name="Porch-"+index};mesh.vertices=new[]{start-side,start+side,end-side,end+side}.Select(node.InverseTransformPoint).ToArray();mesh.triangles=new[]{0,2,1,1,2,3};mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};mesh.RecalculateNormals();AssetDatabase.CreateAsset(mesh,folder+"/Japanese-Porch-"+index+".asset");node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(MaterialRoot+"JI_Stone_Gray.mat");node.gameObject.AddComponent<MeshCollider>().sharedMesh=mesh;node.gameObject.isStatic=true;
        }
    }
    static void MakeRoads(Transform parent, string folder)
    {
        var root=Node(parent,"Ngõ Nhật uốn theo khu dân cư • không đường vòng");var v=new List<Vector3>();var uv=new List<Vector2>();var colors=new List<Color>();var tri=new List<int>();
        foreach(var road in lanes.Concat(approaches))
        {
            int n=Mathf.Max(2,Mathf.CeilToInt(Vector3.Distance(road.a,road.b)/.19f));int offset=v.Count;var side=Vector3.Cross(Vector3.up,road.b-road.a).normalized;
            for(int i=0;i<=n;i++)for(int j=0;j<4;j++){var p=Vector3.Lerp(road.a,road.b,i/(float)n)+side*new[]{-.68f,-.45f,.45f,.68f}[j]*road.width;if(Ground(p,out var ground))p.y=ground.y+.020f;v.Add(root.InverseTransformPoint(p));uv.Add(new Vector2(p.x,p.z));colors.Add(new Color(1,0,0,j==0||j==3?0:1));}
            for(int i=0;i<n;i++)for(int j=0;j<3;j++){int a=offset+i*4+j;tri.AddRange(new[]{a,a+4,a+1,a+1,a+4,a+5});}
        }
        var mesh=new Mesh{name="Organic Japanese lanes",indexFormat=IndexFormat.UInt32};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(tri,0);mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.RecalculateTangents();AssetDatabase.CreateAsset(mesh,folder+"/Japanese-OrganicLanes.asset");
        var mat=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/IslandLifeFinal/NaturalLandscape/Materials/Ground-0.mat")){name="Japanese organic soil lanes",renderQueue=2026};mat.SetFloat("_UseColor",1);mat.SetFloat("_GroundMode",0);mat.SetFloat("_ZWrite",0);AssetDatabase.CreateAsset(mat,folder+"/Japanese-OrganicLanes.mat");root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;root.gameObject.isStatic=true;
    }
    public static int Apply(string outputFolder)
    {
        Need(!EditorApplication.isPlayingOrWillChangePlaymode,"need Edit Mode");
        var revision=Object.FindAnyObjectByType<JapaneseIslandRevision>();var village=Object.FindAnyObjectByType<IslandSlumVillage>();
        Need(revision!=null&&village!=null&&revision.houses.Length==54&&revision.newIslandDoors.Length==54,"54 registered Japanese homes required");
        string folder=outputFolder+"/JapaneseRelayout";Directory.CreateDirectory(folder);AssetDatabase.Refresh();
        Homes=revision.houses;var doors=revision.newIslandDoors;var originalDoors=doors.ToArray();var oldHomePositions=Homes.Select(h=>h.position).ToArray();
        terrain=Object.FindObjectsByType<MeshCollider>().Where(c=>c.enabled&&c.sharedMesh!=null&&(c.sharedMesh.name=="BenDongCoast"||c.name=="Issum • Đảo chính"||c.sharedMesh.name.StartsWith("Coast_")||c.sharedMesh.name.StartsWith("mff_island_"))).ToArray();Need(terrain.Length>0,"terrain missing");
        var stationLocal=village.stations.Select((t,i)=>Homes[i/3].InverseTransformPoint(t.position)).ToArray();
        var rows=new List<string>();var placed=new List<Lot>();var workClearance=new List<Vector3>();var random=new System.Random(7120654);Roads();
        float R(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        for(int i=0;i<Homes.Length;i++)
        {
            var h=Homes[i];var door=doors[i];var frameLocal=h.InverseTransformPoint(door.transform.position);var frameRotation=Quaternion.Inverse(h.rotation)*door.transform.rotation;bool found=false;
            for(int attempt=0;attempt<14000;attempt++)
            {
                // Rejection sampling makes small irregular blocks between curved lanes, not rings or rows.
                var p=new Vector3(R(74,108),6,R(-27,7));var radial=new Vector2(p.x-center.x,p.z-center.y);if(radial.sqrMagnitude>17.2f*17.2f||radial.sqrMagnitude<2.5f*2.5f)continue;
                var nearest=Nearest(p,out float dist);if(dist<.80f||dist>4.1f)continue;var outward=Vector3.ProjectOnPlane(nearest-p,Vector3.up).normalized;
                h.SetPositionAndRotation(p,Quaternion.LookRotation(-outward)*Quaternion.Euler(0,R(-13,13),0));
                var lot=Footprint(h);if(placed.Any(o=>Overlap(lot,o))||lanes.Any(l=>Clashes(lot,l))||approaches.Any(l=>Clashes(lot,l))||workClearance.Any(w=>Distance(lot,w)<.30f))continue;
                bool valid=true;float high=-100,low=100;foreach(int x in new[]{-1,0,1})foreach(int z in new[]{-1,0,1}){var q=lot.center+lot.right*(x*lot.half.x)+lot.forward*(z*lot.half.y);if(!Ground(new Vector3(q.x,6,q.y),out var g)||g.y<5.65f){valid=false;break;}high=Mathf.Max(high,g.y);low=Mathf.Min(low,g.y);}if(!valid||high-low>.24f)continue;
                p.y=high+.018f;h.position=p;door.transform.SetPositionAndRotation(h.TransformPoint(frameLocal),h.rotation*frameRotation);Transform marker=Marker(h,"DoorThreshold"),outside=Marker(h,"DoorOutside");Need(marker!=null&&outside!=null,"door markers "+h.name);door.threshold=marker.position;door.outward=Vector3.ProjectOnPlane(outside.position-marker.position,Vector3.up).normalized;
                if(i<6&&Enumerable.Range(i*3,3).Any(k=>placed.Any(o=>Distance(o,h.TransformPoint(stationLocal[k]))<.30f)))continue;var front=door.threshold+door.outward*.56f;var join=Nearest(front,out _);var approach=new Lane{a=front,b=join,width=.50f};if(placed.Any(o=>Clashes(o,approach)))continue;
                placed.Add(Footprint(h));if(i<6)foreach(int k in Enumerable.Range(i*3,3))workClearance.Add(h.TransformPoint(stationLocal[k]));approaches.Add(approach);FitSupport(h,door,folder,i);EditorUtility.SetDirty(h);EditorUtility.SetDirty(door);EditorUtility.SetDirty(door.transform);PrefabUtility.RecordPrefabInstancePropertyModifications(h);PrefabUtility.RecordPrefabInstancePropertyModifications(door.transform);PrefabUtility.RecordPrefabInstancePropertyModifications(door);rows.Add(i+" | "+h.name+" | "+h.position+" yaw="+h.eulerAngles.y.ToString("F1"));found=true;break;
            }
            Need(found,"could not find a safe irregular plot for "+h.name+" index="+i+"; accepted="+placed.Count);
        }
        for(int i=0;i<village.stations.Length;i++){var t=village.stations[i];t.position=Homes[i/3].TransformPoint(stationLocal[i]);EditorUtility.SetDirty(t);}
        foreach(var r in revision.GetComponentsInChildren<MeshRenderer>())if(r.name=="Đường vòng ven xóm • ngõ Nhật liên thông"||r.name=="Đường chính • ngõ vườn • lối vào hiên"||r.name=="Đường đất nối hiên và bến")r.gameObject.SetActive(false);
        var garden=revision.transform.Find("Vườn Nhật • cây và đèn bám địa hình");int hidden=0;if(garden!=null)foreach(Transform plant in garden){var rs=plant.GetComponentsInChildren<Renderer>();if(rs.Length==0)continue;var b=rs[0].bounds;foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);var lot=new Lot{center=new Vector2(b.center.x,b.center.z),right=Vector2.right,forward=Vector2.up,half=new Vector2(b.extents.x,b.extents.z)};if(placed.Any(h=>Overlap(h,lot))||lanes.Any(l=>Clashes(lot,l))){plant.gameObject.SetActive(false);hidden++;}}
        MakeRoads(revision.transform,folder);Physics.SyncTransforms();RebuildNavigation(village,doors,folder);
        Need(originalDoors.SequenceEqual(revision.newIslandDoors),"door identity changed");
        var mini=Object.FindAnyObjectByType<IssumMinimap>();if(mini!=null){mini.points=mini.points.Where(p=>p.kind!="Home"||!oldHomePositions.Any(q=>Vector3.Distance(q,p.world)<.05f)).Concat(Homes.Select(h=>new IssumMinimap.Point{kind="Home",world=h.position})).ToArray();EditorUtility.SetDirty(mini);}
        Entrances=doors.Select(d=>d.threshold+d.outward*.60f).ToArray();rows.Insert(0,"Repositioned Japanese homes="+Homes.Length+"; existing door components54/stations18/workers6 retained; plaza radius2.5; curved lanes+irregular plots; garden clashes hidden="+hidden+"; CoastalNavigation.asset unchanged");Directory.CreateDirectory("SketchfabReports/SettlementRevision");File.WriteAllLines("SketchfabReports/SettlementRevision/JapaneseRelayout.txt",rows);EditorUtility.SetDirty(revision);return Homes.Length;
    }
    static void RebuildNavigation(IslandSlumVillage village, IssumDoor[] doors, string folder)
    {
        var surface=village.GetComponent<NavMeshSurface>();Need(surface!=null,"village navigation missing");var player=Object.FindAnyObjectByType<FirstDay>().notes.player.GetComponent<CharacterController>();var settings=NavMesh.GetSettingsByID(surface.agentTypeID);settings.agentRadius=player.radius;settings.agentHeight=player.height;settings.agentClimb=player.stepOffset;settings.agentSlope=player.slopeLimit;settings.overrideVoxelSize=true;settings.voxelSize=.035f;
        var sources=new List<NavMeshBuildSource>();foreach(var c in village.GetComponentsInChildren<Collider>()){if(!c.enabled||c.isTrigger||c.GetComponentInParent<IslandSlumWorker>()!=null||c.GetComponentInParent<IssumDoor>()!=null)continue;if(c is MeshCollider m&&m.sharedMesh!=null)sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,sourceObject=m.sharedMesh,transform=m.transform.localToWorldMatrix});else if(c is BoxCollider b)sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,transform=Matrix4x4.TRS(b.transform.TransformPoint(b.center),b.transform.rotation,Vector3.one),size=Vector3.Scale(b.size,b.transform.lossyScale)});}
        var data=NavMeshBuilder.BuildNavMeshData(settings,sources,new Bounds(new Vector3(91,8,-10),new Vector3(74,18,55)),Vector3.zero,Quaternion.identity);Need(data!=null,"navigation build failed");AssetDatabase.CreateAsset(data,folder+"/JapaneseNavigation.asset");surface.RemoveData();surface.navMeshData=data;surface.AddData();EditorUtility.SetDirty(surface);
        var filter=new NavMeshQueryFilter{agentTypeID=surface.agentTypeID,areaMask=NavMesh.AllAreas};var path=new NavMeshPath();
        foreach(var station in village.stations){Need(NavMesh.SamplePosition(station.position,out var hit,.65f,filter)&&Mathf.Abs(hit.position.y-station.position.y)<.25f,"station off ground "+station.name);station.position=hit.position;Need(NavMesh.CalculatePath(village.landing.position,hit.position,filter,path)&&path.status==NavMeshPathStatus.PathComplete,"station disconnected "+station.name);EditorUtility.SetDirty(station);}
        foreach(var door in doors){var p=door.threshold+door.outward*.60f;Need(NavMesh.SamplePosition(p,out var hit,.45f,filter)&&Mathf.Abs(hit.position.y-p.y)<.3f,"entrance off NavMesh "+door.name);Need(NavMesh.CalculatePath(village.landing.position,hit.position,filter,path)&&path.status==NavMeshPathStatus.PathComplete,"entrance unreachable "+door.name);}
        foreach(var worker in village.GetComponentsInChildren<IslandSlumWorker>()){worker.transform.position=village.stations[Mathf.Clamp(worker.seed*3,0,village.stations.Length-1)].position;EditorUtility.SetDirty(worker.transform);}
    }
}
