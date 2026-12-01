using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using IslandSurvival.Player;
using IslandSurvival.Interaction;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static class IssumFirstPersonSetup
    {
        private const string Gameplay = "Assets/Scenes/FloatingIslandGameplay.unity";
        private const string Original = "Assets/Scenes/IslandSurvivalMain.unity";
        private const string Test = "Assets/Scenes/SketchfabIslandTest.unity";

        [Serializable] internal sealed class Report
        {
            public bool actualUnityInspection, sourceSceneUnchanged, testSceneUnchanged, sameImportedIsland, mapVisualsUnchanged, playerVisualsSame, passed;
            public string scene, playerCopiedFrom, sourcePlayerName, sourceAnimator, mapPrefab, backupFolder;
            public string originalSceneHash, testSceneHash, mapVisualSignature, playerMeshSignature;
            public int mapRenderers, playerRenderers;
            public float capsuleHeight, capsuleRadius, eyeHeight;
            public FileHash[] protectedBaseline;
            public List<string> errors = new List<string>();
            public List<string> notes = new List<string>();
        }

        internal static Report Install(Scene gameplay, GameObject map)
        {
            if (Application.isPlaying || gameplay.path != Gameplay) throw new InvalidOperationException("FPS installation is restricted to FloatingIslandGameplay outside Play mode.");
            SketchfabIslandFiles.VerifySource();
            if(gameplay.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<PlayerController>(true)).Any())
                throw new InvalidOperationException("An existing player is already present. No duplicate or overwrite was performed; run Validate instead.");
            var result = new Report { actualUnityInspection = true, scene = gameplay.path, playerCopiedFrom = Original, protectedBaseline = SketchfabIslandFiles.Snapshot(SketchfabIslandFiles.VerifySource()) };
            string originalHash = SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(Original));
            string testHash = SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(Test));
            result.originalSceneHash=originalHash;result.testSceneHash=testHash;
            string visualBefore = MapSignature(map);
            string backup = SketchfabIslandFiles.ReportDirectory("Assets/Experiments/FloatingIslandDefense/IssumFPS");
            result.backupFolder = backup;
            foreach (var path in new[] { Original, Test, Gameplay })
            {
                File.Copy(SketchfabIslandFiles.FullPath(path), Path.Combine(backup, Path.GetFileName(path)));
                File.Copy(SketchfabIslandFiles.FullPath(path + ".meta"), Path.Combine(backup, Path.GetFileName(path) + ".meta"));
            }
            Scene source = default;
            GameObject clone = null;
            var oldCameras=gameplay.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Camera>(true)).ToArray();
            var cameraStates=oldCameras.Select(c=>(camera:c,enabled:c.enabled,tag:c.gameObject.tag)).ToArray();
            var oldListeners=gameplay.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<AudioListener>(true)).ToArray();
            var listenerStates=oldListeners.Select(l=>(listener:l,enabled:l.enabled)).ToArray();
            var overview=oldCameras.FirstOrDefault(c=>c.enabled);
            try
            {
                if (gameplay.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayerController>(true)).Any())
                    throw new InvalidOperationException("A player already exists in the gameplay scene. No duplicate player was added.");
                ValidateMap(gameplay, map, result);
                if (result.errors.Count > 0) throw new InvalidDataException(string.Join("\n", result.errors));
                source = EditorSceneManager.OpenScene(Original, OpenSceneMode.Additive);
                var players = source.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayerController>(true)).ToArray();
                if (players.Length != 1) throw new InvalidDataException("Expected exactly one saved original PlayerController, found " + players.Length);
                var originalPlayer = players[0];
                result.sourcePlayerName = originalPlayer.name;
                SceneManager.SetActiveScene(gameplay);
                clone = Object.Instantiate(originalPlayer.gameObject);
                clone.name = originalPlayer.name + "_IssumFPS";
                clone.transform.localScale = originalPlayer.transform.lossyScale;
                SceneManager.MoveGameObjectToScene(clone, gameplay);
                ClearExternalSceneReferences(clone, gameplay, result);
                var player = clone.GetComponent<PlayerController>();
                var capsule = clone.GetComponent<CharacterController>();
                if (capsule == null || capsule.height > FloatingIslandGameplayChecks.Height + .01f || capsule.radius > FloatingIslandGameplayChecks.Radius + .01f ||
                    Mathf.Abs(clone.transform.lossyScale.x - 1f) > .01f || Mathf.Abs(clone.transform.lossyScale.y - 1f) > .01f || Mathf.Abs(clone.transform.lossyScale.z - 1f) > .01f)
                    throw new InvalidDataException("Original player capsule/scale exceeds the tested navigation dimensions. It was not rescaled or replaced.");
                var animator = player.GetComponentInChildren<Animator>(true);
                var originalAnimator = originalPlayer.GetComponentInChildren<Animator>(true);
                if (animator == null || animator.runtimeAnimatorController == null || originalAnimator == null || animator.runtimeAnimatorController != originalAnimator.runtimeAnimatorController)
                    throw new InvalidDataException("The copied original animation controller is missing or differs.");
                result.sourceAnimator = AssetDatabase.GetAssetPath(animator.runtimeAnimatorController);
                var sourceMeshes = Renderers(originalPlayer.gameObject).Select(MeshKey).ToArray();
                var cloneMeshes = Renderers(clone).Select(MeshKey).ToArray();
                if (!sourceMeshes.SequenceEqual(cloneMeshes)) throw new InvalidDataException("Copied player mesh/material assets differ from the saved original player.");
                result.playerRenderers = cloneMeshes.Length;
                result.playerMeshSignature=string.Join("\n",sourceMeshes);result.playerVisualsSame=true;
                result.capsuleHeight = capsule.height; result.capsuleRadius = capsule.radius;
                player.firstPersonControls = true;
                player.enabled = true;
                clone.SetActive(true);
                var spawn = gameplay.GetRootGameObjects().Single(g => g.name == "PlayerSpawn").transform;
                capsule.enabled = false;
                clone.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
                capsule.enabled = true;
                clone.tag = "Player";
                foreach (var collider in clone.GetComponentsInChildren<Collider>(true))
                    if (collider != capsule) collider.enabled = false;
                foreach (var agent in clone.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) agent.enabled = false;
                foreach (var body in clone.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
                var interaction = clone.GetComponent<InteractionSystem>();if(interaction==null)interaction=clone.AddComponent<InteractionSystem>();
                interaction.useLegacySeaLevelHint = false;
                interaction.enabled = true;
                var effects = clone.GetComponent<SurvivorFootstepEffects>();if(effects==null)effects=clone.AddComponent<SurvivorFootstepEffects>();
                effects.seaLevel = -100000f;
                foreach (var renderer in Renderers(clone))
                {
                    if (renderer.gameObject == clone) throw new InvalidDataException("Root-level player renderer requires separate visibility setup; physics layer was not changed.");
                    renderer.gameObject.layer = 2;
                }
                foreach (var camera in gameplay.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)))
                { camera.enabled = false; if (camera.CompareTag("MainCamera")) camera.tag = "Untagged"; }
                foreach (var listener in gameplay.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<AudioListener>(true))) listener.enabled = false;
                var eye = new GameObject("Issum FPS Camera");
                eye.transform.SetParent(clone.transform, false);
                float foot = capsule.center.y - capsule.height * .5f;
                result.eyeHeight = foot + capsule.height * .9f;
                eye.transform.localPosition = new Vector3(capsule.center.x, result.eyeHeight, capsule.center.z);
                eye.tag = "MainCamera";
                var viewCamera = eye.AddComponent<Camera>();
                if(overview!=null)viewCamera.CopyFrom(overview);
                // CopyFrom also copies the transform. Restore the eye AFTER copying overview settings.
                eye.transform.SetParent(clone.transform,false);eye.transform.localPosition=new Vector3(capsule.center.x,result.eyeHeight,capsule.center.z);eye.transform.localRotation=Quaternion.identity;eye.transform.localScale=Vector3.one;
                viewCamera.ResetWorldToCameraMatrix();viewCamera.ResetProjectionMatrix();
                viewCamera.enabled=true;viewCamera.targetTexture=null;
                viewCamera.orthographic = false; viewCamera.fieldOfView = 75f;
                viewCamera.nearClipPlane = .04f; viewCamera.farClipPlane = 600f;
                viewCamera.cullingMask = ~(1 << 2);
                viewCamera.allowHDR = true;
                var pipeline = eye.AddComponent<UniversalAdditionalCameraData>(); pipeline.renderPostProcessing = false;
                eye.AddComponent<AudioListener>();
                var view = eye.AddComponent<IssumFirstPersonView>();
                view.player = player; view.mapRoot = map.transform; view.spawn = spawn;
                animator.applyRootMotion = false;
                var calibration=IssumCalibrationTools.Apply(gameplay,map);
                result.capsuleHeight=capsule.height;result.capsuleRadius=capsule.radius;result.eyeHeight=view.eyeLocalPosition.y;
                File.WriteAllText(Path.Combine(backup,"CalibrationReport.json"),JsonUtility.ToJson(calibration,true));
                EditorUtility.SetDirty(player);
                foreach(var transform in clone.GetComponentsInChildren<Transform>(true))
                {
                    if(PrefabUtility.IsPartOfPrefabInstance(transform.gameObject))PrefabUtility.RecordPrefabInstancePropertyModifications(transform.gameObject);
                    foreach(var component in transform.GetComponents<Component>())
                        if(component!=null&&PrefabUtility.IsPartOfPrefabInstance(component))PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                }
                result.mapVisualSignature=MapSignature(map);
                result.mapVisualsUnchanged = visualBefore == result.mapVisualSignature;
                if (!result.mapVisualsUnchanged) result.errors.Add("The island mesh/material/transform signature changed during FPS installation.");
                result.notes.Add("Player copied from the saved original scene, including its current mesh/material/animation references. Original prefab and source scene were not saved or changed.");
                result.notes.Add("E reuses InteractionSystem only on existing interactable components. Decorative Sketchfab doors/trees are not automatically converted into gameplay objects.");
                result.notes.Add("Only this player copy enables firstPersonControls; it skips legacy water/forest/marine environment creation.");
            }
            catch (Exception exception)
            {
                result.errors.Add(exception.ToString());
                if (clone != null) Object.DestroyImmediate(clone);
                foreach(var state in cameraStates)if(state.camera!=null){state.camera.enabled=state.enabled;state.camera.gameObject.tag=state.tag;}
                foreach(var state in listenerStates)if(state.listener!=null)state.listener.enabled=state.enabled;
            }
            finally
            {
                if (source.IsValid() && source.isLoaded) EditorSceneManager.CloseScene(source, true);
                if (gameplay.IsValid() && gameplay.isLoaded) SceneManager.SetActiveScene(gameplay);
                result.sourceSceneUnchanged = originalHash == SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(Original));
                result.testSceneUnchanged = testHash == SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(Test));
                if (!result.sourceSceneUnchanged || !result.testSceneUnchanged) result.errors.Add("A protected source scene changed on disk.");
                result.passed = result.errors.Count == 0;
                File.WriteAllText(Path.Combine(backup, "FPSInstallation.json"), JsonUtility.ToJson(result, true));
                File.WriteAllText(SketchfabIslandFiles.FullPath("SketchfabReports/FPSInstallationLast.json"), JsonUtility.ToJson(result, true));
            }
            if (!result.passed) throw new InvalidOperationException("FPS installation failed. Report: " + backup + "\n" + string.Join("\n", result.errors));
            return result;
        }

        private static Renderer[] Renderers(GameObject root) => root.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
        private static string MeshKey(Renderer renderer)
        {
            var mesh = SketchfabIslandFiles.MeshOf(renderer);
            return (mesh == null ? "MISSING" : AssetDatabase.GetAssetPath(mesh) + ":" + mesh.name) + "|" + string.Join("|", renderer.sharedMaterials.Select(m => m == null ? "MISSING" : AssetDatabase.GetAssetPath(m) + ":" + m.name));
        }
        private static string MapSignature(GameObject root)
        {
            return string.Join("\n", root.GetComponentsInChildren<Transform>(true).Select(t => t.name + ":" + t.localPosition.ToString("R") + ":" + t.localRotation.ToString("R") + ":" + t.localScale.ToString("R"))) +
                string.Join("\n", Renderers(root).Select(r => MeshKey(r) + ":" + r.gameObject.layer));
        }
        private static void ClearExternalSceneReferences(GameObject player, Scene gameplay, Report report)
        {
            foreach (var component in player.GetComponentsInChildren<Component>(true))
            {
                if (component == null) throw new InvalidDataException("Original player has a missing component/script.");
                var serialized = new SerializedObject(component); var property = serialized.GetIterator();
                while (property.NextVisible(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var referenced = property.objectReferenceValue;
                    var owner = referenced is Component c ? c.gameObject : referenced as GameObject;
                    if (owner == null || !owner.scene.IsValid() || owner.scene == gameplay) continue;
                    report.notes.Add("Cleared external scene reference on copied player: " + component.name + "/" + property.propertyPath);
                    property.objectReferenceValue = null;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        internal static FileHash[] ProtectedBaseline(string scene)
        {
            string last=SketchfabIslandFiles.FullPath("SketchfabReports/FPSInstallationLast.json");
            if(!File.Exists(last))return null;
            var report=JsonUtility.FromJson<Report>(File.ReadAllText(last));
            return report!=null&&report.passed&&report.scene==scene ? report.protectedBaseline : null;
        }

        internal static void Validate(Scene scene, GameObject map, ValidationReport validation)
        {
            var report = new Report { actualUnityInspection = true, scene = scene.path };
            string last=SketchfabIslandFiles.FullPath("SketchfabReports/FPSInstallationLast.json");
            Report installed=File.Exists(last) ? JsonUtility.FromJson<Report>(File.ReadAllText(last)) : null;
            if(installed==null||!installed.passed||installed.scene!=scene.path)report.errors.Add("No successful original-player FPS installation record for this scene.");
            else
            {
                report.playerCopiedFrom=installed.playerCopiedFrom;report.sourcePlayerName=installed.sourcePlayerName;report.sourceAnimator=installed.sourceAnimator;
                report.originalSceneHash=installed.originalSceneHash;report.testSceneHash=installed.testSceneHash;
                report.sourceSceneUnchanged=installed.originalSceneHash==SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(Original));
                report.testSceneUnchanged=installed.testSceneHash==SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(Test));
                report.mapVisualSignature=MapSignature(map);
                report.mapVisualsUnchanged=report.mapVisualSignature==installed.mapVisualSignature;
                if(!report.sourceSceneUnchanged||!report.testSceneUnchanged)report.errors.Add("A protected original scene differs from the FPS installation snapshot.");
                if(!report.mapVisualsUnchanged)report.errors.Add("Island transforms/mesh/material asset references differ from the FPS installation snapshot.");
            }
            ValidateMap(scene, map, report);
            var players = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayerController>(true)).ToArray();
            if (players.Length != 1) report.errors.Add("Expected one original player copy, found " + players.Length);
            else
            {
                var player = players[0];
                report.playerMeshSignature=string.Join("\n",Renderers(player.gameObject).Select(MeshKey));
                report.playerVisualsSame=installed!=null&&report.playerMeshSignature==installed.playerMeshSignature;
                report.playerRenderers=Renderers(player.gameObject).Length;
                if(!report.playerVisualsSame)report.errors.Add("Player mesh/material assets differ from the copied original player record.");
                var capsule = player.GetComponent<CharacterController>();
                if (!player.firstPersonControls || !player.enabled || capsule == null || !capsule.enabled) report.errors.Add("FPS player/controller is not enabled.");
                if(capsule!=null){report.capsuleHeight=capsule.height;report.capsuleRadius=capsule.radius;}
                if (capsule != null && (capsule.radius > FloatingIslandGameplayChecks.Radius + .01f || capsule.height > FloatingIslandGameplayChecks.Height + .01f)) report.errors.Add("Player capsule exceeds tested navigation/spawn dimensions.");
                var views = player.GetComponentsInChildren<IssumFirstPersonView>(true);
                if (views.Length != 1) report.errors.Add("Expected one FPS view, found " + views.Length);
                else
                {
                    var view = views[0]; var camera = view.GetComponent<Camera>();
                    report.eyeHeight=view.transform.localPosition.y;
                    if (!view.enabled || view.player != player || view.mapRoot != map.transform || view.spawn == null || camera == null || !camera.enabled || camera.orthographic || !camera.CompareTag("MainCamera") || camera.transform.parent != player.transform)
                        report.errors.Add("FPS view/camera/spawn references are invalid.");
                    if (camera != null && Renderers(map).Any(r => (camera.cullingMask & (1 << r.gameObject.layer)) == 0)) report.errors.Add("FPS camera hides an island renderer layer.");
                }
                var interaction = player.GetComponent<InteractionSystem>();
                if (interaction == null || !interaction.enabled || interaction.useLegacySeaLevelHint) report.errors.Add("Existing E interaction adapter is missing or uses legacy sea-level hints.");
                if (!player.GetComponentsInChildren<Animator>(true).Any(a => a.runtimeAnimatorController != null)) report.errors.Add("Original player animator/controller is missing.");
                foreach (var component in player.GetComponentsInChildren<Component>(true))
                {
                    if (component == null) { report.errors.Add("Player has a missing script."); continue; }
                    var serialized = new SerializedObject(component);var property = serialized.GetIterator();
                    while (property.NextVisible(true))
                        if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null && property.objectReferenceEntityIdValue != default)
                            report.errors.Add("Missing player reference: " + component.name + "/" + property.propertyPath);
                }
                var spawn = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "PlayerSpawn");
                if (spawn == null || Vector3.Distance(player.transform.position, spawn.transform.position) > .15f) report.errors.Add("Player is not at PlayerSpawn in the saved gameplay scene.");
            }
            var enabledCameras = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).Where(c => c.enabled && c.gameObject.activeInHierarchy).ToArray();
            if (enabledCameras.Length != 1 || !enabledCameras[0].CompareTag("MainCamera")) report.errors.Add("Expected one enabled MainCamera.");
            if (scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<AudioListener>(true)).Count(a => a.enabled && a.gameObject.activeInHierarchy) != 1) report.errors.Add("Expected one enabled AudioListener.");
            IssumCalibrationTools.Validate(scene,map,validation);
            report.passed = report.errors.Count == 0;
            validation.errors.AddRange(report.errors);
            validation.warnings.Add("FPS controls require Play-mode observation. E only acts on existing interactable components; Sketchfab decorative objects remain decorative.");
            File.WriteAllText(Path.Combine(validation.reportFolder, "FPSConfiguration.json"), JsonUtility.ToJson(report, true));
        }

        private static void ValidateMap(Scene scene, GameObject map, Report result)
        {
            result.mapRenderers = Renderers(map).Length;
            if (result.mapRenderers != 637) result.errors.Add("The existing imported map must retain 637 mesh/skinned renderers.");
            if (scene.GetRootGameObjects().Count(g => g.name == "IssumTown") != 1) result.errors.Add("Expected exactly one existing IssumTown map root.");
            if (scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Terrain>(true)).Any()) result.errors.Add("Unexpected Terrain in the gameplay scene.");
            result.mapPrefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(map);
            var runs = Directory.GetFiles(SketchfabIslandFiles.FullPath(SketchfabIslandFiles.OutputBase), "ImportRun.json", SearchOption.AllDirectories)
                .Select(p => JsonUtility.FromJson<ImportRun>(File.ReadAllText(p))).Where(r => r.scenePath == Test).ToArray();
            result.sameImportedIsland = runs.Any(r => r.prefabPath == result.mapPrefab);
            if (!result.sameImportedIsland) result.errors.Add("Map prefab does not match the existing SketchfabIslandTest import record.");
            if (Renderers(map).Any(r => r.gameObject.layer == 2)) result.errors.Add("The map already uses the player-visibility layer; no renderer layers were changed.");
        }

        [MenuItem("Tools/Floating Island Defense/Stage 1/4 - Add Existing Player and FPS")]
        private static void AddToExistingGameplay()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Gameplay || SceneManager.sceneCount != 1 || scene.isDirty)
                throw new InvalidOperationException("Open only the saved FloatingIslandGameplay scene, outside Play mode.");
            var map = scene.GetRootGameObjects().Single(g => g.name == "IssumTown");
            if (!scene.GetRootGameObjects().Any(g => g.name == "PlayerSpawn") || !scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<NavMeshSurface>()).Any())
                throw new InvalidOperationException("Run Stage 1 Build first to create the tested ground, navigation and spawn.");
            Install(scene, map);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save FPS gameplay scene.");
            Debug.Log("Original player copy and FPS camera saved. Run Stage 1 Validate, then Play for input checks.");
        }
    }
}
