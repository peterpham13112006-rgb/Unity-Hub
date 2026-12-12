using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using IslandLife;
using Object = UnityEngine.Object;

// Only replaces the audited decorative OBJ placeholder. Gameplay and physics objects retain their IDs.
[InitializeOnLoad]
public static class IslandWorldPropRefinement
{
    public const string Report = "SketchfabReports/WorldPropRefinement";
    public const string Art = "Assets/IslandLifeFinal/WorldPropRefinement";
    const string ScenePath = "Assets/Scenes/IslandLifeFinal.unity";
    const string Materials = "Assets/IslandLifeFinal/JapaneseIsland/Materials/";
    static readonly string[] Known = { "ClayPot", "CampLogSeat", "WoodenCrate", "WoodenBarrel", "CraftingWorkbench", "FishDryingRack_Full" };
    static readonly string[] RegionNames = { "Issum", "Đảo Rừng", "Đảo Mỏ", "Đảo Đồng Cỏ", "Đảo Bí Ẩn", "Bến Đông" };

    static IslandWorldPropRefinement() { EditorApplication.update += Poll; }
    static void Poll()
    {
        string p = Report + "/Action.request";
        if (!File.Exists(p) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        string action = File.ReadAllText(p).Trim(); File.Delete(p);
        try
        {
            Directory.CreateDirectory(Report);
            if (action == "Inspect") Inspect();
            else if (action == "Repair") Repair();
            else throw new InvalidOperationException(action);
            File.WriteAllText(Report + "/Result.txt", action + " OK " + DateTime.Now);
        }
        catch (Exception e) { File.WriteAllText(Report + "/Failure.txt", e.ToString()); Debug.LogException(e); }
    }
    static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    static bool Original(MeshFilter f) => AssetDatabase.GetAssetPath(f.sharedMesh).Replace('\\', '/').StartsWith("Assets/Art/Props/", StringComparison.Ordinal);
    static string Kind(MeshFilter f)
    {
        if (f.sharedMesh == null) return null;
        var path = AssetDatabase.GetAssetPath(f.sharedMesh).Replace('\\', '/');
        string name = Path.GetFileNameWithoutExtension(path);
        if (path.StartsWith("Assets/Art/Props/", StringComparison.Ordinal)) return Known.FirstOrDefault(k => name == k);
        if (path.StartsWith(Art + "/Meshes/", StringComparison.Ordinal)) return Known.FirstOrDefault(k => name.StartsWith(k + "_", StringComparison.Ordinal));
        return null;
    }
    static MeshFilter[] Sources() => Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None)
        .Where(f => f.gameObject.scene.path == ScenePath && f.GetComponent<MeshRenderer>() != null && Kind(f) != null).ToArray();
    static bool Textured(Material m) => m != null && ((m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) || (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null));

    static void Inspect()
    {
        Directory.CreateDirectory(Report);
        var all = Sources();
        var rows = new List<string> { "READ ONLY audit; no scene mutation.",
            "Original ClayPot.obj is two cuboids (16 positions/24 triangles), not a hollow vessel.",
            "Crates, barrels, workbench beams and racks are purposeful geometry; do not broadly replace primitive meshes.",
            "Inactive kiln states and held NPC cargo are included without enabling them." };
        foreach (var g in all.GroupBy(Kind)) rows.Add("TYPE " + g.Key + " instances=" + g.Count() + " activeVisible=" + g.Count(f => f.GetComponent<Renderer>().enabled && f.gameObject.activeInHierarchy));
        for (int region = 0; region < 6; region++)
        {
            var local = all.Where(f => IslandRegionContext.RegionFor(f.GetComponent<Renderer>().bounds.center) == region).ToArray();
            rows.Add("REGION " + region + " " + RegionNames[region] + ": " + string.Join(", ", local.GroupBy(Kind).Select(g => g.Key + "=" + g.Count())));
        }
        foreach (var f in all)
        {
            var r = f.GetComponent<MeshRenderer>();
            rows.Add("PROP island=" + IslandRegionContext.RegionFor(r.bounds.center) + " type=" + Kind(f) + " active=" + (r.enabled && f.gameObject.activeInHierarchy) + " path=" + PathOf(f.transform) + " world=" + r.bounds + " local=" + f.sharedMesh.bounds + " up=" + f.transform.up + " mesh=" + AssetDatabase.GetAssetPath(f.sharedMesh) + " mats=" + string.Join(";", r.sharedMaterials.Select(m => m == null ? "NULL" : m.name + "/" + m.shader.name + " texture=" + Textured(m))));
        }
        File.WriteAllLines(Report + (all.Any(f => !Original(f)) ? "/AuditAfter.txt" : "/Audit.txt"), rows);
    }

