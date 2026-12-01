using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static class IssumInteriorUpgrade
    {
        internal const string ScenePath = "Assets/Scenes/FloatingIslandGameplay.unity";
        internal const string Menu = "Tools/Floating Island Defense/Interiors/";
        internal const string RootName = "Issum Furnished Interiors";
        internal const string ReportFolder = "SketchfabReports/IssumInteriors";

        [Serializable] private sealed class Result
        {
            public bool saved, protectedFilesUnchanged;
            public int houses, twoFloorHouses, castleEntrances, outsideColliders;
            public string backup, error;
            public List<string> locations = new List<string>();
            public List<string> unavailable = new List<string>();
        }

        [MenuItem(Menu + "1 - Install Furnished Interiors")]
        internal static void Install()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open the saved FloatingIslandGameplay scene by itself.");
            var roots = scene.GetRootGameObjects();
            var previousRoot = roots.SingleOrDefault(g => g.name == RootName);
            var map = roots.Single(g => g.name == "IssumTown");
            var interaction = Object.FindObjectsByType<IssumDoorInteraction>().Single();
            var capsule = interaction.capsule;
            var source = SketchfabIslandFiles.VerifySource();
            var protectedFiles = SketchfabIslandFiles.Snapshot(source).Concat(new[] {
                "Assets/Scenes/IslandSurvivalMain.unity", "Assets/Scenes/SketchfabIslandTest.unity",
                "ProjectSettings/GraphicsSettings.asset"
            }.Select(path => new FileHash { path = path, sha256 = SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(path)) })).ToArray();

            var report = new Result();
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            string folder = SketchfabIslandFiles.OutputBase + "/FurnishedInteriors_" + stamp;
            report.backup = SketchfabIslandFiles.FullPath(ReportFolder + "/FloatingIslandGameplay.before-" + stamp + ".unity.bak");
            Directory.CreateDirectory(Path.GetDirectoryName(report.backup));
            File.Copy(SketchfabIslandFiles.FullPath(ScenePath), report.backup);

            try
            {
                SketchfabIslandFiles.EnsureAssetFolder(folder);
                var root = new GameObject(RootName).transform;
                var allFilters = map.GetComponentsInChildren<MeshFilter>();
                var houses = allFilters.Where(f => f.sharedMesh != null && IsHouse(f.sharedMesh.name))
                    .OrderBy(f => f.sharedMesh.name, StringComparer.Ordinal).ToArray();
                if (houses.Length != IssumInteriorDesign.HouseUses.Length)
                    throw new InvalidDataException("House geometry differs from the audited island.");
                var previousDoors = interaction.doors.Where(d => d != null).ToDictionary(d => d.name);
                var missing = new HashSet<string>(houses.Select(f => f.sharedMesh.name).Where(name => !previousDoors.ContainsKey(name)));
                var audit = new List<IssumDoorBuilder.Audit>();
                var doorRoot = roots.SingleOrDefault(g => g.name == "Issum Additional Entrances")?.transform;
                if (missing.Count > 0 && doorRoot == null) doorRoot = new GameObject("Issum Additional Entrances").transform;
                foreach (var door in IssumDoorBuilder.Build(map, doorRoot, folder, capsule, audit, true, missing, true))
                    previousDoors.Add(door.name, door);
                interaction.doors = previousDoors.Values.ToArray();
                Physics.SyncTransforms();

                var design = new IssumInteriorDesign(folder);
                for (int i = 0; i < houses.Length; i++)
                {
                    var filter = houses[i];
                    string name = filter.sharedMesh.name;
                    if (!previousDoors.TryGetValue(name, out var door))
                    {
                        report.unavailable.Add(name + ": " + audit.FirstOrDefault(a => a.mesh == name)?.status);
                        continue;
                    }
                    var portal = door.GetComponent<IssumRoomEntrance>();
                    Vector3 exterior;
                    float approach = .27f;
                    if (portal != null && portal.islandReturn != null) { exterior = portal.islandReturn.position; if (portal.Upgraded) approach = portal.approachDistance; }
                    else if (!FindExterior(door, capsule, out exterior, out approach))
                    {
                        report.unavailable.Add(name + ": no supported approach found");
                        continue;
                    }
                    bool two = !name.StartsWith("House_4", StringComparison.Ordinal);
                    var layout = design.House(root, door, i, two, name.StartsWith("House_2", StringComparison.Ordinal) || !two);
                    Link(design, portal, door, capsule, layout.room, layout.room, exterior,
                        Mathf.Clamp(approach, .27f, .67f), IssumInteriorDesign.HouseUses[i]);
                    report.houses++;
                    if (two) report.twoFloorHouses++;
                    report.locations.Add(name + " — " + IssumInteriorDesign.HouseUses[i]);
                }

                var gates = previousDoors.Values.Where(d => d.second != null).OrderBy(d => d.name, StringComparer.Ordinal).ToArray();
                if (gates.Length != 4) throw new InvalidDataException("Expected four installed castle gates.");
                var hall = design.Castle(root, gates);
                for (int i = 0; i < gates.Length; i++)
                {
                    var door = gates[i];
                    if (!FindExterior(door, capsule, out var exterior, out float approach))
                    {
                        report.unavailable.Add(door.name + ": no supported approach found");
                        continue;
                    }
                    Link(design, door.GetComponent<IssumRoomEntrance>(), door, capsule, hall.room, hall.room.Find("Arch " + (i + 1)),
                        exterior, approach, "Đại sảnh lâu đài");
                    report.castleEntrances++;
                }
                if (previousRoot != null && !previousRoot.GetComponentsInChildren<IssumDoor>(true).Any()) Object.DestroyImmediate(previousRoot);
                report.outsideColliders = AddOutsideCollisions(allFilters, capsule);
                report.protectedFilesUnchanged = SketchfabIslandFiles.Changed(protectedFiles).Length == 0;
                if (report.houses < 27 || report.castleEntrances == 0 || !report.protectedFilesUnchanged)
                    throw new InvalidDataException("Interior checks failed before the scene could be saved.");

                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save FloatingIslandGameplay.");
                report.saved = true;
            }
            catch (Exception err)
            {
                report.error = err.ToString();
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                Debug.LogError(report.error);
            }
            Write("InstallLast.json", report);
            if (report.saved)
                Debug.Log($"Issum interiors installed: {report.houses} houses, {report.castleEntrances} castle gates, {report.outsideColliders} exterior colliders.");
        }

        private static bool IsHouse(string name) => name.StartsWith("House_", StringComparison.Ordinal) &&
            name.Length > 8 && name[6] >= '1' && name[6] <= '4' && name[7] == '_';

        private static void Link(IssumInteriorDesign design, IssumRoomEntrance portal, IssumDoor door,
            CharacterController capsule, Transform room, Transform frame, Vector3 exterior, float reach, string style)
        {
            if (portal == null) portal = door.gameObject.AddComponent<IssumRoomEntrance>();
            if (portal.room != null && portal.room != room) Object.DestroyImmediate(portal.room.gameObject);
            portal.door = door;
            portal.player = capsule;
            portal.room = room;
            if (portal.islandReturn == null) portal.islandReturn = IssumInteriorDesign.Node(door.transform, "Outside threshold");
            portal.islandReturn.position = exterior;
            portal.approachDistance = reach;
            portal.roomStyle = style;
            design.Connect(portal, frame, door.second == null ? .55f : Mathf.Max(.56f,door.targetZone.size.x*.9f),
                door.second == null ? .78f : Mathf.Max(.81f,door.targetZone.size.y));
            EditorUtility.SetDirty(portal);
        }

        private static bool FindExterior(IssumDoor door, CharacterController capsule, out Vector3 exterior, out float approach)
        {
            foreach (float distance in new[] { .23f,.29f,.36f,.45f,.54f,.64f,.75f,.85f })
            {
                var p = door.threshold + door.outward * distance;
                foreach (var hit in Physics.RaycastAll(p+Vector3.up*.44f, Vector3.down, .98f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => h.normal.y > .55f).OrderBy(h => Mathf.Abs(h.point.y - door.threshold.y)))
                {
                    if (Mathf.Abs(hit.point.y - door.threshold.y) > .37f) continue;
                    float r = capsule.radius, h = capsule.height;
                    p.y = hit.point.y + .019f;
                    if (Physics.CheckCapsule(p+Vector3.up*(r+.018f),p+Vector3.up*(h-r),r*.92f,~0,QueryTriggerInteraction.Ignore)) continue;
                    exterior = p;
                    approach = Mathf.Clamp(distance - .055f, .24f, .62f);
                    return true;
                }
            }
            exterior = default;
            approach = 0;
            return false;
        }

        private static int AddOutsideCollisions(MeshFilter[] filters, CharacterController capsule)
        {
            int count = 0;
            foreach (var filter in filters)
            {
                var mesh = filter.sharedMesh;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (mesh == null || renderer == null || !renderer.enabled ||
                    filter.GetComponentInParent<Rigidbody>() != null) continue;
                string name = mesh.name.ToLowerInvariant();
                bool tree = name.StartsWith("mff_tree_") || name.StartsWith("tree9");
                bool obstacle = name.StartsWith("bench.") || name.StartsWith("stall2.") ||
                    name.StartsWith("treetrunk.") || name.StartsWith("mff_stone_mossy_") ||
                    name.StartsWith("mff_stone_0.") || name.StartsWith("rock_1_ao") || name.StartsWith("castle-lattice");
                Bounds bounds = renderer.bounds;
                if (!tree && (!obstacle || bounds.size.y < capsule.stepOffset * 1.25f)) continue;
                if (filter.GetComponents<Collider>().Any(c => c.enabled)) { count++; continue; }
                if (tree)
                {
                    Bounds local = mesh.bounds;
                    var trunk = filter.gameObject.AddComponent<CapsuleCollider>();
                    trunk.direction = 1;
                    trunk.height = local.size.y * .44f;
                    trunk.radius = Mathf.Min(local.size.x, local.size.z) * .105f;
                    trunk.center = new Vector3(local.center.x, local.min.y + trunk.height*.5f, local.center.z);
                }
                else
                {
                    var collider = filter.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = mesh;
                }
                count++;
            }
            return count;
        }

        internal static void Write(string file, object report)
        {
            string directory = SketchfabIslandFiles.FullPath(ReportFolder);
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, file), JsonUtility.ToJson(report, true));
        }
    }
}



