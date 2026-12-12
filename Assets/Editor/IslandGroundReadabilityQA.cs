using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using IslandLife;
using IslandSurvival.Player;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Opt-in QA of the saved production scene. Importing this file does not start a test.
[InitializeOnLoad]
public static class IslandGroundReadabilityQA
{
    public const string Report = "SketchfabReports/GroundReadability";
    const string Key = "IslandLife.GroundReadability.QA", Suffix = ".ground-readability-qa";
    const string ScenePath = "Assets/Scenes/IslandLifeFinal.unity";
    const float Minute = 510f;
    const int Width = 1440, Height = 900;
    static readonly string[] Names = { "Issum", "Forest", "Mine", "Meadow", "Mystery", "BenDong" };
    static readonly List<string> log = new();
    static FirstDay day;
    static Ground[] ground;
    static double started;
    static int stage, errors;
    static bool before, finished;
    static string runtimeNavigation;
    static float oldTimeScale, oldWet, oldRain;
    static string[] lastColliderRows;

    [Serializable] public sealed class Structure
    {
        public string scene, sceneFileSHA256, colliders, groundGeometry, navigation, residents, doors, questReferences;
        public int colliderCount, groundCount, residentCount, doorCount;
    }
    [Serializable] public sealed class View
    {
        public string name, groundPath, groundID;
        public int region;
        public bool annex;
        public Vector3 target, nearPosition, widePosition;
        public float eyeHeight, nearFov = 58, wideFov = 55;
    }
    [Serializable] public sealed class Views
    {
        public string scene;
        public float minute, capsuleHeight, derivedEyeHeight;
        public int width, height;
        public View[] views;
    }
    [Serializable] public sealed class EditorPose { public Vector3 player; public Quaternion rotation; public float minute; }
    [Serializable] public sealed class TextureInfo { public string property, path; public int width, height; }
    [Serializable] public sealed class MaterialInfo
    {
        public string path, name, shader, shaderPath;
        public int queue;
        public float useColor = -1, groundMode = -1, zWrite = -1;
        public TextureInfo[] textures;
    }
    [Serializable] public sealed class MeshInfo
    {
        public string rendererPath, rendererID, meshPath, meshName, kind;
        public bool enabled;
        public int region = -1, vertices, triangles, colorCount;
        public Vector3 boundsCenter, boundsSize, position, scale;
        public Quaternion rotation;
        public float dirtMinimum, dirtMaximum, mixedVertexFraction, alphaMinimum, alphaMaximum;
        public MaterialInfo[] materials;
    }
    [Serializable] public sealed class Geometry
    {
        public string rendererPath, meshPath;
        public Vector3[] worldVertices;
        public Color[] colors;
        public int[] triangles;
        public SubmeshGeometry[] submeshes;
    }
    [Serializable] public sealed class SubmeshGeometry { public int slot; public MaterialInfo material; public int[] triangles; }
    [Serializable] public sealed class Inventory
    {
        public string scene, timestamp, note;
        public int physicalGrounds;
        public MeshInfo[] renderers;
    }
    [Serializable] public sealed class GeometryList { public Geometry[] meshes; }
    sealed class Ground { public MeshCollider collider; public int region; public bool annex; }

