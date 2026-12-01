using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FloatingIslandDefense.Residents;
using IslandLife;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    public sealed class IslandLifeKingdomTools : EditorWindow
    {
        public const string ScenePath = "Assets/Scenes/IslandLifeFinal.unity";
        public const string RootName = "Issum Kingdom";
        public const string ReportFolder = "SketchfabReports/Kingdom";
        private const string Art = "Assets/Art/Vegetation/";
        private const string Materials = "Assets/Experiments/FloatingIslandDefense/CoastalDiscovery_20261115_164933_361/";
        private const string TintFolder = "Assets/IslandLifeFinal/MarketNorth/Generated/Pass-20261120_170553_825/";
        private static readonly string[] FirstNames = { "Asta", "Bryn", "Disa", "Einar", "Freya", "Gunnar", "Hilda", "Ivar", "Kari", "Leif", "Runa", "Soren", "Tora", "Ylva" };
        private int seed = 241121;
        private float density = 1f;
        private float maximumTreeSlope = 34f;
        private float treeSpacing = 2.25f;

        // Mỗi xóm có sân riêng. Nhà bám theo sân, góc đường và các bậc đất thực tế.
        private static readonly District[] Districts =
        {
            new("Vườn Bờ Tây", -29,-14, 9,5,7), new("Xóm Thợ Gốm", -17,-18, 9,5,7),
            new("Sân Nam Thành", -3,-22, 9,5,8), new("Ruộng Cối Xay", 13,-25, 10,6,8),
            new("Xóm Chân Thành", 28,-24, 10,6,8), new("Xóm Vườn Đông", 42,-24, 10,5,7),
            new("Xóm Đồi Đông", 49,-5, 9,5,7), new("Vườn Sau Thành", 40,9, 10,6,8),
            new("Xóm Hoa Ven Thành", 24,19, 10,6,8), new("Sân Bắc Thành", 11,20, 9,6,8),
            new("Rừng Ven Bờ Bắc", -1,25, 9,5,7), new("Vườn Sau Chợ", -17,31, 8,4,5),
            new("Nhà Rừng", -75,52, 10,4,4), new("Xóm Đảo Mỏ", 77,59, 9,4,4)
        };

        private sealed class District
        {
            public readonly string name;
            public readonly Vector2 center;
            public readonly float radius;
            public readonly int houses, people;
            public District(string name, float x, float z, float radius, int houses, int people)
            {
                this.name = name;
                center = new Vector2(x,z);
                this.radius = radius;
                this.houses = houses;
                this.people = people;
            }
        }

        private sealed class Area
        {
            public Transform root;
            public Vector3 hub;
            public readonly List<Vector3> porches = new();
            public readonly List<Vector3> routes = new();
            public readonly List<Bounds> houses = new();
            public readonly List<IssumResident> residents = new();
            public int trees;
        }

        private sealed class Model
        {
            public GameObject prefab;
            public Bounds bounds;
        }

        [MenuItem("Tools/Island Life/Kingdom/0 - View kingdom")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath);
            }
            Selection.activeGameObject = GameObject.Find(RootName);
            ShowOverview();
        }

        private static void ShowOverview()
        {
            if (SceneView.lastActiveSceneView == null) return;
            SceneView.lastActiveSceneView.LookAt(new Vector3(9, 6, -2), Quaternion.Euler(52, 148, 0), 112, true);
            SceneView.RepaintAll();
        }

        [MenuItem("Tools/Island Life/Kingdom/1 - Planting settings")]
        private static void Settings() => GetWindow<IslandLifeKingdomTools>("Kingdom");

        private void OnGUI()
        {
            seed = EditorGUILayout.IntField("Seed", seed);
            density = EditorGUILayout.Slider("Mật độ cây", density, .35f, 1.5f);
            treeSpacing = EditorGUILayout.Slider("Khoảng cách tối thiểu", treeSpacing, 1.8f, 4f);
            maximumTreeSlope = EditorGUILayout.Slider("Độ dốc tối đa", maximumTreeSlope, 15f, 42f);
            EditorGUILayout.HelpBox("Xem khung khu trồng trước. Dựng từ Scene gốc hoặc bản sao lưu để giữ bố trí đã chỉnh tay.", MessageType.Info);
            if (GUILayout.Button("Xem ranh giới"))
            {
                ShowOverview();
                SceneView.duringSceneGui -= DrawAreas;
                SceneView.duringSceneGui += DrawAreas;
                SceneView.RepaintAll();
            }
            if (GUILayout.Button("Ẩn ranh giới")) OnDisable();
            if (GUILayout.Button("Dựng trong IslandLifeFinal")) Build(seed, density, treeSpacing, maximumTreeSlope);
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= DrawAreas;
            SceneView.RepaintAll();
        }

        private static void DrawAreas(SceneView view)
        {
            Handles.color = new Color(.94f, .74f, .27f);
            foreach (var d in Districts)
            {
                var point = World(d.center, 7);
                Handles.DrawWireDisc(point, Vector3.up, d.radius);
                Handles.Label(point, d.name);
            }
            Handles.color = new Color(.5f, .85f, .95f);
            var notes = Object.FindAnyObjectByType<CoastalFieldNotes>();
            if (notes != null)
                foreach (var landing in notes.landingPoints)
                    if (landing != null) Handles.DrawWireDisc(landing.position, Vector3.up, 4);
            Handles.DrawLine(new Vector3(-23,6.3f,1), new Vector3(21,16,2.6f));
        }

        public static void BuildDefault() => Build(241121, 1f, 2.25f, 34f);

        internal static void RegisterCoastalAgents(IssumResidentSimulation simulation)
        {
            var firstDay = Object.FindObjectsByType<FirstDay>().Single();
            // Ngày 1 kích hoạt agent sau khi dữ liệu NavMesh của đảo được nạp.
            firstDay.coastalAgents = firstDay.coastalAgents.Concat(simulation.residents.Select(r => r.agent))
                .Where(agent => agent != null).Distinct().ToArray();
        }

        internal static void AddDistantCanopies(Transform kingdom, string folder)
        {
            var woodland = kingdom.Find("Tán cây và vườn");
            var timber = Load<Material>(Materials + "Timber.mat");
            var palette = new[] {
                DistantMaterial("Green", new Color(.24f,.48f,.13f)),
                DistantMaterial("LightGreen", new Color(.34f,.55f,.16f)),
                DistantMaterial("Pink", new Color(.73f,.38f,.48f)),
                DistantMaterial("Gold", new Color(.75f,.60f,.20f))
            };
            var shapes = Enumerable.Range(0,5).Select(i =>
            {
                string path = folder + $"/Crown-{i+1}.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh != null) return mesh;
                mesh = CrownMesh(i);
                AssetDatabase.CreateAsset(mesh,path);
                return mesh;
            }).ToArray();

            // Lá tạo bằng alpha của mẫu gốc mất hình khi xem xa. Giữ tán kín bằng mesh nhẹ dùng chung.
            foreach (var lod in woodland.GetComponentsInChildren<LODGroup>())
            {
                var tree = lod.transform;
                if (!tree.name.StartsWith("NormalTree_",StringComparison.Ordinal) || tree.Find("Tán xa") != null) continue;
                var local = lod.GetLODs()[0].renderers;
                Bounds b = local[0].bounds;
                foreach (var renderer in local) b.Encapsulate(renderer.bounds);
                var crown = Node(tree,"Tán xa",new Vector3(b.center.x,b.min.y,b.center.z));
                crown.rotation = Quaternion.identity;
                crown.localScale = Vector3.Scale(b.size,new Vector3(.96f,1f,.96f))/tree.lossyScale.x;
                crown.gameObject.AddComponent<MeshFilter>().sharedMesh = shapes[tree.name.Last()-'1'];
                var distant = crown.gameObject.AddComponent<MeshRenderer>();
                var materials = local.SelectMany(r=>r.sharedMaterials).ToArray();
                int color = materials.Any(m=>m.name=="Lá hồng") ? 2 :
                    materials.Any(m=>m.name=="Lá vàng") ? 3 : Mathf.Abs(Mathf.RoundToInt(b.center.x*23+b.center.z*393))%2;
                distant.sharedMaterials = new[] { palette[color], timber };
                distant.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lod.SetLODs(new[] { new LOD(.095f,local),new LOD(.0022f,new Renderer[]{distant}) });
                lod.RecalculateBounds();
            }

            Material DistantMaterial(string name, Color color)
            {
                string path = folder + "/Crown-" + name + ".mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (existing != null) return existing;
                var material = new Material(Load<Material>(Materials + "Moss.mat")) { name = "Tán xa " + name };
                material.SetColor("_BaseColor",color);
                material.enableInstancing = true;
                AssetDatabase.CreateAsset(material,path);
                return material;
            }
        }

        private static Mesh CrownMesh(int type)
        {
            float t = (1 + Mathf.Sqrt(5))*.5f;
            var directions = new[] {
                new Vector3(-1,t,0), new Vector3(1,t,0), new Vector3(-1,-t,0), new Vector3(1,-t,0),
                new Vector3(0,-1,t),new Vector3(0,1,t),new Vector3(0,-1,-t),new Vector3(0,1,-t),
                new Vector3(t,0,-1),new Vector3(t,0,1),new Vector3(-t,0,-1),new Vector3(-t,0,1)
            }.Select(d=>d.normalized).ToArray();
            int[] faces = {0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1};
            var verts = new List<Vector3>();
            var leaves = new List<int>();
            var trunk = new List<int>();
            var rng = new System.Random(125+type);
            Ball(new Vector3(0,.68f,0),new Vector3(.40f,.32f,.40f));
            for (int i=0;i<5;i++)
            {
                float angle = i*1.256637f+type*.7f;
                float height = .59f+.18f*(float)rng.NextDouble();
                Ball(new Vector3(Mathf.Cos(angle)*.24f,height,Mathf.Sin(angle)*.24f),
                    new Vector3(.22f,.19f+(type%3)*.023f,.22f));
            }
            for(int i=0;i<6;i++)
            {
                Vector3 Radial(int j) => new Vector3(Mathf.Cos(j*Mathf.PI/3),0,Mathf.Sin(j*Mathf.PI/3));
                var a = Radial(i);
                var b = Radial(i+1);
                int first=verts.Count;
                verts.Add(a*.049f);verts.Add(b*.049f);
                verts.Add(a*.028f+Vector3.up*.69f);verts.Add(b*.028f+Vector3.up*.69f);
                trunk.AddRange(new[]{first,first+2,first+1,first+1,first+2,first+3});
            }
            var mesh=new Mesh{name="Tán cây nhìn xa "+type};
            mesh.SetVertices(verts);
            mesh.subMeshCount=2;
            mesh.SetTriangles(leaves,0);
            mesh.SetTriangles(trunk,1);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            return mesh;

            void Ball(Vector3 center,Vector3 half)
            {
                var dimensions=directions.Select(d=>center+Vector3.Scale(d,half)*Mathf.Lerp(.85f,1.14f,(float)rng.NextDouble())).ToArray();
                foreach(var v in faces) { leaves.Add(verts.Count); verts.Add(dimensions[v]); }
            }
        }

        private static void Build(int seed, float density, float spacing, float maximumSlope)
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Dừng Play và lưu các chỉnh sửa trước khi dựng.");
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
            if (GameObject.Find(RootName) != null)
                throw new InvalidOperationException("Scene đã có Issum Kingdom. Dùng bản sao lưu để dựng lại.");

            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            string backup = "Backups/Kingdom-" + stamp;
            Directory.CreateDirectory(backup);
            File.Copy(ScenePath, backup + "/IslandLifeFinal.unity");
            File.Copy(ScenePath + ".meta", backup + "/IslandLifeFinal.unity.meta");
            string folder = "Assets/IslandLifeFinal/Kingdom/Pass-" + stamp;
            SketchfabIslandFiles.EnsureAssetFolder(folder);

            try
            {
                var builder = new Builder(seed, density, spacing, maximumSlope, folder);
                var report = builder.Generate();
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Không lưu được IslandLifeFinal.");
                Directory.CreateDirectory(ReportFolder);
                File.WriteAllLines(ReportFolder + "/Layout.txt", new[] { "Assets: " + folder, "Backup: " + backup }.Concat(report));
            }
            catch
            {
                // Hủy phần đang dựng và nạp lại trạng thái trước lượt này.
                EditorSceneManager.OpenScene(ScenePath);
                AssetDatabase.DeleteAsset(folder);
                throw;
            }
        }

        private sealed class Builder
        {
            private readonly System.Random random;
            private readonly int seed;
            private readonly float density, spacing, maxSlope;
            private readonly string folder;
            private readonly MeshCollider[] coast, ground;
            private readonly HashSet<Collider> groundSet;
            private readonly IssumResidentSimulation sim;
            private readonly IssumResident[] originalResidents;
            private readonly NavMeshQueryFilter nav;
            private readonly Transform[] protectedPoints;
            private readonly Transform root;
            private readonly List<Vector2> trees = new();
            private readonly List<Vector2> oldTrees = new();
            private readonly List<Area> areas = new();
            private readonly List<string> report = new();
            private readonly List<Vector3> residentSpawns = new();
            private readonly Collider[] overlaps = new Collider[64];
            private readonly Material stone, timber, pink, gold, moss, teal, flower;
            private Model[] models;

            public Builder(int seed, float density, float spacing, float maxSlope, string folder)
            {
                this.seed = seed;
                this.density = density;
                this.spacing = spacing;
                this.maxSlope = maxSlope;
                this.folder = folder;
                random = new System.Random(seed);
                sim = Object.FindObjectsByType<IssumResidentSimulation>().Single();
                originalResidents = sim.residents.ToArray();
                coast = CoastalLand.Names.Select(n => GameObject.Find(n).GetComponent<MeshCollider>()).ToArray();
                ground = sim.ground.Concat(coast).Where(c => c != null).Distinct().ToArray();
                groundSet = new HashSet<Collider>(ground);
                nav = new NavMeshQueryFilter { agentTypeID = originalResidents[0].agent.agentTypeID, areaMask = NavMesh.AllAreas };
                var notes = Object.FindAnyObjectByType<CoastalFieldNotes>();
                protectedPoints = notes.landingPoints.Concat(notes.sites.Select(s => s.transform))
                    .Concat(new[] { notes.surveyBoard, sim.player }).Where(t => t != null).Distinct().ToArray();
                root = new GameObject(RootName).transform;
                stone = Load<Material>(Materials + "Limestone.mat");
                timber = Load<Material>(Materials + "Timber.mat");
                pink = Load<Material>(TintFolder + "Lá hồng.mat");
                gold = Load<Material>(TintFolder + "Lá vàng.mat");
                moss = Load<Material>(Materials + "Moss.mat");
                teal = Load<Material>(Materials + "Teal.mat");
                flower = Load<Material>(Materials + "Marigold.mat");
                residentSpawns.AddRange(originalResidents.Select(r => r.transform.position));
                foreach (var item in Object.FindObjectsByType<Renderer>())
                {
                    string n = item.name.ToLowerInvariant();
                    if (n.Contains("tree") || n.Contains("palm") || n.Contains("cây ") || n.Contains("woodland"))
                        oldTrees.Add(XZ(item.bounds.center));
                }
            }

            public IEnumerable<string> Generate()
            {
                report.Add($"Seed {seed}; density {density}; tree spacing {spacing}; max tree slope {maxSlope}");
                var exteriors = Object.FindObjectsByType<Transform>()
                    .Where(t => t.name == "Mô hình nhà" && t.GetComponent<MeshFilter>() != null)
                    .OrderBy(t => t.parent.parent.name, StringComparer.Ordinal).ThenBy(t => t.parent.name, StringComparer.Ordinal).ToArray();
                models = exteriors.GroupBy(t => t.GetComponent<MeshFilter>().sharedMesh.name, StringComparer.Ordinal)
                    .Select((group,index) => SaveModel(group.First(), index)).ToArray();
                if (models.Length < 4) throw new InvalidDataException("Thiếu mẫu vỏ nhà trong Scene.");
                foreach (var visual in exteriors) Straighten(visual);
                Physics.SyncTransforms();

                for (int i = 0; i < Districts.Length; i++) AddDistrict(Districts[i], i);
                GrowCanopy();
                AddDistantCanopies(root,folder);
                sim.ground = ground;
                sim.residents = originalResidents.Concat(areas.SelectMany(a => a.residents)).ToArray();
                if (sim.residents.Length != 100) throw new InvalidDataException("Không đủ điểm sinh hoạt cho 100 cư dân.");
                RegisterCoastalAgents(sim);
                for (int i = 0; i < areas.Count; i++)
                {
                    var a = areas[i];
                    report.Add($"{a.root.name}: houses={a.houses.Count}; NPC={a.residents.Count}; paths={a.routes.Count}; trees nearby={a.trees}; center={a.hub:F2}");
                }
                report.Add($"TOTAL houses={areas.Sum(a => a.houses.Count)}; trees={trees.Count}; residents={sim.residents.Length}");
                return report;
            }

            private Model SaveModel(Transform source, int index)
            {
                var door = source.parent.GetComponentInChildren<IssumDoor>(true);
                var sourceFilter = source.GetComponent<MeshFilter>();
                var worldToFront = Quaternion.Inverse(Quaternion.LookRotation(Flat(door.outward).normalized));
                var upright = Quaternion.FromToRotation(source.up, Vector3.up);
                var meshBounds = sourceFilter.sharedMesh.bounds;
                var bounds = new Bounds(Vector3.zero, Vector3.zero);
                var orient = worldToFront * upright * source.rotation;
                Vector3 scale = source.lossyScale;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    var corner = new Vector3(meshBounds.extents.x*x, meshBounds.extents.y*y, meshBounds.extents.z*z);
                    var p = orient * Vector3.Scale(corner, scale);
                    if (x == -1 && y == -1 && z == -1) bounds = new Bounds(p, Vector3.zero);
                    else bounds.Encapsulate(p);
                }
                var prefabRoot = new GameObject("Nhà Issum " + (index + 1));
                try
                {
                    var model = Node(prefabRoot.transform, "Vỏ nhà và cửa", -bounds.center + Vector3.up * bounds.extents.y - orient*Vector3.Scale(meshBounds.center, scale));
                    model.rotation = orient;
                    model.localScale = scale;
                    model.gameObject.AddComponent<MeshFilter>().sharedMesh = sourceFilter.sharedMesh;
                    model.gameObject.AddComponent<MeshRenderer>().sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
                    // Vỏ nhà mới là ngoại thất. Collider bao diện tích móng và để mái nhô ra.
                    var body = prefabRoot.AddComponent<BoxCollider>();
                    body.center = Vector3.up * bounds.size.y * .43f;
                    body.size = new Vector3(bounds.size.x*.76f, bounds.size.y*.86f, bounds.size.z*.76f);
                    bounds.center = Vector3.up * bounds.extents.y;
                    return new Model { bounds = bounds, prefab = PrefabUtility.SaveAsPrefabAsset(prefabRoot, folder + $"/Exterior-{index+1:D2}.prefab") };
                }
                finally { Object.DestroyImmediate(prefabRoot); }
            }

            private void Straighten(Transform visual)
            {
                float tilt = Vector3.Angle(visual.up, Vector3.up);
                if (tilt < .7f) return;
                var home = visual.parent;
                var door = home.GetComponentInChildren<IssumDoor>(true);
                var fixedShell = home.GetComponentsInChildren<Transform>()
                    .Single(t => t.name.StartsWith("Fixed original geometry ", StringComparison.Ordinal));
                Vector3 pivot = door.threshold;
                var delta = Quaternion.FromToRotation(visual.up, Vector3.up);
                foreach (var piece in new[] { visual, fixedShell, door.transform })
                {
                    piece.SetPositionAndRotation(pivot + delta * (piece.position - pivot), delta * piece.rotation);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(piece);
                }
                // Giữ lối lên hiên, ngưỡng cửa, điểm trở ra và căn phòng trong nhà.
                report.Add($"Upright {home.parent.name}/{home.name} at {home.position:F2}: {tilt:F2} -> {Vector3.Angle(visual.up, Vector3.up):F2} degrees");
            }

            private void AddDistrict(District d, int index)
            {
                if (!TryHub(d, out var center)) throw new InvalidDataException("Không có sân đi bộ ở " + d.name);
                var a = new Area { hub = center, root = Node(root, d.name, Vector3.zero) };
                areas.Add(a);
                var houses = Node(a.root, "Nhà quanh sân", Vector3.zero);
                for (int i = 0; i < 170 && a.houses.Count < d.houses; i++)
                {
                    float angle = (i * 137.508f + index * 19 + Range(-16,16)) * Mathf.Deg2Rad;
                    float radius = Range(3.2f, d.radius);
                    Vector2 point = XZ(center) + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle))*radius;
                    if (Protected(point, true) || Vector2.Distance(point,d.center) > d.radius + 2.4f) continue;
                    var model = models[(i+index*3)%models.Length];
                    float scale = Range(.83f,1.19f);
                    var look = Quaternion.LookRotation(World(XZ(center)-point, 0)) * Quaternion.Euler(0, Range(-22f,22f), 0);
                    var footExtents = new Vector2(Mathf.Min(2.2f,model.bounds.extents.x * scale), Mathf.Min(2.2f,model.bounds.extents.z * scale));
                    if (!HousePad(point, look, footExtents, out float low, out float high, out var footprint)) continue;
                    var approach = point + XZ(look*Vector3.forward)*(footExtents.y + .55f);
                    if (!Land(approach, out var access) || Mathf.Abs(access.point.y-high) > .42f) continue;
                    if (!Clear(access.point, new Vector3(.23f,.25f,.23f), Quaternion.identity)) continue;
                    if (!Nav(access.point,.4f,out var porch) || !Connected(porch, center, out _)) continue;
                    var home = (GameObject)PrefabUtility.InstantiatePrefab(model.prefab, houses);
                    home.name = "Nhà " + d.name + " " + (a.houses.Count+1);
                    home.transform.SetPositionAndRotation(World(point,high+.035f), look);
                    home.transform.localScale = Vector3.one * scale;
                    var body = home.GetComponent<BoxCollider>();
                    var obstacle = home.AddComponent<NavMeshObstacle>();
                    obstacle.shape = NavMeshObstacleShape.Box;
                    obstacle.center = body.center;
                    obstacle.size = body.size;
                    obstacle.carving = true;
                    var plinth = Box(houses, "Móng đá", World(point,(high + low - .09f)*.5f),
                        new Vector3(footExtents.x*1.74f, high-low+.16f, footExtents.y*1.74f), stone, true);
                    plinth.rotation = look;
                    var threshold = home.transform.position + look * (Vector3.forward * footExtents.y * .82f);
                    var step = Box(houses, "Bậc cửa", (threshold+access.point)*.5f + Vector3.down*.025f,
                        new Vector3(.54f,.07f,Vector3.Distance(threshold,access.point)+.12f), timber, true);
                    step.rotation = Quaternion.LookRotation(threshold-access.point, Vector3.up);
                    a.houses.Add(footprint);
                    a.porches.Add(porch);
                    Physics.SyncTransforms();
                }
                AddCourtyard(a, index);
                PlaceResidents(a, d, index);
            }

            private bool TryHub(District d, out Vector3 hub)
            {
                for (int i = 0; i < 120; i++)
                {
                    var point = i == 0 ? d.center : d.center + UnityEngine.Vector2.ClampMagnitude(new Vector2(Range(-4,4),Range(-4,4)),4);
                    if (Protected(point, true) || !Land(point, out var hit) || hit.point.y < 5.75 || hit.normal.y < .92) continue;
                    if (!Clear(hit.point, new Vector3(1.4f,.35f,1.4f), Quaternion.identity)) continue;
                    if (Nav(hit.point,.30f,out hub)) return true;
                }
                hub = default;
                return false;
            }

            private bool HousePad(Vector2 point, Quaternion yaw, Vector2 e, out float low, out float high, out Bounds bounds)
            {
                low = 999;
                high = -999;
                bounds = new Bounds(World(point,0), Vector3.zero);
                for (int x=-1; x<=1; x++)
                for (int z=-1; z<=1; z++)
                {
                    var p = point + XZ(yaw * new Vector3(x*e.x,0,z*e.y));
                    if (Protected(p,true) || !Land(p, out var hit) || hit.point.y < 5.71 || hit.normal.y < .83f) return false;
                    low = Mathf.Min(low, hit.point.y);
                    high = Mathf.Max(high, hit.point.y);
                    bounds.Encapsulate(World(p,0));
                }
                var padded = bounds;
                padded.Expand(1.05f);
                if (areas.Any(a => a.houses.Any(b => padded.Intersects(b)))) return false;
                if (high - low > .52f) return false;
                return Clear(World(point,low),new Vector3(e.x+.24f,.95f,e.y+.24f),yaw);
            }

            private void AddCourtyard(Area a, int index)
            {
                var yard = Node(a.root, "Sân, giếng và lối đi", Vector3.zero);
                Vector3 center = a.hub;
                var disk = ProjectedDisk(center,1.2f);
                PlaceMesh(yard,"Sân đá",disk,stone, $"Yard-{index:D2}");
                // Giếng, ghế và đèn dùng đúng vật liệu gỗ/đá của bến.
                Vector3 ornament = center + Vector3.right*.57f;
                if (Land(XZ(ornament),out var hit))
                {
                    ornament.y = hit.point.y;
                    for (int n=0;n<9;n++)
                    {
                        float angle = n*40*Mathf.Deg2Rad;
                        var block = Box(yard,"Thành giếng",ornament+new Vector3(Mathf.Cos(angle)*.24f,.12f,Mathf.Sin(angle)*.24f),
                            new Vector3(.16f,.25f,.20f),stone,true);
                        block.rotation = Quaternion.Euler(0,-n*40,0);
                    }
                    Box(yard,"Lòng giếng",ornament + Vector3.up*.045f,new Vector3(.38f,.055f,.38f),teal,false);
                    Box(yard,"Mái giếng",ornament + Vector3.up*.54f,new Vector3(.63f,.075f,.47f),timber,false);
                    foreach (float side in new[] {-.23f,.23f})
                        Box(yard,"Cột giếng",ornament + new Vector3(side,.31f,0),new Vector3(.047f,.52f,.047f),timber,false);
                }
                Vector3 bench = center - Vector3.right*.71f;
                Box(yard, "Ghế gỗ", bench + Vector3.up*.17f, new Vector3(.24f,.055f,.7f), timber,true);
                foreach (float end in new[] {-.25f,.25f})
                    Box(yard,"Chân ghế",bench+new Vector3(0,.077f,end),new Vector3(.17f,.15f,.06f),stone,true);
                Vector3 lamp = center + new Vector3(-.66f,0,.60f);
                Box(yard,"Cột đèn",lamp + Vector3.up*.40f,new Vector3(.07f,.80f,.07f),timber,true);
                Box(yard,"Đèn vàng",lamp + Vector3.up*.84f,new Vector3(.13f,.16f,.13f),flower,false);
                Box(yard,"Nắp đèn",lamp + Vector3.up*.95f,new Vector3(.19f,.045f,.19f),timber,false);
                Physics.SyncTransforms();

                for (int i=0; i<a.porches.Count; i++)
                {
                    if (!Connected(a.porches[i], a.hub, out var path)) continue;
                    var points = path.corners;
                    if (points.Length < 2 || points.Zip(points.Skip(1),Vector3.Distance).Sum()>20) continue;
                    var samples = new List<Vector3>();
                    for (int j=1; j<points.Length; j++)
                    {
                        int slices = Mathf.CeilToInt(Vector3.Distance(points[j-1],points[j])/.32f);
                        for (int k=0;k<slices;k++) samples.Add(Vector3.Lerp(points[j-1],points[j],k/(float)slices));
                    }
                    samples.Add(points.Last());
                    if (samples.Any(p => areas.Any(other => other.houses.Any(b => b.Contains(World(XZ(p),0)))))) continue;
                    var ribbon = PathRibbon(samples,.31f);
                    if (ribbon == null) continue;
                    PlaceMesh(yard,"Ngõ quanh sân",ribbon,timber,$"Lane-{index:D2}-{i:D2}");
                    a.routes.AddRange(samples);
                }
            }

            private void PlaceResidents(Area a, District d, int index)
            {
                var residents = Node(a.root, "Cư dân", Vector3.zero);
                var targets = Node(a.root, "Điểm sinh hoạt", Vector3.zero);
                for (int j = 0; j < d.people; j++)
                {
                    if (residentSpawns.Count >= 100) return;
                    Vector3 nearHome = a.porches.Count > 0 ? a.porches[j%a.porches.Count] : a.hub;
                    if (!ResidentPoint(nearHome,a.hub,2.8f,true,out var home)
                        || !ResidentPoint(a.hub,home,4f,false,out var work)
                        || !ResidentPoint(a.hub,home,2.9f,false,out var social))
                        throw new InvalidDataException("Không đủ lối sinh hoạt tại " + d.name);
                    var source = originalResidents[(j+index) % originalResidents.Length];
                    var actor = Object.Instantiate(source.gameObject, residents);
                    var r = actor.GetComponent<IssumResident>();
                    int id = residentSpawns.Count + 1;
                    actor.name = $"{FirstNames[(j+index*3)%FirstNames.Length]} • {d.name} {j+1}";
                    actor.transform.SetPositionAndRotation(home,Quaternion.Euler(0,Range(0,360),0));
                    r.identity = "issum:kingdom:" + id.ToString("D3");
                    r.displayName = actor.name;
                    r.original = null;
                    r.homeLabel = d.name;
                    r.workLabel = index == 3 ? "Ruộng và cối xay" : "Sân và xưởng của " + d.name;
                    r.home = Node(targets,"Nhà "+id,home);
                    r.work = Node(targets,"Việc "+id,work);
                    r.social = Node(targets,"Gặp gỡ "+id,social);
                    r.patrol = null;
                    r.job = index == 3 && j%2 == 0 ? ResidentJob.Farmer : index%4 == 1 && j%3 == 0 ? ResidentJob.Merchant : ResidentJob.Resident;
                    r.nightShift = false;
                    r.scheduleOffset = (id * 17) % 95;
                    r.agent.avoidancePriority = 21 + (id * 13) % 67;
                    r.agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
                    a.residents.Add(r);
                    residentSpawns.Add(home);
                }
            }

            private bool ResidentPoint(Vector3 center, Vector3 connectedTo, float radius, bool spawn, out Vector3 point)
            {
                for(int i=0;i<160;i++)
                {
                    float angle = Range(0,Mathf.PI*2);
                    float distance = Range(.58f,radius);
                    Vector2 p = XZ(center)+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*distance;
                    if (!Land(p,out var hit) || !Nav(hit.point,.27f,out var candidate) || Vector3.Distance(candidate,connectedTo)<.55f) continue;
                    if (spawn && residentSpawns.Any(other => Vector3.Distance(candidate,other)<.57f)) continue;
                    if (!Clear(candidate,new Vector3(.225f,.23f,.225f),Quaternion.identity)) continue;
                    if (!Connected(candidate,connectedTo,out _)) continue;
                    point = candidate;
                    return true;
                }
                point = default;
                return false;
            }

            private void GrowCanopy()
            {
                var woodland = Node(root,"Tán cây và vườn",Vector3.zero);
                var clumps = CoastPatches();
                for (int index=0;index<coast.Length;index++)
                {
                    var parent = Node(woodland,CoastalLand.Names[index],Vector3.zero);
                    var field = coast[index].bounds;
                    var sites = new List<Vector2>();
                    float pitch = spacing / Mathf.Sqrt(density);
                    // Lưới lệch tâm, lọc qua nhiễu và tán gần nhất để tán tụ thành khoảnh rừng.
                    for (float z=field.min.z;z<field.max.z;z+=pitch)
                    for (float x=field.min.x;x<field.max.x;x+=pitch)
                        sites.Add(new Vector2(x+Range(-pitch*.52f,pitch*.52f),z+Range(-pitch*.52f,pitch*.52f)));
                    for (int i=sites.Count-1;i>0;i--)
                    {
                        int j=random.Next(i+1);
                        (sites[i],sites[j])=(sites[j],sites[i]);
                    }
                    foreach (var p in sites)
                    {
                        if (!Ray(coast[index],p,out var hit) || hit.point.y < 5.45 || hit.normal.y < Mathf.Cos(maxSlope*Mathf.Deg2Rad)) continue;
                        if (Protected(p,false) || oldTrees.Any(other => Vector2.Distance(other,p)<1.48f)) continue;
                        if (trees.Any(other => Vector2.Distance(other,p)<spacing*.8f)) continue;
                        if (areas.Any(a => a.routes.Any(q => Vector2.Distance(XZ(q),p)<.95f) ||
                            a.residents.Any(r => new[]{r.home,r.work,r.social}.Any(t=>Vector2.Distance(XZ(t.position),p)<.75f)))) continue;
                        if (!Clear(hit.point,new Vector3(.38f,.62f,.38f),Quaternion.identity)) continue;
                        if (!Land(p,out var top) || top.point.y > hit.point.y+.34f) continue;
                        float noise = Mathf.PerlinNoise(p.x*.075f+60,p.y*.075f+90);
                        if (noise < (index==0?.27f:.23f) && Range(0,1)>.20f) continue;
                        bool palm = hit.point.y<5.93f && Range(0,1)<.62f;
                        bool accent = clumps.Any(c=>Vector2.Distance(c,p)<4.4f);
                        string asset = palm ? $"Palms/PalmTree_{random.Next(1,6)}.fbx" : $"Trees/NormalTree_{random.Next(1,6)}.fbx";
                        Material tint = !palm && accent && Range(0,1)<.49f ? (noise>.52f?pink:gold) : null;
                        float scale = palm ? Range(.39f,.58f) : Range(.46f,.75f);
                        var tree = Plant(parent,asset,hit.point,scale,tint);
                        var trunk = tree.AddComponent<CapsuleCollider>();
                        trunk.radius = .095f / scale;
                        trunk.height = .85f / scale;
                        trunk.center = Vector3.up * trunk.height*.5f;
                        trees.Add(p);
                        var area = areas.FirstOrDefault(a=>Vector2.Distance(XZ(a.hub),p)<7f);
                        if (area != null) area.trees++;
                        if (random.NextDouble() < .38)
                        {
                            Vector2 small = p+new Vector2(Range(-1.1f,1.1f),Range(-1.1f,1.1f));
                            if (!Protected(small,false) && Ray(coast[index],small,out var bush) && bush.point.y>5.60f &&
                                Clear(bush.point,new Vector3(.39f,.24f,.39f),Quaternion.identity))
                                Plant(parent,random.Next(2)==0?"Bushes/Bush_Small.fbx":"Bushes/Bush_Small_Flowers.fbx",bush.point,Range(.34f,.57f),null);
                        }
                    }
                }
            }

            private List<Vector2> CoastPatches()
            {
                var patches = areas.Select(a=>XZ(a.hub)+new Vector2(Range(-6,6),Range(-6,6))).ToList();
                foreach (var c in coast.Skip(1))
                    for (int i=0;i<8;i++) patches.Add(XZ(c.bounds.center)+new Vector2(Range(-12,12),Range(-10,10)));
                return patches;
            }

            private GameObject Plant(Transform parent, string relative, Vector3 point, float scale, Material tint)
            {
                string path = Art + relative;
                var plant = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(path), parent);
                plant.name = Path.GetFileNameWithoutExtension(relative);
                plant.transform.SetPositionAndRotation(point,Quaternion.Euler(0,Range(0,360),0));
                plant.transform.localScale = Vector3.one*scale;
                IslandSurvival.EditorTools.MaterialSetupHelper.ApplyStylizedMaterials(plant,path);
                var renderers = plant.GetComponentsInChildren<Renderer>();
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                {
                    bounds.Encapsulate(renderer.bounds);
                    if (tint != null) renderer.sharedMaterials = renderer.sharedMaterials
                        .Select(m=>m != null && m.name == "M_Tree_Leaves" ? tint : m).ToArray();
                }
                plant.transform.position += Vector3.up*(point.y-bounds.min.y-.018f);
                var lod = plant.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(.007f,renderers) });
                lod.RecalculateBounds();
                return plant;
            }

            private bool Protected(Vector2 p, bool house)
            {
                if (protectedPoints.Any(t=>Vector2.Distance(XZ(t.position),p)<(house?4.2f:3.3f))) return true;
                if (Distance(p,new Vector2(-37,-1),new Vector2(-8,-1)) < (house?3.7f:2.2f)) return true;
                if (Distance(p,new Vector2(-17.25f,3),new Vector2(-17.25f,27)) < (house?2.1f:1.38f)) return true;
                if (p.x > -27 && p.x < -8.5f && p.y > 0 && p.y < 23.4f) return true;
                if (p.x > 1 && p.x < 31 && p.y > -17 && p.y < 12) return true;
                if (Distance(p,new Vector2(29,-8),new Vector2(53,-17)) < (house?3.7f:2.4f)) return true;
                if (p.x>37 && p.x<52 && p.y>-19 && p.y<-6) return true;
                if (Distance(p,new Vector2(-23,1.8f),new Vector2(-5,1.8f)) < 2.2f) return true;
                if (areas.Any(a=>Vector2.Distance(XZ(a.hub),p)<(house?2.6f:1.8f))) return true;
                return false;
            }

            private bool Land(Vector2 p, out RaycastHit best)
            {
                best = default;
                foreach (var g in ground)
                    if (Ray(g,p,out var hit) && (best.collider==null || hit.point.y > best.point.y)) best=hit;
                return best.collider != null;
            }

            private bool Clear(Vector3 bottom, Vector3 half, Quaternion rotation)
            {
                var center = bottom + Vector3.up*(half.y+.04f);
                int n = Physics.OverlapBoxNonAlloc(center,half,overlaps,rotation,~0,QueryTriggerInteraction.Ignore);
                if (n == overlaps.Length) return false;
                for (int i=0; i<n;i++)
                {
                    var c = overlaps[i];
                    if (groundSet.Contains(c) || c is CharacterController || c.GetComponentInParent<IssumResident>()!=null) continue;
                    if (c.bounds.max.y < bottom.y+.085f) continue;
                    return false;
                }
                return true;
            }

            private bool Nav(Vector3 point, float radius, out Vector3 navPoint)
            {
                navPoint = default;
                if (!NavMesh.SamplePosition(point,out var hit,radius,nav)) return false;
                if (!Land(XZ(hit.position),out var floor) || Mathf.Abs(floor.point.y-hit.position.y)>.15f) return false;
                navPoint=hit.position;
                return true;
            }

            private bool Connected(Vector3 a, Vector3 b, out NavMeshPath path)
            {
                path = new NavMeshPath();
                return NavMesh.CalculatePath(a,b,nav,path) && path.status==NavMeshPathStatus.PathComplete;
            }

            private Mesh ProjectedDisk(Vector3 center, float radius)
            {
                var vertices = new List<Vector3> { center + Vector3.up*.025f };
                var indices = new List<int>();
                for(int i=0;i<20;i++)
                {
                    float t=i*Mathf.PI*2/20;
                    var point=XZ(center)+new Vector2(Mathf.Cos(t),Mathf.Sin(t))*radius;
                    vertices.Add((Land(point,out var hit)?hit.point:World(point,center.y))+Vector3.up*.025f);
                    indices.AddRange(new[]{0,1+(i+1)%20,1+i});
                }
                return MeshFrom(vertices,indices);
            }

            private Mesh PathRibbon(List<Vector3> route, float width)
            {
                var vertices=new List<Vector3>();
                var indices=new List<int>();
                for(int i=0;i<route.Count;i++)
                {
                    var tangent=XZ(route[Mathf.Min(i+1,route.Count-1)]-route[Mathf.Max(0,i-1)]).normalized;
                    var normal=new Vector2(-tangent.y,tangent.x)*width;
                    foreach(float side in new[]{-1f,1f})
                    {
                        if (!Land(XZ(route[i])+normal*side,out var hit) || Mathf.Abs(hit.point.y-route[i].y)>.24f) return null;
                        vertices.Add(hit.point+Vector3.up*.023f);
                    }
                    if(i>0){int j=i*2;indices.AddRange(new[]{j-2,j-1,j,j-1,j+1,j});}
                }
                return MeshFrom(vertices,indices);
            }

            private void PlaceMesh(Transform parent, string name, Mesh mesh, Material material, string key)
            {
                var item=Node(parent,name,Vector3.zero).gameObject;
                mesh.name=key;
                AssetDatabase.CreateAsset(mesh,folder+"/"+key+".asset");
                item.AddComponent<MeshFilter>().sharedMesh=mesh;
                item.AddComponent<MeshRenderer>().sharedMaterial=material;
            }

            private float Range(float low,float high) => Mathf.Lerp(low,high,(float)random.NextDouble());
        }

        private static Mesh MeshFrom(List<Vector3> vertices,List<int> triangles)
        {
            var mesh=new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,vertices.Select(v=>XZ(v)*.35f).ToList());
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("Thiếu asset có sẵn",path);
        private static Transform Node(Transform parent,string name,Vector3 world)
        {
            var item=new GameObject(name).transform;
            item.SetParent(parent,false);
            item.position=world;
            return item;
        }

        private static Transform Box(Transform parent,string name,Vector3 at,Vector3 size,Material look,bool solid)
        {
            var item=GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name=name;
            item.transform.SetParent(parent,false);
            item.transform.position=at;
            item.transform.localScale=size;
            item.GetComponent<MeshRenderer>().sharedMaterial=look;
            if(!solid) Object.DestroyImmediate(item.GetComponent<BoxCollider>());
            return item.transform;
        }

        private static bool Ray(MeshCollider ground,Vector2 point,out RaycastHit hit)
        {
            hit=default;
            var b=ground.bounds;
            return point.x>=b.min.x && point.x<=b.max.x && point.y>=b.min.z && point.y<=b.max.z &&
                ground.Raycast(new Ray(World(point,35),Vector3.down),out hit,50);
        }

        private static float Distance(Vector2 p,Vector2 a,Vector2 b)
        {
            var v=b-a;
            return Vector2.Distance(p,a+v*Mathf.Clamp01(Vector2.Dot(p-a,v)/v.sqrMagnitude));
        }

        private static Vector2 XZ(Vector3 p)=>new Vector2(p.x,p.z);
        private static Vector3 World(Vector2 p,float y)=>new Vector3(p.x,y,p.y);
        private static Vector3 Flat(Vector3 p)=>World(XZ(p),0);
    }
}
