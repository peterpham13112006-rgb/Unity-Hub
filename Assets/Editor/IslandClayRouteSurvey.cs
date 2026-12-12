using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using IslandLife;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Explicit Inspect request only. Queries the loaded scene without changing any Unity objects or assets.
[InitializeOnLoad] public static class IslandClayRouteSurvey
{
    const string Report = "SketchfabReports/ClayRoute", ScenePath = "Assets/Scenes/IslandLifeFinal.unity";
    const float MinX = 74, MaxX = 112, MinZ = -31, MaxZ = -5, Spacing = .4f;
    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
    [Serializable] public sealed class Sample
    {
        public float x, z, y, slope, navGap, pathLength, doorDistance, workDistance, roadRed;
        public bool ground, nav, completePath, capsuleClear, road;
        public Vector3 normal, navPosition;
        public string groundPath = "", blockers = "", door = "", work = "", roadPath = "";
    }
    [Serializable] public sealed class SurfaceData
    {
        public string generated, scene, description;
        public float minX = MinX, maxX = MaxX, minZ = MinZ, maxZ = MaxZ, spacing = Spacing;
        public int registeredGroundCount, samples, agentType, areaMask;
        public Vector3 ferryLanding, ferryNavPosition, capsuleScale, capsuleCenter;
        public float capsuleRadius, capsuleHeight, capsuleSkin, capsuleStep, capsuleSlope;
        public bool ferryNavFound, sceneDirtyBefore, sceneDirtyAfter;
        public List<Sample> points = new List<Sample>();
    }
    struct Point { public string name; public Vector3 position; }
    struct RoadTriangle { public Vector3 a, b, c; public string name; public bool color; public float ar, br, cr; }
    static readonly Dictionary<Vector2Int, List<RoadTriangle>> roadCells = new Dictionary<Vector2Int, List<RoadTriangle>>();
    static readonly List<string> warnings = new List<string>();

    static IslandClayRouteSurvey() { EditorApplication.update += Poll; }
    static void Poll()
    {
        string request = Report + "/Survey.request";
        if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        string action;
        try { action = File.ReadAllText(request).Trim(); if (action.Length == 0) return; File.Delete(request); }
        catch (IOException) { return; }
        Directory.CreateDirectory(Report);
        try
        {
            if (action != "Inspect") throw new InvalidOperationException("Only the read-only Inspect action is supported.");
            Inspect();
        }
        catch (Exception error) { File.WriteAllText(Report + "/Failure.txt", error.ToString(), Utf8); Debug.LogException(error); }
    }

    public static void Inspect()
    {
        var scene = SceneManager.GetActiveScene();
        Need(scene.path == ScenePath && !EditorApplication.isPlayingOrWillChangePlaymode, "Open the main IslandLifeFinal scene in Edit Mode.");
        var day = Object.FindAnyObjectByType<FirstDay>();
        Need(day != null && day.notes != null && day.notes.player != null, "FirstDay player reference is missing.");
        var capsule = day.notes.player.GetComponent<CharacterController>();
        Need(capsule != null, "The real player CharacterController is missing.");
        Need(day.notes.landingPoints != null && day.notes.landingPoints.Length > 5 && day.notes.landingPoints[5] != null, "Bến Đông ferry landing index 5 is missing.");
        var floors = Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None)
            .Where(c => c.gameObject.scene == scene && c.enabled && c.gameObject.activeInHierarchy && c.sharedMesh != null && IslandRegionContext.IsGroundSurface(c)).ToArray();
        Need(floors.Length > 0, "No registered ground colliders were found.");
        var groundSet = new HashSet<Collider>(floors);
        var filter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
        if (day.coastalAgents != null) foreach (var a in day.coastalAgents) if (a != null) { filter.agentTypeID = a.agentTypeID; break; }
        var scale = capsule.transform.lossyScale;
        float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float height = Mathf.Max(radius * 2, capsule.height * Mathf.Abs(scale.y));
        var data = new SurfaceData
        {
            generated = DateTime.Now.ToString("O"), scene = scene.path,
            description = "Read-only 0.4m grid; highest registered ground; NavMesh sample radius 0.2m; complete path from current notes.landingPoints[5]; overlaps use the real scaled capsule and ignore registered ground, player and NPC colliders. No scene objects, navigation, PlayerPrefs or assets are changed.",
            registeredGroundCount = floors.Length, ferryLanding = day.notes.landingPoints[5].position,
            capsuleScale = scale, capsuleCenter = capsule.center, capsuleRadius = radius, capsuleHeight = height,
            capsuleSkin = capsule.skinWidth, capsuleStep = capsule.stepOffset, capsuleSlope = capsule.slopeLimit,
            agentType = filter.agentTypeID, areaMask = filter.areaMask, sceneDirtyBefore = scene.isDirty
        };
        data.ferryNavFound = NavMesh.SamplePosition(data.ferryLanding, out var ferry, .4f, filter) && Mathf.Abs(ferry.position.y - data.ferryLanding.y) <= .4f;
        data.ferryNavPosition = data.ferryNavFound ? ferry.position : data.ferryLanding;
        var doors = Object.FindObjectsByType<IssumDoor>(FindObjectsSortMode.None).Where(d => d.gameObject.scene == scene)
            .Select(d => new Point { name = PathOf(d.transform), position = d.threshold }).ToArray();
        var work = WorkPoints(day, scene);
        var objects = new List<string>
        {
            "READ ONLY Bến Đông clay route survey " + data.generated,
            "Scene=" + scene.path + "; dirty=" + scene.isDirty,
            "Grid x=" + MinX + ".." + MaxX + ", z=" + MinZ + ".." + MaxZ + ", step=" + Spacing,
            "REAL FERRY index=5 " + PathOf(day.notes.landingPoints[5]) + " at=" + V(data.ferryLanding) + " nav=" + data.ferryNavFound + " " + V(data.ferryNavPosition),
            "REAL CAPSULE " + PathOf(capsule.transform) + " radius=" + F(radius) + " height=" + F(height) + " localCenter=" + V(capsule.center) + " scale=" + V(scale) + " skin=" + F(capsule.skinWidth) + " step=" + F(capsule.stepOffset),
            "RegisteredGroundCount=" + floors.Length + "; query agentType=" + filter.agentTypeID + "; areaMask=" + filter.areaMask
        };
        foreach (var f in floors) objects.Add("GROUND " + PathOf(f.transform) + " mesh=" + AssetDatabase.GetAssetPath(f.sharedMesh) + " bounds=" + f.bounds);
        var pottery = day.potteryTrade;
        if (pottery != null)
        {
            AddRef(objects, "CLAY interaction", pottery.clayBank); AddRef(objects, "CLAY whole root", pottery.clayBank != null ? pottery.clayBank.parent : null);
            AddRef(objects, "POTTERY board", pottery.board); AddRef(objects, "POTTERY kiln", pottery.kiln);
            AddRef(objects, "POTTERY harbor", pottery.harbor); AddRef(objects, "POTTERY market", pottery.market); AddRef(objects, "POTTERY toolBench", pottery.toolBench);
            AddRef(objects, "CLAY dust", pottery.clayDust != null ? pottery.clayDust.transform : null);
        }
        foreach (var p in doors.Where(p => InArea(p.position, 3))) objects.Add("DOOR " + p.name + " threshold=" + V(p.position));
        foreach (var p in work.Where(p => InArea(p.position, 3))) objects.Add("WORK " + p.name + " at=" + V(p.position));
        foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c => c.gameObject.scene == scene && c.enabled && !c.isTrigger && InArea(c.bounds, 1) && !groundSet.Contains(c) && !Actor(c, day.notes.player)))
            objects.Add("SOLID " + PathOf(c.transform) + " type=" + c.GetType().Name + " bounds=" + c.bounds);
        warnings.Clear(); BuildRoadIndex(scene, objects);
        var path = new NavMeshPath();
        Vector3 centerOffset = capsule.transform.TransformVector(capsule.center), axis = capsule.transform.up;
        int nx = Mathf.RoundToInt((MaxX - MinX) / Spacing), nz = Mathf.RoundToInt((MaxZ - MinZ) / Spacing);
        for (int iz = 0; iz <= nz; iz++) for (int ix = 0; ix <= nx; ix++)
        {
            var sample = new Sample { x = MinX + ix * Spacing, z = MinZ + iz * Spacing, navGap = -1, pathLength = -1, doorDistance = -1, workDistance = -1, roadRed = -1 };
            var point = new Vector3(sample.x, 0, sample.z);
            if (Ground(floors, point, out var hit))
            {
                point = hit.point; sample.ground = true; sample.y = point.y; sample.normal = hit.normal; sample.slope = Vector3.Angle(Vector3.up, hit.normal); sample.groundPath = PathOf(hit.transform);
                var center = point + Vector3.up * .012f + centerOffset;
                float half = Mathf.Max(0, height * .5f - radius);
                var blocked = Physics.OverlapCapsule(center - axis * half, center + axis * half, radius, ~(1 << 2), QueryTriggerInteraction.Ignore)
                    .Where(c => !groundSet.Contains(c) && !Actor(c, day.notes.player)).Select(c => PathOf(c.transform)).Distinct().ToArray();
                sample.capsuleClear = blocked.Length == 0; sample.blockers = string.Join(" | ", blocked);
                sample.nav = NavMesh.SamplePosition(point, out var nav, .2f, filter);
                if (sample.nav)
                {
                    sample.navPosition = nav.position; sample.navGap = Vector3.Distance(point, nav.position);
                    sample.completePath = data.ferryNavFound && NavMesh.CalculatePath(ferry.position, nav.position, filter, path) && path.status == NavMeshPathStatus.PathComplete;
                    if (sample.completePath) { sample.pathLength = 0; var corners = path.corners; for (int i = 1; i < corners.Length; i++) sample.pathLength += Vector3.Distance(corners[i - 1], corners[i]); }
                }
                Road(point, sample);
            }
            Closest(point, doors, out sample.doorDistance, out sample.door); Closest(point, work, out sample.workDistance, out sample.work);
            data.points.Add(sample);
        }
        data.samples = data.points.Count; data.sceneDirtyAfter = scene.isDirty;
        Need(data.sceneDirtyBefore == data.sceneDirtyAfter, "Scene dirty state changed during read-only survey.");
        Directory.CreateDirectory(Report);
        File.WriteAllText(Report + "/Surface.json", JsonUtility.ToJson(data, true), Utf8);
        var csv = new StringBuilder("x,z,ground,y,slope,normalX,normalY,normalZ,nav,navX,navY,navZ,navGap,completePath,pathLength,capsuleClear,road,roadRed,doorDistance,workDistance,groundPath,blockers,door,work,roadPath\n");
        foreach (var p in data.points) csv.AppendLine(string.Join(",", new[] { F(p.x), F(p.z), B(p.ground), F(p.y), F(p.slope), F(p.normal.x), F(p.normal.y), F(p.normal.z), B(p.nav), F(p.navPosition.x), F(p.navPosition.y), F(p.navPosition.z), F(p.navGap), B(p.completePath), F(p.pathLength), B(p.capsuleClear), B(p.road), F(p.roadRed), F(p.doorDistance), F(p.workDistance), Q(p.groundPath), Q(p.blockers), Q(p.door), Q(p.work), Q(p.roadPath) }));
        File.WriteAllText(Report + "/Surface.csv", csv.ToString(), Utf8);
        objects.AddRange(warnings.Select(w => "WARNING " + w));
        objects.Add("SAMPLES " + data.samples + " ground=" + data.points.Count(p => p.ground) + " nav=" + data.points.Count(p => p.nav) + " ferryComplete=" + data.points.Count(p => p.completePath) + " clear=" + data.points.Count(p => p.ground && p.capsuleClear) + " road=" + data.points.Count(p => p.road));
        File.WriteAllLines(Report + "/Objects.txt", objects, Utf8);
        File.WriteAllText(Report + "/Result.txt", "Inspect OK " + data.generated + " samples=" + data.samples + " registeredGround=" + floors.Length + " ferryNav=" + data.ferryNavFound + " sceneDirtyUnchanged=True; no scene mutation/Play/refresh/save", Utf8);
        roadCells.Clear();
    }

    static Point[] WorkPoints(FirstDay day, Scene scene)
    {
        var points = new HashSet<Transform>(); Action<Transform> add = t => { if (t != null && t.gameObject.scene == scene) points.Add(t); };
        var contracts = day.GetComponent<IslandExpeditionContracts>();
        if (contracts != null && contracts.regions != null) foreach (var r in contracts.regions) if (r != null) { add(r.basePoint); if (r.contracts != null) foreach (var c in r.contracts) if (c != null && c.steps != null) foreach (var s in c.steps) if (s != null) add(s.point); }
        foreach (var r in Object.FindObjectsByType<IssumResident>(FindObjectsSortMode.None)) { add(r.work); add(r.home); add(r.social); }
        foreach (var w in Object.FindObjectsByType<IslandDistrictWorker>(FindObjectsSortMode.None)) if (w.stations != null) foreach (var t in w.stations) add(t);
        foreach (var v in Object.FindObjectsByType<IslandSlumVillage>(FindObjectsSortMode.None)) if (v.stations != null) foreach (var t in v.stations) add(t);
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name == "ServicePoint" || t.name == "Điểm tương tác") add(t);
        return points.Select(t => new Point { name = PathOf(t), position = t.position }).ToArray();
    }
    static bool Actor(Collider c, Transform player) => c.transform == player || c.transform.IsChildOf(player) || c.GetComponentInParent<NavMeshAgent>() != null || c.GetComponentInParent<IssumResident>() != null || c.GetComponentInParent<IslandDistrictWorker>() != null || c.GetComponentInParent<IslandSlumWorker>() != null;
    static bool Ground(MeshCollider[] floors, Vector3 point, out RaycastHit hit)
    {
        hit = default; float highest = float.NegativeInfinity; var ray = new Ray(new Vector3(point.x, 70, point.z), Vector3.down);
        foreach (var floor in floors) if (floor.bounds.Contains(new Vector3(point.x, floor.bounds.center.y, point.z)) && floor.Raycast(ray, out var next, 95) && next.point.y > highest) { hit = next; highest = next.point.y; }
        return highest > float.NegativeInfinity;
    }
    static void Closest(Vector3 point, Point[] candidates, out float distance, out string name)
    {
        float best = float.PositiveInfinity; name = "";
        foreach (var candidate in candidates) { float d = Vector2.SqrMagnitude(new Vector2(candidate.position.x - point.x, candidate.position.z - point.z)); if (d < best) { best = d; name = candidate.name; } }
        distance = float.IsPositiveInfinity(best) ? -1 : Mathf.Sqrt(best);
    }
    static void BuildRoadIndex(Scene scene, List<string> objects)
    {
        roadCells.Clear();
        foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.gameObject.scene == scene && r.enabled && InArea(r.bounds, 1)))
        {
            var filter = renderer.GetComponent<MeshFilter>(); if (filter == null || filter.sharedMesh == null) continue;
            var mesh = filter.sharedMesh; var materials = renderer.sharedMaterials;
            string token = (renderer.name + " " + mesh.name).ToLowerInvariant();
            bool named = new[] { "đường", "ngõ", "lối mòn", "road", "paths", "lanes" }.Any(token.Contains);
            bool ground = renderer.GetComponent<Collider>() != null && IslandRegionContext.IsGroundSurface(renderer.GetComponent<Collider>());
            if (!named && !ground && !materials.Any(m => m != null && m.HasProperty("_GroundMode") && m.GetFloat("_GroundMode") > .5f)) continue;
            objects.Add("ROAD/SURFACE " + PathOf(renderer.transform) + " mesh=" + AssetDatabase.GetAssetPath(mesh) + " bounds=" + renderer.bounds + " mats=" + string.Join(";", materials.Select(m => m != null ? m.name + "/" + m.shader.name : "NULL")));
            if (!mesh.isReadable) { warnings.Add("Road mesh not readable: " + PathOf(renderer.transform)); continue; }
            var vertices = mesh.vertices; var colors = mesh.colors; bool hasColors = colors.Length == vertices.Length;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var material = sub < materials.Length ? materials[sub] : null;
                bool painted = ground && hasColors;
                bool solidRoad = named || material != null && material.HasProperty("_GroundMode") && material.GetFloat("_GroundMode") > .5f;
                if (!painted && !solidRoad) continue;
                var ids = mesh.GetTriangles(sub);
                for (int i = 0; i < ids.Length; i += 3)
                {
                    int a = ids[i], b = ids[i + 1], c = ids[i + 2];
                    var t = new RoadTriangle { a = filter.transform.TransformPoint(vertices[a]), b = filter.transform.TransformPoint(vertices[b]), c = filter.transform.TransformPoint(vertices[c]), name = PathOf(renderer.transform), color = painted && !solidRoad, ar = hasColors ? colors[a].r : 0, br = hasColors ? colors[b].r : 0, cr = hasColors ? colors[c].r : 0 };
                    var min = Vector3.Min(t.a, Vector3.Min(t.b, t.c)); var max = Vector3.Max(t.a, Vector3.Max(t.b, t.c));
                    if (max.x < MinX || min.x > MaxX || max.z < MinZ || min.z > MaxZ || Mathf.Abs(Vector3.Cross(t.b - t.a, t.c - t.a).normalized.y) < .45f) continue;
                    for (int x = Mathf.Max(Mathf.FloorToInt(MinX), Mathf.FloorToInt(min.x)); x <= Mathf.Min(Mathf.CeilToInt(MaxX), Mathf.FloorToInt(max.x)); x++)
                        for (int z = Mathf.Max(Mathf.FloorToInt(MinZ), Mathf.FloorToInt(min.z)); z <= Mathf.Min(Mathf.CeilToInt(MaxZ), Mathf.FloorToInt(max.z)); z++)
                        { var key = new Vector2Int(x, z); if (!roadCells.TryGetValue(key, out var list)) roadCells[key] = list = new List<RoadTriangle>(); list.Add(t); }
                }
            }
        }
    }
    static void Road(Vector3 point, Sample sample)
    {
        if (!roadCells.TryGetValue(new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.z)), out var triangles)) return;
        foreach (var t in triangles)
        {
            var u = new Vector2(t.b.x - t.a.x, t.b.z - t.a.z); var v = new Vector2(t.c.x - t.a.x, t.c.z - t.a.z); var w = new Vector2(point.x - t.a.x, point.z - t.a.z);
            float determinant = u.x * v.y - v.x * u.y; if (Mathf.Abs(determinant) < .000001f) continue;
            float a = (w.x * v.y - v.x * w.y) / determinant, b = (u.x * w.y - w.x * u.y) / determinant;
            if (a < -.0001f || b < -.0001f || a + b > 1.0001f) continue;
            float y = t.a.y + (t.b.y - t.a.y) * a + (t.c.y - t.a.y) * b; if (Mathf.Abs(y - point.y) > .16f) continue;
            float red = t.color ? t.ar * (1 - a - b) + t.br * a + t.cr * b : 1;
            if (red > sample.roadRed) { sample.roadRed = red; sample.roadPath = t.name; }
            if (!t.color || red > .54f) sample.road = true;
        }
    }
    static void AddRef(List<string> rows, string label, Transform t) { rows.Add(label + "=" + (t != null ? PathOf(t) + " world=" + V(t.position) + " local=" + V(t.localPosition) : "NULL")); }
    static bool InArea(Vector3 p, float margin) => p.x >= MinX - margin && p.x <= MaxX + margin && p.z >= MinZ - margin && p.z <= MaxZ + margin;
    static bool InArea(Bounds b, float margin) => b.max.x >= MinX - margin && b.min.x <= MaxX + margin && b.max.z >= MinZ - margin && b.min.z <= MaxZ + margin;
    static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    static string F(float f) => f.ToString("0.######", Invariant);
    static string V(Vector3 v) => "(" + F(v.x) + "," + F(v.y) + "," + F(v.z) + ")";
    static string B(bool value) => value ? "1" : "0";
    static string Q(string value) => "\"" + (value ?? "").Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
    static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
