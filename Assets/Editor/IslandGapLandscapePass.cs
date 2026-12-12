using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using IslandLife;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

// Explicit read-only survey of physical land. This never reruns the old five-region landscape pass.
[InitializeOnLoad] public static partial class IslandGapLandscapePass
{
    public const string Report="SketchfabReports/GapLandscape", RootName="Island Life • Vườn và cảnh quan khoảng trống";
    const float Step=1.5f;
    [Serializable] public sealed class Cell { public Vector3 point,normal;public int region;public bool annex,treeSafe;public float clearance; }
    [Serializable] public sealed class Survey { public string scene;public List<Cell> cells=new();public List<Cluster> clusters=new(); }
    [Serializable] public sealed class Cluster { public Vector3 point;public int region;public bool annex;public int cells;public float radius; }
    struct Ground { public MeshCollider collider;public int region;public bool annex;public Color[] colors;public int[] triangles;public bool colored,soil; }
    struct Segment { public Vector3 a,b;public float width; }
    static readonly List<Ground> land=new();
    static readonly List<Segment> routes=new();
    static readonly List<Vector3> targets=new();
    static readonly Dictionary<Vector2Int,List<Bounds>> occupied=new();
    static readonly List<Bounds> featureBounds=new();
    static readonly string[] Names={"Issum","Đảo Rừng","Đảo Mỏ","Đảo Đồng Cỏ","Đảo Bí Ẩn","Bến Đông"};
    static int renderedFeatures;
    static IslandGapLandscapePass(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        string path=Report+"/Action.request";
        if(!File.Exists(path)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        string action=File.ReadAllText(path).Trim();File.Delete(path);Directory.CreateDirectory(Report);
        try{Guard();if(action=="Inspect")Inspect();else if(action=="Build")Build();else if(action=="Test"){var qa=typeof(IslandGapLandscapePass).Assembly.GetType("IslandGapLandscapeQA");if(qa==null)throw new InvalidOperationException("Landscape QA source has not been imported yet");qa.GetMethod("Run").Invoke(null,null);}else throw new InvalidOperationException("Unknown gap landscape action "+action);File.WriteAllText(Report+"/Result.txt",action+" OK "+DateTime.Now);}
        catch(Exception e){File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}
    }
    static void Guard()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty)throw new InvalidOperationException("Need saved main scene in Edit Mode");
    }
    static Vector2Int Hash(Vector3 p)=>new(Mathf.FloorToInt(p.x/2),Mathf.FloorToInt(p.z/2));
    static float Distance(Vector3 p,Bounds b)
    {float x=Mathf.Max(0,Mathf.Abs(p.x-b.center.x)-b.extents.x),z=Mathf.Max(0,Mathf.Abs(p.z-b.center.z)-b.extents.z);return Mathf.Sqrt(x*x+z*z);}
    static float Distance(Vector3 p,Vector3 a,Vector3 b)
    {var delta=Vector3.ProjectOnPlane(b-a,Vector3.up);float t=Mathf.Clamp01(Vector3.Dot(Vector3.ProjectOnPlane(p-a,Vector3.up),delta)/Mathf.Max(.00001f,delta.sqrMagnitude));return Vector3.ProjectOnPlane(p-a-delta*t,Vector3.up).magnitude;}
    static void Occupy(Bounds b)
    {
        featureBounds.Add(b);var min=Hash(b.min-Vector3.one*1.5f);var max=Hash(b.max+Vector3.one*1.5f);
        for(int x=min.x;x<=max.x;x++)for(int z=min.y;z<=max.y;z++){var key=new Vector2Int(x,z);if(!occupied.TryGetValue(key,out var bucket))occupied[key]=bucket=new();bucket.Add(b);}
    }
    static void Target(Transform t){if(t!=null)targets.Add(t.position);}
    static void Setup()
    {
        land.Clear();routes.Clear();targets.Clear();occupied.Clear();featureBounds.Clear();renderedFeatures=0;
        var registered=new HashSet<MeshCollider>();var expansion=Object.FindAnyObjectByType<IslandArchipelagoExpansion>();var settlement=Object.FindAnyObjectByType<IslandSettlementRevision>();
        void Add(MeshCollider collider,int region,bool annex)
        {
            if(collider==null||!collider.enabled||!collider.gameObject.activeInHierarchy||collider.sharedMesh==null||!registered.Add(collider))return;
            var r=collider.GetComponent<Renderer>();var m=r!=null?r.sharedMaterial:null;var mesh=collider.sharedMesh;
            land.Add(new Ground{collider=collider,region=region,annex=annex,colors=mesh.colors,triangles=mesh.triangles,colored=annex||m!=null&&m.HasProperty("_UseColor")&&m.GetFloat("_UseColor")>.5f,soil=m!=null&&m.HasProperty("_GroundMode")&&m.GetFloat("_GroundMode")<.5f});
        }
        if(expansion!=null)for(int i=0;i<expansion.districts.Length;i++)
        {
            var district=expansion.districts[i];Add(district.terrain,i,true);
            if(district.terrain!=null)foreach(var c in district.terrain.transform.parent.GetComponentsInChildren<MeshCollider>())if(c.name=="Đường nối liên tục • có collider thật")Add(c,i,true);
            routes.Add(new Segment{a=district.originalLanding,b=new Vector3(district.center.x,6.38f,district.center.z),width=1.2f});
            if(district.stations!=null)foreach(var t in district.stations)Target(t);
        }
        foreach(var c in Object.FindObjectsByType<MeshCollider>())
        {
            if(c.sharedMesh==null)continue;string mesh=c.sharedMesh.name;int region=-1;
            for(int i=0;i<5;i++)if(mesh=="Coast_"+i||c.name==new[]{"Issum • Đảo chính","Đảo Rừng","Đảo Mỏ","Đảo Đồng Cỏ","Đảo Bí Ẩn"}[i])region=i;
            if(mesh=="BenDongCoast")region=5;
            if(mesh.StartsWith("mff_island_",StringComparison.Ordinal)||mesh.StartsWith("HighGround-",StringComparison.Ordinal)||mesh.StartsWith("Coastline ",StringComparison.Ordinal))region=0;
            if(region>=0)Add(c,region,false);
        }
        if(settlement!=null)foreach(var d in settlement.districts)
        {
            if(d.street!=null)for(int i=1;i<d.street.Length;i++)if(Vector3.ProjectOnPlane(d.street[i]-d.street[i-1],Vector3.up).magnitude<6.5f)routes.Add(new Segment{a=d.street[i-1],b=d.street[i],width=.88f});
            if(d.homes!=null)foreach(var h in d.homes)if(h!=null)Target(h.Find("DoorOutside"));
            if(d.landmark!=null)Target(d.landmark.Find("ServicePoint"));
        }
        foreach(var door in Object.FindObjectsByType<IssumDoor>())
        {targets.Add(door.threshold);routes.Add(new Segment{a=door.threshold,b=door.threshold+Vector3.ProjectOnPlane(door.outward,Vector3.up).normalized*1.7f,width=.85f});}
        var day=Object.FindAnyObjectByType<FirstDay>();
        if(day!=null)
        {
            Target(day.guide);Target(day.dockmaster);Target(day.beacon);Target(day.fishingTeacher);Target(day.fishMerchant);Target(day.fishingSpot);
            foreach(var t in day.cargo??Array.Empty<Transform>())Target(t);foreach(var t in day.discoveries??Array.Empty<Transform>())Target(t);
            if(day.notes!=null)foreach(var t in day.notes.landingPoints??Array.Empty<Transform>())Target(t);
            if(day.nightwatch!=null){Target(day.nightwatch.bed);Target(day.nightwatch.wakePoint);foreach(var l in day.nightwatch.lanterns??Array.Empty<IssumNightwatch.Lantern>())Target(l.point);}
            var contracts=day.GetComponent<IslandExpeditionContracts>();if(contracts!=null)foreach(var r in contracts.regions){Target(r.basePoint);foreach(var c in r.contracts)foreach(var s in c.steps)Target(s.point);}
        }
        foreach(var resident in Object.FindObjectsByType<IssumResident>()){Target(resident.home);Target(resident.work);}
        foreach(var renderer in Object.FindObjectsByType<MeshRenderer>())
        {
            if(!renderer.enabled||!renderer.gameObject.activeInHierarchy||renderer.GetComponentInParent<NavMeshAgent>()!=null||renderer.GetComponent<TextMesh>()!=null||registered.Contains(renderer.GetComponent<MeshCollider>()))continue;
            var b=renderer.bounds;
            // Terrain/roads and very large merged ground skins are not physical occupied features.
            if(b.size.y<.075f||b.size.y>35||b.size.x>18||b.size.z>18||b.max.y<5.35f)continue;
            if(renderer.sharedMaterials.Any(m=>m!=null&&(m.shader.name.Contains("Ground")||m.shader.name.Contains("Puddle"))))continue;
            Occupy(b);renderedFeatures++;
        }
    }
    static bool Surface(Vector3 sample,out Vector3 point,out Vector3 normal,out int region,out bool annex,out bool road)
    {
        point=normal=Vector3.zero;region=-1;annex=road=false;float top=float.NegativeInfinity;
        foreach(var g in land)
        {
            var c=g.collider;if(sample.x<c.bounds.min.x||sample.x>c.bounds.max.x||sample.z<c.bounds.min.z||sample.z>c.bounds.max.z)continue;
            if(!c.Raycast(new Ray(new Vector3(sample.x,70,sample.z),Vector3.down),out var hit,90)||hit.point.y<5.35f||hit.point.y>30||hit.point.y<top+.0001f)continue;
            top=hit.point.y;point=hit.point;normal=hit.normal;region=g.region;annex=g.annex;road=g.soil;
            int triangle=hit.triangleIndex*3;
            if(g.colored&&g.colors.Length>0&&triangle>=0&&triangle+2<g.triangles.Length)
            {int a=g.triangles[triangle],b=g.triangles[triangle+1],d=g.triangles[triangle+2];if(a<g.colors.Length&&b<g.colors.Length&&d<g.colors.Length)road=(g.colors[a].r+g.colors[b].r+g.colors[d].r)/3>.28f;}
        }
        return region>=0;
    }
    static bool IsRoad(Vector3 p,float radius=0)
    {
        foreach(var route in routes)if(Mathf.Abs(p.y-Mathf.Lerp(route.a.y,route.b.y,.5f))<5&&Distance(p,route.a,route.b)<route.width+radius)return true;
        float edge=.65f+radius;foreach(var offset in new[]{Vector3.zero,Vector3.right*edge,Vector3.left*edge,Vector3.forward*edge,Vector3.back*edge})if(Surface(p+offset,out _,out _,out _,out _,out bool road)&&road)return true;
        return false;
    }
    static float Clearance(Vector3 p)
    {
        float clearance=1.5f;if(occupied.TryGetValue(Hash(p),out var list))foreach(var b in list)
        {if(b.min.y>p.y+4||b.max.y<p.y-.1f)continue;clearance=Mathf.Min(clearance,Distance(p,b));}
        return clearance;
    }
    static bool Protected(Vector3 p)
    {foreach(var t in targets)if(Mathf.Abs(p.y-t.y)<2&&Vector3.ProjectOnPlane(p-t,Vector3.up).sqrMagnitude<1.45f*1.45f)return true;return false;}
    public static void Inspect()
    {
        Setup();Directory.CreateDirectory(Report);var survey=new Survey{scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().path};
        var rows=new List<string>{"READ ONLY audit: no objects, assets, terrain, collider, NavMesh, door or mission changed.","Grid="+Step+"m; grounded y>5.35; slope normal.y>.86; occupancy uses actual visible mesh bounds; protected streets/door approaches/quest/NPC work/landing/lantern points remain empty.","Ground colliders="+land.Count+"; occupied visible features="+renderedFeatures+"; protected targets="+targets.Count+"; protected road segments="+routes.Count};
        var stats=new int[6,7];var grid=new HashSet<Vector2Int>();
        foreach(var g in land)
        {var bounds=g.collider.bounds;for(int x=Mathf.CeilToInt(bounds.min.x/Step);x<=Mathf.FloorToInt(bounds.max.x/Step);x++)for(int z=Mathf.CeilToInt(bounds.min.z/Step);z<=Mathf.FloorToInt(bounds.max.z/Step);z++)grid.Add(new Vector2Int(x,z));}
        foreach(var q in grid.OrderBy(p=>p.x).ThenBy(p=>p.y))
        {
            var sample=new Vector3(q.x*Step,0,q.y*Step);if(!Surface(sample,out var p,out var normal,out int r,out bool annex,out _))continue;stats[r,0]++;
            if(normal.y<.86f){stats[r,1]++;continue;}if(IsRoad(p)){stats[r,2]++;continue;}if(Protected(p)){stats[r,3]++;continue;}
            float clearance=Clearance(p);if(clearance<.60f){stats[r,4]++;continue;}
            bool treeSafe=!NavMesh.SamplePosition(p,out _,.55f,NavMesh.AllAreas)&&clearance>1.3f;
            survey.cells.Add(new Cell{point=p,normal=normal,region=r,annex=annex,treeSafe=treeSafe,clearance=clearance});stats[r,5]++;if(treeSafe)stats[r,6]++;
        }
        foreach(var group in survey.cells.GroupBy(c=>(c.region,c.annex)))
        {
            var remaining=group.ToList();while(remaining.Count>0)
            {
                var seed=remaining.OrderByDescending(c=>c.clearance).ThenBy(c=>c.point.x).ThenBy(c=>c.point.z).First();
                var near=remaining.Where(c=>Vector3.ProjectOnPlane(c.point-seed.point,Vector3.up).sqrMagnitude<2.3f*2.3f&&Mathf.Abs(c.point.y-seed.point.y)<.65f).ToArray();
                if(near.Length>=2)survey.clusters.Add(new Cluster{point=seed.point,region=group.Key.region,annex=group.Key.annex,cells=near.Length,radius=1.65f});
                remaining.RemoveAll(c=>Vector3.ProjectOnPlane(c.point-seed.point,Vector3.up).sqrMagnitude<3.1f*3.1f);
            }
        }
        for(int r=0;r<6;r++)rows.Add("REGION "+r+" "+Names[r]+" sampled="+stats[r,0]+" steep="+stats[r,1]+" roads="+stats[r,2]+" targets="+stats[r,3]+" occupied="+stats[r,4]+" clearCells="+stats[r,5]+" offNavTreeCells="+stats[r,6]+" originalCells="+survey.cells.Count(c=>c.region==r&&!c.annex)+" annexCells="+survey.cells.Count(c=>c.region==r&&c.annex)+" candidateClusters="+survey.clusters.Count(c=>c.region==r));
        foreach(var c in survey.clusters)rows.Add("CLUSTER region="+c.region+" annex="+c.annex+" point="+c.point.ToString("F3")+" radius="+c.radius+" cells="+c.cells);
        File.WriteAllText(Report+"/Audit.json",JsonUtility.ToJson(survey,true));File.WriteAllLines(Report+"/Audit.txt",rows);
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Read-only audit unexpectedly dirtied scene");
    }
}
