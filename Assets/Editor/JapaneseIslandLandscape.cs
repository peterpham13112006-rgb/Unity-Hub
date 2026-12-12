using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using FloatingIslandDefense;
using Object = UnityEngine.Object;

// Explicitly invoked by the island integration pass. No polling or automatic scene mutation.
public static class JapaneseIslandLandscape
{
    const string RootName = "Vườn Nhật • cây và đèn bám địa hình";
    const string TreeFolder = "Assets/Art/Vegetation/Trees/";
    const string MaterialFolder = "Assets/Art/Materials/";
    static readonly Vector2 Center = new Vector2(91, -10);

    public static Transform Build(Transform parent, IslandSlumVillage village,
        Transform[] houses, IssumDoor[] doors, string outputFolder)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Landscape must be built outside Play Mode.");
        if (parent == null || village == null || houses == null || doors == null)
            throw new ArgumentException("Need island parent, village, houses and doors.");
        if (parent.Find(RootName) != null)
            throw new InvalidOperationException("Japanese landscape already exists under this parent.");

        var coast = Object.FindObjectsByType<MeshCollider>()
            .FirstOrDefault(c => c.name.StartsWith("Coast_5") && c.bounds.Contains(new Vector3(91, c.bounds.center.y, -10)));
        if (coast == null) throw new InvalidOperationException("Missing Bến Đông Coast_5 collider.");
        var root = new GameObject(RootName).transform;
        root.SetParent(parent, false);
        Directory.CreateDirectory(outputFolder + "/LandscapeMeshes");
        AssetDatabase.Refresh();

        var houseBounds = houses.Where(h => h != null).Select(BoundsOf).ToArray();
        var occupied = new List<Bounds>();
        var bins = new Dictionary<Material, List<CombineInstance>>();
        var rng = new System.Random(4122619);
        int trees = 0, bamboo = 0, shrubs = 0, grass = 0, flowers = 0, stones = 0, lanterns = 0, fences = 0;
        Material bark = LoadMaterial(MaterialFolder + "M_Tree_Bark.mat");
        Material leaves = LoadMaterial(MaterialFolder + "M_Tree_Leaves.mat");
        Material cherry = LoadMaterial("Assets/IslandLifeFinal/MarketNorth/Generated/Pass-20261120_170553_825/Lá hồng.mat");
        Material bush = LoadMaterial(MaterialFolder + "M_Bush_Foliage.mat");
        Material gravel = LoadMaterial("Assets/IslandLifeFinal/NaturalLandscape/Materials/Gravel.mat");
        var grassPalette = new[] { "Olive", "Sunlit", "Deep" }.Select(n => LoadMaterial(
            "Assets/IslandLifeFinal/ReferenceGround/Materials/Grass-" + n + ".mat")).ToArray();
        Material petals = LoadMaterial("Assets/IslandLifeFinal/ReferenceGround/Materials/Flowers-Ivory.mat");

