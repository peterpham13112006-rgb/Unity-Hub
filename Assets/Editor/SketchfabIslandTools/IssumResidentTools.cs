using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FloatingIslandDefense.Residents;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static class IssumResidentTools
    {
        internal const string ScenePath = "Assets/Scenes/FloatingIslandGameplay.unity";
        private const string Menu = "Tools/Floating Island Defense/Issum Residents/";
        private const string SimulationName = "Issum Residents";
        private const string ReportPath = "SketchfabReports/IssumResidents";
        private static readonly string[] ProtectedPaths =
        {
            "Assets/Scenes/IslandSurvivalMain.unity", "Assets/Scenes/SketchfabIslandTest.unity",
            "Assets/Scripts/Player/PlayerController.cs", "ProjectSettings/GraphicsSettings.asset"
        };

        private sealed class Definition
        {
            public string mesh, name;
            public ResidentJob role;
            public string landmark;
            public bool night;
            public Definition(string mesh, string name, ResidentJob role, string landmark = null, bool night = false)
            {
                this.mesh = mesh; this.name = name; this.role = role; this.landmark = landmark; this.night = night;
            }
        }

        private static readonly Definition[] Candidates =
        {
            new Definition("archer_m_easy.001_0", "Ansel", ResidentJob.Guard, "Bridge-", true),
            new Definition("archer_m_easy.002_0", "Birgit", ResidentJob.Guard, "Castle-gate"),
            new Definition("Guest_m_3.001_0", "Oskar", ResidentJob.Merchant, "stall2."),
            new Definition("Guest_m_3.002_0", "Leif", ResidentJob.Resident),
            new Definition("Guest_m_4.001_0", "Joren", ResidentJob.Carrier, "SFMC_geo12384"),
            new Definition("Guest_m_4.002_0", "Edvin", ResidentJob.Farmer, "Mill-wind"),
            new Definition("Guest_m_1.001_0", "Haldor", ResidentJob.Resident)
        };

        private static readonly string[] Garments =
        {
            "Cube.000_0", "Guest_f_1.001_0", "Guest_f_2.001_0", "Guest_f_4.001_0", "queen_posed.001_0"
        };

        private static readonly int[] Armed = { 28, 35, 37, 39, 42, 43, 44, 45, 48, 50, 176, 178, 179, 180, 181, 182, 2 };
        private static readonly int[] Fallen = { 38, 41, 47, 177, 3 };

        [Serializable] private sealed class Entry
        {
            public string mesh, classification, rig, disposition, name, job, home, work, note;
            public float bodyHeight;
            public bool routeVerified, deformationVerified;
            public Vector3 spawn, homePoint, workPoint, socialPoint;
        }

        [Serializable] private sealed class Census
        {
            public string scene, backup, generatedMeshes, error;
            public int mapRenderers, nativeSkins, nativeAnimationClips, humans, living, installed, unresolved, fallen;
            public bool saved, protectedFilesVerified;
            public List<Entry> figures = new List<Entry>();
        }

        [Serializable] private sealed class Policy { public PolicyEntry[] entries; }
        [Serializable] private sealed class PolicyEntry { public string meshName, role; }

        [MenuItem(Menu + "1 - Prepare All Residents")]
        private static void Prepare()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene = SceneManager.GetActiveScene();
            var report = new Census { scene = scene.path };
            string output = null;
            GameObject root = null;
            bool sceneModified = false;
            var changed = new List<(Renderer renderer, bool enabled)>();
            try
            {
                if (scene.path != ScenePath || scene.isDirty || SceneManager.sceneCount != 1)
                    throw new InvalidOperationException("Open only FloatingIslandGameplay and save its changes before preparing residents.");
                var map = FindRoot(scene, "IssumTown");
                var player = FindRoot(scene, "Player_IslandSurvivor_IssumFPS");
                if (map == null || player == null || player.GetComponentInChildren<Camera>(true) == null)
                    throw new InvalidOperationException("The Issum map or its existing FPS Player could not be found.");
                var surface = FindRoot(scene, "Navigation_WalkableOnly")?.GetComponent<NavMeshSurface>();
                if (surface == null || surface.navMeshData == null)
                    throw new InvalidOperationException("The walkable NavMeshSurface has no baked navigation.");
                var reference = SketchfabIslandFiles.VerifySource();
                var hashes = SketchfabIslandFiles.Snapshot(reference)
                    .Concat(ProtectedPaths.Select(p => new FileHash { path = p, sha256 = SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(p)) }))
                    .ToArray();
                var renderers = map.GetComponentsInChildren<Renderer>(true);
                var meshes = renderers.Where(r => SketchfabIslandFiles.MeshOf(r) != null).ToArray();
                var byName = meshes.ToLookup(r => SketchfabIslandFiles.MeshOf(r).name, StringComparer.Ordinal);
                report.mapRenderers = meshes.Length;
                report.nativeSkins = map.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
                report.nativeAnimationClips = AnimationUtility.GetAnimationClips(map).Length;
                foreach (var definition in Candidates)
                    report.figures.Add(CensusEntry(byName, definition.mesh, definition.role.ToString(), "Evaluating"));
                foreach (string name in Garments)
                    report.figures.Add(CensusEntry(byName, name, "Living civilian or court figure",
                        "Static: authored foot, garment and accessory weights plus walking clips required"));
                foreach (int index in Armed)
                    report.figures.Add(CensusEntry(byName, Viking(index), "Living-appearing armed figure",
                        "Static: baked asymmetric pose or equipment; needs an original-character skeleton, skin weights and neutral locomotion"));
                foreach (int index in Fallen)
                    report.figures.Add(CensusEntry(byName, Viking(index), "Prone / fallen, condition unknown",
                        "Excluded from autonomous residents"));
                report.humans = report.figures.Count(e => e.rig != "Missing");
                report.fallen = report.figures.Count(e => e.rig != "Missing" && e.classification.StartsWith("Prone"));
                report.living = report.humans - report.fallen;

                Physics.SyncTransforms();
                var policy = JsonUtility.FromJson<Policy>(File.ReadAllText(SketchfabIslandFiles.FullPath(SketchfabIslandFiles.ToolFolder + "/Stage15Classification.json")));
                var walkable = new HashSet<string>(policy.entries.Where(e => e.role == "Walkable").Select(e => e.meshName));
                var ground = map.GetComponentsInChildren<MeshCollider>(false)
                    .Where(c => c.enabled && !c.isTrigger && c.sharedMesh != null && walkable.Contains(c.sharedMesh.name)).ToArray();
                var blockers = new HashSet<Collider>(map.GetComponentsInChildren<BoxCollider>(false).Where(c => c.enabled && !c.isTrigger));
                var settings = NavMesh.GetSettingsByID(surface.agentTypeID);
                var dimensions = IssumCalibrationTools.ForMap(map);
                settings.agentRadius = dimensions.radius;
                settings.agentHeight = dimensions.height;
                root = FindRoot(scene, SimulationName);
                var existingSimulation = root == null ? null : root.GetComponent<IssumResidentSimulation>();
                if (root != null && (existingSimulation == null || existingSimulation.residents == null ||
                    existingSimulation.residents.Any(r => r == null || r.original == null || r.original.enabled ||
                        r.agent == null || r.motion == null || r.home == null || r.work == null || r.social == null)))
                    throw new InvalidDataException("The existing resident setup has invalid references. No scene changes were made.");
                var installed = existingSimulation == null ? new List<IssumResident>() : existingSimulation.residents.ToList();
                var planner = new ResidentPlanner(ground, blockers, settings, installed.Select(r => r.transform.position));
                var plans = new List<(Definition definition, Entry entry, Renderer source, ResidentPlanner.Plan plan)>();
                for (int index = 0; index < Candidates.Length; index++)
                {
                    var definition = Candidates[index];
                    var entry = report.figures[index];
                    var source = byName[definition.mesh].SingleOrDefault();
                    if (source == null) continue;
                    var current = installed.SingleOrDefault(r => r.sourceMesh == definition.mesh);
                    if (current != null)
                    {
                        FillInstalled(entry, current);
                        continue;
                    }
                    var plan = planner.Create(source, definition.landmark, meshes, out string diagnosis);
                    entry.note = diagnosis;
                    if (plan == null) { entry.disposition = "Static: no distinct supported spawn or complete home/work/social routes"; continue; }
                    plans.Add((definition, entry, source, plan));
                }

                report.installed = installed.Count;
                report.unresolved = report.living - report.installed;
                float agentRadius = settings.agentRadius * .93f;
                bool agentsNeedRepair = installed.Any(r => Mathf.Abs(r.agent.baseOffset) > .0001f ||
                    Mathf.Abs(r.agent.radius - agentRadius) > .0001f);
                if (plans.Count == 0 && existingSimulation != null && !agentsNeedRepair)
                {
                    report.protectedFilesVerified = SketchfabIslandFiles.Changed(hashes).Length == 0;
                    report.saved = true;
                    Write("PreparationLast.json", report);
                    Debug.Log($"Issum Residents: {report.installed}/{report.living} installed. No new placements passed. See PreparationLast.json.");
                    return;
                }
                string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
                string folder = SketchfabIslandFiles.FullPath(ReportPath);
                Directory.CreateDirectory(folder);
                string backup = Path.Combine(folder, "FloatingIslandGameplay.before-" + stamp + ".unity.bak");
                File.Copy(SketchfabIslandFiles.FullPath(ScenePath), backup, false);
                report.backup = backup;
                output = SketchfabIslandFiles.OutputBase + "/IssumResidentMeshes_" + stamp;
                SketchfabIslandFiles.EnsureAssetFolder(output);
                report.generatedMeshes = output;
                sceneModified = true;
                if (root == null) root = new GameObject(SimulationName);
                var simulation = existingSimulation != null ? existingSimulation : root.AddComponent<IssumResidentSimulation>();
                simulation.player = player.transform;
                simulation.ground = ground;
                foreach (var resident in installed) ConfigureFootprint(resident.agent, resident.motion.bodyHeight, agentRadius);
                foreach (var item in plans)
                {
                    var actor = new GameObject(item.definition.name);
                    actor.transform.SetParent(root.transform, false);
                    actor.transform.position = item.plan.spawn;
                    try
                    {
                        var motion = IssumResidentRig.Create(item.source, actor, output);
                        var resident = actor.AddComponent<IssumResident>();
                        var agent = actor.AddComponent<NavMeshAgent>();
                        agent.agentTypeID = surface.agentTypeID;
                        ConfigureFootprint(agent, motion.bodyHeight, agentRadius);
                        agent.speed = motion.bodyHeight * 1.8f;
                        agent.acceleration = agent.speed * 5f;
                        agent.angularSpeed = 520f;
                        agent.stoppingDistance = .045f;
                        agent.avoidancePriority = 25 + installed.Count * 5;
                        agent.autoTraverseOffMeshLink = false;
                        resident.identity = "issum:" + item.definition.mesh;
                        resident.displayName = item.definition.name;
                        resident.sourceMesh = item.definition.mesh;
                        resident.job = item.plan.specialist || item.definition.role == ResidentJob.Guard ? item.definition.role : ResidentJob.Resident;
                        resident.nightShift = resident.job == ResidentJob.Guard && item.definition.night;
                        resident.scheduleOffset = installed.Count * 15;
                        resident.original = item.source;
                        resident.homeLabel = item.plan.homeLabel;
                        resident.workLabel = item.plan.workLabel;
                        resident.home = Marker(root.transform, resident.displayName + " • Home", item.plan.home);
                        resident.work = Marker(root.transform, resident.displayName + " • Work", item.plan.work);
                        resident.social = Marker(root.transform, resident.displayName + " • Social", item.plan.social);
                        resident.patrol = resident.job == ResidentJob.Guard ? resident.social : null;
                        resident.agent = agent;
                        resident.motion = motion;
                        changed.Add((item.source, item.source.enabled));
                        item.source.enabled = false;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(item.source);
                        installed.Add(resident);
                        FillInstalled(item.entry, resident);
                        if (item.definition.landmark != null && !item.plan.specialist)
                            item.entry.note += " Requested landmark not reachable within this district; assigned a local activity instead.";
                    }
                    catch (InvalidDataException error)
                    {
                        Object.DestroyImmediate(actor);
                        item.entry.disposition = "Static: " + error.Message;
                    }
                }
                simulation.residents = installed.ToArray();
                report.installed = installed.Count;
                report.unresolved = report.living - report.installed;
                report.protectedFilesVerified = SketchfabIslandFiles.Changed(hashes).Length == 0;
                if (!report.protectedFilesVerified || installed.Count == 0)
                    throw new InvalidDataException("No eligible residents or a protected file changed. Scene has not been saved.");
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the gameplay scene.");
                report.saved = true;
            }
            catch (Exception error)
            {
                report.error = error.ToString();
                if (!report.saved && sceneModified)
                {
                    foreach (var item in changed)
                    {
                        item.renderer.enabled = item.enabled;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(item.renderer);
                    }

                    if (output != null) AssetDatabase.DeleteAsset(output);
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }
                Debug.LogError("Issum preparation: " + error.Message);
            }
            Write("PreparationLast.json", report);
            if (report.saved) Debug.Log($"Issum Residents: {report.installed}/{report.living} installed. See PreparationLast.json.");
        }

        private static void ConfigureFootprint(NavMeshAgent agent, float height, float radius)
        {
            agent.height = height;
            agent.radius = radius;
            agent.baseOffset = 0f;
        }

        private static void FillInstalled(Entry entry, IssumResident resident)
        {
            entry.name = resident.displayName;
            entry.job = resident.job.ToString();
            entry.home = resident.homeLabel;
            entry.work = resident.workLabel;
            entry.bodyHeight = resident.motion.bodyHeight;
            entry.spawn = resident.transform.position;
            entry.homePoint = resident.home.position;
            entry.workPoint = resident.work.position;
            entry.socialPoint = resident.social.position;
            entry.deformationVerified = true;
            entry.routeVerified = true;
            entry.disposition = "Installed: native appearance, derived foot rig";
        }

        internal static void Write(string filename, object report)
        {
            string directory = SketchfabIslandFiles.FullPath(ReportPath);
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, filename), JsonUtility.ToJson(report, true));
        }

        internal static GameObject FindRoot(Scene scene, string name)
        {
            return scene.GetRootGameObjects().SingleOrDefault(g => g.name == name);
        }

        private static Transform Marker(Transform root, string name, Vector3 position)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(root, false);
            marker.position = position;
            return marker;
        }

        private static string Viking(int number) => $"VikingShipObjects.{number:000}_0";

        private static Entry CensusEntry(ILookup<string, Renderer> byName, string mesh, string classification, string disposition)
        {
            var renderer = byName[mesh].SingleOrDefault();
            return new Entry
            {
                mesh = mesh, classification = classification, disposition = renderer == null ? "Missing" : disposition,
                rig = renderer == null ? "Missing" : renderer is SkinnedMeshRenderer ? "Skin" : "Static mesh"
            };
        }
    }
}





