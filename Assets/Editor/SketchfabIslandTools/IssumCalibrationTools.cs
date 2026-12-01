using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using IslandSurvival.Player;
using IslandSurvival.Interaction;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static class IssumCalibrationTools
    {
        [Serializable] private sealed class Reference { public string meshName, excluded; public int vertexCount; public int[] bodyVertexIndices; }
        internal struct Dimensions
        {
            public float height, radius, step, skin, foot, edge, voxel;
        }
        [Serializable] internal sealed class CalibrationReport
        {
            public bool actualUnityInspection, applied, calibrationPassed, rollbackVerified;
            public float finalHeightError, relativeHeightError;
            public string overallGameplayStatus="Play/input and full route validation are separate; no overall PASS is claimed by calibration.";
            public string scene, referenceMesh, referenceExclusions, navAsset, error;
            public float npcBodyHeight, npcWholeMeshHeight, playerBodyBefore, playerBodyAfter, visualFactorBefore, visualFactorAfter;
            public Vector3 rootScaleBefore, rootScaleAfter, capsuleCenterBefore, capsuleCenterAfter, eyeLocalPosition;
            public float capsuleHeightBefore, capsuleHeightAfter, capsuleRadiusBefore, capsuleRadiusAfter, walkBefore, walkAfter, runAfter, gravityAfter, jumpAfter, interactionAfter;
            public List<string> notes = new List<string>();
        }

        internal static Dimensions ForMap(GameObject map)
        {
            return DimensionsForHeight(MeasureReference(map, out _, out _).size.y);
        }

        private static Dimensions DimensionsForHeight(float h)
        {
            RequireHeight(h, "NPC body");
            if (h > 3f) throw new InvalidDataException("Unexpected measured humanoid reference height: " + h);
            return new Dimensions { height = h, radius = h * (.35f / 1.8f), step = h * (.4f / 1.8f), skin = h * (.08f / 1.8f), foot = h * (.08f / 1.8f), edge = h * .4f, voxel = Mathf.Max(.01f, h * (.35f / 1.8f) / 3f) };
        }

        private static readonly HashSet<string> BodyNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "Rogue_Head", "Rogue_Body", "Rogue_ArmLeft", "Rogue_ArmRight", "Rogue_LegLeft", "Rogue_LegRight"
        };

        private static Bounds MeasureReference(GameObject map, out Renderer reference, out Reference selector)
        {
            selector = JsonUtility.FromJson<Reference>(File.ReadAllText(SketchfabIslandFiles.FullPath(SketchfabIslandFiles.ToolFolder + "/NPCBodyReference.json")));
            if (selector == null || selector.meshName != "Cube.000_0" || selector.vertexCount != 1134 ||
                selector.bodyVertexIndices == null || selector.bodyVertexIndices.Length < 3 ||
                selector.bodyVertexIndices.Any(i => i < 0 || i >= 1134))
                throw new InvalidDataException("Invalid body mask for the verified standing adult wizard Cube.000_0.");
            string meshName = selector.meshName;
            var matches = map.GetComponentsInChildren<MeshFilter>(true)
                .Where(f => f.sharedMesh != null && f.sharedMesh.name == meshName).ToArray();
            if (matches.Length != 1) throw new InvalidDataException("Expected one standing adult wizard reference mesh: " + meshName);
            var filter = matches[0];
            reference = filter.GetComponent<Renderer>();
            if (!(reference is MeshRenderer) || !filter.sharedMesh.isReadable || filter.sharedMesh.vertexCount != selector.vertexCount)
                throw new InvalidDataException("Reference renderer/vertex layout differs from the verified standing humanoid.");
            CheckTransform(filter.transform);
            var vertices = filter.sharedMesh.vertices;
            var bounds = MeasureWorldBounds(selector.bodyVertexIndices.Select(i => filter.transform.TransformPoint(vertices[i])), "NPC body");
            DimensionsForHeight(bounds.size.y);
            return bounds;
        }

        private static Bounds PlayerBody(GameObject player, bool compensateScale = true)
        {
            var body = player.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(renderer => BodyNames.Contains(renderer.name)).ToArray();
            if (body.Length != BodyNames.Count || body.Select(renderer => renderer.name).Distinct().Count() != BodyNames.Count)
                throw new InvalidDataException("Expected six distinct Rogue body renderers. Separate hair, hats, weapons and accessories are excluded.");
            var points = new List<Vector3>();
            var baked = new Mesh();
            try
            {
                foreach (var renderer in body)
                {
                    CheckTransform(renderer.transform);
                    if (renderer.sharedMesh == null) throw new InvalidDataException("Missing body mesh: " + renderer.name);
                    // Compensate for renderer scale in BakeMesh. TransformPoint then applies the complete hierarchy exactly once.
                    renderer.BakeMesh(baked, compensateScale);
                    if (baked.vertexCount == 0) throw new InvalidDataException("No baked body vertices: " + renderer.name);
                    points.AddRange(baked.vertices.Select(vertex => renderer.transform.TransformPoint(vertex)));
                }
            }
            finally { Object.DestroyImmediate(baked); }
            return MeasureWorldBounds(points, "Player body");
        }

        private static Bounds MeasureWorldBounds(IEnumerable<Vector3> points, string label)
        {
            Vector3 min = default, max = default;
            bool hasVertex = false;
            foreach (var point in points)
            {
                if (!Finite(point)) throw new InvalidDataException(label + " contains a non-finite world vertex.");
                min = hasVertex ? Vector3.Min(min, point) : point;
                max = hasVertex ? Vector3.Max(max, point) : point;
                hasVertex = true;
            }
            if (!hasVertex) throw new InvalidDataException(label + " has no vertices.");
            RequireHeight(max.y - min.y, label);
            var bounds = new Bounds();
            bounds.SetMinMax(min, max);
            return bounds;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);

        private static void CheckTransform(Transform transform)
        {
            for (var current = transform; current != null; current = current.parent)
            {
                Vector3 scale = current.localScale;
                if (!Finite(scale) || scale.x == 0f || scale.y == 0f || scale.z == 0f)
                    throw new InvalidDataException("Invalid Transform scale at " + current.name + ": " + scale.ToString("R"));
            }
        }

        private static void RequireHeight(float height, string label)
        {
            if (!Finite(height) || height <= .0001f)
                throw new InvalidDataException(label + " height is zero, negative or non-finite: " + height);
        }

        private static float ScaleFactor(float targetHeight, float originalHeight)
        {
            RequireHeight(targetHeight, "NPC body");
            RequireHeight(originalHeight, "Original Player body");
            float factor = targetHeight / originalHeight;
            if (!Finite(factor) || factor <= 0f)
                throw new InvalidDataException("Calculated visual scale is invalid: " + factor);
            return factor;
        }

        internal static CalibrationReport Apply(Scene scene, GameObject map) => Apply(scene, map, new CalibrationReport());

        private static CalibrationReport Apply(Scene scene, GameObject map, CalibrationReport report)
        {
            var player = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayerController>(true)).Single();
            CheckTransform(player.transform);
            if(!Finite(player.transform.lossyScale)||(player.transform.lossyScale-Vector3.one).sqrMagnitude>.0001f)throw new InvalidDataException("Player Root world scale is not one. Refusing to guess capsule scaling; the Root was not changed.");
            var view = player.GetComponentsInChildren<IssumFirstPersonView>(true).Single();
            var capsule = player.GetComponent<CharacterController>();
            var interaction = player.GetComponent<InteractionSystem>();
            if (capsule == null || interaction == null) throw new InvalidDataException("Player capsule or existing interaction component is missing.");
            report.actualUnityInspection = true;
            report.scene = scene.path;
            report.rootScaleBefore = player.transform.localScale;
            var referenceBounds = MeasureReference(map, out var reference, out var selector);
            report.referenceMesh = selector.meshName; report.referenceExclusions = selector.excluded;
            report.npcBodyHeight = referenceBounds.size.y; report.npcWholeMeshHeight = reference.bounds.size.y;
            var before = PlayerBody(player.gameObject); report.playerBodyBefore = before.size.y;
            report.capsuleHeightBefore = capsule.height; report.capsuleRadiusBefore = capsule.radius; report.capsuleCenterBefore = capsule.center; report.walkBefore = player.walkSpeed;
            var profile = player.GetComponent<IssumPlayerCalibration>(); if (profile == null) profile = player.gameObject.AddComponent<IssumPlayerCalibration>();
            if (!profile.calibrated)
            {
                profile.originalBodyHeight = before.size.y;
                profile.originalWalk = player.walkSpeed; profile.originalRun = player.runSpeed; profile.originalGravity = player.gravity; profile.originalJump = player.firstPersonJumpHeight;
                profile.originalAcceleration = player.acceleration; profile.originalDeceleration = player.deceleration;
                profile.originalWalkAnimation = player.walkAnimationReferenceSpeed; profile.originalRunAnimation = player.runAnimationReferenceSpeed;
                profile.originalInteraction = interaction.interactionRadius; profile.originalCapsuleHeight = capsule.height; profile.originalCapsuleRadius = capsule.radius; profile.originalCapsuleCenter = capsule.center;
            }
            RequireHeight(profile.originalBodyHeight, "Original Player body");
            report.visualFactorBefore = profile.appliedVisualFactor;
            if (profile.visualModel == null)
            {
                var visuals = player.transform.Cast<Transform>().Where(t => t != view.transform && (t.name == "Rig" || t.GetComponentsInChildren<Renderer>(true).Any())).ToArray();
                if (visuals.Length == 0) throw new InvalidDataException("No original visual hierarchy found.");
                var wrapper = new GameObject("IssumPlayerVisualModel"); wrapper.transform.SetParent(player.transform, false);
                foreach (var child in visuals) child.SetParent(wrapper.transform, false);
                var animator = player.GetComponent<Animator>();
                if (animator != null)
                {
                    UnityEditorInternal.ComponentUtility.CopyComponent(animator);
                    if (!UnityEditorInternal.ComponentUtility.PasteComponentAsNew(wrapper)) throw new InvalidOperationException("Could not preserve Animator on the visual hierarchy.");
                    Object.DestroyImmediate(animator);
                }
                var relay = wrapper.AddComponent<IssumAnimationRelay>(); relay.player = player;
                profile.visualModel = wrapper.transform; profile.originalVisualScale = wrapper.transform.localScale;
            }
            float factor = ScaleFactor(report.npcBodyHeight, profile.originalBodyHeight);
            Vector3 visualScale = profile.originalVisualScale * factor;
            if (!Finite(visualScale) || visualScale.x <= 0f || visualScale.y <= 0f || visualScale.z <= 0f)
                throw new InvalidDataException("Invalid visual model scale: " + visualScale.ToString("R"));
            profile.visualModel.localScale = visualScale;
            profile.visualModel.localPosition = Vector3.zero;
            var after = PlayerBody(player.gameObject);
            profile.visualModel.localPosition -= Vector3.up * ((after.min.y - player.transform.position.y) / player.transform.lossyScale.y);
            after = PlayerBody(player.gameObject);
            report.playerBodyAfter = after.size.y; report.visualFactorAfter = factor;
            report.finalHeightError = Mathf.Abs(after.size.y - report.npcBodyHeight);
            report.relativeHeightError = report.finalHeightError / report.npcBodyHeight;
            if (report.relativeHeightError > .02f)
                throw new InvalidDataException($"Body verification failed: original={profile.originalBodyHeight:R}, NPC={report.npcBodyHeight:R}, applied factor={factor:R}, measured={after.size.y:R}, error={report.finalHeightError:R}.");
            var dims = DimensionsForHeight(report.npcBodyHeight);
            capsule.enabled = false;
            capsule.stepOffset = 0f;
            capsule.radius = dims.radius;
            capsule.height = dims.height;
            capsule.center = Vector3.up * (dims.height * .5f);
            capsule.stepOffset = dims.step; capsule.skinWidth = dims.skin; capsule.minMoveDistance = .001f * factor;
            capsule.enabled = true;
            player.walkSpeed = profile.originalWalk * factor; player.runSpeed = profile.originalRun * factor;
            player.gravity = profile.originalGravity * factor; player.firstPersonJumpHeight = profile.originalJump * factor;
            player.acceleration = profile.originalAcceleration * factor; player.deceleration = profile.originalDeceleration * factor;
            player.walkAnimationReferenceSpeed = profile.originalWalkAnimation * factor; player.runAnimationReferenceSpeed = profile.originalRunAnimation * factor;
            interaction.interactionRadius = profile.originalInteraction * factor;
            interaction.useLegacySeaLevelHint = false; player.firstPersonControls = true;
            profile.npcReference = reference; profile.npcBodyHeight = dims.height; profile.appliedVisualFactor = factor; profile.calibrated = true;
            ConfigureCamera(scene, player, view, map, dims);
            report.rootScaleAfter = player.transform.localScale;
            report.capsuleHeightAfter = capsule.height; report.capsuleRadiusAfter = capsule.radius; report.capsuleCenterAfter = capsule.center;
            report.eyeLocalPosition = view.transform.localPosition; report.walkAfter = player.walkSpeed; report.runAfter = player.runSpeed;
            report.gravityAfter = player.gravity; report.jumpAfter = player.firstPersonJumpHeight; report.interactionAfter = interaction.interactionRadius;
            foreach (var transform in player.GetComponentsInChildren<Transform>(true))
            {
                if (PrefabUtility.IsPartOfPrefabInstance(transform.gameObject)) PrefabUtility.RecordPrefabInstancePropertyModifications(transform.gameObject);
                foreach (var component in transform.GetComponents<Component>()) if (component != null && PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            }
            report.applied = true; report.calibrationPassed = true;
            report.notes.Add("Measured world-space bounds from body vertices. Wizard hat/staff and separate Player hair, hat, cape, basket and weapons are excluded.");
            report.notes.Add("Animator moved with its original relative child paths; animation events forwarded by IssumAnimationRelay. Existing mesh/material/controller assets retained.");
            return report;
        }

        private static void ConfigureCamera(Scene scene, PlayerController player, IssumFirstPersonView view, GameObject map, Dimensions dims)
        {
            var camera = view.GetComponent<Camera>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var other in root.GetComponentsInChildren<Camera>(true)) if (other != camera) { other.enabled = false; if (other.CompareTag("MainCamera")) other.tag = "Untagged"; }
                foreach (var listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = listener.gameObject == view.gameObject;
            }
            view.transform.SetParent(player.transform, false);
            view.eyeLocalPosition = Vector3.up * (dims.height * .9f);
            view.transform.localPosition = view.eyeLocalPosition; view.transform.localRotation = Quaternion.identity; view.transform.localScale = Vector3.one;
            view.mapRoot = map.transform; view.enforceFirstPersonOnPlay = true;
            camera.enabled = true; camera.tag = "MainCamera"; camera.orthographic = false; camera.fieldOfView = 75f;
            camera.nearClipPlane = Mathf.Min(.04f, dims.height * .04f); camera.depth = 1; camera.targetDisplay = 0; camera.targetTexture = null;
            camera.rect = new Rect(0, 0, 1, 1); camera.ResetWorldToCameraMatrix(); camera.ResetProjectionMatrix();
            var listenerOnView = view.GetComponent<AudioListener>(); if (listenerOnView == null) listenerOnView = view.gameObject.AddComponent<AudioListener>(); listenerOnView.enabled = true;
        }

        internal static void Validate(Scene scene, GameObject map, ValidationReport validation)
        {
            var player = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayerController>(true)).Single();
            var profile = player.GetComponent<IssumPlayerCalibration>(); var view = player.GetComponentsInChildren<IssumFirstPersonView>(true).Single();
            if (profile == null || !profile.calibrated) { validation.errors.Add("Player has not been calibrated to the body-only NPC reference. Run Stage 1 / 6 - Repair FPS Scale and Navigation."); return; }
            var npc = MeasureReference(map, out _, out _); var body = PlayerBody(player.gameObject); var dims = ForMap(map); var capsule = player.GetComponent<CharacterController>();
            if (Mathf.Abs(body.size.y - npc.size.y) > npc.size.y * .02f) validation.errors.Add("Player body height differs from adult NPC reference.");
            if (capsule == null || Mathf.Abs(capsule.height - dims.height) > .005f || Mathf.Abs(capsule.radius - dims.radius) > .005f) validation.errors.Add("CharacterController dimensions differ from measured world scale.");
            if (Vector3.Distance(view.transform.localPosition, Vector3.up * (dims.height * .9f)) > .002f) validation.errors.Add("FPS camera is not at measured eye height.");
            if (Vector3.Distance(view.eyeLocalPosition, view.transform.localPosition) > .002f) validation.errors.Add("Saved FPS eye offset differs from camera transform.");
            validation.warnings.Add("Native body-only heights: NPC=" + npc.size.y + ", Player=" + body.size.y + ". Input and wall clearance still require Play-mode verification.");
        }

        [MenuItem("Tools/Floating Island Defense/Stage 1/6 - Repair FPS Scale and Navigation")]
        public static void RepairExisting() => RunRepair(false);

        [MenuItem("Tools/Floating Island Defense/Stage 1/7 - Test Player Calibration")]
        public static void TestCalibration() => RunRepair(true);

        private sealed class RollbackProbe : Exception { }

        private static PlayerController ScenePlayer(Scene scene) =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayerController>(true)).Single();

        private static void ExpectInvalid(Action test, string label)
        {
            try { test(); }
            catch (InvalidDataException) { return; }
            throw new InvalidOperationException("Invalid calibration input was accepted: " + label);
        }

        private static void VerifyMeasurement(PlayerController player, CalibrationReport report)
        {
            const float nestedFactor = .375f;
            var scratch = new GameObject("Temporary calibration test") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var clone = Object.Instantiate(player.gameObject, scratch.transform, false);
                clone.SetActive(false);
                float original = PlayerBody(clone).size.y;
                var accessory = new GameObject("Test oversized hat");
                accessory.transform.SetParent(clone.transform, false);
                var skin = accessory.AddComponent<SkinnedMeshRenderer>();
                skin.localBounds = new Bounds(Vector3.up * 30f, Vector3.one * 60f);
                if (Mathf.Abs(PlayerBody(clone).size.y - original) > .0001f)
                    throw new InvalidOperationException("An accessory entered the body measurement.");
                scratch.transform.localScale = Vector3.one * .5f;
                clone.transform.localScale *= .75f;
                float measured = PlayerBody(clone).size.y;
                float legacy = PlayerBody(clone, false).size.y;
                if (Mathf.Abs(measured - original * nestedFactor) > .002f)
                    throw new InvalidOperationException($"Nested-scale test: original={original:R}, expected={original * nestedFactor:R}, measured={measured:R}, legacy={legacy:R}.");
                report.notes.Add($"Unity measurement test: height {original:R} with oversized hat ignored; at 0.5 × 0.75 expected {original * nestedFactor:R}, measured {measured:R}, old BakeMesh overload {legacy:R}.");
                ExpectInvalid(() => MeasureReference(scratch, out _, out _), "missing verified adult");
                ExpectInvalid(() => ScaleFactor(0f, original), "zero height");
                ExpectInvalid(() => ScaleFactor(float.NaN, original), "NaN height");
                ExpectInvalid(() => ScaleFactor(.46f, float.PositiveInfinity), "infinite height");
                scratch.transform.localScale = new Vector3(0, 1, 1);
                ExpectInvalid(() => CheckTransform(clone.transform), "zero scale in parent");
                report.notes.Add("Rejected missing reference, zero/NaN/infinite height and zero parent scale.");
            }
            finally { Object.DestroyImmediate(scratch); }
        }

        private static string PlayerSnapshot(Scene scene)
        {
            var player = ScenePlayer(scene);
            var capsule = player.GetComponent<CharacterController>();
            var view = player.GetComponentInChildren<IssumFirstPersonView>(true);
            var animator = player.GetComponentInChildren<Animator>(true);
            return string.Join("|", PlayerBody(player.gameObject).size.y.ToString("R"),
                player.transform.position.ToString("R"), player.transform.localScale.ToString("R"),
                capsule.height.ToString("R"), capsule.radius.ToString("R"), capsule.center.ToString("R"),
                view.transform.localPosition.ToString("R"), view.eyeLocalPosition.ToString("R"),
                AssetDatabase.GetAssetPath(animator.runtimeAnimatorController),
                player.GetComponent<IssumPlayerCalibration>() != null);
        }

        private static void RunRepair(bool test)
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene = SceneManager.GetActiveScene();
            const string gameplayPath = "Assets/Scenes/FloatingIslandGameplay.unity";
            if (scene.path != gameplayPath || SceneManager.sceneCount != 1 || scene.isDirty)
                throw new InvalidOperationException("Stop Play and open only the saved FloatingIslandGameplay scene. Save intended edits before calibration.");
            var map = scene.GetRootGameObjects().Single(g => g.name == "IssumTown");
            string backup = SketchfabIslandFiles.ReportDirectory("Assets/Experiments/FloatingIslandDefense/FPSCalibration");
            string sceneFile = SketchfabIslandFiles.FullPath(gameplayPath);
            string backupScene = Path.Combine(backup, "FloatingIslandGameplay.before.unity");
            File.Copy(sceneFile, backupScene);
            File.Copy(sceneFile + ".meta", Path.Combine(backup, "FloatingIslandGameplay.before.unity.meta"));
            var protectedBefore = SketchfabIslandFiles.Snapshot(SketchfabIslandFiles.VerifySource());
            var report = new CalibrationReport { actualUnityInspection = true, scene = gameplayPath };
            string beforeSnapshot = PlayerSnapshot(scene);
            string navRecord = null;
            bool committed = false;
            try
            {
                if (test) VerifyMeasurement(ScenePlayer(scene), report);
                Apply(scene, map, report);
                if (test) throw new RollbackProbe();
                string navFolder = AssetDatabase.GenerateUniqueAssetPath(SketchfabIslandFiles.OutputBase + "/CalibratedNavigation_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));
                SketchfabIslandFiles.EnsureAssetFolder(navFolder);
                report.navAsset = SketchfabIslandStage15.RebuildNavigation(scene, map, navFolder);
                navRecord = SketchfabIslandStage15.PrepareSpawnAndRepairRecord(scene, map, report.navAsset);
                if (SketchfabIslandFiles.Changed(protectedBefore).Length != 0)
                    throw new InvalidOperationException("A protected source file changed; scene was not saved.");
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save repaired gameplay scene.");
                committed = true;
            }
            catch (Exception exception)
            {
                try
                {
                    if (!File.ReadAllBytes(sceneFile).SequenceEqual(File.ReadAllBytes(backupScene)))
                        File.Copy(backupScene, sceneFile, true);
                    var restored = EditorSceneManager.OpenScene(gameplayPath, OpenSceneMode.Single);
                    report.rollbackVerified = PlayerSnapshot(restored) == beforeSnapshot &&
                        File.ReadAllBytes(sceneFile).SequenceEqual(File.ReadAllBytes(backupScene));
                }
                catch (Exception rollbackError) { report.error = "Rollback check failed: " + rollbackError; }
                if (exception is RollbackProbe && report.rollbackVerified)
                {
                    report.applied = false;
                    report.notes.Add("Unity rollback test passed: forced failure after application, then restored original scene bytes and live Player/capsule/eye/Animator configuration.");
                }
                else
                {
                    report.applied = false;
                    report.calibrationPassed = false;
                    report.error = exception + (string.IsNullOrEmpty(report.error) ? "" : "\n" + report.error);
                    Debug.LogError("Player calibration failed. " + report.error + "\nReport: " + backup);
                }
            }

            string filename = test ? "CalibrationRegression.json" : "CalibrationReport.json";
            string json = JsonUtility.ToJson(report, true);
            File.WriteAllText(Path.Combine(backup, filename), json);
            File.WriteAllText(SketchfabIslandFiles.FullPath("SketchfabReports/" + (test ? "CalibrationRegressionLast.json" : "CalibrationLast.json")), json);
            if (committed && navRecord != null)
                File.WriteAllText(SketchfabIslandFiles.FullPath("SketchfabReports/Stage1Last.json"), navRecord);
            if (report.calibrationPassed)
                Debug.Log($"Player calibration {(test ? "regression test passed" : "saved")}. NPC={report.npcBodyHeight:R}, Player={report.playerBodyBefore:R} -> {report.playerBodyAfter:R}, scale={report.visualFactorAfter:R}, error={report.finalHeightError:R}.");
        }
    }
}

