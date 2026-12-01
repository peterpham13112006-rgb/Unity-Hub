using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FloatingIslandDefense.EditorTools
{
    [InitializeOnLoad]
    internal static class IssumDoorViewCheck
    {
        private const string Key = "IssumDoorViewValidation";
        [Serializable] private sealed class Result
        {
            public bool played, finished, inRange, awayHidden, ignoresPitch, opened, viewRendered, entered, returned;
            public bool closeFromNear, outsideAfterReturn, closedPreviewHidden;
            public int stableSamples, totalSamples, contrastingPixels, errors;
            public string door, error;
        }

        private static Result report;
        private static IssumRoomEntrance entrance;
        private static IssumDoorInteraction interaction;
        private static Vector3 saved;
        private static Quaternion savedRotation;
        private static float started;
        private static bool previewRead;
        private static Vector3 initialEye;
        private static Quaternion initialEyeRotation;
        private static IslandSurvival.Player.IssumFirstPersonView fps;

        static IssumDoorViewCheck() { EditorApplication.playModeStateChanged += State; }

        [MenuItem("Tools/Floating Island Defense/Living World/4 - Validate Door Focus and Interior View")]
        private static void Run()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/FloatingIslandGameplay.unity" || scene.isDirty)
                throw new InvalidOperationException("Open the saved FloatingIslandGameplay scene.");
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }

        private static void State(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Key, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                report = new Result { played = true };
                started = Time.unscaledTime;
                previewRead = false;
                Application.logMessageReceived += Log;
                EditorApplication.delayCall += Prepare;
                EditorApplication.update += Tick;
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                SessionState.EraseBool(Key);
                Application.logMessageReceived -= Log;
                EditorApplication.update -= Tick;
                if (report != null) Write();
            }
        }

        private static void Prepare()
        {
            try
            {
                var entrances = UnityEngine.Object.FindObjectsByType<IssumRoomEntrance>();
                entrance = entrances.First(e => e.door.name == "House_4_AO.001_0");
                interaction = entrance.player.GetComponent<IssumDoorInteraction>();
                var door = entrance.door;
                report.door = door.name;
                saved = entrance.player.transform.position;
                savedRotation = entrance.player.transform.rotation;
                Vector3 center = door.targetZone.bounds.center;
                Vector3 baseEye = entrance.islandReturn.position + Vector3.up * entrance.player.height * .84f;
                Vector3 aim = (center - baseEye).normalized;
                report.inRange = interaction.FindDoor(new Ray(baseEye, aim)) == door;
                report.awayHidden = interaction.ResolveDoor(new Ray(baseEye + door.outward * 1.5f, aim), door) == null;
                report.ignoresPitch = interaction.ResolveDoor(new Ray(baseEye, Vector3.down), door) == door;
                IssumDoor previous = null;
                foreach (float d in new[] { .38f, .50f, .68f, .82f, .99f })
                    foreach (float side in new[] { -.055f, -.025f, 0f, .025f, .055f })
                    {
                        var eye = center + door.outward * d + door.transform.right * side;
                        var ray = new Ray(eye, (center - eye).normalized);
                        previous = interaction.ResolveDoor(ray, previous);
                        report.totalSamples++;
                        if (previous == door) report.stableSamples++;
                    }
                entrance.player.enabled = false;
                entrance.player.transform.position = entrance.islandReturn.position + door.outward * .23f;
                entrance.player.enabled = true;
                Physics.SyncTransforms();
                initialEye = entrance.player.transform.position + Vector3.up * entrance.player.height * .9f;
                initialEyeRotation = Quaternion.LookRotation(center - initialEye);
                fps = interaction.view.GetComponent<IslandSurvival.Player.IssumFirstPersonView>();
                fps.enabled = false;
                interaction.view.transform.SetPositionAndRotation(initialEye, initialEyeRotation);
                report.opened = door.TryToggle(entrance.player);
            }
            catch (Exception e) { report.error = e.ToString(); report.errors++; }
        }

        private static void Tick()
        {
            if (report == null || !EditorApplication.isPlaying) return;
            if (entrance != null && Time.unscaledTime - started < 4.5f)
                interaction.view.transform.SetPositionAndRotation(initialEye, initialEyeRotation);
            if (!previewRead && entrance != null && Time.unscaledTime - started > 1.7f)
            {
                previewRead = true;
                var output = entrance.GetComponent<IssumRoomPreview>().CurrentView;
                if (output != null && output.IsCreated())
                {
                    var old = RenderTexture.active;
                    RenderTexture.active = output;
                    var capture = new Texture2D(output.width, output.height, TextureFormat.RGB24, false);
                    try
                    {
                        capture.ReadPixels(new Rect(0, 0, output.width, output.height), 0, 0);
                        capture.Apply();
                        var pixels = capture.GetPixels32();
                        report.contrastingPixels = pixels.Count(c => c.r > 75 && (c.r - c.b) > 13);
                        report.viewRendered = report.contrastingPixels > 500 && pixels.Distinct().Take(45).Count() >= 45;
                        string folder = SketchfabIslandFiles.FullPath("SketchfabReports/DoorView");
                        Directory.CreateDirectory(folder);
                        File.WriteAllBytes(Path.Combine(folder, "InteriorPreview.png"), capture.EncodeToPNG());
                    }
                    finally { RenderTexture.active = old; UnityEngine.Object.Destroy(capture); }
                    ScreenCapture.CaptureScreenshot(Path.Combine(SketchfabIslandFiles.FullPath("SketchfabReports/DoorView"), "DoorwayInGame.png"));
                }
                Write();
            }
            if (Time.unscaledTime - started < 7f) return;
            if (entrance != null)
            {
                report.entered = entrance.EnterRoom();
                report.returned = entrance.ReturnToIsland();
                report.outsideAfterReturn = IssumRoomEntrance.Active == null;
                report.closeFromNear = entrance.door.TryToggle(entrance.player);
                if (!report.closeFromNear) entrance.door.TryToggle(null);
                entrance.door.Advance(1f);
                report.closedPreviewHidden = !entrance.door.IsOpen;
                entrance.player.enabled = false;
                entrance.player.transform.SetPositionAndRotation(saved,savedRotation);
                entrance.player.enabled = true;
                if (fps != null) fps.enabled = true;
            }
            report.finished = true;
            Write();
            Debug.Log($"Issum door view: {report.stableSamples}/{report.totalSamples} focus samples, interior rendered: {report.viewRendered}, errors: {report.errors}.");
            EditorApplication.ExitPlaymode();
        }

        private static void Log(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                report.errors++;
                report.error = message;
            }
        }

        private static void Write()
        {
            string folder = SketchfabIslandFiles.FullPath("SketchfabReports/DoorView");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "PlayLast.json"), JsonUtility.ToJson(report, true));
        }
    }
}


