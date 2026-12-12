using System;
using System.IO;
using System.Linq;
using System.Reflection;
using IslandLife;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static partial class FirstDayTools
    {
        private const string FinalTestKey = "IslandLife.Final.PlayTest";
        private const string FinalTestSave = FirstDay.FinalSaveKey + ".qa";
        private static FirstDay finalTestDay, previousFinalDay;
        private static int finalStage, finalErrors, searchStartupErrors;
        private static double finalTimeout;
        private static float castTime;
        private static Vector3 savedFinalPosition;
        private static float savedFinalMinute;

        [MenuItem(FinalMenu + "2 - Verify Day One in Play Mode")]
        internal static void RunFinalPlayTest()
        {
            PrepareFinal();
            SessionState.SetBool(FinalTestKey, true);
            SessionState.SetInt(FinalTestKey + ".Exit", 1);
            PlayerPrefs.DeleteKey(FinalTestSave);
            EditorApplication.EnterPlaymode();
        }

        private static void OnFinalPlayMode(PlayModeStateChange change)
        {
            if (!SessionState.GetBool(FinalTestKey, false)) return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                finalStage = finalErrors = searchStartupErrors = 0;
                finalTimeout = EditorApplication.timeSinceStartup + 110;
                Application.runInBackground = true; // QA must keep advancing while external tools inspect the Editor.
                Application.logMessageReceived += ObserveFinalLog;
                EditorApplication.update += TickFinalTest;
            }
            else if (change == PlayModeStateChange.ExitingPlayMode)
            {
                Application.logMessageReceived -= ObserveFinalLog;
                EditorApplication.update -= TickFinalTest;
                PlayerPrefs.DeleteKey(FinalTestSave);
                PlayerPrefs.Save();
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(FinalTestKey);
                if (Application.isBatchMode) EditorApplication.Exit(SessionState.GetInt(FinalTestKey + ".Exit", 1));
            }
        }

        private static void ObserveFinalLog(string message, string stack, LogType type)
        {
            if (type == LogType.Exception && stack.Contains("UnityEditor.Search.SearchDatabase.GetDefaultSearchDatabase") &&
                stack.Contains("UnityEditor.Search.SearchInit.IndexationOnStartup"))
            {
                searchStartupErrors++;
                return;
            }
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert ||
                message.Contains("No coastal NavMesh") || message.Contains("no valid NavMesh")) finalErrors++;
        }

        private static void TickFinalTest()
        {
            try
            {
                Require(EditorApplication.timeSinceStartup < finalTimeout, "Timed out at stage " + finalStage);
                finalTestDay = Object.FindAnyObjectByType<FirstDay>();
                if (finalTestDay == null || finalTestDay == previousFinalDay) return;
                var day = finalTestDay;
                var notes = day.notes;
                switch (finalStage)
                {
                    case 0:
                        if (Time.timeScale > 0) return;
                        InvokeFinal("StartFinalGame", false);
                        Require(day.State == FirstDay.Chapter.Welcome && notes.Coins == 0, "New Game was not clean");
                        Require(day.atmosphere.playerView.isActiveAndEnabled && day.minimap.island != null, "FPS or minimap missing");
                        var sea = CoastalSeafaring.Active;
                        var offMesh = day.coastalAgents.Where(agent => !agent.isOnNavMesh &&
                            (sea == null || !sea.IsCrewAfloat(agent))).Select(agent => agent.name).ToArray();
                        Require(offMesh.Length == 0, "Agents off the NavMesh: " + string.Join(", ", offMesh));
                        Require(Vector3.Distance(notes.player.position, day.guide.position) <= 10f && day.Objective == day.guide,
                            "The guide is too far from spawn or untracked");
                        Require(!Use(day.beacon) && !day.BeaconLit, "Lighthouse could be lit before delivery");
                        Require(Use(day.guide), "Guide interaction did not start cargo work");
                        Require(Use(day.cargo[0]) && !Use(day.cargo[0]), "Cargo pickup was duplicated or did not work");
                        Require(!Use(day.dockmaster) && notes.Coins == 0 && day.Collected == 1, "Partial delivery removed cargo or paid");
                        ReloadFinal(1);
                        break;
                    case 1:
                        if (Time.timeScale > 0) return;
                        InvokeFinal("StartFinalGame", true);
                        Require(day.State == FirstDay.Chapter.Cargo && day.Collected == 1 && !day.cargo[0].gameObject.activeSelf,
                            "Continue lost the partial cargo state");
                        Require(Vector3.Distance(notes.player.position, savedFinalPosition) < .25f, "Continue did not restore player position");
                        Require(Mathf.Abs(day.atmosphere.Minutes - savedFinalMinute) < 1f, "Continue did not restore clock");
                        Require(Use(day.cargo[1]) && Use(day.cargo[2]) && day.Objective == day.dockmaster, "Missing cargo or wrong delivery objective");
                        Require(Use(day.dockmaster) && notes.Coins == 50 && day.State == FirstDay.Chapter.Guard &&
                            day.deliveredShipment.activeSelf, "Wrong delivery reward or missing shipment display");
                        ReloadFinal(2);
                        break;
                    case 2:
                        if (Time.timeScale > 0) return;
                        InvokeFinal("StartFinalGame", true);
                        Require(day.State == FirstDay.Chapter.Guard && notes.Coins == 50 &&
                            day.deliveredShipment.activeSelf, "Continue lost the delivery reward or shipment display");
                        Require(Use(day.dockmaster) && !Use(day.dockmaster) && notes.Coins == 50, "Delivery reward repeated");
                        day.atmosphere.townClock.currentMinute = 990f;
                        Require(Use(day.beacon) && !day.BeaconLit, "Lamp setup lit it before sunset");
                        Require(Use(day.beacon) && !day.BeaconLit && day.atmosphere.Minutes >= 1080f, "Wait for sunset failed");
                        Require(Use(day.beacon) && day.BeaconLit && !Use(day.beacon), "Lamp activation failed or repeated");
                        Require(Time.timeScale > 0 && day.atmosphere.playerView.isActiveAndEnabled, "Arrival took control of the player");
                        ReloadFinal(3);
                        break;
                    case 3:
                        if (Time.timeScale > 0) return;
                        InvokeFinal("StartFinalGame", true);
                        Require(day.State == FirstDay.Chapter.Beacon && day.BeaconLit && day.beaconLight.enabled &&
                            day.lighthouseSweep.gameObject.activeSelf && notes.Coins == 50, "Continue lost the in-progress arrival");
                        finalStage = 4;
                        break;
                    case 4:
                        File.WriteAllText(SketchfabIslandFiles.FullPath(Reports + "/FinalArrivalQA.txt"), $"Time={Time.time}; TimeScale={Time.timeScale}; focused={Application.isFocused}; runInBackground={Application.runInBackground}; State={day.State}; ShipArrival={day.ShipArrival}; Map={IslandLife.UI.IslandWorldMap.BlocksGameplayInput}; Modes={IslandPlayModes.MenuOpen}");
                        if (day.State != FirstDay.Chapter.Complete) return;
                        Require(day.ShipArrival == 1f && Time.timeScale == 0 && notes.Coins == 75, "Finale failed without side jobs");
                        ReloadFinal(5);
                        break;
                    case 5:
                        if (Time.timeScale > 0) return;
                        InvokeFinal("StartFinalGame", true);
                        Require(day.State == FirstDay.Chapter.Complete && day.BeaconLit && notes.Coins == 75 && Time.timeScale == 0,
                            "Continue failed to restore the completed day");
                        InvokeFinal("NextDay");
                        Require(Time.timeScale == 1 && Mathf.Repeat(day.atmosphere.Minutes, 1440f) >= 420,
                            "Continuing to Day Two did not advance time");
                        Require(Use(day.fishingTeacher) && !Use(day.fishMerchant), "Fishing lesson or insufficient-fish check failed");
                        Require(Use(day.fishingSpot) && !Use(day.fishingSpot) && Use(day.fishingSpot), "Cast and early pull checks failed");
                        castTime = Time.time;
                        finalStage = 6;
                        break;
                    case 6:
                        if (Time.time < castTime + 3.15f) return;
                        Require(Use(day.fishingSpot) && Use(day.fishingSpot), "First fish or recast failed");
                        castTime = Time.time;
                        finalStage = 7;
                        break;
                    case 7:
                        if (Time.time < castTime + 4.15f) return;
                        Require(Use(day.fishingSpot) && Use(day.fishMerchant) && !Use(day.fishMerchant) && notes.Coins == 95,
                            "Fish sale did not consume two fish or paid twice");
                        Require(Use(day.treasureChest.transform) && !day.treasureChest.activeSelf && !Use(day.treasureChest.transform),
                            "The chest was missing or could be opened twice");
                        GoToFinal(day.discoveries[0]);
                        finalStage = 8;
                        break;
                    case 8:
                        Require(day.Visited > 0, "Discovery did not register");
                        ReloadFinal(9);
                        break;
                    case 9:
                        if (Time.timeScale > 0) return;
                        InvokeFinal("StartFinalGame", true);
                        Require(day.State == FirstDay.Chapter.Complete && Time.timeScale == 1 && day.Visited > 0 &&
                            day.BeaconLit && !day.treasureChest.activeSelf && notes.Coins == 95, "Day Two Continue lost side activity data");
                        Require(finalErrors == 0, "Play Mode logged " + finalErrors + " runtime errors or NPC navigation warnings");
                        FinishFinalTest(null);
                        break;
                }
            }
            catch (Exception error) { FinishFinalTest(error.ToString()); }
        }

        private static bool Use(Transform target)
        {
            GoToFinal(target);
            return finalTestDay.Interact(target);
        }

        private static void GoToFinal(Transform target)
        {
            var controller = finalTestDay.notes.player.GetComponent<CharacterController>();
            controller.enabled = false;
            controller.transform.position = target.position + Vector3.up * .04f;
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        private static void ReloadFinal(int stage)
        {
            InvokeFinal("SaveFinal");
            savedFinalPosition = finalTestDay.notes.player.position;
            savedFinalMinute = finalTestDay.atmosphere.Minutes;
            previousFinalDay = finalTestDay;
            finalStage = stage;
            EditorSceneManager.LoadSceneInPlayMode(FinalScene, new LoadSceneParameters(LoadSceneMode.Single));
        }

        private static void InvokeFinal(string method, params object[] arguments)
        {
            typeof(FirstDay).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(finalTestDay, arguments);
        }

        private static void FinishFinalTest(string failure)
        {
            EditorApplication.update -= TickFinalTest;
            bool passed = failure == null;
            SessionState.SetInt(FinalTestKey + ".Exit", passed ? 0 : 1);
            WriteReportFolder();
            string report = $"Play Mode: true\nPassed: {passed}\nStage: {finalStage}/9\n" +
                $"Runtime errors and navigation warnings: {finalErrors}\nCoastal agents checked: {finalTestDay?.coastalAgents?.Length ?? 0}\n" +
                $"Unity Editor Search indexing exceptions: {searchStartupErrors}\n" +
                "Sequence: New Game, early lighthouse, partial delivery and reload, delivery reward and reload, sunset, " +
                "interrupted arrival, summary, Day Two, optional fishing, chest and discovery reload.\n" +
                "Automated checks move the player between points and invoke interactions. They do not simulate keyboard or collision traversal.\n" + failure;
            File.WriteAllText(SketchfabIslandFiles.FullPath(Reports + "/FinalPlayLast.txt"), report);
            if (passed) Debug.Log(report); else Debug.LogError(report);
            EditorApplication.ExitPlaymode();
        }
    }
}

