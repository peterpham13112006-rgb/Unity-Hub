using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FloatingIslandDefense.EditorTools
{
    [InitializeOnLoad]
    internal static class IssumDoorProximityCheck
    {
        private const string Session = "IssumDoorProximityCheck";

        [Serializable] private sealed class Result
        {
            public bool played, finished, openedByInput, closedByInput, viewRendered, outOfRangeHidden;
            public int probeHits, probeTotal, focusedFrames, missedFrames, errors;
            public string door;
        }

        private static Result result;
        private static IssumRoomEntrance entrance;
        private static IssumDoorInteraction input;
        private static float started, nextWrite;
        private static int lastFrame;

        static IssumDoorProximityCheck() { EditorApplication.playModeStateChanged += OnState; }

        [MenuItem("Tools/Floating Island Defense/Living World/5 - Test Door Proximity with F")]
        private static void Run()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            if (SceneManager.GetActiveScene().path != "Assets/Scenes/FloatingIslandGameplay.unity")
                throw new InvalidOperationException("Open FloatingIslandGameplay first.");
            SessionState.SetBool(Session, true);
            EditorApplication.EnterPlaymode();
        }

        private static void OnState(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Session, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                result = new Result { played = true };
                started = Time.unscaledTime;
                nextWrite = 0;
                lastFrame = -1;
                Application.logMessageReceived += Log;
                EditorApplication.delayCall += SetPosition;
                EditorApplication.update += Observe;
            }
            if (state == PlayModeStateChange.ExitingPlayMode)
            {
                SessionState.EraseBool(Session);
                EditorApplication.update -= Observe;
                Application.logMessageReceived -= Log;
                if (result != null) Write();
            }
        }

        private static void SetPosition()
        {
            entrance = UnityEngine.Object.FindObjectsByType<IssumRoomEntrance>().First(e => e.door.name == "House_4_AO.001_0");
            input = entrance.player.GetComponent<IssumDoorInteraction>();
            var door = entrance.door;
            result.door = door.name;
            Vector3 center = door.targetZone.bounds.center;
            IssumDoor previous = null;
            foreach (float distance in new[] { .23f, .4f, .55f, .75f, .98f })
                foreach (float side in new[] { -.06f, 0f, .06f })
                    foreach (Vector3 direction in new[] { -door.outward, Vector3.down, door.transform.right })
                    {
                        var point = center + door.outward * distance + door.transform.right * side;
                        previous = input.ResolveDoor(new Ray(point, direction), previous);
                        result.probeTotal++;
                        if (previous == door) result.probeHits++;
                    }
            result.outOfRangeHidden = input.ResolveDoor(new Ray(center + door.outward * 1.4f, -door.outward), door) != door;
            var fps = input.view.GetComponent<IslandSurvival.Player.IssumFirstPersonView>();
            fps.enabled = false;
            entrance.player.enabled = false;
            entrance.player.transform.SetPositionAndRotation(entrance.islandReturn.position + door.outward * .03f,
                Quaternion.LookRotation(-door.outward));
            entrance.player.enabled = true;
            fps.enabled = true;
            Physics.SyncTransforms();
            Cursor.lockState = CursorLockMode.Locked;
        }

        private static void Observe()
        {
            if (entrance == null || !EditorApplication.isPlaying || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            var door = entrance.door;
            if (input.Focused == door) result.focusedFrames++;
            else if (Application.isFocused && Cursor.lockState == CursorLockMode.Locked) result.missedFrames++;
            if (door.IsOpen)
            {
                result.openedByInput = true;
                var preview = entrance.GetComponent<IssumRoomPreview>();
                if (preview != null && preview.CurrentView != null) result.viewRendered = true;
            }
            else if (result.openedByInput && !door.IsMoving) result.closedByInput = true;

            float time = Time.unscaledTime;
            if (time >= nextWrite)
            {
                nextWrite = time + .5f;
                Write();
            }
            if ((result.closedByInput && time - started > 3f) || time - started > 95f)
            {
                result.finished = true;
                Write();
                EditorApplication.ExitPlaymode();
            }
        }

        private static void Log(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) result.errors++;
        }

        private static void Write()
        {
            string folder = SketchfabIslandFiles.FullPath("SketchfabReports/DoorView");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "ProximityLast.json"), JsonUtility.ToJson(result, true));
        }
    }
}

