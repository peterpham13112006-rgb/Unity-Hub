using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FloatingIslandDefense.Residents;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FloatingIslandDefense.EditorTools
{
    [InitializeOnLoad]
    internal static class IssumTownTools
    {
        private const string ScenePath = "Assets/Scenes/FloatingIslandGameplay.unity";
        private const string Root = "Issum Town Features";
        private const string Menu = "Tools/Floating Island Defense/Issum Town/";
        private const string Session = "IssumTownValidation";
        private static float until;
        private static Runtime result;

        [Serializable] private sealed class InstallReport
        {
            public string backup, generatedAssets, error;
            public bool saved, protectedFilesVerified;
            public int doors, gates, houses, entries, houseEntries, minimapMarkers, residents;
            public List<IssumDoorBuilder.Audit> audit = new List<IssumDoorBuilder.Audit>();
        }

        [Serializable] private sealed class Runtime
        {
            public bool played, finished, fpsCamera, singleAudio, minimapRendered, mapPositionTracks, layoutsValid;
            public int errors, doorCount, doorTargeted, doorClosedPassageBlocked, doorOpenedPassageClear, doorRotated, doorClosed, rangeWorks;
            public int npcCount, npcMoving, npcAnimated, npcArrivals, npcUnsupported, npcRouteRejected;
            public float elapsed, averageFps;
            public List<string> messages = new List<string>();
            public List<string> doorDetails = new List<string>();
            public List<string> npcDetails = new List<string>();
        }

        static IssumTownTools() { EditorApplication.playModeStateChanged += OnPlayState; }

        [MenuItem(Menu + "1 - Install Doors and Minimap")]
        private static void Install()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene = SceneManager.GetActiveScene();
            var result = new InstallReport();
            GameObject features = null;
            try
            {
                if (scene.path != ScenePath || scene.isDirty || SceneManager.sceneCount != 1)
                    throw new InvalidOperationException("Open the saved FloatingIslandGameplay scene by itself, outside Play Mode.");
                if (Find(scene, Root) != null) { Debug.Log("Issum Town is already installed. Run its Play Mode validation."); return; }
                var map = Find(scene, "IssumTown");
                var player = Find(scene, "Player_IslandSurvivor_IssumFPS");
                var camera = player?.GetComponentInChildren<Camera>(true);
                var capsule = player?.GetComponent<CharacterController>();
                var sim = Find(scene, "Issum Residents")?.GetComponent<IssumResidentSimulation>();
                if (map == null || camera == null || capsule == null || sim == null)
                    throw new InvalidDataException("Missing Issum, player camera, capsule, or installed residents.");
                var source = SketchfabIslandFiles.VerifySource();
                var hashes = SketchfabIslandFiles.Snapshot(source).Concat(new[] { "Assets/Scenes/IslandSurvivalMain.unity",
                    "Assets/Scenes/SketchfabIslandTest.unity", "ProjectSettings/GraphicsSettings.asset" }
                    .Select(p => new FileHash { path = p, sha256 = SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(p)) })).ToArray();
                string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
                result.backup = SketchfabIslandFiles.FullPath("SketchfabReports/IssumTown/FloatingIslandGameplay.before-" + stamp + ".unity.bak");
                Directory.CreateDirectory(Path.GetDirectoryName(result.backup));
                File.Copy(SketchfabIslandFiles.FullPath(ScenePath), result.backup);
                result.generatedAssets = SketchfabIslandFiles.OutputBase + "/IssumTown_" + stamp;
                SketchfabIslandFiles.EnsureAssetFolder(result.generatedAssets);
                features = new GameObject(Root);
                var minimap = IssumMinimapBuilder.Build(map, player.transform, features, result.generatedAssets);
                var doors = IssumDoorBuilder.Build(map, features.transform, result.generatedAssets, capsule, result.audit);
                if (doors.Length == 0) throw new InvalidDataException("No authored door masks matched the saved scene.");
                var input = player.AddComponent<IssumDoorInteraction>();
                input.view = camera;
                input.capsule = capsule;
                input.doors = doors;
                sim.startingMinute = 505f;
                sim.minutesPerSecond = 4f;
                result.doors = doors.Length;
                result.gates = result.audit.Count(d => d.gate && d.installed);
                result.houses = result.doors - result.gates;
                result.entries = result.audit.Count(d => d.usablePassage);
                result.houseEntries = result.audit.Count(d => !d.gate && d.usablePassage);
                result.minimapMarkers = minimap.points.Length;
                result.residents = sim.residents.Length;
                result.protectedFilesVerified = SketchfabIslandFiles.Changed(hashes).Length == 0;
                if (!result.protectedFilesVerified) throw new InvalidDataException("Protected source files changed.");
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save FloatingIslandGameplay.");
                result.saved = true;
                Debug.Log($"Issum Town saved: {result.houses} house leaves, {result.gates} gates, {result.entries} verified passages.");
            }
            catch (Exception error)
            {
                result.error = error.ToString();
                if (features != null)
                {
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                    if (result.generatedAssets != null) AssetDatabase.DeleteAsset(result.generatedAssets);
                }
                Debug.LogError(result.error);
            }
            Write("InstallLast.json", result);
        }

        [MenuItem(Menu + "2 - Validate in Play Mode")]
        private static void Validate()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty || Find(scene, Root) == null)
                throw new InvalidOperationException("Open the saved, installed FloatingIslandGameplay scene.");
            SessionState.SetBool(Session, true);
            EditorApplication.EnterPlaymode();
        }

        private static float start;
        private static int frame;
        private static void OnPlayState(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Session, false))
            {
                result = new Runtime { played = true };
                start = Time.unscaledTime;
                until = start + 75f;
                frame = Time.frameCount;
                Application.logMessageReceived += Log;
                EditorApplication.update += Observe;
                EditorApplication.delayCall += CheckFeatures;
            }
            if (state == PlayModeStateChange.ExitingPlayMode && SessionState.GetBool(Session, false))
            {
                SessionState.EraseBool(Session);
                Application.logMessageReceived -= Log;
                EditorApplication.update -= Observe;
                if (result != null) Write("PlayLast.json", result);
            }
        }

        private static void CheckFeatures()
        {
            if (!EditorApplication.isPlaying || result == null) return;
            try
            {
                var scene = SceneManager.GetActiveScene();
                var map = Find(scene, Root).GetComponent<IssumMinimap>();
                var player = map.player;
                var input = player.GetComponent<IssumDoorInteraction>();
                var capsule = input.capsule;
                result.fpsCamera = input.view.isActiveAndEnabled && !input.view.orthographic && input.view.CompareTag("MainCamera");
                result.singleAudio = ObjectCount<AudioListener>(scene) == 1;
                var tex = map.island;
                result.minimapRendered = tex != null && tex.width == 512 && tex.GetPixels32().Where(c => c.a > 230).Distinct().Take(20).Count() == 20;
                result.mapPositionTracks = map.PositionFor(player.position + Vector3.forward).y < map.PositionFor(player.position).y &&
                    map.PositionFor(player.position + Vector3.right).x > map.PositionFor(player.position).x;
                result.layoutsValid = new[] { new Vector2Int(800, 600), new Vector2Int(1920, 1080), new Vector2Int(2560, 1080) }
                    .All(s => { Rect r = IssumMinimap.Layout(s.x, s.y); return r.y > 0 && r.xMax < s.x && r.x > s.x * .67f && r.height == r.width; });

                result.doorCount = input.doors.Length;
                foreach (var door in input.doors)
                {
                    Vector3 center = door.targetZone.bounds.center;
                    Vector3 right = door.transform.right;
                    bool aimed = new[] { .36f, .56f, .76f }.Any(distance => new[] { -.14f, 0f, .14f }
                        .Any(lateral => new[] { -1f, 1f }.Any(side =>
                        {
                            Vector3 eye = center + door.outward * (side * distance) + right * lateral;
                            return input.FindDoor(new Ray(eye, (center - eye).normalized)) == door;
                        })));
                    if (aimed) result.doorTargeted++;
                    if (input.FindDoor(new Ray(center + door.outward * (input.range + .35f), -door.outward)) != door) result.rangeWorks++;
                    if (door.throughPassage && !ClearOpening(door, capsule)) result.doorClosedPassageBlocked++;
                    var before = door.first.localRotation;
                    bool toggled = door.TryToggle(null);
                    door.Advance(1f);
                    Physics.SyncTransforms();
                    bool rotated = toggled && door.IsOpen && Quaternion.Angle(before, door.first.localRotation) > 70f;
                    if (rotated) result.doorRotated++;
                    if (door.throughPassage && ClearOpening(door, capsule)) result.doorOpenedPassageClear++;
                    door.TryToggle(null);
                    door.Advance(1f);
                    Physics.SyncTransforms();
                    if (!door.IsOpen && Quaternion.Angle(before, door.first.localRotation) < 1f) result.doorClosed++;
                    result.doorDetails.Add($"{door.name}: targeted={aimed}, swing={rotated}, supported passage={door.throughPassage}");
                }
                Write("PlayLast.json", result);
            }
            catch (Exception error) { result.errors++; result.messages.Add(error.ToString()); }
        }

        private static bool ClearOpening(IssumDoor door, CharacterController capsule)
        {
            float r = capsule.radius * .91f, h = capsule.height;
            Vector3 p = door.threshold;
            var floorRay = new Ray(p + Vector3.up * h * .43f, Vector3.down);
            if (Physics.Raycast(floorRay, out RaycastHit hit, h * .8f, ~0, QueryTriggerInteraction.Ignore) && hit.normal.y > .55f)
                p.y = hit.point.y;
            return !Physics.CheckCapsule(p + Vector3.up * (r + .034f), p + Vector3.up * (h - r + .018f), r, ~0, QueryTriggerInteraction.Ignore);
        }

        private static int ObjectCount<T>(Scene scene) where T : Behaviour =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>()).Count(x => x.isActiveAndEnabled);

        private static void Observe()
        {
            if (!EditorApplication.isPlaying || result == null) return;
            float now = Time.unscaledTime;
            if (now < until) return;
            var simulation = Find(SceneManager.GetActiveScene(), "Issum Residents")?.GetComponent<IssumResidentSimulation>();
            if (simulation != null)
            {
                var actors = simulation.residents;
                result.npcCount = actors.Length;
                result.npcMoving = actors.Count(a => a.distanceTravelled > .15f);
                result.npcAnimated = actors.Count(a => a.motion.animatedFrames > 0);
                result.npcArrivals = actors.Count(a => a.workVisits > 0);
                result.npcUnsupported = actors.Sum(a => a.unsupportedSamples);
                result.npcRouteRejected = actors.Sum(a => a.rejectedPaths);
                foreach (var a in actors)
                    result.npcDetails.Add($"{a.displayName}: {a.distanceTravelled:F2} m, {a.motion.animatedFrames} animated frames, {a.workVisits} arrivals, {a.workCycles} work cycles, {a.unsupportedSamples} rejected ground samples near {a.lastUnsupportedPosition:F2}");
            }
            result.elapsed = now - start;
            result.averageFps = (Time.frameCount - frame) / result.elapsed;
            result.finished = true;
            Write("PlayLast.json", result);
            Debug.Log($"Issum Town validation: {result.npcMoving}/{result.npcCount} moving; {result.doorRotated}/{result.doorCount} doors rotated; minimap visible data: {result.minimapRendered}. See PlayLast.json.");
            EditorApplication.ExitPlaymode();
        }

        private static void Log(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            result.errors++;
            if (result.messages.Count < 20) result.messages.Add(message);
        }

        private static GameObject Find(Scene scene, string name) => scene.GetRootGameObjects().SingleOrDefault(g => g.name == name);

        private static void Write(string file, object payload)
        {
            string folder = SketchfabIslandFiles.FullPath("SketchfabReports/IssumTown");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, file), JsonUtility.ToJson(payload, true));
        }
    }
}


