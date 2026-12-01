using System;
using System.IO;
using System.Linq;
using FloatingIslandDefense.Residents;
using IslandLife;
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
    [InitializeOnLoad]
    internal static partial class FirstDayTools
    {
        private const string Menu = "Tools/Island Life/First Day/";
        private const string Test = "IslandLife.FirstDay.Test";
        private const string Reports = "SketchfabReports/FirstDay";
        private const string Playable = "Assets/Scenes/IslandLifePlayable.unity";
        private const string SaveKey = "IslandLife.Playable.FirstDay.v1";
        private static FirstDay quest;
        private static CharacterController capsule;
        private static double timeout;
        private static int errors;
        private static float fishingAttempt;
        private static int caught;
        private static bool restored;
        private static bool treasureVerified;

        [MenuItem(Menu + "0 - Open IslandLifePlayable")]
        private static void OpenPlayable()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            if (SceneManager.GetActiveScene().isDirty) throw new InvalidOperationException("Save the current scene first.");
            var scene = EditorSceneManager.OpenScene(Playable, OpenSceneMode.Single);
            var day = Object.FindObjectsByType<FirstDay>().Single();
            if (day.treasureChest != null) return;
            string path = File.ReadAllLines(SketchfabIslandFiles.FullPath("SketchfabReports/IssumHarbor/Install.txt"))[1];
            var wood = AssetDatabase.LoadAssetAtPath<Material>(path + "/Oak.mat");
            var brass = AssetDatabase.LoadAssetAtPath<Material>(path + "/Brass.mat");
            var chest = Node(day.notes.sites[3].transform,"Rương bí mật",new Vector3(.64f,0,.51f));
            Shape(chest,"Thân rương",PrimitiveType.Cube,new Vector3(0,.17f,0),new Vector3(.54f,.34f,.37f),wood);
            Shape(chest,"Viền vàng",PrimitiveType.Cube,new Vector3(0,.31f,0),new Vector3(.56f,.055f,.38f),brass);
            day.treasureChest = chest.gameObject;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Unable to save IslandLifePlayable.");
        }

        static FirstDayTools()
        {
            EditorApplication.playModeStateChanged += OnFinalPlayMode;
            EditorApplication.playModeStateChanged += state =>
            {
                if (!SessionState.GetBool(Test, false)) return;
                if (state == PlayModeStateChange.EnteredPlayMode) EditorApplication.delayCall += RunSequence;
                if (state == PlayModeStateChange.ExitingPlayMode) Cleanup();
            };
        }

        [MenuItem(Menu + "1 - Install First Day")]
        private static void Install()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != CoastalPhase.ScenePath || scene.isDirty || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open the saved IslandLifeCoastal scene alone.");
            var notes = Object.FindObjectsByType<CoastalFieldNotes>().Single();
            if (notes.GetComponent<FirstDay>() != null) return;
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            WriteReportFolder();
            File.Copy(SketchfabIslandFiles.FullPath(scene.path), SketchfabIslandFiles.FullPath(Reports + "/Coast.before-" + stamp + ".unity.bak"));
            try
            {
                var atmosphere = Object.FindObjectsByType<CoastalAtmosphere>().Single();
                if (atmosphere.townClock == null) throw new InvalidOperationException("The coastal clock is missing.");
                var harbor = notes.landingPoints[0];
                var spawn = notes.player.position;
                var filter = new NavMeshQueryFilter { areaMask = 1, agentTypeID = Object.FindObjectsByType<NavMeshSurface>().Single().agentTypeID };
                Physics.SyncTransforms();
                Vector3 guide = GroundNear(spawn - harbor.forward * 3.5f + harbor.right * 1.5f, spawn, filter);
                Vector3 dockmaster = GroundNear(harbor.position + harbor.forward * 3.8f + harbor.right * 1.6f, spawn, filter);
                var lighthouse = GameObject.Find("Hải đăng Bờ Hổ Phách").transform;
                Vector3 beacon = GroundNear(lighthouse.position + (harbor.position - lighthouse.position).normalized * 2f, spawn, filter);
                string harborReport = File.ReadAllLines(SketchfabIslandFiles.FullPath("SketchfabReports/IssumHarbor/Install.txt"))[1];
                var wood = AssetDatabase.LoadAssetAtPath<Material>(harborReport + "/Oak.mat");
                var iron = AssetDatabase.LoadAssetAtPath<Material>(harborReport + "/Trim.mat");
                var gold = AssetDatabase.LoadAssetAtPath<Material>(harborReport + "/Brass.mat");
                if (wood == null || iron == null || gold == null) throw new InvalidOperationException("Harbor materials are missing.");
                var root = new GameObject("Ngày đầu tiên • Nhiệm vụ").transform;
                var day = notes.gameObject.AddComponent<FirstDay>();
                day.notes = notes;
                day.atmosphere = atmosphere;
                day.minimap = Object.FindObjectsByType<IssumMinimap>().Single();
                var models = atmosphere.townClock.residents.Where(r => r != null && r.original != null &&
                    r.original.TryGetComponent<MeshFilter>(out var mesh) && mesh.sharedMesh != null).ToArray();
                if (models.Length == 0) throw new InvalidOperationException("No existing resident model found.");
                day.guide = Contact(root, "Người hướng dẫn", guide, models[0].original, spawn);
                day.dockmaster = Contact(root, "Quản cảng", dockmaster, models[models.Length - 1].original, harbor.position);
                Vector3[] anchors =
                {
                    spawn + harbor.forward * 5f + harbor.right * 2.45f,
                    new Vector3(-35.8f,5.84f,-12.4f),
                    spawn + harbor.forward * 13f - harbor.right * 2.5f
                };
                day.cargo = anchors.Select((anchor,index) =>
                {
                    var crate = Node(root,"Thùng hàng " + (index + 1),GroundNear(anchor,spawn,filter));
                    Shape(crate,"Thùng gỗ",PrimitiveType.Cube,Vector3.up*.25f,new Vector3(.55f,.50f,.52f),wood);
                    foreach(float x in new[]{-.16f,.16f})
                        Shape(crate,"Đai thùng",PrimitiveType.Cube,new Vector3(x,.25f,0),new Vector3(.075f,.52f,.54f),iron);
                    return crate;
                }).ToArray();
                day.discoveries = notes.sites.Take(3).Select(s => s.transform).ToArray();
                if (day.discoveries.Length != 3) throw new InvalidOperationException("Three discovery sites are required.");
                day.discoveryNames = new[] { "Trạm thảo mộc • Đảo Rừng", "Trạm quặng • Đảo Mỏ", "Kho hạt giống • Đảo Đồng Cỏ" };
                for (int i = 0; i < day.discoveries.Length; i++)
                    if (!CoastalPhase.Route(notes.landingPoints[i + 1].position, day.discoveries[i].position, filter))
                        throw new InvalidOperationException("Discovery route is blocked: " + day.discoveryNames[i]);
                day.beacon = Node(root,"Công tắc hải đăng",beacon);
                Shape(day.beacon,"Trụ công tắc",PrimitiveType.Cube,Vector3.up*.43f,new Vector3(.15f,.86f,.16f),iron);
                Shape(day.beacon,"Đèn hiệu",PrimitiveType.Sphere,Vector3.up*.92f,new Vector3(.24f,.24f,.24f),gold);
                day.beaconLight = Node(root,"Ánh đèn hải đăng",lighthouse.position + Vector3.up * 6.6f).gameObject.AddComponent<Light>();
                day.beaconLight.type = LightType.Point;
                day.beaconLight.range = 13;
                day.beaconLight.intensity = 8;
                day.beaconLight.color = new Color(1f,.68f,.29f);
                day.beaconLight.enabled = false;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the first day.");
                Debug.Log("First Day installed in IslandLifeCoastal.");
            }
            catch
            {
                EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
                throw;
            }
        }

        private static Transform Contact(Transform root,string name,Vector3 floor,Renderer original,Vector3 facing)
        {
            var contact = Node(root,name,floor);
            var visual = Node(contact,"Existing resident model");
            var mesh = original.GetComponent<MeshFilter>().sharedMesh;
            Vector3 scale = original.transform.lossyScale;
            visual.localScale = new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z));
            visual.rotation = original.transform.rotation;
            visual.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = visual.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = original.sharedMaterials;
            float height = renderer.bounds.size.y;
            if (height < .01f) throw new InvalidOperationException("Resident visual has no visible height.");
            visual.localScale *= .95f / height;
            visual.position += floor - new Vector3(renderer.bounds.center.x,renderer.bounds.min.y,renderer.bounds.center.z);
            Vector3 direction = Vector3.ProjectOnPlane(facing-floor,Vector3.up);
            if (direction.sqrMagnitude > .01f) contact.rotation = Quaternion.LookRotation(direction);
            return contact;
        }

        private static Vector3 GroundNear(Vector3 anchor, Vector3 from, NavMeshQueryFilter filter)
        {
            foreach (float radius in new[] { 0f,.6f,1.2f,2.1f,3.4f })
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = anchor + Quaternion.Euler(0,i*45,0) * Vector3.forward * radius;
                    if (!NavMesh.SamplePosition(p,out var sample,.9f,filter)) continue;
                    if (!Physics.Raycast(sample.position + Vector3.up*.36f,Vector3.down,out var hit,.75f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                        hit.point.y < SeaLevel + .14f || hit.normal.y < .70f ||
                        !CoastalPhase.Route(from,hit.point,filter)) continue;
                    if (Physics.CheckCapsule(hit.point + Vector3.up*.26f,hit.point + Vector3.up*.81f,.19f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                    return hit.point + Vector3.up*.025f;
                }
            throw new InvalidOperationException("No walkable quest site near " + anchor);
        }

        [MenuItem(Menu + "2 - Test First Day in Play Mode")]
        private static void StartTest()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            if (SceneManager.GetActiveScene().path != Playable ||
                Object.FindFirstObjectByType<FirstDay>() == null) throw new InvalidOperationException("Install First Day first.");
            SessionState.SetString(Test + ".Save",PlayerPrefs.GetString(SaveKey));
            PlayerPrefs.DeleteKey(SaveKey);
            SessionState.SetBool(Test,true);
            EditorApplication.EnterPlaymode();
        }

        private static void RunSequence()
        {
            errors = 0;
            restored = false;
            treasureVerified = false;
            Application.logMessageReceived += ObserveLog;
            try
            {
                quest = Object.FindObjectsByType<FirstDay>().Single();
                capsule = quest.notes.player.GetComponent<CharacterController>();
                Require(CoastalPhase.Supported(capsule.transform.position), "Spawn unsupported");
                Require(quest.atmosphere.playerView.isActiveAndEnabled && quest.minimap.island != null, "FPS or minimap unavailable");
                Require(!quest.Interact(quest.dockmaster), "Early delivery accepted");
                Visit(quest.guide);
                Require(quest.Interact(quest.guide), "Guide did not start the quest");
                for (int i = 0; i < quest.cargo.Length; i++)
                {
                    Visit(quest.cargo[i]);
                    Require(quest.Interact(quest.cargo[i]) && quest.Collected == i+1, "Wrong cargo progress");
                    Require(!quest.Interact(quest.cargo[i]), "Duplicate pickup accepted");
                }
                Visit(quest.dockmaster);
                Require(quest.Interact(quest.dockmaster) && quest.notes.Coins == FirstDay.Reward, "Wrong delivery reward");
                Require(quest.Interact(quest.dockmaster) && quest.notes.Coins == FirstDay.Reward &&
                    quest.State == FirstDay.Chapter.Fishing, "Rod was not granted or delivery rewarded twice");
                Visit(quest.notes.landingPoints[0]);
                Require(quest.Interact(quest.notes.landingPoints[0]), "Fishing did not start");
                Require(!quest.Interact(quest.notes.landingPoints[0]), "Early pull should fail");
                Require(quest.Interact(quest.notes.landingPoints[0]), "Retry after early pull failed");
                fishingAttempt = Time.time;
                caught = 0;
                timeout = EditorApplication.timeSinceStartup + 35;
                EditorApplication.update += AwaitFish;
            }
            catch (Exception ex) { Finish(ex.Message); }
        }

        private static void AwaitFish()
        {
            if (EditorApplication.timeSinceStartup >= timeout) { Finish("Fishing timed out"); return; }
            if (Time.time < fishingAttempt + 3.2f + caught) return;
            try
            {
                var pier = quest.notes.landingPoints[0];
                Require(quest.Interact(pier), "Fish was not landed");
                if (++caught == 1)
                {
                    EditorApplication.update -= AwaitFish;
                    EditorSceneManager.LoadSceneInPlayMode(Playable, new LoadSceneParameters(LoadSceneMode.Single));
                    EditorApplication.update += ResumeFishing;
                    return;
                }
                EditorApplication.update -= AwaitFish;
                Visit(quest.dockmaster);
                Require(quest.Interact(quest.dockmaster) && quest.notes.Coins == 70,"Fish sale failed");
                for (int i = 0; i < quest.discoveries.Length; i++)
                {
                    Require(quest.notes.Travel(i+1), "Ferry travel failed");
                    Visit(quest.discoveries[i]);
                    quest.ObserveDiscovery();
                    Require(quest.Visited == i+1, "Wrong discovery progress");
                }
                Require(quest.State == FirstDay.Chapter.Secret,"The treasure objective did not unlock");
                Visit(quest.beacon);
                Require(!quest.Interact(quest.beacon),"The beacon accepted a player before finding the treasure");
                Require(quest.notes.Travel(4),"Travel to the secret island failed");
                Require(quest.Objective == null, "Secret chest must not be revealed by a marker");
                Visit(quest.treasureChest.transform);
                Require(quest.Interact(quest.treasureChest.transform) && !quest.treasureChest.activeSelf &&
                    quest.State == FirstDay.Chapter.Guard,"The chest did not grant the item or unlock the final assignment");
                Require(!quest.Interact(quest.treasureChest.transform),"The chest could be opened twice");
                treasureVerified = true;
                Require(quest.notes.Travel(0), "Return to Issum failed");
                Visit(quest.dockmaster);
                Require(quest.Interact(quest.dockmaster) && quest.notes.Coins == 85,"Final assignment or discovery rewards failed");
                Visit(quest.beacon);
                quest.atmosphere.townClock.currentMinute = 900f;
                Require(quest.Interact(quest.beacon) && !quest.beaconLight.enabled,
                    "Daytime interaction must wait for night without lighting the beacon");
                Require(quest.Interact(quest.beacon) && quest.beaconLight.enabled, "Beacon failed");
                Require(!quest.Interact(quest.beacon), "Beacon accepted duplicate activation");
                timeout = EditorApplication.timeSinceStartup + 15;
                EditorApplication.update += AwaitEnding;
            }
            catch (Exception ex) { Finish(ex.Message); }
        }

        private static void ResumeFishing()
        {
            if (EditorApplication.timeSinceStartup >= timeout)
            {
                EditorApplication.update -= ResumeFishing;
                Finish("Could not reload saved progress");
                return;
            }
            var active = Object.FindAnyObjectByType<FirstDay>();
            if (active == null || active == quest || active.State == FirstDay.Chapter.Welcome) return;
            EditorApplication.update -= ResumeFishing;
            try
            {
                quest = active;
                capsule = quest.notes.player.GetComponent<CharacterController>();
                Require(quest.State == FirstDay.Chapter.Fishing && quest.Collected == 3 &&
                    quest.notes.Coins == 50, "Saved quest, cargo or wallet did not restore");
                Visit(quest.notes.landingPoints[0]);
                Require(quest.Interact(quest.notes.landingPoints[0]), "Second cast failed after reload");
                restored = true;
                fishingAttempt = Time.time;
                EditorApplication.update += AwaitFish;
            }
            catch (Exception ex) { Finish(ex.Message); }
        }

        private static void Visit(Transform point)
        {
            capsule.enabled = false;
            capsule.transform.position = point.position + Vector3.up*.04f;
            capsule.enabled = true;
            Physics.SyncTransforms();
        }

        private static void AwaitEnding()
        {
            if (quest != null && quest.State == FirstDay.Chapter.Complete)
                Finish(quest.atmosphere.Hour >= 18 && quest.notes.Coins == 110 && errors == 0
                    ? null : "Evening, final reward or runtime error check failed");
            else if (EditorApplication.timeSinceStartup >= timeout) Finish("Ending did not appear");
        }

        private static void Require(bool value,string failure)
        {
            if (!value) throw new InvalidOperationException(failure);
        }

        private static void ObserveLog(string message,string trace,LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
        }

        private static void Finish(string failure)
        {
            Cleanup();
            WriteReportFolder();
            string result = $"Play Mode: true\nPassed: {failure == null}\nCargo: {quest?.Collected}\nFish caught: {caught}\nSave reload before second catch: {restored}\nVisits: {quest?.Visited}\nTreasure and unlock order verified: {treasureVerified}\nCoins: {quest?.notes.Coins}\nEnding: {quest?.State}\nRuntime errors: {errors}\n{failure}\nTest uses quest interaction methods and moves between points. Manual movement is separate.";
            File.WriteAllText(SketchfabIslandFiles.FullPath(Reports + "/PlayablePlayLast.txt"),result);
            if (failure == null) Debug.Log(result); else Debug.LogError(result);
            EditorApplication.ExitPlaymode();
        }

        private static void Cleanup()
        {
            SessionState.EraseBool(Test);
            string previous = SessionState.GetString(Test + ".Save","");
            if (previous.Length == 0) PlayerPrefs.DeleteKey(SaveKey); else PlayerPrefs.SetString(SaveKey,previous);
            PlayerPrefs.Save();
            SessionState.EraseString(Test + ".Save");
            EditorApplication.update -= AwaitEnding;
            EditorApplication.update -= AwaitFish;
            EditorApplication.update -= ResumeFishing;
            Application.logMessageReceived -= ObserveLog;
        }

        private static void WriteReportFolder() => Directory.CreateDirectory(SketchfabIslandFiles.FullPath(Reports));

        [MenuItem(Menu + "3 - Build Windows x64")]
        private static void Build()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            if (SceneManager.GetActiveScene().path != Playable || SceneManager.GetActiveScene().isDirty ||
                Object.FindFirstObjectByType<FirstDay>() == null) throw new InvalidOperationException("Save the installed First Day scene first.");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException("Windows Standalone support is unavailable.");
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            string output = SketchfabIslandFiles.FullPath("Builds/IslandLifeWindows-" + stamp + "/IslandLife.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Playable },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            }).summary;
            if (result.result == BuildResult.Succeeded)
            {
                const string license = "Assets/ImportedAssets/Sketchfab/issum_the_town_on_capital_isle/license.txt";
                File.Copy(SketchfabIslandFiles.FullPath(license),Path.Combine(Path.GetDirectoryName(output),"Issum-Credits.txt"));
            }
            WriteReportFolder();
            string summary = $"{result.result}\n{output}\nBytes: {result.totalSize}\nErrors: {result.totalErrors}\nWarnings: {result.totalWarnings}";
            File.WriteAllText(SketchfabIslandFiles.FullPath(Reports + "/PlayableBuildLast.txt"),summary);
            Debug.Log(summary);
        }
    }
}
