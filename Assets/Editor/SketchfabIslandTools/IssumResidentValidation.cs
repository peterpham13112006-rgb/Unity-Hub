using System;
using System.Collections.Generic;
using System.Linq;
using FloatingIslandDefense.Residents;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FloatingIslandDefense.EditorTools
{
    [InitializeOnLoad]
    internal static class IssumResidentValidation
    {
        private const string Menu = "Tools/Floating Island Defense/Issum Residents/2 - Run Play Mode Validation";
        private const string Session = "IssumResidentValidationPending";

        [Serializable] private sealed class Result
        {
            public bool actualUnityPlayMode, finished, fpsCameraActive, agentReferencesValid, noDuplicateOriginals;
            public bool structuralPassed, playbackPassed, interrupted;
            public float elapsed, minute, averageFramesPerSecond, frameAverageMilliseconds;
            public int residents, animated, reachedWork, worked, socialized, rested, slept, ate, errors, warnings;
            public int routeFailures, unsupportedSamples;
            public int distantWorked, detailedWorked;
            public List<string> console = new List<string>();
            public List<Record> actors = new List<Record>();
        }

        [Serializable] private sealed class Record
        {
            public string id, name, job, state, workLocation, failure;
            public float metresTravelled;
            public int animatedFrames, workVisits, workCycles, patrolStops, socialVisits, restVisits, sleepVisits, meals;
            public int nearTicks, farTicks, rejectedPaths, unsupportedSamples, farWorkCycles, nearWorkCycles;
            public bool onNavMesh, homePath, workPath, socialPath, groundAtAgent, originalHidden;
        }

        private static Result report;
        private static IssumResidentSimulation simulation;
        private static double started, lastWrite;
        private static int firstFrame;
        private static float oldRate, oldRadius;
        private static readonly Dictionary<IssumResident, int> PreviousWork = new Dictionary<IssumResident, int>();

        static IssumResidentValidation()
        {
            EditorApplication.playModeStateChanged += PlayStateChanged;
        }

        [MenuItem(Menu)]
        private static void Run()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != IssumResidentTools.ScenePath || scene.isDirty ||
                IssumResidentTools.FindRoot(scene, "Issum Residents") == null)
                throw new InvalidOperationException("Open the saved FloatingIslandGameplay scene after preparing residents.");
            IssumResidentTools.Write("PlayModeLast.json", new Result());
            SessionState.SetBool(Session, true);
            EditorApplication.EnterPlaymode();
        }

        private static void PlayStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Session, false))
            {
                simulation = IssumResidentTools.FindRoot(SceneManager.GetActiveScene(), "Issum Residents")?.GetComponent<IssumResidentSimulation>();
                report = new Result { actualUnityPlayMode = true };
                if (simulation == null || simulation.residents == null || simulation.residents.Length == 0)
                {
                    report.console.Add("No residents found in the running scene.");
                    report.errors++;
                    Finish(true);
                    EditorApplication.ExitPlaymode();
                    return;
                }
                firstFrame = Time.frameCount;
                started = lastWrite = EditorApplication.timeSinceStartup;
                PreviousWork.Clear();
                foreach (var actor in simulation.residents)
                {
                    if (actor != null) PreviousWork[actor] = actor.workCycles;
                    report.actors.Add(new Record());
                }
                oldRate = simulation.minutesPerSecond;
                oldRadius = simulation.nearRadius;
                simulation.minutesPerSecond = 17f;
                Application.logMessageReceived += OnLog;
                EditorApplication.update += Observe;
            }
            else if (state == PlayModeStateChange.ExitingPlayMode && report != null && !report.finished)
                Finish(true);
        }

        private static void Observe()
        {
            if (simulation == null) return;
            double now = EditorApplication.timeSinceStartup;
            report.elapsed = (float)(now - started);
            simulation.nearRadius = report.elapsed < 8f ? oldRadius : report.elapsed < 42f ? 100f : .01f;
            for (int i = 0; i < simulation.residents.Length; i++)
            {
                var actor = simulation.residents[i];
                if (actor == null) continue;
                int diff = actor.workCycles - PreviousWork[actor];
                if (diff <= 0) continue;
                if (simulation.player != null && (actor.transform.position - simulation.player.position).sqrMagnitude <=
                    simulation.nearRadius * simulation.nearRadius)
                    report.actors[i].nearWorkCycles += diff;
                else report.actors[i].farWorkCycles += diff;
                PreviousWork[actor] = actor.workCycles;
            }
            if (now - lastWrite >= 4)
            {
                Snapshot();
                IssumResidentTools.Write("PlayModeLast.json", report);
                lastWrite = now;
            }
            if (simulation.currentMinute < simulation.startingMinute + 1475f && report.elapsed < 160f) return;
            Finish(false);
            EditorApplication.ExitPlaymode();
        }

        private static void Snapshot()
        {
            if (simulation == null) return;
            report.minute = simulation.currentMinute;
            report.averageFramesPerSecond = report.elapsed > 0f ? (Time.frameCount - firstFrame) / report.elapsed : 0f;
            report.frameAverageMilliseconds = report.averageFramesPerSecond > 0f ? 1000f / report.averageFramesPerSecond : 0f;
            report.residents = simulation.residents.Length;
            var playerCamera = simulation.player?.GetComponentInChildren<Camera>();
            report.fpsCameraActive = playerCamera != null && playerCamera.enabled && playerCamera.name == "Issum FPS Camera" &&
                simulation.player.GetComponent<CharacterController>() != null;
            report.agentReferencesValid = simulation.residents.All(a => a != null && a.agent != null && a.motion != null &&
                a.motion.skin != null && a.motion.skin.sharedMesh != null && a.original != null &&
                a.home != null && a.work != null && a.social != null);
            report.noDuplicateOriginals = report.agentReferencesValid &&
                simulation.residents.Select(a => a.original).Distinct().Count() == simulation.residents.Length &&
                simulation.residents.Select(a => a.identity).Distinct().Count() == simulation.residents.Length &&
                simulation.residents.All(a => !a.original.enabled && a.motion.skin.enabled);

            for (int i = 0; i < simulation.residents.Length; i++)
            {
                var a = simulation.residents[i];
                var r = report.actors[i];
                if (a == null || a.agent == null || a.motion == null) { r.failure = "Missing actor references"; continue; }
                r.id = a.identity; r.name = a.displayName; r.job = a.job.ToString(); r.state = a.state.ToString();
                r.workLocation = a.workLabel; r.metresTravelled = a.distanceTravelled;
                r.animatedFrames = a.motion.animatedFrames; r.workVisits = a.workVisits; r.workCycles = a.workCycles;
                r.patrolStops = a.patrolStops; r.socialVisits = a.socialVisits; r.restVisits = a.restVisits;
                r.sleepVisits = a.sleepVisits; r.meals = a.meals;
                r.nearTicks = a.detailedTicks; r.farTicks = a.distantTicks;
                r.rejectedPaths = a.rejectedPaths; r.unsupportedSamples = a.unsupportedSamples;
                r.onNavMesh = a.agent.isOnNavMesh; r.originalHidden = a.original != null && !a.original.enabled;
                r.groundAtAgent = r.onNavMesh && simulation.HasGround(a.agent.nextPosition, a.agent.height);
                r.homePath = PathExists(a.agent, a.home); r.workPath = PathExists(a.agent, a.work);
                r.socialPath = PathExists(a.agent, a.social);
                r.failure = !r.onNavMesh ? "Agent off NavMesh" : !r.groundAtAgent ? "No ground at agent" :
                    !r.homePath || !r.workPath || !r.socialPath ? "Incomplete route" : null;
            }
            report.animated = report.actors.Count(r => r.animatedFrames > 0);
            report.reachedWork = report.actors.Count(r => r.workVisits > 0);
            report.worked = report.actors.Count(r => r.workCycles > 0);
            report.socialized = report.actors.Count(r => r.socialVisits > 0);
            report.rested = report.actors.Count(r => r.restVisits > 0);
            report.slept = report.actors.Count(r => r.sleepVisits > 0);
            report.ate = report.actors.Count(r => r.meals > 0);
            report.routeFailures = report.actors.Sum(r => r.rejectedPaths);
            report.unsupportedSamples = report.actors.Sum(r => r.unsupportedSamples);
            report.distantWorked = report.actors.Count(r => r.farWorkCycles > 0);
            report.detailedWorked = report.actors.Count(r => r.nearWorkCycles > 0);
            report.structuralPassed = report.agentReferencesValid && report.noDuplicateOriginals && report.fpsCameraActive &&
                report.actors.All(r => string.IsNullOrEmpty(r.failure));
            report.playbackPassed = report.finished && !report.interrupted && report.structuralPassed && report.errors == 0 &&
                report.animated == report.residents && report.reachedWork == report.residents && report.unsupportedSamples == 0 &&
                report.actors.All(r => r.metresTravelled > .1f && r.nearTicks > 0 && r.farTicks > 0);
        }

        private static bool PathExists(NavMeshAgent agent, Transform target)
        {
            if (!agent.isOnNavMesh || target == null) return false;
            var path = new NavMeshPath();
            return agent.CalculatePath(target.position, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Warning) report.warnings++;
            else if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) report.errors++;
            else return;
            if (report.console.Count < 24) report.console.Add(type + " " + message);
        }

        private static void Finish(bool interrupted)
        {
            report.interrupted = interrupted;
            report.finished = true;
            Snapshot();
            EditorApplication.update -= Observe;
            Application.logMessageReceived -= OnLog;
            SessionState.EraseBool(Session);
            if (simulation != null)
            {
                simulation.nearRadius = oldRadius;
                simulation.minutesPerSecond = oldRate;
            }
            IssumResidentTools.Write("PlayModeLast.json", report);
            Debug.Log($"Issum Residents play validation: {report.reachedWork}/{report.residents} reached work, {report.animated} animated, {report.errors} errors. See PlayModeLast.json.");
        }
    }
}