    // Compare every non-rendering scene component, including transforms, collider meshes, NPCs,
    // door components, quest references, navigation data and active flags. No object is replaced.
    static Dictionary<string, string> Guard()
    {
        var result = new Dictionary<string, string>();
        foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                result.Add("gameObject:" + t.gameObject.GetEntityId(), EditorJsonUtility.ToJson(t.gameObject));
            foreach (var c in root.GetComponentsInChildren<Component>(true))
                if (c != null && !(c is Renderer) && !(c is MeshFilter)) result.Add(c.GetEntityId().ToString(), EditorJsonUtility.ToJson(c));
        }
        return result;
    }
    static void AssertGuard(Dictionary<string, string> before)
    {
        var after = Guard();
        if (before.Count != after.Count) throw new InvalidOperationException("Non-rendering component count changed.");
        foreach (var row in before)
            if (!after.TryGetValue(row.Key, out string json) || row.Value != json) throw new InvalidOperationException("Gameplay/physics/transform changed: " + row.Key);
    }
    static void SaveOverride(Object target)
    {
        EditorUtility.SetDirty(target);
        if (PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
    }
    static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/'); Folder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
    static T Need<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing existing asset: " + path);

    static Texture2D ClayNormal(List<string> created)
    {
        // The original project map is imported as sRGB/default. Correct a private copy only,
        // so the pottery receives a proper tangent normal without changing terrain rendering.
        const string path = Art + "/Textures/ClayFine_Normal.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path); if (existing != null) return existing;
        Folder(Art + "/Textures");
        if (!AssetDatabase.CopyAsset("Assets/Art/Textures/Terrain/Terrain_WarmSand_Normal.png", path)) throw new IOException("Unable to reuse clay fine-grain normal.");
        created.Add(path);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new Exception("Normal texture importer missing.");
        importer.textureType = TextureImporterType.NormalMap; importer.sRGBTexture = false;
        importer.SaveAndReimport(); return Need<Texture2D>(path);
    }

    static Material Clay(bool raw, bool inside, List<string> created)
    {
        string name = "Clay_" + (raw ? "Unfired" : "Terracotta") + (inside ? "_Inside" : "_Outside");
        string path = Art + "/Materials/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path); if (existing != null) return existing;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null || !shader.isSupported) throw new InvalidOperationException("URP Lit not available.");
        var material = new Material(shader) { name = name, enableInstancing = true };
        var albedo = Need<Texture2D>("Assets/Art/Textures/Terrain/Terrain_WarmSand_Albedo.png");
        var normal = ClayNormal(created);
        material.SetTexture("_BaseMap", albedo); material.SetTexture("_BumpMap", normal);
        material.SetTextureScale("_BaseMap", new Vector2(3, 2)); material.SetTextureScale("_BumpMap", new Vector2(3, 2));
        var color = raw ? new Color(.63f, .61f, .53f) : new Color(.86f, .49f, .30f);
        if (inside) color *= .72f; color.a = 1;
        material.SetColor("_BaseColor", color); material.SetFloat("_BumpScale", raw ? .18f : .12f);
        material.SetFloat("_Smoothness", raw ? .07f : .21f); material.SetFloat("_Metallic", 0);
        material.EnableKeyword("_NORMALMAP");
        AssetDatabase.CreateAsset(material, path); created.Add(path); return material;
    }

    // The continuous profile passes over foot, belly and rolled lip into a genuinely hollow cavity.
    // No triangle caps the mouth. UVs follow the throwing direction.
    static Mesh HollowPot(Mesh source, List<string> created)
    {
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long id);
        string path = Art + "/Meshes/ClayPot_Hollow_" + guid + "_" + id + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (existing != null) return existing;
        var profile = new[] { new Vector2(0,.018f), new Vector2(.22f,.018f), new Vector2(.23f,0), new Vector2(.32f,0),
            new Vector2(.34f,.025f), new Vector2(.32f,.06f), new Vector2(.39f,.10f), new Vector2(.46f,.18f),
            new Vector2(.50f,.30f), new Vector2(.49f,.48f), new Vector2(.44f,.61f), new Vector2(.37f,.71f),
            new Vector2(.26f,.78f), new Vector2(.25f,.86f), new Vector2(.28f,.91f), new Vector2(.31f,.94f),
            new Vector2(.31f,.975f), new Vector2(.295f,1), new Vector2(.25f,1), new Vector2(.235f,.98f),
            new Vector2(.235f,.955f), new Vector2(.25f,.94f), new Vector2(.22f,.90f), new Vector2(.215f,.86f),
            new Vector2(.225f,.80f), new Vector2(.335f,.71f), new Vector2(.405f,.61f), new Vector2(.455f,.47f),
            new Vector2(.465f,.30f), new Vector2(.43f,.20f), new Vector2(.365f,.12f), new Vector2(.29f,.085f), new Vector2(0,.085f) };
        const int segments = 48; int stride = segments + 1;
        var vertices = new List<Vector3>(); var uv = new List<Vector2>();
        var outer = new List<int>(); var inner = new List<int>();
        float length = 0;
        for (int row = 0; row < profile.Length; row++)
        {
            if (row > 0) length += Vector2.Distance(profile[row - 1], profile[row]);
            for (int side = 0; side <= segments; side++)
            {
                float angle = side * Mathf.PI * 2 / segments;
                float radius = profile[row].x * (1 + .0025f * Mathf.Sin(angle * 3 + row * .20f));
                vertices.Add(new Vector3(Mathf.Cos(angle) * radius, profile[row].y, Mathf.Sin(angle) * radius));
                uv.Add(new Vector2((float)side / segments, length));
            }
        }
        for (int row = 0; row < profile.Length - 1; row++)
        for (int side = 0; side < segments; side++)
        {
            int a = row * stride + side, b = a + stride;
            var triangles = row >= 18 ? inner : outer;
            if (profile[row].x > .00001f) { triangles.Add(a); triangles.Add(b); triangles.Add(a + 1); }
            if (profile[row + 1].x > .00001f) { triangles.Add(a + 1); triangles.Add(b); triangles.Add(b + 1); }
        }
        var mesh = new Mesh { name = "ClayPot • hollow wheel-thrown terracotta" };
        mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.subMeshCount = 2;
        mesh.SetTriangles(outer, 0); mesh.SetTriangles(inner, 1); mesh.RecalculateBounds();
        Bounds canonical = mesh.bounds, wanted = source.bounds;
        var fitted = mesh.vertices;
        for (int i = 0; i < fitted.Length; i++)
        {
            var v = fitted[i] - canonical.min;
            fitted[i] = wanted.min + Vector3.Scale(v, new Vector3(wanted.size.x / canonical.size.x, wanted.size.y / canonical.size.y, wanted.size.z / canonical.size.z));
        }
        mesh.vertices = fitted; mesh.RecalculateNormals();
        var normals = mesh.normals;
        for (int row = 0; row < profile.Length; row++)
        {
            int first = row * stride, last = first + segments; var n = (normals[first] + normals[last]).normalized;
            normals[first] = normals[last] = n;
        }
        mesh.normals = normals; mesh.RecalculateTangents(); mesh.RecalculateBounds();
        if ((mesh.bounds.min - wanted.min).sqrMagnitude > 1e-9f || (mesh.bounds.max - wanted.max).sqrMagnitude > 1e-9f) throw new Exception("Pot local fitting changed envelope.");
        AssetDatabase.CreateAsset(mesh, path); created.Add(path); return mesh;
    }

    static Mesh CrateUV(Mesh source, List<string> created)
    {
        if (source.uv.Length == source.vertexCount && source.uv.Any(v => v.sqrMagnitude > .0001f)) return source;
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long id);
        string path = Art + "/Meshes/WoodenCrate_UV_" + guid + "_" + id + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (existing != null) return existing;
        var mesh = Object.Instantiate(source); mesh.name = source.name + " • existing slats with planar wood UV";
        var vertices = mesh.vertices; var normals = mesh.normals;
        if (normals.Length != vertices.Length) { mesh.RecalculateNormals(); normals = mesh.normals; }
        var uv = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            var n = normals[i]; var v = vertices[i];
            if (Mathf.Abs(n.y) >= Mathf.Max(Mathf.Abs(n.x), Mathf.Abs(n.z))) uv[i] = new Vector2(v.x, v.z);
            else if (Mathf.Abs(n.x) > Mathf.Abs(n.z)) uv[i] = new Vector2(v.z, v.y);
            else uv[i] = new Vector2(v.x, v.y);
        }
        mesh.uv = uv; mesh.RecalculateTangents();
        AssetDatabase.CreateAsset(mesh, path); created.Add(path); return mesh;
    }

    static void Repair()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Need clean main scene in Edit Mode.");
        if (!File.Exists(Report + "/Audit.txt")) throw new InvalidOperationException("Read-only live audit required before repair.");
        var all = Sources(); var pots = all.Where(f => Original(f) && Kind(f) == "ClayPot" && f.GetComponent<Renderer>().enabled).ToArray();
        if (pots.Length == 0) { Inspect(); File.WriteAllText(Report + "/Repair.txt", "Already repaired; no original ClayPot renderers remain."); return; }
        if (pots.Length != 23 || pots.Any(f => Vector3.Distance(f.sharedMesh.bounds.size, new Vector3(.36f, .54f, .36f)) > .005f)) throw new InvalidOperationException("Live pot selection differs from reviewed source bounds/count.");
        var trade = Object.FindAnyObjectByType<IssumPotteryTrade>();
        if (trade == null || trade.harbor == null) throw new InvalidOperationException("Pottery trade and original harbor target required.");
        string backup = "Backups/WorldPropRefinement-" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        Directory.CreateDirectory(backup); File.Copy(scene.path, backup + "/IslandLifeFinal.unity");
        var created = new List<string>(); var rows = new List<string> { "Backup=" + Path.GetFullPath(backup),
            "Scope: source-matched ClayPot placeholder, plus missing wood textures on existing held WoodenCrate; no broad cube replacement.",
            "Materials reuse local WarmSand albedo/normal and JapaneseIsland PBR wood. No downloads, paid tools or original asset edits." };
        try
        {
            Photo(trade.harbor.parent, "KhoGom-before");
            var guard = Guard(); Folder(Art + "/Meshes"); Folder(Art + "/Materials");
            int[] potRegions = new int[6], crateRegions = new int[6]; int crateCount = 0;
            foreach (var f in pots)
            {
                var renderer = f.GetComponent<MeshRenderer>(); var bounds = renderer.bounds;
                int region = IslandRegionContext.RegionFor(bounds.center); string context = PathOf(f.transform);
                bool raw = context.Contains("Hũ chưa nung");
                f.sharedMesh = HollowPot(f.sharedMesh, created);
                renderer.sharedMaterials = new[] { Clay(raw, false, created), Clay(raw, true, created) };
                if (renderer.sharedMaterials.Length != f.sharedMesh.subMeshCount) throw new Exception("Pot submesh/material mismatch.");
                if (Vector3.Distance(renderer.bounds.center, bounds.center) > .0002f || Vector3.Distance(renderer.bounds.size, bounds.size) > .0003f) throw new Exception("Pot world envelope changed: " + context);
                SaveOverride(f); SaveOverride(renderer); potRegions[region]++;
                rows.Add("POT region=" + region + " raw=" + raw + " active=" + f.gameObject.activeInHierarchy + " meshVertices=" + f.sharedMesh.vertexCount + " " + context);
            }
            foreach (var f in all.Where(f => Original(f) && Kind(f) == "WoodenCrate" && f.GetComponent<Renderer>().enabled))
            {
                var renderer = f.GetComponent<MeshRenderer>(); var mats = renderer.sharedMaterials; bool changed = false;
                for (int slot = 0; slot < mats.Length; slot++)
                {
                    var mat = mats[slot]; if (mat == null || Textured(mat)) continue;
                    string name = mat.name;
                    if (name != "WoodLight" && name != "WoodDark") continue;
                    mats[slot] = Need<Material>(Materials + (name == "WoodLight" ? "JI_Wood_Cedar" : "JI_Wood_Dark") + ".mat");
                    if (!Textured(mats[slot])) throw new Exception("Existing PBR wood texture missing.");
                    changed = true;
                }
                if (!changed) continue;
                f.sharedMesh = CrateUV(f.sharedMesh, created); renderer.sharedMaterials = mats;
                SaveOverride(f); SaveOverride(renderer); int region = IslandRegionContext.RegionFor(renderer.bounds.center);
                crateRegions[region]++; crateCount++; rows.Add("CRATE texture/UV only region=" + region + " " + PathOf(f.transform));
            }
            Photo(trade.harbor.parent, "KhoGom-after"); AssertGuard(guard);
            for (int region = 0; region < 6; region++) rows.Add("REGION " + RegionNames[region] + ": pots=" + potRegions[region] + ", untextured cargo renderer slots=" + crateRegions[region] + "; other audited purposeful geometry retained.");
            rows.Add("TOTAL pots=" + pots.Length + " crateRenderers=" + crateCount + " sharedNewAssets=" + created.Count);
            rows.Add("PASS all original non-rendering components/IDs/serialized data unchanged; transform hierarchy, interaction targets, collider meshes, doors, NPC/jobs, NavMesh and active flags identical.");
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Unable to save refined scene.");
            File.WriteAllLines(Report + "/Repair.txt", rows); Inspect();
        }
        catch
        {
            EditorSceneManager.OpenScene(scene.path);
            foreach (var path in created.AsEnumerable().Reverse()) AssetDatabase.DeleteAsset(path);
            throw;
        }
    }

    static void Photo(Transform station, string name)
    {
        var target = station.position + Vector3.up * .57f;
        var eye = target + station.forward * 1.45f + station.right * .38f + Vector3.up * .32f;
        var node = new GameObject("QA transient pottery camera") { hideFlags = HideFlags.HideAndDontSave };
        var camera = node.AddComponent<Camera>(); camera.nearClipPlane = .01f; camera.farClipPlane = 100;
        camera.fieldOfView = 46; camera.allowHDR = false;
        camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
        var rt = RenderTexture.GetTemporary(1280, 800, 24); var prior = RenderTexture.active;
        try
        {
            camera.targetTexture = rt; RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = rt });
            RenderTexture.active = rt; var pixels = new Texture2D(1280, 800, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); pixels.Apply();
            File.WriteAllBytes(Report + "/" + name + ".png", pixels.EncodeToPNG()); Object.DestroyImmediate(pixels);
        }
        finally { RenderTexture.active = prior; camera.targetTexture = null; RenderTexture.ReleaseTemporary(rt); Object.DestroyImmediate(node); }
    }
}