    static IslandGroundReadabilityQA()
    {
        EditorApplication.update += Poll;
        EditorApplication.playModeStateChanged += Mode;
    }
    static void Poll()
    {
        string request = Report + "/QA.request";
        if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        string action;
        try { action = File.ReadAllText(request).Trim(); File.Delete(request); }
        catch (IOException) { return; }
        try
        {
            Guard();
            if (action == "Inspect") Inspect();
            else if (action == "Before") Run(true);
            else if (action == "Test") Run(false);
            else throw new InvalidOperationException("Expected Inspect, Before, or Test");
            File.WriteAllText(Report + "/RequestResult.txt", action + " accepted " + DateTime.Now.ToString("O"));
        }
        catch (Exception ex)
        {
            Directory.CreateDirectory(Report);
            File.WriteAllText(Report + "/Failure.txt", ex.ToString());
            Debug.LogException(ex);
        }
    }
    static void Guard()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        Need(!EditorApplication.isPlayingOrWillChangePlaymode && scene.path == ScenePath && !scene.isDirty, "Need the saved production scene in Edit Mode");
        Directory.CreateDirectory(Report);
    }
    static T[] InScene<T>() where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)
        .Where(c => c.gameObject.scene.path == ScenePath).ToArray();
    static string PathOf(Transform t) => t == null ? "-" : t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    static string ID(Object value) => value == null ? "-" : GlobalObjectId.GetGlobalObjectIdSlow(value).ToString();
    static string Asset(Object value) => value == null ? "-" : AssetDatabase.GetAssetPath(value);
    static string V(Vector3 v) => v.x.ToString("R", CultureInfo.InvariantCulture) + "," + v.y.ToString("R", CultureInfo.InvariantCulture) + "," + v.z.ToString("R", CultureInfo.InvariantCulture);
    static string Q(Quaternion q) => V(new Vector3(q.x, q.y, q.z)) + "," + q.w.ToString("R", CultureInfo.InvariantCulture);
    static string Frame(Transform t)
    {
        // Local serialized transforms avoid round-off in recomputed world/lossyScale matrices after a Play reload.
        var parents = new List<string>();
        for (var at = t; at != null; at = at.parent) parents.Add(at.name + "|" + V(at.localPosition) + "|" + Q(at.localRotation) + "|" + V(at.localScale));
        return string.Join("/", parents);
    }
    static string Hash(string value)
    {
        using var hash = SHA256.Create();
        return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "");
    }
    static string HashFile(string path)
    {
        using var hash = SHA256.Create();
        return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-", "");
    }
    static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    static void Index()
    {
        var expansion = InScene<IslandArchipelagoExpansion>().Single();
        Need(expansion.districts.Length == 6, "Missing production six-annex registry");
        var entries = new List<Ground>();
        foreach (var c in InScene<MeshCollider>().Where(c => c.enabled && c.gameObject.activeInHierarchy && c.sharedMesh != null && IslandRegionContext.IsGroundSurface(c)))
        {
            int region = -1; bool annex = false;
            for (int i = 0; i < 6; i++)
            {
                var d = expansion.districts[i];
                if (c == d.terrain || c.name == "Đường nối liên tục • có collider thật" && c.transform.parent == d.terrain.transform.parent)
                { region = i; annex = true; break; }
            }
            if (region < 0)
            {
                string mesh = c.sharedMesh.name;
                string[] originalNames = { "Issum • Đảo chính", "Đảo Rừng", "Đảo Mỏ", "Đảo Đồng Cỏ", "Đảo Bí Ẩn" };
                for (int i = 0; i < 5; i++) if (mesh == "Coast_" + i || c.name == originalNames[i]) region = i;
                if (mesh == "BenDongCoast") region = 5;
                if (mesh.StartsWith("mff_island_", StringComparison.Ordinal) || mesh.StartsWith("HighGround-", StringComparison.Ordinal) || mesh.StartsWith("Coastline ", StringComparison.Ordinal)) region = 0;
            }
            Need(region >= 0, "Registered ground lacks explicit region: " + PathOf(c.transform));
            entries.Add(new Ground { collider = c, region = region, annex = annex });
        }
        ground = entries.OrderBy(g => PathOf(g.collider.transform), StringComparer.Ordinal).ToArray();
        Need(Enumerable.Range(0, 6).All(r => ground.Any(g => g.region == r && !g.annex) && ground.Any(g => g.region == r && g.annex)), "Missing original or annex physical ground");
        Physics.SyncTransforms();
    }
    static string MeshPhysical(Mesh mesh)
    {
        if (mesh == null) return "-";
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string guid, out long fileID);
        var rows = new StringBuilder(guid).Append('|').Append(fileID).Append('|').Append(Asset(mesh));
        foreach (var v in mesh.vertices) rows.Append('|').Append(V(v));
        foreach (int t in mesh.triangles) rows.Append(',').Append(t);
        return Hash(rows.ToString()); // Colors/materials are intentionally outside the physical geometry signature.
    }
    public static Structure CaptureStructure() => Snapshot();
    static Structure Snapshot()
    {
        Index();
        var cache = new Dictionary<Mesh, string>();
        string MeshHash(Mesh m) { if (m == null) return "-"; if (!cache.TryGetValue(m, out var value)) cache[m] = value = MeshPhysical(m); return value; }
        var colliders = InScene<Collider>().OrderBy(c => PathOf(c.transform), StringComparer.Ordinal).ThenBy(c => c.GetType().Name).ToArray();
        var rows = new List<string>();
        foreach (var c in colliders)
        {
            string row = ID(c) + "|" + Frame(c.transform) + "|" + c.GetType().Name + "|" + c.enabled + "|" + c.isTrigger + "|" + c.gameObject.layer;
            if (c is MeshCollider mc) row += "|" + MeshHash(mc.sharedMesh) + "|" + mc.convex + "|" + mc.cookingOptions;
            if (c is BoxCollider box) row += "|" + V(box.center) + "|" + V(box.size);
            if (c is CapsuleCollider cap) row += "|" + V(cap.center) + "|" + cap.radius + "|" + cap.height + "|" + cap.direction;
            if (c is SphereCollider sphere) row += "|" + V(sphere.center) + "|" + sphere.radius;
            if (c is CharacterController cc) row += "|" + V(cc.center) + "|" + cc.radius + "|" + cc.height + "|" + cc.stepOffset + "|" + cc.slopeLimit;
            rows.Add(row);
        }
        // Multiple colliders of the same type and duplicate sibling names are legal. Native enumeration order is not stable across reload.
        rows.Sort(StringComparer.Ordinal); lastColliderRows = rows.ToArray();
        var residents = InScene<IssumResident>().OrderBy(r => PathOf(r.transform), StringComparer.Ordinal).ToArray();
        var doors = InScene<IssumDoor>().OrderBy(d => PathOf(d.transform), StringComparer.Ordinal).ToArray();
        return new Structure
        {
            scene = ScenePath, sceneFileSHA256 = HashFile(ScenePath), colliderCount = colliders.Length, groundCount = ground.Length, residentCount = residents.Length, doorCount = doors.Length,
            colliders = Hash(string.Join("\n", rows)),
            groundGeometry = Hash(string.Join("\n", ground.Select(g => Frame(g.collider.transform) + "|" + MeshHash(g.collider.sharedMesh)).OrderBy(row => row, StringComparer.Ordinal))),
            navigation = Navigation(),
            residents = Hash(string.Join("\n", residents.Select(r => PathOf(r.transform) + "|" + r.identity + "|" + r.job + "|" + PathOf(r.home) + "|" + PathOf(r.work)).OrderBy(row => row, StringComparer.Ordinal)) + "\n" + WorkerReferences()),
            doors = Hash(string.Join("\n", doors.Select(d => PathOf(d.transform) + "|" + V(d.threshold) + "|" + V(d.outward) + "|" + PathOf(d.first) + "|" + PathOf(d.second)).OrderBy(row => row, StringComparer.Ordinal))),
            questReferences = Hash(QuestReferences())
        };
    }
    static string WorkerReferences()
    {
        var rows = new List<string>();
        foreach (var component in InScene<IslandDistrictWorker>().Cast<Component>().Concat(InScene<IslandSlumWorker>()).OrderBy(c => PathOf(c.transform), StringComparer.Ordinal))
        {
            rows.Add(PathOf(component.transform) + "|" + component.GetType().Name);
            foreach (var field in component.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public).OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                var value = field.GetValue(component);
                if (value is Component c) rows.Add(field.Name + "=" + PathOf(c.transform));
                else if (value is GameObject go) rows.Add(field.Name + "=" + PathOf(go.transform));
                else if (value is Transform[] transforms) rows.Add(field.Name + "=" + string.Join(";", transforms.Select(PathOf)));
                else if (value != null && (field.FieldType.IsPrimitive || field.FieldType.IsEnum || value is string)) rows.Add(field.Name + "=" + value);
            }
        }
        return string.Join("\n", rows);
    }
    static string Navigation()
    {
        var rows = new List<string>();
        foreach (var s in InScene<NavMeshSurface>().OrderBy(s => PathOf(s.transform), StringComparer.Ordinal))
        {
            string path = Asset(s.navMeshData);
            rows.Add(Frame(s.transform) + "|" + s.enabled + "|" + s.agentTypeID + "|" + path + "|" + (File.Exists(path) ? HashFile(path) : "missing"));
        }
        foreach (var l in InScene<NavMeshLink>().OrderBy(l => PathOf(l.transform), StringComparer.Ordinal))
            rows.Add(Frame(l.transform) + "|" + l.enabled + "|" + V(l.startPoint) + "|" + V(l.endPoint) + "|" + l.width + "|" + l.agentTypeID + "|" + l.bidirectional + "|" + l.area);
        return Hash(string.Join("\n", rows.OrderBy(row => row, StringComparer.Ordinal)));
    }
    static string QuestReferences()
    {
        var source = InScene<FirstDay>().Single();
        var rows = new List<string>();
        void Add(string label, Transform t) => rows.Add(label + "|" + (t == null ? "-" : PathOf(t) + "|" + V(t.position)));
        Add("guide", source.guide); Add("dockmaster", source.dockmaster); Add("beacon", source.beacon);
        Add("fishTeacher", source.fishingTeacher); Add("fishMerchant", source.fishMerchant); Add("fishSpot", source.fishingSpot);
        foreach (var t in source.cargo ?? Array.Empty<Transform>()) Add("cargo", t);
        foreach (var t in source.discoveries ?? Array.Empty<Transform>()) Add("discovery", t);
        foreach (var t in source.notes.landingPoints ?? Array.Empty<Transform>()) Add("landing", t);
        Add("survey", source.notes.surveyBoard);
        foreach (var site in source.notes.sites ?? Array.Empty<CoastalResource>()) if (site != null) Add("resource", site.transform);
        foreach (var contract in InScene<IslandExpeditionContracts>()) foreach (var region in contract.regions)
        {
            Add("base:" + region.regionIndex, region.basePoint);
            foreach (var mission in region.contracts)
            {
                rows.Add("mission|" + mission.id + "|" + mission.reward + "|" + mission.timeLimit);
                foreach (var step in mission.steps) { Add(mission.id + ":" + step.label, step.point); rows.Add(step.kind + "|" + step.duration + "|" + step.amount); }
            }
        }
        return string.Join("\n", rows);
    }
    static void Compare(Structure expected, Structure actual)
    {
        Need(expected != null && actual.scene == expected.scene, "Missing production baseline");
        foreach (string field in new[] { "colliders", "groundGeometry", "navigation", "residents", "doors", "questReferences" })
            Need((string)typeof(Structure).GetField(field).GetValue(expected) == (string)typeof(Structure).GetField(field).GetValue(actual), "Saved production protection changed: " + field);
    }
    static bool Hit(Vector3 p, IEnumerable<Ground> candidates, out RaycastHit best)
    {
        best = default; float height = float.NegativeInfinity;
        foreach (var g in candidates)
        {
            var c = g.collider; var b = c.bounds;
            if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z) continue;
            if (c.Raycast(new Ray(new Vector3(p.x, 70, p.z), Vector3.down), out var h, 95) && h.point.y > 5.35f && h.point.y < 30 && h.point.y > height)
            { best = h; height = h.point.y; }
        }
        return height > float.NegativeInfinity;
    }
    static MeshRenderer[] GroundRenderers()
    {
        var physical = ground.Select(g => g.collider.GetComponent<MeshRenderer>()).Where(r => r != null).ToHashSet();
        var registered = InScene<IslandNaturalLandscapeRecord>().SelectMany(r => r.surfaces ?? Array.Empty<IslandNaturalLandscapeRecord.Surface>()).Select(s => s.renderer).ToHashSet();
        return InScene<MeshRenderer>().Where(r =>
        {
            if (physical.Contains(r)) return true;
            var filter = r.GetComponent<MeshFilter>();
            if (filter == null) return false;
            var mesh = filter.sharedMesh;
            if (mesh == null || !mesh.isReadable) return false;
            for (var parent = r.transform; parent != null; parent = parent.parent)
            {
                string name = parent.name.ToLowerInvariant();
                if (name.Contains("foundation") || name.Contains("basement") || name.Contains("móng") || name.Contains("plinth") || name.StartsWith("fitted")) return false;
            }
            if (r.bounds.size.x > 4 && r.bounds.size.z > 4 && r.sharedMaterials.Any(m => m != null && Asset(m).EndsWith("/East-Meadow.mat", StringComparison.Ordinal))) return true;
            bool material = r.sharedMaterials.Any(m => m != null && m.shader != null && (m.shader.name == "IslandLife/Reference Ground PBR" || m.shader.name == "IslandLife/Natural Island Ground" || m.shader.name == "IslandLife/Survival Wet Ground" || m.shader.name == "IslandLife/Open World Ground"));
            if (!material && !registered.Contains(r)) return false;
            // Material names alone also match foundations. Require actual mesh triangles closely above registered land.
            var vertices = mesh.vertices; var triangles = mesh.triangles; int measured = 0, grounded = 0;
            for (int n = 0; n + 2 < triangles.Length && measured < 48; n += Math.Max(3, triangles.Length / 48 / 3 * 3))
            {
                Vector3 a = r.transform.TransformPoint(vertices[triangles[n]]), b = r.transform.TransformPoint(vertices[triangles[n + 1]]), c = r.transform.TransformPoint(vertices[triangles[n + 2]]);
                if (Vector3.Cross(b - a, c - a).normalized.y < .72f) continue;
                var p = (a + b + c) / 3; measured++;
                if (Hit(p, ground, out var h) && p.y >= h.point.y - .015f && p.y - h.point.y < .085f) grounded++;
            }
            return measured > 0 && grounded >= Math.Max(1, Mathf.CeilToInt(measured * .70f));
        }).OrderBy(r => PathOf(r.transform), StringComparer.Ordinal).ToArray();
    }
    public static void Inspect()
    {
        Guard(); Index();
        var meshes = new List<MeshInfo>(); var geometry = new List<Geometry>();
        foreach (var r in GroundRenderers())
        {
            var filter = r.GetComponent<MeshFilter>();
            if (filter == null) continue;
            var mesh = filter.sharedMesh;
            if (mesh == null) continue;
            var colors = mesh.colors; var physical = ground.FirstOrDefault(g => g.collider.GetComponent<MeshRenderer>() == r);
            var info = new MeshInfo
            {
                rendererPath = PathOf(r.transform), rendererID = ID(r), meshPath = Asset(mesh), meshName = mesh.name,
                kind = physical != null ? (physical.annex ? "annex physical ground/connector" : "original physical ground") : "grounded visual overlay",
                region = physical != null ? physical.region : -1, enabled = r.enabled && r.gameObject.activeInHierarchy,
                vertices = mesh.vertexCount, triangles = mesh.triangles.Length / 3, colorCount = colors.Length,
                boundsCenter = r.bounds.center, boundsSize = r.bounds.size, position = r.transform.position, rotation = r.transform.rotation, scale = r.transform.lossyScale,
                dirtMinimum = colors.Length > 0 ? colors.Min(c => c.r) : -1, dirtMaximum = colors.Length > 0 ? colors.Max(c => c.r) : -1,
                mixedVertexFraction = colors.Length > 0 ? colors.Count(c => c.r > .08f && c.r < .92f) / (float)colors.Length : 0,
                alphaMinimum = colors.Length > 0 ? colors.Min(c => c.a) : 1, alphaMaximum = colors.Length > 0 ? colors.Max(c => c.a) : 1,
                materials = r.sharedMaterials.Select(MaterialData).ToArray()
            };
            meshes.Add(info);
            geometry.Add(new Geometry { rendererPath = info.rendererPath, meshPath = info.meshPath, worldVertices = mesh.vertices.Select(r.transform.TransformPoint).ToArray(), colors = colors, triangles = mesh.triangles,
                submeshes = Enumerable.Range(0, mesh.subMeshCount).Select(slot => new SubmeshGeometry { slot = slot, material = slot < info.materials.Length ? info.materials[slot] : null, triangles = mesh.GetTriangles(slot) }).ToArray() });
        }
        var inventory = new Inventory { scene = ScenePath, timestamp = DateTime.Now.ToString("O"), physicalGrounds = ground.Length, renderers = meshes.ToArray(), note = "Read-only saved-scene inventory. Overlays require upward mesh triangles within 8.5cm above registered physical land; foundations are not selected merely by material name. Geometry JSON contains real world vertices, masks and triangle indices." };
        File.WriteAllText(Report + "/Inventory.json", JsonUtility.ToJson(inventory, true));
        File.WriteAllText(Report + "/MeshGeometry.json", JsonUtility.ToJson(new GeometryList { meshes = geometry.ToArray() }));
        var lines = new List<string> { inventory.note, "Scene=" + ScenePath + "; PhysicalGround=" + ground.Length + "; GroundRenderers=" + meshes.Count };
        foreach (var mesh in meshes)
        {
            lines.Add(mesh.kind + " | region=" + mesh.region + " | " + mesh.rendererPath + " | " + mesh.meshPath + " | vertices=" + mesh.vertices + "; triangles=" + mesh.triangles + "; colors=" + mesh.colorCount + "; mixed=" + mesh.mixedVertexFraction);
            foreach (var m in mesh.materials) if (m != null)
            {
                lines.Add("  " + m.path + " | " + m.shader + " | " + m.shaderPath + " | queue=" + m.queue + "; UseColor=" + m.useColor + "; GroundMode=" + m.groundMode + "; ZWrite=" + m.zWrite);
                foreach (var t in m.textures) lines.Add("    " + t.property + "=" + t.path + " (" + t.width + "x" + t.height + ")");
            }
        }
        File.WriteAllLines(Report + "/Inventory.txt", lines);
        Need(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty, "Read-only inventory dirtied the scene");
    }
    static MaterialInfo MaterialData(Material m)
    {
        if (m == null) return null;
        string[] properties = { "_BaseMap", "_MainTex", "_GrassMap", "_SoilTex", "_GrassTex", "_BumpMap", "_BumpTex", "_SoilNormal", "_GrassNormal", "_RoughMap", "_RoughTex", "_AOMap", "_AOTex" };
        return new MaterialInfo { path = Asset(m), name = m.name, shader = m.shader != null ? m.shader.name : "missing", shaderPath = Asset(m.shader), queue = m.renderQueue,
            useColor = m.HasProperty("_UseColor") ? m.GetFloat("_UseColor") : -1, groundMode = m.HasProperty("_GroundMode") ? m.GetFloat("_GroundMode") : -1, zWrite = m.HasProperty("_ZWrite") ? m.GetFloat("_ZWrite") : -1,
            textures = properties.Where(m.HasProperty).Select(p => { var t = m.GetTexture(p); return new TextureInfo { property = p, path = Asset(t), width = t != null ? t.width : 0, height = t != null ? t.height : 0 }; }).ToArray() };
    }
    public static void Run(bool captureBefore)
    {
        Guard();
        if (SessionState.GetBool(Key, false)) CancelPending();
        var structure = Snapshot();
        File.WriteAllLines(Report + "/" + (captureBefore ? "Before" : "After") + "-Source-Colliders.txt", lastColliderRows);
        if (captureBefore)
        {
            Need(!File.Exists(Report + "/Baseline.json") && !File.Exists(Report + "/Poses.json"), "Before evidence exists; archive its report explicitly before replacing it");
            File.WriteAllText(Report + "/Baseline.json", JsonUtility.ToJson(structure, true));
        }
        else
        {
            Need(File.Exists(Report + "/Poses.json") && File.Exists(Report + "/Before.txt") && File.ReadAllText(Report + "/Before.txt").Contains("Passed=True"), "Successful Before capture required before Test");
            Compare(JsonUtility.FromJson<Structure>(File.ReadAllText(Report + "/Baseline.json")), structure);
        }
        day = InScene<FirstDay>().Single();
        SnapshotProfile("Real", FirstDay.FinalSaveKey); SnapshotProfile("Isolated", FirstDay.FinalSaveKey + Suffix);
        SessionState.SetString(Key + ".Source", JsonUtility.ToJson(structure));
        SessionState.SetString(Key + ".Suffix", SessionState.GetString("IslandLife.Final.SaveSuffix", ""));
        SessionState.SetBool(Key + ".OldTest", SessionState.GetBool("IslandLife.Final.PlayTest", false));
        SessionState.SetBool(Key + ".Background", Application.runInBackground);
        SessionState.SetString(Key + ".Pose", JsonUtility.ToJson(new EditorPose { player = day.notes.player.position, rotation = day.notes.player.rotation, minute = day.atmosphere.Minutes }));
        SessionState.SetBool(Key + ".Before", captureBefore);
        PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey + Suffix);
        SessionState.SetString("IslandLife.Final.SaveSuffix", Suffix); SessionState.SetBool("IslandLife.Final.PlayTest", false);
        SessionState.SetBool(Key, true); EditorApplication.EnterPlaymode();
    }
    static void CancelPending()
    {
        Need(!EditorApplication.isPlayingOrWillChangePlaymode, "Cannot cancel an active Play capture");
        RestoreProfile("Real", FirstDay.FinalSaveKey); RestoreProfile("Isolated", FirstDay.FinalSaveKey + Suffix); PlayerPrefs.Save();
        SessionState.SetString("IslandLife.Final.SaveSuffix", SessionState.GetString(Key + ".Suffix", ""));
        SessionState.SetBool("IslandLife.Final.PlayTest", SessionState.GetBool(Key + ".OldTest", false));
        Application.runInBackground = SessionState.GetBool(Key + ".Background", false);
        SessionState.EraseBool(Key);
        File.WriteAllText(Report + "/PendingPlayCancellation.txt", "A previous Play request was rejected before EnteredPlayMode. Original save profiles, suffix and test/background flags restored before retry. " + DateTime.Now.ToString("O"));
    }
    static void SnapshotProfile(string label, string key) { SessionState.SetBool(Key + label + ".Had", PlayerPrefs.HasKey(key)); SessionState.SetString(Key + label, PlayerPrefs.GetString(key, "")); }
    static bool ProfileMatches(string label, string key) => PlayerPrefs.HasKey(key) == SessionState.GetBool(Key + label + ".Had", false) && PlayerPrefs.GetString(key, "") == SessionState.GetString(Key + label, "");
    static void RestoreProfile(string label, string key) { if (SessionState.GetBool(Key + label + ".Had", false)) PlayerPrefs.SetString(key, SessionState.GetString(Key + label, "")); else PlayerPrefs.DeleteKey(key); }
    static void Mode(PlayModeStateChange value)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (value == PlayModeStateChange.EnteredPlayMode)
        {
            stage = errors = 0; finished = false; before = SessionState.GetBool(Key + ".Before", false); started = EditorApplication.timeSinceStartup; log.Clear();
            oldTimeScale = Time.timeScale; oldWet = Shader.GetGlobalFloat("_IslandRainWet"); oldRain = Shader.GetGlobalFloat("_IslandRainActive");
            Application.logMessageReceived += Observe; EditorApplication.update += Tick; Application.runInBackground = true;
        }
        if (value == PlayModeStateChange.ExitingPlayMode)
        {
            EditorApplication.update -= Tick; Application.logMessageReceived -= Observe;
            RestoreProfile("Real", FirstDay.FinalSaveKey); RestoreProfile("Isolated", FirstDay.FinalSaveKey + Suffix); PlayerPrefs.Save();
            Application.runInBackground = SessionState.GetBool(Key + ".Background", false); Time.timeScale = oldTimeScale;
            Shader.SetGlobalFloat("_IslandRainWet", oldWet); Shader.SetGlobalFloat("_IslandRainActive", oldRain);
            if (!finished) File.AppendAllText(Report + "/" + (before ? "Before" : "After") + ".txt", "\nInterrupted; profiles restored. Passed=False\n");
        }
        if (value == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetString("IslandLife.Final.SaveSuffix", SessionState.GetString(Key + ".Suffix", "")); SessionState.SetBool("IslandLife.Final.PlayTest", SessionState.GetBool(Key + ".OldTest", false));
            bool sameStructure = false; string issue = "";
            var savedStructure = JsonUtility.FromJson<Structure>(SessionState.GetString(Key + ".Source", ""));
            string phase = SessionState.GetBool(Key + ".Before", false) ? "Before" : "After";
            try
            {
                var restoredStructure = Snapshot();
                File.WriteAllLines(Report + "/" + phase + "-Restored-Colliders.txt", lastColliderRows);
                File.WriteAllText(Report + "/" + phase + "-RestoredStructure.json", JsonUtility.ToJson(restoredStructure, true));
                Compare(savedStructure, restoredStructure); sameStructure = true;
            }
            catch (Exception e) { issue = e.Message; }
            var original = InScene<FirstDay>().SingleOrDefault(); var pose = JsonUtility.FromJson<EditorPose>(SessionState.GetString(Key + ".Pose", ""));
            bool restored = original != null && pose != null && Vector3.Distance(original.notes.player.position, pose.player) < .0001f && Quaternion.Angle(original.notes.player.rotation, pose.rotation) < .001f && Mathf.Abs(original.atmosphere.Minutes - pose.minute) < .0001f;
            File.WriteAllLines(Report + "/" + phase + "-Restoration.txt", new[] { "EditorPlaying=" + EditorApplication.isPlaying, "RealProfileRestored=" + ProfileMatches("Real", FirstDay.FinalSaveKey), "PreviousIsolatedProfileRestored=" + ProfileMatches("Isolated", FirstDay.FinalSaveKey + Suffix), "EditorPlayerAndClockRestored=" + restored, "SavedStructureRestored=" + sameStructure, "SerializedSceneFileUnchanged=" + (savedStructure != null && savedStructure.sceneFileSHA256 == HashFile(ScenePath)), "SerializedSceneSHA256=" + HashFile(ScenePath), "SceneDirty=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty, "SaveSuffixRestored=" + (SessionState.GetString("IslandLife.Final.SaveSuffix", "") == SessionState.GetString(Key + ".Suffix", "")), issue });
            SessionState.EraseBool(Key);
        }
    }
    static void Observe(string message, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) { errors++; log.Add(message + "\n" + stack); } }
    static void Morning()
    {
        var atmosphere = day.atmosphere;
        atmosphere.townClock.currentMinute = Minute;
        typeof(CoastalAtmosphere).GetProperty("Hour").SetValue(atmosphere, Minute / 60f);
        typeof(CoastalAtmosphere).GetProperty("Weather").SetValue(atmosphere, "Trời quang");
        typeof(CoastalAtmosphere).GetField("cloudCover", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(atmosphere, 0f);
        typeof(CoastalAtmosphere).GetMethod("ApplyLighting", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(atmosphere, new object[] { false });
        foreach (var sky in InScene<IslandSkyAtmosphere>()) sky.Apply(Minute / 60f, 0);
        if (atmosphere.rain != null) atmosphere.rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        Shader.SetGlobalFloat("_IslandRainWet", .12f); Shader.SetGlobalFloat("_IslandRainActive", 0);
    }
    static Views MakeViews()
    {
        var capsule = day.notes.player.GetComponent<CharacterController>(); var fps = day.atmosphere.playerView.GetComponent<IssumFirstPersonView>();
        Need(capsule != null && fps != null, "Missing production first-person eye/capsule");
        Vector3 feet = capsule.transform.TransformPoint(capsule.center - Vector3.up * (capsule.height * .5f));
        float eye = Mathf.Clamp((capsule.transform.TransformPoint(fps.eyeLocalPosition) - feet).y, .25f, .5f);
        var result = new List<View>();
        for (int region = 0; region < 6; region++) for (int type = 0; type < 2; type++) result.Add(ChooseView(region, type == 1, eye));
        var views = new Views { scene = ScenePath, minute = Minute, width = Width, height = Height, capsuleHeight = capsule.height, derivedEyeHeight = eye, views = result.ToArray() };
        ValidateViews(views);
        return views;
    }
    static View ChooseView(int region, bool annex, float eye)
    {
        var candidates = ground.Where(g => g.region == region && g.annex == annex && g.collider.name != "Đường nối liên tục • có collider thật").ToArray();
        var bounds = candidates[0].collider.bounds; foreach (var g in candidates.Skip(1)) bounds.Encapsulate(g.collider.bounds);
        Vector3 preferred = bounds.center;
        if (region == 0 && !annex) preferred = new Vector3(-17, 6, -11);
        var points = new List<RaycastHit>();
        for (float x = Mathf.Ceil(bounds.min.x); x <= bounds.max.x; x += 1.25f) for (float z = Mathf.Ceil(bounds.min.z); z <= bounds.max.z; z += 1.25f)
            if (Hit(new Vector3(x, 0, z), candidates, out var h) && h.normal.y > .88f && Hit(h.point, ground, out var top) && Mathf.Abs(top.point.y - h.point.y) < .005f) points.Add(h);
        Need(points.Count > 0, "No sampled physical ground for " + Names[region] + " annex=" + annex);
        var registered = ground.Select(g => g.collider).ToHashSet();
        float best = float.PositiveInfinity; View chosen = null;
        foreach (var h in points.OrderBy(h => Vector3.ProjectOnPlane(h.point - preferred, Vector3.up).sqrMagnitude).Take(90))
        {
            for (int angle = 0; angle < 8; angle++)
            {
                float a = angle * Mathf.PI / 4; var direction = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var aim = h.point + Vector3.up * .025f;
                if (!Hit(h.point + direction * 1.35f, candidates, out var cameraFloor) || cameraFloor.normal.y < .80f) continue;
                var position = cameraFloor.point + Vector3.up * eye;
                var overlaps = Physics.OverlapSphere(position, .035f, ~(1 << 2), QueryTriggerInteraction.Ignore);
                if (overlaps.Any(c => !registered.Contains(c) && !c.transform.IsChildOf(day.notes.player))) continue;
                var delta = aim - position;
                int blockers = Physics.RaycastAll(position, delta.normalized, delta.magnitude - .04f, ~(1 << 2), QueryTriggerInteraction.Ignore).Count(hit => !registered.Contains(hit.collider) && !hit.transform.IsChildOf(day.notes.player));
                float score = blockers * 1000 + Vector3.ProjectOnPlane(h.point - preferred, Vector3.up).magnitude + angle * .005f;
                if (score >= best) continue;
                best = score; chosen = new View { name = Names[region] + (annex ? "-Annex" : "-Original"), region = region, annex = annex, groundPath = PathOf(h.collider.transform), groundID = ID(h.collider), target = aim, nearPosition = position, widePosition = h.point + direction * 6 + Vector3.up * 4, eyeHeight = eye };
            }
        }
        Need(chosen != null && best < 1000, "No unobstructed physical-ground eye pose for " + Names[region] + " annex=" + annex);
        chosen.widePosition = ClearWidePosition(chosen.target, ground.Select(g => g.collider).ToHashSet());
        return chosen;
    }
    static Vector3 ClearWidePosition(Vector3 aim, HashSet<MeshCollider> registered)
    {
        // A camera can sit above a doorway yet look through a nearby roof. Check visible
        // building bounds as well as physics; decorative roof tiles need no collider.
        var nearby = InScene<MeshRenderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy &&
            Vector3.ProjectOnPlane(r.bounds.center - aim, Vector3.up).sqrMagnitude < 225 &&
            r.bounds.max.y > aim.y + .4f && r.bounds.size.y > .025f &&
            (r.GetComponent<MeshCollider>() == null || !registered.Contains(r.GetComponent<MeshCollider>())))
            .Select(r => r.bounds).ToArray();
        Vector3 best = aim + Vector3.up * 10 + Vector3.back * 5; int least = int.MaxValue;
        foreach (float height in new[] { 4f, 6f, 9f }) for (int angle = 0; angle < 16; angle++)
        {
            float a = angle * Mathf.PI / 8; var p = aim + new Vector3(Mathf.Cos(a) * 5, height, Mathf.Sin(a) * 5);
            var delta = aim - p; var ray = new Ray(p, delta.normalized);
            int blocked = nearby.Count(b => b.Contains(p) || b.IntersectRay(ray, out float distance) && distance < delta.magnitude - .18f);
            if (blocked < least) { least = blocked; best = p; }
            if (blocked == 0) return p;
        }
        return best;
    }
    static void ValidateViews(Views views)
    {
        Need(views != null && views.scene == ScenePath && views.views != null && views.views.Length == 12 && views.width == Width && views.height == Height, "Expected twelve frozen production poses");
        Need(views.views.Select(v => v.region + ":" + v.annex).Distinct().Count() == 12, "Duplicate or missing original/annex view");
        foreach (var view in views.views)
        {
            // Match the exact registered support used to create the pose. An overlapping timber connector belongs to the same annex but is a different surface.
            var exact = ground.Where(g => g.region == view.region && g.annex == view.annex && PathOf(g.collider.transform) == view.groundPath).ToArray();
            Need(exact.Length == 1 && Hit(view.target, exact, out var support) && Mathf.Abs(support.point.y + .025f - view.target.y) < .005f,
                "Frozen pose lacks its exact physical support: " + view.name + " | " + view.groundPath + " | target=" + V(view.target));
            Need(Hit(view.target, ground, out var top) && Mathf.Abs(top.point.y + .025f - view.target.y) < .005f, "Frozen soil/grass target is covered by another physical ground layer: " + view.name);
        }
    }
    static void Tick()
    {
        try
        {
            Need(EditorApplication.timeSinceStartup - started < 180, "Ground QA timeout");
            if (stage == 0)
            {
                if (EditorApplication.timeSinceStartup - started < .6) return;
                day = InScene<FirstDay>().Single();
                typeof(FirstDay).GetMethod("StartFinalGame", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(day, new object[] { false });
                Time.timeScale = 0; Index(); Morning(); runtimeNavigation = Navigation();
                Views views;
                if (before) { views = MakeViews(); File.WriteAllText(Report + "/Poses.json", JsonUtility.ToJson(views, true)); }
                else views = JsonUtility.FromJson<Views>(File.ReadAllText(Report + "/Poses.json"));
                ValidateViews(views); // Validate all twelve before rendering or freezing a baseline JSON.
                log.Add("Saved production scene; original materials/geometry; actual URP player camera; fixed clear 08:30, dry wetness=.12; simulation frozen during capture.");
                log.Add("Actual capsule height=" + views.capsuleHeight + "; eye above feet=" + views.derivedEyeHeight + "; near camera follows physical ground; wide eye=ground+4m.");
                foreach (var view in views.views)
                {
                    Morning(); Capture(view, false); Capture(view, true); log.Add("CAPTURE " + view.name + " near+wide | " + view.groundPath);
                }
                Need(Navigation() == runtimeNavigation, "Navigation asset/link changed while capturing");
                Need(ProfileMatches("Real", FirstDay.FinalSaveKey), "Real save changed during ground QA");
                Need(errors == 0, "Runtime errors=" + errors);
                stage = 1; End(true);
            }
        }
        catch (Exception ex) { log.Add(ex.ToString()); End(false); }
    }
    static void Capture(View view, bool wide)
    {
        var camera = day.atmosphere.playerView;
        Vector3 oldPosition = camera.transform.position; Quaternion oldRotation = camera.transform.rotation;
        float oldFov = camera.fieldOfView, oldNear = camera.nearClipPlane, oldAspect = camera.aspect;
        int oldMask = camera.cullingMask; var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(Width, Height, 24); Texture2D pixels = null;
        try
        {
            camera.transform.SetPositionAndRotation(wide ? view.widePosition : view.nearPosition, Quaternion.LookRotation(view.target - (wide ? view.widePosition : view.nearPosition)));
            camera.fieldOfView = wide ? view.wideFov : view.nearFov; camera.nearClipPlane = .012f; camera.aspect = Width / (float)Height;
            camera.cullingMask = oldMask & ~(1 << 2); camera.targetTexture = rt;
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = rt });
            RenderTexture.active = rt; pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); pixels.Apply();
            File.WriteAllBytes(Report + "/" + (before ? "Before-" : "After-") + view.name + (wide ? "-Wide" : "-Near") + ".png", pixels.EncodeToPNG());
        }
        finally
        {
            if (pixels != null) Object.DestroyImmediate(pixels);
            camera.targetTexture = oldTarget; RenderTexture.active = oldActive; RenderTexture.ReleaseTemporary(rt);
            camera.transform.SetPositionAndRotation(oldPosition, oldRotation); camera.fieldOfView = oldFov; camera.nearClipPlane = oldNear; camera.aspect = oldAspect; camera.cullingMask = oldMask;
        }
    }
    public static void CaptureFinalGroundViews(FirstDay source)
    {
        Need(EditorApplication.isPlaying && source != null, "Final ground views require the production Play scene");
        var previous = day;bool previousBefore=before;day=source;before=false;
        try{
            var views=JsonUtility.FromJson<Views>(File.ReadAllText(Report+"/Poses.json"));
            foreach(var view in views.views){Morning();Capture(view,false);Capture(view,true);}
            File.WriteAllText(Report+"/FinalVisualReview.txt","24 matched near/wide production camera views recaptured after the authored clay feature and final reference/cliff material corrections. Protected source structure/profile restoration is checked by ClayJourneyQA. Earlier Ground Before/After pass verified original physics, navigation, NPC/door/quest references before the authorized clay relocation. "+DateTime.Now.ToString("O"));
        }finally{day=previous;before=previousBefore;}
    }
    static void End(bool passed)
    {
        if (finished) return; finished = true;
        log.Add("Passed=" + passed + "; RuntimeErrors=" + errors + "; captures=" + (passed ? 24 : 0) + "; source collider/ground geometry/NavMesh/NPC assignments/door points/quest references checked. No traversal or FPS claim.");
        File.WriteAllLines(Report + "/" + (before ? "Before" : "After") + ".txt", log);
        EditorApplication.ExitPlaymode();
    }
}
