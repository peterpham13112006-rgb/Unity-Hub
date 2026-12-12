using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IslandLife;
using IslandSurvival.Player;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using static FloatingIslandDefense.EditorTools.CoastalLand;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static partial class FirstDayTools
    {
        internal const string FinalScene = "Assets/Scenes/IslandLifeFinal.unity";
        private const string FinalMenu = "Tools/Island Life/Final/";
        private const string FinalAssets = "Assets/IslandLifeFinal";

        [MenuItem(FinalMenu + "1 - Prepare or open IslandLifeFinal")]
        internal static void PrepareFinal()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save open scenes before preparing IslandLifeFinal.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(FinalScene) != null)
            {
                var final = EditorSceneManager.OpenScene(FinalScene);
                var day = Object.FindObjectsByType<FirstDay>().Single();
                bool needsShipment = day.deliveredShipment == null;
                bool needsAgentSetup = day.coastalAgents == null || day.coastalAgents.Length == 0;
                if (needsShipment) AddDeliveryFeedback(day);
                if (needsAgentSetup) ConfigureCoastalAgentsAndSigns(day);
                ValidateFinal(day);
                if (needsShipment || needsAgentSetup)
                {
                    EditorSceneManager.MarkSceneDirty(final);
                    if (!EditorSceneManager.SaveScene(final)) throw new IOException("Could not update " + FinalScene);
                }
                SetFinalStartup();
                return;
            }

            if (!AssetDatabase.CopyAsset(Playable, FinalScene)) throw new IOException("Could not copy " + Playable);
            try
            {
                var scene = EditorSceneManager.OpenScene(FinalScene);
                ConfigureFinal(Object.FindObjectsByType<FirstDay>().Single());
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save " + FinalScene);
            }
            catch
            {
                EditorSceneManager.OpenScene(Playable);
                AssetDatabase.DeleteAsset(FinalScene);
                throw;
            }
            SetFinalStartup();
        }

        private static void SetFinalStartup()
        {
            var old = EditorBuildSettings.scenes.Where(s => s.path != FinalScene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(FinalScene, true) }.Concat(old).ToArray();
        }

        private static void ConfigureFinal(FirstDay day)
        {
            var surface = Object.FindObjectsByType<NavMeshSurface>().FirstOrDefault(s=>AssetDatabase.GetAssetPath(s.navMeshData).EndsWith("/CoastalNavigation.asset",StringComparison.Ordinal));
            if(surface==null)throw new InvalidDataException("Original coastal navigation is missing.");
            if (surface.navMeshData == null) throw new InvalidDataException("The coastal scene has no NavMesh asset.");
            surface.AddData();
            var filter = new NavMeshQueryFilter { areaMask = 1, agentTypeID = surface.agentTypeID };
            Physics.SyncTransforms();
            var notes = day.notes;
            var district = Object.FindObjectsByType<HarborLife>().Single();
            var spawn = notes.player.position;
            var pier = notes.landingPoints[0];
            var market = district.transform.Cast<Transform>().Where(t => t.name == "Quầy chợ ven biển")
                .OrderBy(t => (t.position - spawn).sqrMagnitude).First();
            var warehouse = district.transform.Cast<Transform>().Where(t => t.name == "Kho và quầy hàng cảng")
                .OrderBy(t => (t.position - market.position).sqrMagnitude).First();
            var material = day.cargo[0].GetComponentInChildren<MeshRenderer>().sharedMaterial;
            var trim = day.cargo[0].GetChild(1).GetComponent<MeshRenderer>().sharedMaterial;
            var resident = day.guide.GetComponentInChildren<MeshRenderer>();
            var root = new GameObject("Issum · Ngày đầu tiên").transform;

            day.finalRoute = true;
            day.guide.position = GroundNear(Vector3.Lerp(spawn, day.guide.position, .65f), spawn, filter);
            if (Vector3.Distance(day.guide.position, spawn) > 10f)
                throw new InvalidDataException("The guide must be near the player spawn.");
            var sign = GroundNear(day.guide.position + day.guide.right * 1.2f, spawn, filter);
            Sign(root, sign, spawn, "TUYỂN NGƯỜI\nGặp trưởng làng · F", material);

            var reserved = new List<Vector3>();
            for (int i = 0; i < day.cargo.Length; i++)
            {
                Vector3 target = warehouse.position + warehouse.forward * 1.3f + warehouse.right * (i - 1) * .85f;
                day.cargo[i].position = OpenPoint(target, spawn, filter, reserved, .62f);
                if (Vector3.Distance(day.cargo[i].position, warehouse.position) > 4f)
                    throw new InvalidDataException("A cargo crate is outside the warehouse frontage.");
            }
            Sign(root, warehouse.position + warehouse.up * .14f, pier.position, "KHO HÀNG", material);

            day.fishingSpot = pier;
            var fisher = OpenPoint(pier.position + pier.right * 2.3f - pier.forward * .4f, spawn, filter,
                new List<Vector3> { pier.position, day.dockmaster.position }, 2.4f);
            day.fishingTeacher = Contact(root, "Ngư dân", fisher, resident, pier.position);
            var seller = OpenPoint(market.position + market.forward * 1.4f, spawn, filter, reserved, 1.15f);
            day.fishMerchant = Contact(root, "Người bán cá", seller, resident, pier.position);
            Sign(root, market.position, pier.position, "CHỢ ISSUM", material);
            Sign(root, fisher + day.fishingTeacher.right * .53f, pier.position, "CẦU CÂU", material);
            Sign(root, day.dockmaster.position + day.dockmaster.right * .66f, spawn, "GIAO HÀNG", material);

            Vector3 towardBeacon = Vector3.ProjectOnPlane(day.beacon.position - pier.position, Vector3.up).normalized;
            var chestSpot = OpenPoint(pier.position + towardBeacon * 7f, spawn, filter,
                new List<Vector3> { day.dockmaster.position, fisher, pier.position }, 2.8f);
            var boat = Node(root, "Thuyền kéo lên bờ", chestSpot + Vector3.up * .02f);
            boat.rotation = Quaternion.LookRotation(-towardBeacon) * Quaternion.Euler(0f, 0f, 21f);
            Shape(boat, "Thân thuyền", PrimitiveType.Capsule, new Vector3(0f, .23f, 0f),
                new Vector3(.66f, 1.24f, .38f), material).localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = -1; i <= 1; i++)
                Shape(boat, "Ghế gỗ", PrimitiveType.Cube, new Vector3(0f, .36f, i * .44f),
                    new Vector3(.56f, .066f, .18f), trim);
            if (day.treasureChest == null)
            {
                var chest = Node(root, "Rương bí mật");
                Shape(chest, "Thân rương", PrimitiveType.Cube, Vector3.up * .17f, new Vector3(.54f, .34f, .37f), material);
                Shape(chest, "Viền", PrimitiveType.Cube, Vector3.up * .31f, new Vector3(.56f, .055f, .38f), trim);
                day.treasureChest = chest.gameObject;
            }
            day.treasureChest.transform.SetParent(root, true);
            day.treasureChest.transform.position = GroundNear(chestSpot + boat.right * .94f, spawn, filter);
            day.discoveries = new[] { market, pier, day.beacon };
            day.discoveryNames = new[] { "Chợ Issum", "Bến Issum", "Hải đăng Bờ Hổ Phách" };

            day.atmosphere.playerView.GetComponent<IssumFirstPersonView>().externalMenu = true;
            day.atmosphere.warmCoastalLighting = true;
            district.lateArrival = day;
            AddBeacon(day, district, root);
            AddDeliveryFeedback(day);
            ConfigureCoastalAgentsAndSigns(day);
            ValidateFinal(day);
        }

        private static void ConfigureCoastalAgentsAndSigns(FirstDay day)
        {
            day.coastalAgents = Object.FindObjectsByType<NavMeshAgent>();
            foreach (var agent in day.coastalAgents) agent.enabled = false;
            var questProps = GameObject.Find("Issum · Ngày đầu tiên");
            foreach (var label in questProps.GetComponentsInChildren<TextMesh>(true)) label.characterSize = .012f;
            foreach (var label in day.deliveredShipment.GetComponentsInChildren<TextMesh>(true)) label.characterSize = .012f;
        }

        private static void AddDeliveryFeedback(FirstDay day)
        {
            var dock = day.dockmaster;
            var root = Node(null, "Hàng đã giao tại bến", dock.position + dock.right * 1.12f);
            root.rotation = dock.rotation;
            foreach (var crate in day.cargo)
            {
                var display = Object.Instantiate(crate.gameObject, root, false);
                display.name = "Thùng đã giao";
                display.transform.localPosition = new Vector3((root.childCount - 1) * .31f, 0f, .02f);
                display.transform.localScale *= .55f;
            }
            var material = day.cargo[0].GetComponentInChildren<MeshRenderer>().sharedMaterial;
            Sign(root, root.position + dock.right * .22f, dock.position, "ĐÃ GIAO 3/3", material);
            day.deliveredShipment = root.gameObject;
            day.deliveredShipment.SetActive(false);
            day.deliveryChime = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_pickup_chime.wav");
        }

        private static Vector3 OpenPoint(Vector3 anchor, Vector3 from, NavMeshQueryFilter filter,
            List<Vector3> reserved, float separation)
        {
            for (int r = 0; r <= 5; r++)
                for (int angle = 0; angle < (r == 0 ? 1 : 8); angle++)
                {
                    var sample = anchor + Quaternion.Euler(0, 45 * angle, 0) * Vector3.forward * (r * .68f);
                    Vector3 floor;
                    try { floor = GroundNear(sample, from, filter); }
                    catch (InvalidOperationException) { continue; }
                    if (reserved.Any(p => (p - floor).sqrMagnitude < separation * separation)) continue;
                    reserved.Add(floor);
                    return floor;
                }
            throw new InvalidDataException("No clear quest point near " + anchor);
        }

        private static void Sign(Transform root, Vector3 position, Vector3 facing, string name, Material material)
        {
            var sign = Node(root, "Biển " + name.Replace('\n', ' '));
            sign.position = position;
            var direction = Vector3.ProjectOnPlane(facing - position, Vector3.up);
            if (direction.sqrMagnitude > .01f) sign.rotation = Quaternion.LookRotation(direction);
            Shape(sign, "Cọc", PrimitiveType.Cube, Vector3.up * .47f, new Vector3(.065f, .94f, .065f), material);
            Shape(sign, "Bảng", PrimitiveType.Cube, Vector3.up * .97f, new Vector3(.85f, .32f, .035f), material);
            var words = Node(sign, "Chữ", new Vector3(0f, .97f, .024f));
            words.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var label = words.gameObject.AddComponent<TextMesh>();
            label.text = name;
            label.fontSize = 44;
            label.characterSize = .012f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = new Color(1f, .91f, .64f);
        }

        private static void AddBeacon(FirstDay day, HarborLife district, Transform root)
        {
            Transform pivot = Node(root, "Hướng rọi hải đăng", day.beaconLight.transform.position);
            Vector3 lane = district.boats[2].TransformPoint(Vector3.zero) + district.transform.TransformVector(district.shippingLane);
            pivot.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(lane - pivot.position, Vector3.up));
            day.lighthouseSweep = Node(pivot, "Ánh sáng quét");
            var spot = day.lighthouseSweep.gameObject.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = 65f;
            spot.spotAngle = 21f;
            spot.color = new Color(1f, .78f, .43f);
            spot.intensity = 13f;
            spot.shadows = LightShadows.None;

            SketchfabIslandFiles.EnsureAssetFolder(FinalAssets);
            const string beamPath = FinalAssets + "/BeaconBeam.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(beamPath);
            if (material == null)
            {
                var shader = Shader.Find("IslandLife/LighthouseBeam");
                if (shader == null) throw new InvalidOperationException("Import the lighthouse beam shader first.");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, beamPath);
            }
            const string meshPath = FinalAssets + "/BeaconBeam.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "Lighthouse beam" };
                mesh.vertices = new[] {
                    new Vector3(-.08f, 0, 0), new Vector3(.08f, 0, 0), new Vector3(6, 0, 59), new Vector3(-6, 0, 59),
                    new Vector3(0, -.08f, 0), new Vector3(0, .08f, 0), new Vector3(0, 6, 59), new Vector3(0, -6, 59)
                };
                mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
                mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            var beam = Node(day.lighthouseSweep, "Luồng sáng").gameObject;
            beam.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = beam.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            day.lighthouseSweep.gameObject.SetActive(false);
            day.beaconLight.enabled = false;
        }

        private static void ValidateFinal(FirstDay day)
        {
            if (!day.finalRoute || day.cargo.Length != 3 || day.minimap.island == null ||
                day.lighthouseSweep == null || day.treasureChest == null || day.atmosphere.playerView == null ||
                day.deliveredShipment == null)
                throw new InvalidDataException("IslandLifeFinal is missing required scene references.");
            var surface = Object.FindObjectsByType<NavMeshSurface>().FirstOrDefault(s=>AssetDatabase.GetAssetPath(s.navMeshData).EndsWith("/CoastalNavigation.asset",StringComparison.Ordinal));
            if(surface==null)throw new InvalidDataException("Original coastal navigation is missing.");
            surface.AddData();
            var filter = new NavMeshQueryFilter { areaMask = 1, agentTypeID = surface.agentTypeID };
            Physics.SyncTransforms();
            var spawn = day.notes.player.position;
            var targets = day.cargo.Concat(new[] { day.guide, day.dockmaster, day.beacon,
                day.fishMerchant, day.fishingTeacher, day.fishingSpot, day.treasureChest.transform });
            foreach (var target in targets)
                if (target == null || !CoastalPhase.Supported(target.position) || !CoastalPhase.Route(spawn, target.position, filter))
                    throw new InvalidDataException("No supported walkable route from spawn to " + target?.name + " " + target?.position);
            Debug.Log("IslandLifeFinal configuration valid: scene references, dock, market, cargo, coast and lighthouse routes.");
        }

        [MenuItem(FinalMenu + "3 - Build Windows x64")]
        internal static void BuildFinal()
        {
            PrepareFinal();
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException("Windows x64 Build Support is missing.");
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            string output = SketchfabIslandFiles.FullPath("Builds/IslandLifeFinal-" + stamp + "/IslandLife.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var summary = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { FinalScene }, locationPathName = output, target = BuildTarget.StandaloneWindows64
            }).summary;
            if (summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Island Life build failed: {summary.result}, {summary.totalErrors} errors.");
            const string license = "Assets/ImportedAssets/Sketchfab/issum_the_town_on_capital_isle/license.txt";
            File.Copy(SketchfabIslandFiles.FullPath(license), Path.Combine(Path.GetDirectoryName(output), "Issum-Credits.txt"));
            WriteReportFolder();
            string report = $"Succeeded\n{output}\nBytes: {summary.totalSize}\nWarnings: {summary.totalWarnings}";
            File.WriteAllText(SketchfabIslandFiles.FullPath(Reports + "/FinalBuildLast.txt"), report);
            Debug.Log(report);
        }
    }
}

