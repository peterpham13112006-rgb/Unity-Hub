using System;
using System.IO;
using System.Linq;
using IslandLife;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using static FloatingIslandDefense.EditorTools.CoastalLand;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal sealed class CoastalDiscovery
    {
        private const string Group = "Issum Coastal Discovery";
        private readonly Material stone, timber, roof, teal, gold, moss, cloud;

        private CoastalDiscovery(string folder)
        {
            stone = Surface(folder + "/Limestone.mat", new Color(.77f, .66f, .50f));
            timber = Surface(folder + "/Timber.mat", new Color(.35f, .17f, .09f));
            roof = Surface(folder + "/Terracotta.mat", new Color(.66f, .23f, .15f));
            teal = Surface(folder + "/Teal.mat", new Color(.15f, .49f, .46f));
            gold = Surface(folder + "/Marigold.mat", new Color(.91f, .61f, .19f));
            moss = Surface(folder + "/Moss.mat", new Color(.34f, .48f, .21f));
            cloud = Surface(folder + "/Cloud.mat", new Color(.94f, .92f, .85f));
        }

        [MenuItem("Tools/Island Life/Discovery/Install Coastal Discovery")]
        private static void Install()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != CoastalPhase.ScenePath || scene.isDirty || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open the saved IslandLifeCoastal scene alone.");
            var existing = GameObject.Find(Group);
            if (existing != null)
            {
                var entrySign = existing.transform.Find("Lối vào chợ cảng/Biển mở đầu");
                var board = entrySign.Find("Bảng gỗ");
                if (board.localScale.x >= 2.05f) return;
                string backup = SketchfabIslandFiles.FullPath("SketchfabReports/CoastalDiscovery/Before-sign-" +
                    DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".unity.bak");
                File.Copy(SketchfabIslandFiles.FullPath(scene.path), backup);
                AdjustEntrySign(entrySign);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the entry sign.");
                return;
            }

            var notes = Object.FindObjectsByType<CoastalFieldNotes>().Single();
            var atmosphere = Object.FindObjectsByType<CoastalAtmosphere>().Single();
            var controller = notes.player.GetComponent<CharacterController>();
            var marker = scene.GetRootGameObjects().Single(o => o.name == "PlayerSpawn").transform;
            var harbor = notes.landingPoints[0];
            Vector3 inland = harbor.forward;
            inland.y = 0;
            inland.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, inland);
            var filter = new NavMeshQueryFilter
            {
                agentTypeID = Object.FindObjectsByType<NavMeshSurface>().Single().agentTypeID,
                areaMask = 1
            };
            Physics.SyncTransforms();
            Vector3 spawn = FindSpawn(harbor.position, inland, side, controller, filter);
            Vector3 tower = Dry(harbor.position - side * 5f + inland * 2f);
            var sites = notes.sites.Select(site => site.transform.position).ToArray();
            if (sites.Length != 4) throw new InvalidOperationException("Expected four survey sites.");
            var floors = sites.Select(site => Dry(site + Vector3.forward * 3.1f)).ToArray();

            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            string reports = SketchfabIslandFiles.FullPath("SketchfabReports/CoastalDiscovery");
            Directory.CreateDirectory(reports);
            File.Copy(SketchfabIslandFiles.FullPath(scene.path), Path.Combine(reports, "Coastal.before-" + stamp + ".unity.bak"));
            var protectedBefore = SketchfabIslandFiles.Snapshot(SketchfabIslandFiles.VerifySource());
            string folder = SketchfabIslandFiles.OutputBase + "/CoastalDiscovery_" + stamp;
            try
            {
                SketchfabIslandFiles.EnsureAssetFolder(folder);
                var artist = new CoastalDiscovery(folder);
                var root = new GameObject(Group).transform;
                artist.Beacon(Node(root, "Hải đăng Bờ Hổ Phách", tower));
                Vector3 focus = Vector3.Lerp(harbor.position, tower, .32f);
                focus.y = spawn.y;
                var rotation = Quaternion.LookRotation(focus - spawn);
                marker.SetPositionAndRotation(spawn, rotation);
                notes.player.SetPositionAndRotation(spawn, rotation);
                artist.Entry(root, spawn, rotation);
                for (int index = 0; index < sites.Length; index++)
                    artist.Site(root, index, floors[index], sites[index], notes.landingPoints[index + 1]);
                atmosphere.discoveryClouds = artist.Clouds(root, harbor.position);
                atmosphere.warmCoastalLighting = true;
                if (SketchfabIslandFiles.Changed(protectedBefore).Length != 0)
                    throw new IOException("A protected source changed.");
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the coastal scene.");
                File.WriteAllText(Path.Combine(reports, "Install.txt"),
                    $"{scene.path}\n{folder}\nSpawn {spawn}, yaw {rotation.eulerAngles.y:F1}\nBeacon {tower}\nFour survey landmarks, five cloud groups.\nDry spawn, clear capsule and complete route to harbor verified in Editor.");
                Debug.Log("Coastal Discovery saved.");
            }
            catch
            {
                EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
                throw;
            }
        }

        private static bool Ground(Vector3 p, out Vector3 floor)
        {
            floor = default;
            if (!Physics.Raycast(new Vector3(p.x, 16f, p.z), Vector3.down, out var hit, 16f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                hit.point.y <= SeaLevel + .22f || hit.normal.y < .78f) return false;
            floor = hit.point;
            return true;
        }

        private static Vector3 Dry(Vector3 anchor)
        {
            foreach (float radius in new[] { 0f, .7f, 1.4f, 2.1f })
                for (int i = 0; i < 8; i++)
                {
                    var offset = Quaternion.Euler(0, i * 45, 0) * Vector3.forward * radius;
                    if (Ground(anchor + offset, out var floor) && Mathf.Abs(floor.y - anchor.y) < 2.2f)
                        return floor;
                }
            throw new InvalidOperationException("No dry landmark floor near " + anchor);
        }

        private static Vector3 FindSpawn(Vector3 harbor, Vector3 inland, Vector3 side,
            CharacterController capsule, NavMeshQueryFilter filter)
        {
            foreach (float distance in new[] { 12f, 10f, 8f, 6f, 4f })
                foreach (float offset in new[] { 0f, 1.4f, -1.4f })
                {
                    if (!Ground(harbor + inland * distance + side * offset, out var floor) ||
                        !CoastalPhase.Route(floor, harbor, filter)) continue;
                    var spawn = floor + Vector3.up * .05f;
                    float radius = capsule.radius * .96f;
                    Vector3 center = spawn + capsule.center;
                    float segment = Mathf.Max(0, capsule.height * .5f - radius);
                    if (!Physics.CheckCapsule(center - Vector3.up * segment, center + Vector3.up * segment,
                            radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        return spawn;
                }
            throw new InvalidOperationException("No clear coastal spawn connected to the harbor.");
        }

        private Transform Box(Transform parent, string name, Vector3 p, Vector3 size, Material material) =>
            Shape(parent, name, PrimitiveType.Cube, p, size, material);

        private void Beacon(Transform node)
        {
            for (int i = 0; i < 9; i++)
            {
                float radius = 2.65f - i * .105f;
                Shape(node, "Tầng đá hải đăng", PrimitiveType.Cylinder, Vector3.up * (.33f + i * .65f),
                    new Vector3(radius, .33f, radius), i == 2 || i == 6 ? roof : stone);
            }
            Shape(node, "Ban công", PrimitiveType.Cylinder, Vector3.up * 6f, new Vector3(2.5f,.10f,2.5f), timber);
            Box(node, "Buồng đèn", Vector3.up * 6.5f, new Vector3(1.14f,.87f,1.14f), gold);
            Box(node, "Mái hải đăng", Vector3.up * 7f, new Vector3(1.68f,.24f,1.68f), roof);
            for (int i = 0; i < 4; i++)
            {
                var face = Node(node, "Ô cửa", Vector3.zero);
                face.localRotation = Quaternion.Euler(0, i * 90, 0);
                Box(face,"Cửa sổ cao",new Vector3(0,3.2f,1.13f),new Vector3(.26f,.61f,.09f),timber);
            }
        }

        private void Entry(Transform root, Vector3 spawn, Quaternion rotation)
        {
            var frame = Node(root, "Lối vào chợ cảng", spawn);
            frame.rotation = rotation;
            for (int i = -1; i <= 1; i += 2)
            {
                var foot = Dry(frame.TransformPoint(new Vector3(i * 2.03f, 0, 4f)));
                Box(root,"Trụ cờ",foot + Vector3.up * 1.42f,new Vector3(.12f,2.84f,.12f),timber);
                Box(root,"Thùng hàng",foot + frame.right * (i * .43f) + Vector3.up * .22f,
                    new Vector3(.44f,.44f,.44f),timber);
            }
            for (int i = 0; i < 10; i++)
            {
                float x = -1.8f + i * .40f;
                var flag = Box(frame,"Cờ chợ",new Vector3(x,2.48f + x*x*.065f,4f),
                    new Vector3(.29f,.31f,.042f), i % 3 == 0 ? teal : i % 3 == 1 ? roof : gold);
                flag.localRotation = Quaternion.Euler(0,12f,(i-4)*4f);
            }
            var sign = Node(frame, "Biển mở đầu", new Vector3(-1.68f, 0, 2.7f));
            Sign(sign, "CHỢ CẢNG\nCầu tàu • Khảo sát 4 đảo");
            AdjustEntrySign(sign);
        }

        private static void AdjustEntrySign(Transform sign)
        {
            sign.Find("Bảng gỗ").localScale = new Vector3(2.08f,.49f,.09f);
            sign.Find("Chữ").GetComponent<TextMesh>().characterSize = .037f;
        }

        private void Site(Transform root, int index, Vector3 floor, Vector3 sample, Transform landing)
        {
            string[] names = { "Trạm thảo mộc", "Trạm quặng sắt", "Nhà kho hạt giống", "Cổng bia cổ" };
            var building = Node(root, names[index], floor);
            building.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(floor - sample, Vector3.up));
            for (int side = -1; side <= 1; side += 2)
            {
                if (index == 3)
                {
                    Box(building,"Trụ di tích",new Vector3(side*.85f,1.2f,0),new Vector3(.55f,2.4f,.60f),stone);
                    Box(building,"Rêu trên đá",new Vector3(side*.85f,.22f,-.31f),new Vector3(.51f,.42f,.05f),moss);
                    continue;
                }
                for (int depth = -1; depth <= 1; depth += 2)
                    Box(building,"Cột nhà",new Vector3(side*1.06f,1f,depth*.67f),new Vector3(.16f,2f,.16f),timber);
                var roofPart = Box(building,"Mái dốc",new Vector3(side*.59f,2.16f,0),
                    new Vector3(1.45f,.14f,1.84f), index == 0 ? teal : index == 1 ? stone : roof);
                roofPart.localRotation = Quaternion.Euler(0,0,-side*22f);
                Box(building,"Kệ đồ",new Vector3(side*.65f,.44f,.37f),new Vector3(.57f,.88f,.48f),
                    index == 1 ? stone : timber);
                for (int n = 0; n < 3; n++)
                    Shape(building,"Mẫu trưng bày",index == 1 ? PrimitiveType.Cube : PrimitiveType.Capsule,
                        new Vector3(side*.65f+(n-1)*.16f,.96f,.38f),new Vector3(.13f,.15f,.14f),
                        index == 0 ? moss : index == 1 ? teal : gold);
            }
            if (index == 3)
            {
                Box(building,"Đà đá chạm",Vector3.up*2.46f,new Vector3(2.26f,.44f,.72f),stone);
                Shape(building,"Đá khảm",PrimitiveType.Sphere,new Vector3(0,2.46f,-.39f),new Vector3(.29f,.24f,.12f),teal);
            }
            var sign = Node(root, names[index] + " • biển bến", Dry(landing.position + landing.right * 1.18f));
            sign.rotation = Quaternion.LookRotation(landing.forward);
            Sign(sign, names[index]);
        }

        private void Sign(Transform parent, string title)
        {
            Box(parent,"Cọc biển",Vector3.up*.62f,new Vector3(.12f,1.24f,.12f),timber);
            Box(parent,"Bảng gỗ",Vector3.up*1.23f,new Vector3(1.56f,.47f,.09f),timber);
            var label = Node(parent,"Chữ",new Vector3(0,1.23f,-.052f));
            var text = label.gameObject.AddComponent<TextMesh>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = new Color(1f,.91f,.70f);
            text.fontSize = 44;
            text.characterSize = .046f;
            text.text = title;
        }

        private Transform[] Clouds(Transform root, Vector3 harbor)
        {
            var groups = new Transform[5];
            for (int i = 0; i < groups.Length; i++)
            {
                groups[i] = Node(root,"Mây tầng ven biển", new Vector3(harbor.x-20+i*24,19+i%3*3,harbor.z-61+i%2*29));
                for (int j = 0; j < 4; j++)
                    Shape(groups[i],"Khối mây",PrimitiveType.Sphere,new Vector3(j*2.7f,j%2*.65f,j%3*.79f),
                        new Vector3(5.3f+j*.42f,2.2f+j%2*.65f,4.8f),cloud).GetComponent<Renderer>().shadowCastingMode =
                        UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return groups;
        }
    }
}