        bool Ground(Vector2 p, out Vector3 q)
        {
            q = default;
            if (Vector2.Distance(p, Center) > 19.1f) return false;
            if (!coast.Raycast(new Ray(new Vector3(p.x, 40, p.y), Vector3.down), out var hit, 45)
                || hit.normal.y < .82f || hit.point.y < 5.6f) return false;
            q = hit.point;
            return true;
        }
        bool Walkway(Vector3 p, float radius)
        {
            // Main street and the complete landing remain clear, including vegetation crowns.
            if (p.x > 75.1f - radius && p.x < 104.6f + radius && Mathf.Abs(p.z + 10) < 1.02f + radius) return true;
            foreach (var door in doors.Where(d => d != null))
            {
                var threshold = door.threshold;
                var outward = Vector3.ProjectOnPlane(door.outward, Vector3.up).normalized;
                if (outward.sqrMagnitude < .5f) outward = door.transform.forward;
                var approach = threshold + outward * 1.5f;
                var street = new Vector3(approach.x, approach.y, -10);
                if (SegmentDistance(p, threshold, approach) < .75f + radius || SegmentDistance(p, approach, street) < .75f + radius) return true;
            }
            if (village.landing != null && Vector2.Distance(XZ(p), XZ(village.landing.position)) < 1.3f + radius) return true;
            if (village.stations != null && village.stations.Any(t => t != null && Vector2.Distance(XZ(p), XZ(t.position)) < .45f + radius)) return true;
            return false;
        }
        bool Free(Vector3 p, float radius, bool checkPlants = true)
        {
            if (Walkway(p, radius)) return false;
            foreach (var bounds in houseBounds)
                if (DistanceXZ(p, bounds) < .50f + radius) return false;
            if (checkPlants && occupied.Any(b => DistanceXZ(p, b) < radius + .12f)) return false;
            return true;
        }
        GameObject Fit(string assetPath, string label, Vector3 p, float height, float yaw, Material single = null, Material foliage = null)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (source == null) throw new InvalidOperationException("Missing reused landscape asset: " + assetPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source, root);
            go.name = label;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var b = BoundsOf(go.transform);
            if (b.size.y <= .0001f) { Object.DestroyImmediate(go); throw new InvalidOperationException("Empty plant mesh: " + assetPath); }
            go.transform.localScale *= height / b.size.y;
            b = BoundsOf(go.transform);
            go.transform.position += p - new Vector3(b.center.x, b.min.y, b.center.z);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (single != null)
                {
                    var materials = r.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        string originalName = (r.name + " " + (materials[i] != null ? materials[i].name : "")).ToLowerInvariant();
                        bool trunk = originalName.Contains("bark") || originalName.Contains("trunk") || originalName.Contains("stem");
                        materials[i] = foliage == null ? single : materials.Length > 1
                            ? (i == 0 ? single : foliage) : trunk ? single : foliage;
                    }
                    r.sharedMaterials = materials;
                }
                r.receiveShadows = true;
                r.gameObject.isStatic = true;
            }
            return go;
        }
        bool Plant(string asset, string label, Vector2 at, float height, float yaw, Material first = null, Material second = null)
        {
            if (!Ground(at, out var p) || !Free(p, .4f)) return false;
            var go = Fit(asset, label, p, height, yaw, first, second);
            var b = BoundsOf(go.transform);
            float radius = Mathf.Max(b.extents.x, b.extents.z);
            if (!Free(p, radius)) { Object.DestroyImmediate(go); return false; }
            occupied.Add(b);
            return true;
        }
        void Detail(string asset, string label, Vector3 p, float height, Material material)
        {
            var go = Fit(asset, label, p + Vector3.up * .007f, height, (float)rng.NextDouble() * 360, material);
            var filters = go.GetComponentsInChildren<MeshFilter>();
            if (filters.All(f => f.sharedMesh != null && f.sharedMesh.isReadable))
            {
                foreach (var f in filters)
                {
                    var r = f.GetComponent<MeshRenderer>();
                    if (r == null) continue;
                    var materials = r.sharedMaterials;
                    for (int i = 0; i < f.sharedMesh.subMeshCount && i < materials.Length; i++)
                    {
                        var mat = materials[i];
                        if (mat == null) continue;
                        if (!bins.TryGetValue(mat, out var list)) bins[mat] = list = new List<CombineInstance>();
                        list.Add(new CombineInstance { mesh = f.sharedMesh, subMeshIndex = i,
                            transform = root.worldToLocalMatrix * f.transform.localToWorldMatrix });
                    }
                }
                Object.DestroyImmediate(go);
            }
        }

        // A varied outer grove frames the island, leaving the bridge axis unobstructed.
        var treePlots = new[] {
            new Vector2(78,-20), new Vector2(81,-24), new Vector2(89,-26), new Vector2(99,-23),
            new Vector2(106,-19), new Vector2(108,-11), new Vector2(105,0), new Vector2(99,5),
            new Vector2(88,6), new Vector2(80,0), new Vector2(77,-5), new Vector2(84,-19),
            new Vector2(92,-20), new Vector2(100,-1), new Vector2(84,-1), new Vector2(92,0)
        };
        for (int i = 0; i < treePlots.Length; i++)
        {
            bool pink = i % 4 == 0;
            bool pine = i % 4 == 2;
            string asset = pine ? "Assets/IslandLifeFinal/PineRefresh/Prefabs/Spruce-" + i % 3 + ".prefab"
                : TreeFolder + "NormalTree_" + (i % 5 + 1) + ".fbx";
            if (Plant(asset, pink ? "Anh đào • vườn Bến Đông" : pine ? "Thông Nhật • ven vườn" : "Cây bóng mát • Bến Đông",
                treePlots[i], 2.0f + .22f * (i % 5), i * 137.51f,
                pine ? null : bark, pink ? cherry : pine ? null : leaves)) trees++;
        }

        string bambooAsset = FindModel("BambooClump");
        if (bambooAsset != null)
            foreach (var at in new[] { new Vector2(79,-18), new Vector2(103,-21), new Vector2(106,-3), new Vector2(87,3) })
                if (Plant(bambooAsset, "Khóm trúc • vườn Nhật", at, 1.65f, rng.Next(360))) bamboo++;

        // Low shrubs and sparse flowers transition between the street edge and each garden.
        for (int attempt = 0; attempt < 1300 && (shrubs < 32 || grass < 150 || flowers < 54 || stones < 65); attempt++)
        {
            var at = new Vector2(77 + (float)rng.NextDouble() * 30, -26 + (float)rng.NextDouble() * 32);
            if (!Ground(at, out var p) || !Free(p, .07f, false)) continue;
            float streetDistance = Mathf.Abs(p.z + 10);
            if (shrubs < 32 && streetDistance > 2.15f && Free(p, .32f) && rng.NextDouble() < .18)
            {
                var go = Fit("Assets/Art/Vegetation/Bushes/Bush_Small.fbx", "Bụi vườn thấp", p,
                    .17f + .08f * (float)rng.NextDouble(), rng.Next(360), bush);
                occupied.Add(BoundsOf(go.transform)); shrubs++;
            }
            else if (flowers < 54 && streetDistance > 1.5f && rng.NextDouble() < .26)
            { Detail("Assets/Art/Vegetation/Plants/Flower_3_Clump.fbx", "Hoa ven vườn", p, .075f, petals); flowers++; }
            else if (stones < 65 && streetDistance < 2.25f)
            { Detail("Assets/IslandLifeFinal/ReferenceGround/Models/WaystoneCluster.fbx", "Sỏi mép ngõ", p, .023f + .015f * (float)rng.NextDouble(), gravel); stones++; }
            else if (grass < 150 && streetDistance > 1.45f)
            { Detail("Assets/IslandLifeFinal/ReferenceGround/Models/EastMeadowGrass.fbx", "Cỏ tự nhiên ven ngõ", p, .09f + .06f * (float)rng.NextDouble(), grassPalette[rng.Next(3)]); grass++; }
        }

        string lanternAsset = FindModel("StoneLantern");
        if (lanternAsset != null)
        {
            foreach (float x in new[] { 79.6f, 86.7f, 94.1f, 102.7f })
                foreach (float z in new[] { -11.75f, -8.25f })
                    if (Ground(new Vector2(x, z), out var p) && Free(p, .16f))
                    {
                        var go = Fit(lanternAsset, "Đèn đá Nhật • mép đường", p, .52f, x * 31);
                        occupied.Add(BoundsOf(go.transform)); lanterns++;
                    }
        }

        var fenceAsset = "Assets/Resources/Art/Buildings/Modular_Fence_Wood.prefab";
        foreach (var h in houses.Where(h => h != null))
        {
            var door = doors.FirstOrDefault(d => d != null && d.transform.IsChildOf(h));
            var direction = door != null ? Vector3.ProjectOnPlane(door.outward, Vector3.up).normalized : -h.forward;
            if (direction.sqrMagnitude < .5f) continue;
            var right = Vector3.Cross(Vector3.up, direction).normalized;
            var b = BoundsOf(h);
            float depth = Mathf.Abs(direction.x) * b.extents.x + Mathf.Abs(direction.z) * b.extents.z;
            var rear = b.center - direction * (depth + .57f);
            foreach (float side in new[] { -.54f, 0f, .54f })
            {
                var at = rear + right * side;
                if (!Ground(XZ(at), out var p) || !Free(p, .09f, false)) continue;
                // Source asset is 2.3 wide by 1.05 high; normalizing height produces a .55m rail segment.
                Fit(fenceAsset, "Hàng rào thấp • sau vườn", p, .25f,
                    Quaternion.LookRotation(direction).eulerAngles.y);
                fences++;
            }
        }

        int meshCount = 0;
        foreach (var bin in bins)
        {
            var mesh = new Mesh { name = "Japanese garden details " + meshCount, indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(bin.Value.ToArray(), true, true);
            mesh.RecalculateBounds();
            string path = AssetDatabase.GenerateUniqueAssetPath(outputFolder + "/LandscapeMeshes/Details-" + meshCount + ".asset");
            AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject("Chi tiết vườn gộp • " + bin.Key.name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = bin.Key;
            renderer.receiveShadows = true; renderer.shadowCastingMode = ShadowCastingMode.Off;
            go.isStatic = true; meshCount++;
        }
        File.WriteAllText(outputFolder + "/JapaneseLandscape.txt",
            $"Trees={trees}; Bamboo={bamboo}; Shrubs={shrubs}; Grass={grass}; Flowers={flowers}; Gravel={stones}; StoneLanterns={lanterns}; FenceSegments={fences}; DetailBatches={meshCount}\n" +
            "Main street and landing reserved; all house bounds +0.5m reserved; door approaches 1.5m wide reserved.\n" +
            "Cosmetic colliders=0; no terrain, bridge, resident, occupation, quest or NavMesh mutation. Existing source models/materials reused.\n" +
            "Bamboo=" + (bambooAsset ?? "not imported") + "; StoneLantern=" + (lanternAsset ?? "not imported"));
        AssetDatabase.SaveAssets();
        return root;
    }

    static Vector2 XZ(Vector3 p) => new Vector2(p.x, p.z);
    static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector2 delta = XZ(b) - XZ(a);
        if (delta.sqrMagnitude < .00001f) return Vector2.Distance(XZ(p), XZ(a));
        return Vector2.Distance(XZ(p), XZ(a) + delta * Mathf.Clamp01(Vector2.Dot(XZ(p) - XZ(a), delta) / delta.sqrMagnitude));
    }
    static float DistanceXZ(Vector3 p, Bounds b)
    {
        float x = Mathf.Max(b.min.x - p.x, 0, p.x - b.max.x);
        float z = Mathf.Max(b.min.z - p.z, 0, p.z - b.max.z);
        return Mathf.Sqrt(x * x + z * z);
    }
    static Bounds BoundsOf(Transform root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
        if (renderers.Length == 0) return new Bounds(root.position, Vector3.zero);
        var bounds = renderers[0].bounds;
        foreach (var r in renderers.Skip(1)) bounds.Encapsulate(r.bounds);
        return bounds;
    }
    static Material LoadMaterial(string path)
    {
        var result = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (result == null) throw new InvalidOperationException("Missing reused material: " + path);
        return result;
    }
    static string FindModel(string stem)
    {
        string converted="Assets/IslandLifeFinal/JapaneseIsland/Prefabs/"+stem+".prefab";
        if(AssetDatabase.LoadAssetAtPath<GameObject>(converted)!=null)return converted;
        return AssetDatabase.FindAssets(stem + " t:Model", new[] { "Assets/IslandLifeFinal" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .FirstOrDefault(p => string.Equals(Path.GetFileNameWithoutExtension(p), stem, StringComparison.OrdinalIgnoreCase));
    }
}
