using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using IslandLife;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Explicit authoring only. The root agent controls when Install runs; loading this class does not alter the scene.
[InitializeOnLoad] public static class IslandClayRoutePass
{
    public const string Report = "SketchfabReports/ClayRoute", Art = "Assets/IslandLifeFinal/ClayRoute";
    public const string RootName = "Bến Đông • Hai lối đến vỉa sét";
    const string ScenePath = "Assets/Scenes/IslandLifeFinal.unity";
    static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
    static readonly string[] Models = { "ErodedBridge", "FlatStone-0", "FlatStone-1", "FlatStone-2", "AbandonedWatchHut" };
    static readonly string[] CreatedAssets = { Art + "/Materials/LocalTidalWater.mat", Art + "/Meshes/LocalTidalShoal.asset", Art + "/Materials/DryStonePBR.mat", Art + "/Materials/WetStonePBR.mat", Art + "/Materials/MossStonePBR.mat" };
    static readonly Dictionary<string,Material> stoneMaterials = new Dictionary<string,Material>();
    static readonly Vector2[] Coast = { new Vector2(78,-22.6f), new Vector2(78,-23.4f), new Vector2(81.6f,-27), new Vector2(84.8f,-27), new Vector2(85.6f,-26.2f) };
    static readonly Vector2[] Hill = { new Vector2(78,-22.6f), new Vector2(78.8f,-21.8f), new Vector2(79.2f,-21.8f), new Vector2(79.6f,-21.4f), new Vector2(80.4f,-21.4f), new Vector2(81.6f,-22.6f), new Vector2(82.4f,-22.6f), new Vector2(82.8f,-23), new Vector2(84,-23), new Vector2(84.8f,-22.2f), new Vector2(88.8f,-22.2f), new Vector2(88.8f,-23), new Vector2(89.6f,-23), new Vector2(89.6f,-23.8f), new Vector2(88.8f,-24.6f), new Vector2(88.8f,-25.4f), new Vector2(88,-26.2f), new Vector2(85.6f,-26.2f) };
    static IslandClayRoutePass() { EditorApplication.update += Poll; }
    static void Poll()
    {
        string request = Report + "/Route.request";
        if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        string action;
        try { action = File.ReadAllText(request).Trim(); if (action.Length == 0) return; File.Delete(request); }
        catch (IOException) { return; }
        Directory.CreateDirectory(Report);
        try
        {
            if (action == "Inspect") Inspect();
            else if (action == "Install") Install();
            else if (action == "Survey") IslandClayRouteSurvey.Inspect();
            else if (action == "Polish") Polish();
            else throw new InvalidOperationException("Expected Inspect, Install or Survey.");
            File.WriteAllText(Report + "/RouteResult.txt", action + " OK " + DateTime.Now.ToString("O"), Utf8);
        }
        catch (Exception error) { File.WriteAllText(Report + "/RouteFailure.txt", error.ToString(), Utf8); Debug.LogException(error); }
    }
    static FirstDay Guard(bool clean)
    {
        var scene = SceneManager.GetActiveScene();
        Need(scene.path == ScenePath && !EditorApplication.isPlayingOrWillChangePlaymode && (!clean || !scene.isDirty), "Need the main IslandLifeFinal scene in Edit Mode" + (clean ? ", saved before installation." : "."));
        var day = Object.FindAnyObjectByType<FirstDay>();
        Need(day != null && day.potteryTrade != null && day.potteryTrade.clayBank != null && day.notes != null, "Existing pottery and ferry references are required.");
        return day;
    }
    public static void Inspect()
    {
        var day = Guard(false); var rows = new List<string> { "Read-only clay route preflight " + DateTime.Now.ToString("O") };
        rows.Add("Clay point " + GlobalObjectId.GetGlobalObjectIdSlow(day.potteryTrade.clayBank) + " at=" + day.potteryTrade.clayBank.position);
        foreach (string name in Models)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/Models/" + name + ".fbx");
            rows.Add(name + " present=" + (model != null));
            if (model == null) continue;
            var origin = Marker(model.transform, "U_Origin"); var up = Marker(model.transform, "U_Up"); var bow = Marker(model.transform, "U_Bow");
            rows.Add("  markers=" + (origin != null && up != null && bow != null) + " renderers=" + model.GetComponentsInChildren<Renderer>(true).Length + (origin != null && up != null ? " unit=" + Vector3.Distance(origin.position, up.position) : ""));
        }
        var installed = Object.FindAnyObjectByType<IslandClayJourney>();
        rows.Add("Installed=" + (installed != null));
        if (installed != null)
        {
            rows.Add("Clusters=" + installed.transform.childCount + " coast=" + Length(installed.coastRoute) + " hill=" + Length(installed.hillRoute));
            rows.Add("Current tide=" + installed.WaterLevel + " bounds=" + installed.lowWater + ".." + installed.highWater + "; floorMin=" + installed.minimumBed);
            rows.Add("Note=" + (installed.notePoint != null) + " bridge=" + (installed.bridge != null) + " stones=" + installed.steppingStones.Length);
        }
        Directory.CreateDirectory(Report); File.WriteAllLines(Report + "/Preflight.txt", rows, Utf8);
    }
    public static void Install()
    {
        var day = Guard(true); var scene = SceneManager.GetActiveScene();
        Need(GameObject.Find(RootName) == null && Object.FindAnyObjectByType<IslandClayJourney>() == null, "Clay route is already installed; Inspect it instead of duplicating it.");
        foreach (string path in CreatedAssets) Need(!File.Exists(path) && AssetDatabase.LoadAssetAtPath<Object>(path) == null, "A prior generated clay asset already exists; review it before installing: " + path);
        foreach (string name in Models)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/Models/" + name + ".fbx");
            Need(source != null && Marker(source.transform, "U_Origin") != null && Marker(source.transform, "U_Up") != null && Marker(source.transform, "U_Bow") != null, "Model or normalization marker missing: " + name);
        }
        var trade = day.potteryTrade; var clay = trade.clayBank.parent;
        Need(clay != null && clay.name == "Đất sét", "Expected the original clay bank root, not a replacement interaction.");
        foreach (var resident in Object.FindObjectsByType<IssumResident>()) foreach (var reference in new[] { resident.home, resident.work, resident.social, resident.patrol })
            Need(reference == null || !reference.IsChildOf(clay), "An NPC references the clay subtree: " + resident.name);
        var floors = Object.FindObjectsByType<MeshCollider>().Where(c => c.enabled && c.sharedMesh != null && c.gameObject.scene == scene && IslandRegionContext.IsGroundSurface(c)).ToArray();
        Need(floors.Length > 0, "No registered physical ground.");
        var ocean = day.atmosphere.transform.Find("Animated ocean"); var oceanPosition = ocean != null ? ocean.position : Vector3.zero;
        var oceanScale = ocean != null ? ocean.localScale : Vector3.one;
        string clayId = GlobalObjectId.GetGlobalObjectIdSlow(trade.clayBank).ToString();
        string backup = BackupSceneAndHashes(); stoneMaterials.Clear();
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Bến Đông two clay routes");
        Undo.RegisterFullObjectHierarchyUndo(clay.gameObject, "Move original clay bank"); Undo.RecordObject(trade, "Bind clay journey");
        try
        {
            var root = new GameObject(RootName); Undo.RegisterCreatedObjectUndo(root, "Clay route clusters");
            var record = root.AddComponent<IslandClayJourney>(); record.day = day; record.pottery = trade; record.ground = floors;
            record.originalClayGlobalId = clayId; record.originalClayParent = PathOf(clay.parent); record.originalClayPosition = clay.position; record.originalClayRotation = clay.rotation;
            record.coastRoute = Coast.Select(p => Ground(record, p)).ToArray(); record.hillRoute = Hill.Select(p => Ground(record, p)).ToArray();
            record.fork = record.coastRoute[0]; record.rejoin = record.coastRoute[record.coastRoute.Length - 1];
            record.tidalCenterline = new[] { new Vector3(78.8f,0,-24.2f), new Vector3(81.6f,0,-27), new Vector3(83.6f,0,-27) };
            var crossing = Node(root.transform, "01 • Cọc nước, cầu cũ và đá bước");
            var watch = Node(root.transform, "02 • Chòi gác bỏ lại và ghi chép");
            var bank = Node(root.transform, "03 • Vỉa sét cũ chuyển đến Bến Đông");
            record.bridge = Model("ErodedBridge", crossing, new Vector3(79.6f,5.50f,-25), Quaternion.LookRotation(new Vector3(1,0,-1)));
            var locations = new[] { new Vector3(78.8f,5.45f,-24.2f), new Vector3(80.35f,5.50f,-25.75f), new Vector3(80.8f,5.51f,-26.2f), new Vector3(81.25f,5.52f,-26.65f), new Vector3(81.8f,5.52f,-27), new Vector3(82.3f,5.53f,-27), new Vector3(82.8f,5.53f,-27), new Vector3(83.3f,5.54f,-27), new Vector3(83.8f,5.55f,-27) };
            record.steppingStones = locations.Select((p,i) => Model("FlatStone-" + i % 3, crossing, p, Quaternion.Euler(0, i < 4 ? 135 + (i % 3 - 1) * 7 : 90 + (i % 3 - 1) * 9, 0))).ToArray();
            Water(record, crossing, ocean != null ? ocean.GetComponent<Renderer>() : null);
            var floats = new List<Transform>(); var posts = new List<Transform>();
            foreach (var p in new[] { new Vector2(80.8f,-25.9f), new Vector2(82,-27.2f) })
            {
                var at = Ground(record, p); var post = Node(crossing, "Cọc mực nước • hai vạch đọc tại chỗ"); post.position = new Vector3(p.x, 0, p.y); posts.Add(post);
                Shape(post, "Gỗ cọc bạc màu", new Vector3(0,(at.y+5.92f)*.5f,0), new Vector3(.035f,5.92f-at.y+.10f,.035f), Mat("WoodWeathered"), true);
                Shape(post, "Vạch nhạt • bãi bắt đầu khô", new Vector3(0,5.22f,0), new Vector3(.041f,.015f,.041f), Mat("Paper"), false);
                Shape(post, "Vạch sẫm • dùng cầu và đá", new Vector3(0,5.43f,0), new Vector3(.043f,.020f,.043f), Mat("Iron"), false);
                var level = Shape(post, "Phao gỗ theo đúng mặt nước", new Vector3(.037f,record.WaterLevel,0), new Vector3(.045f,.025f,.045f), Mat("WoodCut"), false); floats.Add(level);
            }
            record.levelFloats = floats.ToArray(); record.levelPosts = posts.ToArray();
            record.hut = Model("AbandonedWatchHut", watch, Ground(record, new Vector2(89.6f,-22.2f)), Quaternion.identity);
            record.notePoint = Marker(record.hut, "NoteAnchor"); Need(record.notePoint != null, "The watch hut requires a visible note and NoteAnchor.");
            Undo.SetTransformParent(clay, bank, "Keep original clay bank identity");
            var clayGround = Ground(record, new Vector2(85.6f,-26.2f)); record.GroundAt(clayGround, out var clayHit);
            clay.SetPositionAndRotation(clayGround, Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward, clayHit.normal), clayHit.normal));
            trade.clayBank.position = Ground(record, new Vector2(85.6f,-25.8f)) + Vector3.up * .005f;
            trade.clayJourney = record; record.UpdateWaterVisuals();
            Need(GlobalObjectId.GetGlobalObjectIdSlow(trade.clayBank).ToString() == clayId, "Original clay interaction identity changed.");
            Need(root.transform.childCount == 3, "Expected exactly three crafted clusters.");
            Need(ocean == null || ocean.position == oceanPosition && ocean.localScale == oceanScale, "Global ocean changed.");
            EditorUtility.SetDirty(trade); EditorSceneManager.MarkSceneDirty(scene); AssetDatabase.SaveAssets();
            Need(EditorSceneManager.SaveScene(scene), "Could not save the authored clay route scene.");
            Undo.CollapseUndoOperations(group);
            Directory.CreateDirectory(Report);
            File.WriteAllLines(Report + "/Install.txt", new[] { "Installed " + DateTime.Now.ToString("O"), "Preinstall scene + meta and current source hashes=" + backup, "Same clay point=" + clayId, "Old clay root=" + record.originalClayPosition + " parent=" + record.originalClayParent, "Fork=" + record.fork + " rejoin=" + record.rejoin + " clay=" + trade.clayBank.position, "Coast=" + Length(record.coastRoute) + "m hill=" + Length(record.hillRoute) + "m; physical walking QA still required", "Three clusters; bridge=1; stones=" + locations.Length + "; posts=2; hut=1; visible note=1", "Global ocean, lighting, native NavMesh assets, houses, other workpoints and quest reward values unchanged." }, Utf8);
        }
        catch (Exception original)
        {
            var cleanup = new List<string> { "INSTALL FAILED; restoring the explicit preinstall scene copy", original.ToString() };
            try { Undo.RevertAllDownToGroup(group); } catch (Exception error) { cleanup.Add("Undo cleanup: " + error); }
            foreach (string path in CreatedAssets)
                try { if (AssetDatabase.LoadAssetAtPath<Object>(path) != null || File.Exists(path)) { bool deleted = AssetDatabase.DeleteAsset(path); if (!deleted || File.Exists(path)) throw new IOException("Owned generated asset was not deleted: " + path); cleanup.Add("Deleted owned generated asset " + path); } }
                catch (Exception error) { cleanup.Add("Asset cleanup failed " + path + ": " + error); }
            try
            {
                File.Copy(backup + "/IslandLifeFinal.unity", ScenePath, true);
                if (File.Exists(backup + "/IslandLifeFinal.unity.meta")) File.Copy(backup + "/IslandLifeFinal.unity.meta", ScenePath + ".meta", true);
                AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                cleanup.Add("Restored saved scene + meta and reopened the original scene.");
            }
            catch (Exception error) { cleanup.Add("SCENE RESTORE FAILED; recover manually from " + backup + ": " + error); }
            File.WriteAllLines(Report + "/Rollback.txt", cleanup, Utf8); throw;
        }
    }
    static Transform Model(string name, Transform parent, Vector3 position, Quaternion rotation)
    {
        var wrapper = Node(parent, name);
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/Models/" + name + ".fbx");
        var model = Object.Instantiate(source, wrapper).transform; model.name = "Original Blender geometry";
        var origin = Marker(model, "U_Origin"); var up = Marker(model, "U_Up"); var bow = Marker(model, "U_Bow");
        Vector3 vertical = up.position - origin.position, forward = bow.position - origin.position;
        float unit = vertical.magnitude; Need(unit > .00001f && Vector3.Cross(vertical, forward).magnitude > .00001f, "Degenerate unit markers: " + name);
        model.localRotation = Quaternion.Inverse(Quaternion.LookRotation(forward, vertical)) * model.localRotation;
        model.localScale /= unit; model.localPosition -= origin.position;
        Need(origin.position.sqrMagnitude < .000001f && Vector3.Distance(up.position - origin.position, Vector3.up) < .001f && Vector3.Dot((bow.position - origin.position).normalized, Vector3.forward) > .999f, "Normalization did not preserve unit marker axes: " + name);
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            var materials = renderer.sharedMaterials; for (int i = 0; i < materials.Length; i++) materials[i] = Mat(materials[i] != null ? materials[i].name : renderer.name);
            renderer.sharedMaterials = materials; renderer.shadowCastingMode = ShadowCastingMode.On; renderer.receiveShadows = true;
            var filter = renderer.GetComponent<MeshFilter>();
            string detail = renderer.name.ToLowerInvariant();
            if (filter != null && filter.sharedMesh != null && renderer.bounds.size.magnitude >= .055f && !new[] { "paper", "ink", "clip", "nail", "peg", "grain" }.Any(detail.Contains))
            { var collider = renderer.gameObject.AddComponent<MeshCollider>(); collider.sharedMesh = filter.sharedMesh; }
        }
        wrapper.SetPositionAndRotation(position, rotation); return wrapper;
    }
    static Material Mat(string semantic)
    {
        string t = semantic.ToLowerInvariant(); string path;
        if (t.Contains("paper") || t.Contains("note")) path = "Assets/IslandLifeFinal/JapaneseIsland/Materials/JI_Linen.mat";
        else if (t.Contains("roof")) path = "Assets/IslandLifeFinal/JapaneseIsland/Materials/JI_Roof_Slate_1.mat";
        else if (t.Contains("iron")) path = "Assets/IslandLifeFinal/JapaneseIsland/Materials/JI_Metal.mat";
        else if (t.Contains("moss") || t.Contains("stone")) return StoneMaterial(t.Contains("moss") ? "Moss" : t.Contains("wet") ? "Wet" : "Dry");
        else if (t.Contains("cut")) path = "Assets/IslandLifeFinal/JapaneseIsland/Materials/JI_Wood_Cedar.mat";
        else path = "Assets/Art/Materials/M_Wood_Weathered.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path); Need(material != null && material.shader != null && material.shader.isSupported, "Required reused material missing: " + path); return material;
    }
    public static void Polish()
    {
        Guard(true);Need(Object.FindAnyObjectByType<IslandClayJourney>()!=null,"Install the three authored clusters first");
        string backup=Report+"/Backups/StoneMaterials-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");Directory.CreateDirectory(backup);
        var diffuse=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_CliffRock_Albedo.png");var normal=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/IslandLifeFinal/GroundReadability/Textures/CoastalRockNormal.png");Need(diffuse!=null&&normal!=null,"Existing project rock PBR maps missing");
        foreach(string kind in new[]{"Dry","Wet","Moss"}){string path=Art+"/Materials/"+kind+"StonePBR.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);Need(m!=null,"Missing owned stone material "+kind);File.Copy(path,backup+"/"+kind+"StonePBR.mat");File.Copy(path+".meta",backup+"/"+kind+"StonePBR.mat.meta");m.SetTexture("_BaseMap",diffuse);m.SetTexture("_BumpMap",normal);m.SetFloat("_BumpScale",.55f);m.EnableKeyword("_NORMALMAP");m.SetColor("_BaseColor",kind=="Wet"?new Color(.50f,.55f,.52f,1):kind=="Moss"?new Color(.42f,.53f,.30f,1):new Color(.88f,.91f,.86f,1));m.SetFloat("_Smoothness",kind=="Wet"?.38f:kind=="Moss"?.18f:.13f);EditorUtility.SetDirty(m);}
        AssetDatabase.SaveAssets();File.WriteAllText(Report+"/StoneMaterialPolish.txt","Original Blender UVs + reused project rock albedo/OpenGL normal; dry, wet lower sides and moss differ in tint/roughness. Only three newly owned material copies changed. Backup="+backup);
    }
    static Material StoneMaterial(string kind)
    {
        if (stoneMaterials.TryGetValue(kind, out var found) && found != null) return found;
        var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Rock_Stylized.mat"); Need(source != null, "Existing rock PBR material is required.");
        var material = new Material(source) { name = "Clay route • " + kind + " stone PBR" };
        if (material.HasProperty("_BaseColor"))
        {
            Color color = source.GetColor("_BaseColor");
            material.SetColor("_BaseColor", kind == "Wet" ? new Color(color.r*.57f,color.g*.61f,color.b*.63f,color.a) : kind == "Moss" ? Color.Lerp(color,new Color(.20f,.27f,.13f,color.a),.62f) : color);
        }
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", kind == "Wet" ? .61f : kind == "Moss" ? .19f : .14f);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0);
        Ensure(Art + "/Materials"); AssetDatabase.CreateAsset(material, Art + "/Materials/" + kind + "StonePBR.mat"); stoneMaterials[kind] = material; return material;
    }
    static string BackupSceneAndHashes()
    {
        string folder = Report + "/Backups/PreInstall-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"); Directory.CreateDirectory(folder);
        File.Copy(ScenePath, folder + "/IslandLifeFinal.unity"); if (File.Exists(ScenePath + ".meta")) File.Copy(ScenePath + ".meta", folder + "/IslandLifeFinal.unity.meta");
        var paths = new List<string> { ScenePath, ScenePath + ".meta", "Assets/Scripts/Environment/IssumPotteryTrade.cs", "Assets/Scripts/Environment/FirstDay.IslandMissions.cs", "Assets/Scripts/Environment/FirstDay.FinalRoute.cs", "Assets/Scripts/Environment/CoastalSeafaring.cs", "Assets/Scripts/UI/IslandMissionTrail.cs", "Assets/Scripts/Environment/IslandClayJourney.cs", "Assets/Editor/IslandClayRoutePass.cs", "Assets/Editor/IslandClayRouteSurvey.cs" };
        paths.AddRange(Models.Select(m => Art + "/Models/" + m + ".fbx"));
        var rows = new List<string> { "Preinstall physical scene + .meta backup made before any scene or generated-asset mutation.", "Source hashes are the current authored code, not pre-edit source backups. Exact predecessor rollback is explicitly reconstructed at SketchfabReports/ClayRoute/ReverseExistingSources.patch.", "Created assets to delete on failed installation: " + string.Join(";",CreatedAssets) };
        using (var hash = SHA256.Create()) foreach (string path in paths) if (File.Exists(path)) rows.Add(path + " SHA256=" + BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant());
        File.WriteAllLines(folder + "/CurrentSourceAndSceneHashes.txt", rows, Utf8); File.WriteAllText(Report + "/LatestPreInstallBackup.txt", folder, Utf8); return folder;
    }
    static void Water(IslandClayJourney record, Transform parent, Renderer ocean)
    {
        Need(ocean != null && ocean.sharedMaterial != null, "The existing ocean material is required for a matching local water patch.");
        var material = new Material(ocean.sharedMaterial) { name = "Bến Đông • mặt nước cục bộ đúng mực cọc" };
        if (material.HasProperty("_WaveHeight")) material.SetFloat("_WaveHeight", 0);
        if (material.HasProperty("_WaveNormalScale")) material.SetFloat("_WaveNormalScale", .18f);
        Ensure(Art + "/Materials"); AssetDatabase.CreateAsset(material, Art + "/Materials/LocalTidalWater.mat");
        var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var indices = new List<int>(); const float step = .12f;
        for (float x = 78.2f; x < 84.3f; x += step) for (float z = -27.7f; z < -23.6f; z += step)
        {
            var cell = new[] { new Vector3(x,0,z), new Vector3(x+step,0,z), new Vector3(x+step,0,z+step), new Vector3(x,0,z+step) };
            bool Valid(Vector3 p) => record.InTidalCorridor(p) && record.GroundAt(p, out var hit) && hit.point.y >= record.minimumBed && hit.point.y <= record.highWater + .10f;
            if (!cell.All(Valid)) continue;
            int n = vertices.Count; vertices.AddRange(cell); uv.AddRange(cell.Select(p => new Vector2(p.x*.4f,p.z*.4f))); indices.AddRange(new[] {n,n+2,n+1,n,n+3,n+2});
        }
        Need(indices.Count > 0, "No physically verified tidal shoal cells.");
        var mesh = new Mesh { name = "Local tidal shoal • bounded original ground" }; mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(indices, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); mesh.RecalculateTangents();
        Ensure(Art + "/Meshes"); AssetDatabase.CreateAsset(mesh, Art + "/Meshes/LocalTidalShoal.asset");
        record.waterSurface = Node(parent, "Mặt nước thủy triều cục bộ • không nâng đại dương"); record.waterSurface.gameObject.layer = 4;
        record.waterSurface.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var renderer = record.waterSurface.gameObject.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = true;
    }
    static Transform Shape(Transform parent, string name, Vector3 local, Vector3 size, Material material, bool collision)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(parent, false); go.transform.localPosition = local; go.transform.localScale = size; go.GetComponent<Renderer>().sharedMaterial = material;
        if (!collision) Object.DestroyImmediate(go.GetComponent<Collider>()); return go.transform;
    }
    static Vector3 Ground(IslandClayJourney record, Vector2 xz) { Need(record.GroundAt(new Vector3(xz.x,0,xz.y), out var hit), "Missing registered ground at " + xz); return hit.point; }
    static Transform Marker(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name || t.name == "marker" + name);
    static Transform Node(Transform parent, string name) { var t = new GameObject(name).transform; t.SetParent(parent, false); return t; }
    static string PathOf(Transform t) => t == null ? "<root>" : t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    static float Length(Vector3[] route) { float length = 0; for (int i = 1; i < route.Length; i++) length += Vector3.Distance(route[i-1], route[i]); return length; }
    static void Ensure(string path) { if (AssetDatabase.IsValidFolder(path)) return; string parent = path.Substring(0,path.LastIndexOf('/')); Ensure(parent); AssetDatabase.CreateFolder(parent,path.Substring(path.LastIndexOf('/')+1)); }
    static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
