using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using FloatingIslandDefense.Residents;
using IslandLife;
using IslandSurvival.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Observes the saved production scene. All gameplay writes use a fresh QA profile.
// No scene/asset save, scene opening, refresh, navigation bake, or lighting edit occurs here.
[InitializeOnLoad]
public static class ModernHarborQA
{
    public const string Report = "SketchfabReports/ModernHarbor";
    const string ScenePath = "Assets/Scenes/IslandLifeFinal.unity";
    const string Key = "IslandLife.ModernHarbor.QA", SuffixKey = "IslandLife.Final.SaveSuffix";
    const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const float ObserveSeconds = 43f;
    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    static bool running, finishing, before;
    static double started, at, pollAt;
    static int stage, errors, lastFrame = -1, routeSteps;
    static FirstDay day;
    static HarborLife harbor;
    static CoastalSeafaring sea;
    static Camera camera;
    static Vector3 berth, savedPlayer;
    static Quaternion savedPlayerRotation;
    static float savedMinute, savedTimeScale, castAt, observationAt;
    static bool savedPlayerEnabled;
    static int originalCoins, originalSeaCatch;
    static FirstDay.Chapter originalChapter;
    static string runtimeResidents;
    static Batch batch;
    static readonly List<string> messages = new List<string>();
    static readonly List<Motion> motions = new List<Motion>();
    static readonly List<CrewSample> crew = new List<CrewSample>();

    [Serializable] public sealed class Baseline
    {
        public string sceneHash, residents, boats, arrival, navigation;
        public Vector3 shippingLane;
        public int playerControllers, capsules, residentsCount;
    }
    [Serializable] public sealed class MotionResult
    {
        public string name;
        public int samples;
        public float seconds, heaveRange, angleRange;
        public Vector3 first, last;
    }
    [Serializable] public sealed class CrewResult
    {
        public string name, deck;
        public int samples, animatorStates;
        public int walkFrames, workFrames, walkBoneFrames, workBoneFrames, observedLoops;
        public float pathDistance, localDisplacement, boneAngle, normalizedTimeRange;
        public Vector3 localMin, localMax;
        public bool animator, finiteMesh, onDeck, walkingRoute;
    }
    [Serializable] public sealed class Batch
    {
        public string phase, scene, unity, profile, startedUtc, finishedUtc;
        public bool passed, realSaveUnchanged, sceneUnchanged, navUnchanged, cleanEditor;
        public int runtimeErrors, residents, crewActors, playerControllers, capsules, fishingFleet, navigationCalls;
        public float observedSeconds, navigationDistance;
        public MotionResult[] boatMotion;
        public CrewResult[] crew;
        public string[] notes;
    }
    [Serializable] public sealed class CapturePlan { public Vector3 eye, target, waterEye, waterTarget; }

    sealed class Motion
    {
        public Transform hull;
        public Quaternion firstRotation;
        public Vector3 first;
        public float minY = float.PositiveInfinity, maxY = float.NegativeInfinity, maxAngle;
        public readonly List<float> heights = new List<float>();
        public readonly List<float> times = new List<float>();
    }
    sealed class CrewSample
    {
        public object actor;
        public object definition;
        public Transform root, deck;
        public Animator animator;
        public Transform[] bones;
        public Quaternion[] firstBones;
        public Vector3 first, previous, min, max;
        public float pathDistance, displacement, boneAngle, minTime = float.PositiveInfinity, maxTime = float.NegativeInfinity;
        public int samples;
        public float previousPhase;
        public int observedLoops;
        public bool walkingRoute;
        public readonly HashSet<int> states = new HashSet<int>();
    }

    static ModernHarborQA()
    {
        EditorApplication.update += Poll;
        EditorApplication.playModeStateChanged += Mode;
    }

    public static void Run(bool baseline = false)
    {
        Need(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating,
            "QA requires idle Edit Mode.");
        var scene = SceneManager.GetActiveScene();
        Need(scene.path == ScenePath && !scene.isDirty, "QA requires the saved production IslandLifeFinal scene.");
        Need(!NavigationDirty(), "A navigation asset was already dirty before harbor QA.");
        Need(!SessionState.GetBool(Key, false), "Harbor QA is already active.");
        Need(!SessionState.GetBool("IslandLife.Final.PlayTest", false), "Day-one regression is already active.");
        harbor = Object.FindObjectsByType<HarborLife>().Single(h => h.name == "Issum Harbor District");
        Need(harbor.boats != null && harbor.boats.Length == 3 && harbor.boats.All(b => b != null), "Original three hull references are required.");
        Directory.CreateDirectory(Report);
        var snapshot = new Baseline {
            sceneHash = Hash(ScenePath), navigation = NavigationFingerprint(), residents = Residents(),
            residentsCount = Object.FindObjectsByType<IssumResident>().Length,
            boats = BoatSignature(harbor), arrival = NodePath(harbor.lateArrival != null ? harbor.lateArrival.transform : null),
            shippingLane = harbor.shippingLane,
            playerControllers = Object.FindObjectsByType<PlayerController>().Length,
            capsules = Object.FindObjectsByType<CharacterController>().Length
        };
        Need(snapshot.residentsCount == 100, "Expected 100 original residents before Play.");
        SessionState.SetString(Key + ".Baseline", JsonUtility.ToJson(snapshot));
        SessionState.SetBool(Key + ".Before", baseline);
        SessionState.SetString(Key + ".OldSuffix", SessionState.GetString(SuffixKey, ""));
        SessionState.SetBool(Key + ".OldTest", SessionState.GetBool("IslandLife.Final.PlayTest", false));
        SessionState.SetBool(Key + ".HadSave", PlayerPrefs.HasKey(FirstDay.FinalSaveKey));
        SessionState.SetString(Key + ".Save", PlayerPrefs.GetString(FirstDay.FinalSaveKey, ""));
        SessionState.SetBool(Key + ".Background", Application.runInBackground);
        SessionState.SetFloat(Key + ".TimeScale", Time.timeScale);
        SessionState.SetInt(Key + ".Cursor", (int)Cursor.lockState);
        SessionState.SetBool(Key + ".CursorVisible", Cursor.visible);
        string suffix = ".modern-harbor-qa-" + Guid.NewGuid().ToString("N");
        SessionState.SetString(Key + ".Profile", FirstDay.FinalSaveKey + suffix);
        SessionState.SetBool("IslandLife.Final.PlayTest", false);
        SessionState.SetString(SuffixKey, suffix);
        SessionState.SetBool(Key, true);
        Application.runInBackground = true;
        EditorApplication.EnterPlaymode();
    }

    static void Poll()
    {
        if (running) { Tick(); return; }
        if (EditorApplication.timeSinceStartup < pollAt || EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode) return;
        pollAt = EditorApplication.timeSinceStartup + .35;
        string request = Report + "/QA.request";
        if (!File.Exists(request)) return;
        string action;
        try { action = File.ReadAllText(request).Trim(); File.Delete(request); }
        catch (IOException) { return; }
        try {
            if (action == "Before") Run(true);
            else if (action == "Test") Run(false);
            else throw new InvalidOperationException("Unknown harbor QA action: " + action);
        }
        catch (Exception e) { File.WriteAllText(Report + "/QAFailure.txt", e.ToString()); Debug.LogException(e); }
    }

    static void Mode(PlayModeStateChange change)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            before = SessionState.GetBool(Key + ".Before", false);
            running = true; finishing = false; stage = errors = routeSteps = 0; lastFrame = -1;
            day = null; sea = null; camera = null; batch = null; motions.Clear(); crew.Clear(); messages.Clear();
            started = at = EditorApplication.timeSinceStartup;
            Application.logMessageReceived += Log;
            Application.runInBackground = true;
        }
        if (change == PlayModeStateChange.ExitingPlayMode)
        {
            if (running && !finishing) {
                messages.Add("Play was stopped before QA finished.");
                StoreResult(false);
            }
            RestoreRuntime();
            running = false;
            Application.logMessageReceived -= Log;
            PlayerPrefs.DeleteKey(SessionState.GetString(Key + ".Profile", ""));
            PlayerPrefs.Save();
        }
        if (change == PlayModeStateChange.EnteredEditMode)
        {
            try { FinalizeReport(); }
            finally {
                SessionState.SetString(SuffixKey, SessionState.GetString(Key + ".OldSuffix", ""));
                SessionState.SetBool("IslandLife.Final.PlayTest", SessionState.GetBool(Key + ".OldTest", false));
                Application.runInBackground = SessionState.GetBool(Key + ".Background", false);
                Time.timeScale = SessionState.GetFloat(Key + ".TimeScale", 1f);
                Cursor.lockState = (CursorLockMode)SessionState.GetInt(Key + ".Cursor", 0);
                Cursor.visible = SessionState.GetBool(Key + ".CursorVisible", true);
                SessionState.EraseBool(Key);
            }
        }
    }

    static void Log(string message, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert ||
            message.Contains("No coastal NavMesh") || message.Contains("no valid NavMesh")) {
            errors++;
            if (messages.Count < 60) messages.Add(type + ": " + message + " | " + stack);
        }
    }

    static void Tick()
    {
        try {
            Need(EditorApplication.timeSinceStartup - started < 100, "Harbor QA timeout at stage " + stage);
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            if (stage == 0) {
                if (EditorApplication.timeSinceStartup - started < 2) return;
                day = Object.FindAnyObjectByType<FirstDay>(); sea = CoastalSeafaring.Active;
                if (day == null || sea == null) return;
                Need(day.finalRoute && day.notes != null && day.notes.player != null, "Production day route/player missing.");
                harbor = Object.FindObjectsByType<HarborLife>().Single(h => h.name == "Issum Harbor District");
                camera = day.atmosphere.playerView;
                savedPlayer = day.notes.player.position; savedPlayerRotation = day.notes.player.rotation;
                savedMinute = day.atmosphere.townClock.currentMinute; savedTimeScale = Time.timeScale;
                savedPlayerEnabled = day.notes.player.GetComponent<PlayerController>().enabled;
                InvokeDay("StartFinalGame", false);
                day.notes.player.GetComponent<PlayerController>().enabled = false;
                Time.timeScale = 1;
                day.atmosphere.townClock.currentMinute = 540;
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                originalCoins = day.notes.Coins; originalChapter = day.State; originalSeaCatch = day.SeaCatch;
                Need(originalCoins == 0 && originalChapter == FirstDay.Chapter.Welcome, "Isolated new game was not clean.");
                Need(PlayerPrefs.GetString(FirstDay.FinalSaveKey, "") == SessionState.GetString(Key + ".Save", ""), "Real save changed at boot.");
                berth = sea.PlayerBoat.position;
                batch = new Batch { phase = before ? "Before" : "After", scene = ScenePath, unity = Application.unityVersion,
                    profile = SessionState.GetString(Key + ".Profile", ""), startedUtc = DateTime.UtcNow.ToString("O") };
                CheckOriginalReferences();
                if (!before) SetupObservations();
                observationAt = Time.time;
                Next(1); return;
            }
            Cursor.lockState = CursorLockMode.None;
            if (!before && stage < 20) SampleObservations();
            double elapsed = EditorApplication.timeSinceStartup - at;
            if (stage == 1 && elapsed > .5) {
                runtimeResidents = Residents();
                CaptureHarbor(before ? "Before" : "After-start");
                if (before) { Finish(true); return; }
                MovePlayer(sea.BoardingPoint);
                Need(sea.CanBoard && sea.Board() && sea.IsBoarded, "Could not board from the original dry landing.");
                messages.Add("PASS Board() at production dry landing " + sea.BoardingPoint);
                Next(2); return;
            }
            if (stage == 2) {
                NavigateToward(berth + harbor.shippingLane.normalized * 9f, .25f);
                float depth = sea.Surface - (float)typeof(CoastalSeafaring).GetMethod("Floor", AnyInstance).Invoke(sea, new object[] { sea.PlayerBoat.position });
                if (routeSteps < 6 || depth < .68f) {
                    Need(routeSteps < 52, "No safe fishing water reached with bounded navigation."); return;
                }
                Next(3); return;
            }
            if (stage == 3) {
                sea.Navigate(0, 0, .2f);
                if (elapsed < .6) return;
                Need(sea.Fish() && sea.PlayerLineOut, "Fish() did not cast in safe water.");
                Need(!sea.Fish(), "Early reel unexpectedly succeeded.");
                castAt = Time.time; Next(4); return;
            }
            if (stage == 4 && Time.time - castAt > 2.65f) {
                Need(sea.PlayerFishBite && sea.Fish() && day.SeaCatch == originalSeaCatch + 1, "Actual timed fish bite/reel failed.");
                Need(day.notes.Coins == originalCoins && day.State == originalChapter, "Sea fishing changed mission/currency.");
                messages.Add("PASS bounded Navigate() calls=" + batch.navigationCalls + "; distance=" + batch.navigationDistance.ToString("F2", Invariant) + "m; timed Fish() + early-reel rejection.");
                Next(5); return;
            }
            if (stage == 5) {
                float distance = Vector3.ProjectOnPlane(sea.PlayerBoat.position - berth, Vector3.up).magnitude;
                if (distance > .45f) {
                    NavigateToward(berth, distance < 2f ? .10f : .22f);
                    Need(elapsed < 30, "Could not navigate back to the original berth."); return;
                }
                sea.Navigate(0, 0, .3f);
                Need(sea.Disembark() && !sea.IsBoarded, "Disembark() failed at the original berth.");
                Need(day.notes.player.GetComponent<CharacterController>().enabled, "Player capsule did not resume after disembarking.");
                Need(Vector3.Distance(day.notes.player.position, sea.BoardingPoint) < 4.5f && day.notes.player.position.y > sea.Surface,
                    "Disembark did not return to the original dry landing.");
                messages.Add("PASS return to original berth and dry Disembark(); capsule restored.");
                CaptureNativeModes();
                Next(6); return;
            }
            if (stage == 6 && Time.time - observationAt >= ObserveSeconds) {
                CheckObservations();
                CheckOriginalReferences();
                Need(Residents() == runtimeResidents, "Resident job/home/work assignments changed during harbor observation.");
                Need(day.notes.Coins == originalCoins && day.State == originalChapter, "Harbor QA changed quest/currency state.");
                Need(errors == 0, "New runtime errors/navigation warnings=" + errors);
                day.atmosphere.townClock.currentMinute = 540;
                Next(20); return;
            }
            if (stage == 20 && elapsed > .3) {
                CaptureHarbor("After");
                CaptureCrew();
                Finish(true);
            }
        }
        catch (Exception e) { messages.Add(e.ToString()); Finish(false); }
    }

    static void SetupObservations()
    {
        var component = Object.FindObjectsByType<MonoBehaviour>()
            .SingleOrDefault(c => c != null && c.GetType().Name == "HarborDeckCrew");
        Need(component != null, "HarborDeckCrew runtime component is missing.");
        object collection = Member(component, "Crew", "Actors", "actors");
        Need(collection is IEnumerable, "HarborDeckCrew exposes no enumerable Actors.");
        object[] definitions = (Member(component, "actors") as IEnumerable)?.Cast<object>().ToArray() ?? Array.Empty<object>();
        foreach (object actor in (IEnumerable)collection) {
            var root = AsTransform(Member(actor, "Root", "root", "visual", "Visual"));
            var deck = AsTransform(Member(actor, "Hull", "hull", "Deck", "deck", "boat", "Boat"));
            var animator = Member(actor, "Animator", "animator") as Animator;
            if (animator == null && root != null) animator = root.GetComponentInChildren<Animator>(true);
            Need(root != null && deck != null && animator != null && animator.runtimeAnimatorController != null, "Incomplete crew actor.");
            var bones = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(s => s.bones).Where(b => b != null).Distinct().ToArray();
            Need(bones.Length >= 8, "Crew does not have a valid animated bone rig: " + root.name);
            Vector3 p = deck.InverseTransformPoint(root.position);
            string actorName = Member(actor, "Name", "name") as string;
            object definition = definitions.FirstOrDefault(d => (Member(d, "name") as string) == actorName);
            Need(definition != null, "No authored deck route for crew " + actorName);
            var path = Member(definition, "path") as Vector3[] ?? Array.Empty<Vector3>();
            Vector3 workPoint = (Vector3)Member(definition, "workPoint");
            bool walkingRoute = path.Any(v => Vector3.Distance(v, workPoint) > .02f);
            crew.Add(new CrewSample { actor = actor, definition = definition, root = root, deck = deck, animator = animator, bones = bones,
                firstBones = bones.Select(b => b.localRotation).ToArray(), first = p, previous = p, min = p, max = p, walkingRoute = walkingRoute });
        }
        Need(crew.Count == 4, "Expected four decorative deck actors, got " + crew.Count);
        Need(crew.Select(c => c.root).Distinct().Count() == 4, "Duplicate crew actor references.");
        Need(crew.Select(c => c.deck).Distinct().Count() == 2, "Crew must occupy the launch and cargo decks.");
        Need(crew.Count(c => c.walkingRoute) == 3, "Expected three walking deck workers plus one captain.");
        var fleet = sea.transform.GetComponentsInChildren<Transform>(true);
        Need(crew.All(c => !c.root.IsChildOf(sea.transform)), "Decorative crew was copied into player/fishing fleet.");
        Need(sea.GetComponentsInChildren<Animator>(true).Length == 0 && sea.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length == 0,
            "Decorative animated bodies were copied beneath the player/fishing hulls.");
        Need(crew.All(c => c.root.GetComponentsInChildren<Collider>(true).Length == 0 && c.root.GetComponentsInChildren<NavMeshAgent>(true).Length == 0),
            "Visual deck crew added collisions or navigation agents.");
        Need(!fleet.Any(t => t.GetComponent<MonoBehaviour>() != null && t.GetComponents<MonoBehaviour>().Any(m => m != null && m.GetType().Name == "HarborDeckCrew")), "Crew runtime helper duplicated beneath seafaring fleet.");
        var baseline = JsonUtility.FromJson<Baseline>(SessionState.GetString(Key + ".Baseline", ""));
        Need(Object.FindObjectsByType<PlayerController>().Length == baseline.playerControllers, "A player controller was cloned into the new crew.");
        Need(Object.FindObjectsByType<CharacterController>().Length == baseline.capsules, "A character controller was cloned into the new crew.");
        Need(Object.FindObjectsByType<IssumResident>().Length == 100, "New crew duplicated original resident AI.");
        foreach (var hull in harbor.boats.Concat(crew.Select(c => c.deck)).Distinct())
            motions.Add(new Motion { hull = hull, first = hull.localPosition, firstRotation = hull.localRotation });
        batch.crewActors = crew.Count; batch.fishingFleet = sea.FleetSize;
        Need(batch.fishingFleet == 5, "Original five fishing vessels changed.");
        messages.Add("PASS four visual crew, two decks, 100 residents, one original player/capsule set, five original fishing vessels.");
    }

    static void SampleObservations()
    {
        if (Time.timeScale <= 0) return;
        foreach (var m in motions) {
            float y = m.hull.localPosition.y;
            m.minY = Mathf.Min(m.minY, y); m.maxY = Mathf.Max(m.maxY, y);
            m.maxAngle = Mathf.Max(m.maxAngle, Quaternion.Angle(m.firstRotation, m.hull.localRotation));
            m.heights.Add(y); m.times.Add(Time.time);
        }
        foreach (var c in crew) {
            Need(c.root != null && c.deck != null && c.animator != null && c.animator.isActiveAndEnabled, "Crew actor disappeared/disabled.");
            Vector3 p = c.deck.InverseTransformPoint(c.root.position);
            Need(Finite(p), "Nonfinite crew root.");
            c.min = Vector3.Min(c.min, p); c.max = Vector3.Max(c.max, p);
            c.pathDistance += Vector3.Distance(c.previous, p); c.previous = p;
            c.displacement = Mathf.Max(c.displacement, Vector3.Distance(c.first, p));
            Need(InsideDeck(c, p), "Crew left permitted deck bounds: " + c.root.name + " / " + p);
            for (int i = 0; i < c.bones.Length; i++) {
                Need(Finite(c.bones[i].localPosition) && Finite(c.bones[i].localRotation), "Nonfinite crew bone.");
                c.boneAngle = Mathf.Max(c.boneAngle, Quaternion.Angle(c.firstBones[i], c.bones[i].localRotation));
            }
            var state = c.animator.GetCurrentAnimatorStateInfo(0);
            c.states.Add(state.shortNameHash); c.minTime = Mathf.Min(c.minTime, state.normalizedTime); c.maxTime = Mathf.Max(c.maxTime, state.normalizedTime);
            float phase = Number(Member(c.actor, "Phase"));
            if (c.samples > 0 && phase + .1f < c.previousPhase) c.observedLoops++;
            c.previousPhase = phase;
            c.samples++;
        }
    }

    static bool InsideDeck(CrewSample c, Vector3 point)
    {
        // A valid route must also stay inside the rendered hull footprint, not merely its own waypoint envelope.
        Bounds footprint = default; bool hasFootprint = false;
        foreach (var renderer in c.deck.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled))
            foreach (var corner in BoundsCorners(renderer.localBounds)) {
                Vector3 local = c.deck.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                if (!hasFootprint) { footprint = new Bounds(local, Vector3.zero); hasFootprint = true; }
                else footprint.Encapsulate(local);
            }
        if (!hasFootprint || point.x < footprint.min.x - .05f || point.x > footprint.max.x + .05f ||
            point.z < footprint.min.z - .05f || point.z > footprint.max.z + .05f) return false;
        object bounds = Member(c.actor, "DeckBounds", "deckBounds", "Bounds", "bounds");
        if (bounds is Bounds b) { b.Expand(.12f); return b.Contains(point); }
        var authoredPath = Member(c.definition, "path") as Vector3[];
        object work = Member(c.definition, "workPoint");
        if (authoredPath != null && work is Vector3 workPoint) {
            var pathBounds = new Bounds(workPoint, Vector3.one * .12f);
            foreach (var p in authoredPath) pathBounds.Encapsulate(p);
            pathBounds.Expand(.16f);
            return pathBounds.Contains(point);
        }
        // Fallback is deliberately conservative until a runtime Actor publishes its exact usable deck.
        var renderers = c.deck.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && !f.transform.IsChildOf(c.root));
        Bounds deckBounds = default; bool first = true;
        foreach (var f in renderers) foreach (var corner in BoundsCorners(f.sharedMesh.bounds)) {
            Vector3 p = c.deck.InverseTransformPoint(f.transform.TransformPoint(corner));
            if (first) { deckBounds = new Bounds(p, Vector3.zero); first = false; } else deckBounds.Encapsulate(p);
        }
        return !first && point.x >= deckBounds.min.x - .05f && point.x <= deckBounds.max.x + .05f &&
            point.z >= deckBounds.min.z - .05f && point.z <= deckBounds.max.z + .05f;
    }

    static void CheckObservations()
    {
        batch.observedSeconds = Time.time - observationAt;
        batch.boatMotion = motions.Select(m => new MotionResult { name = NodePath(m.hull), samples = m.heights.Count,
            seconds = m.times.Count > 1 ? m.times.Last() - m.times.First() : 0, heaveRange = m.maxY - m.minY,
            angleRange = m.maxAngle, first = m.first, last = m.hull.localPosition }).ToArray();
        Need(batch.boatMotion.All(m => m.samples > 20 && m.seconds >= 8 && m.heaveRange > .006f && m.angleRange > .2f), "A harbor hull did not heave/rock over actual frames.");
        for (int i = 0; i < motions.Count; i++) for (int j = i + 1; j < motions.Count; j++) {
            var a = motions[i]; var b = motions[j]; int n = Mathf.Min(a.heights.Count, b.heights.Count);
            float difference = 0;
            for (int k = 0; k < n; k++) difference = Mathf.Max(difference, Mathf.Abs((a.heights[k] - a.heights[0]) - (b.heights[k] - b.heights[0])));
            Need(difference > .002f, "Two boats share the same heave trajectory: " + a.hull.name + " / " + b.hull.name);
        }
        batch.crew = crew.Select(c => new CrewResult { name = c.root.name, deck = NodePath(c.deck), samples = c.samples,
            animator = c.animator.runtimeAnimatorController != null, animatorStates = c.states.Count, pathDistance = c.pathDistance,
            localDisplacement = c.displacement, boneAngle = c.boneAngle, normalizedTimeRange = c.maxTime - c.minTime,
            localMin = c.min, localMax = c.max, onDeck = true, finiteMesh = ValidateSkin(c),
            walkFrames = (int)Number(Member(c.actor, "WalkFrames")), workFrames = (int)Number(Member(c.actor, "WorkFrames")),
            walkBoneFrames = (int)Number(Member(c.actor, "WalkBoneFrames")), workBoneFrames = (int)Number(Member(c.actor, "WorkBoneFrames")),
            observedLoops = c.observedLoops, walkingRoute = c.walkingRoute }).ToArray();
        Need(batch.crew.All(c => c.samples > 40 && c.boneAngle > 2 && c.normalizedTimeRange > .05f && c.finiteMesh &&
            c.workFrames > 5 && c.workBoneFrames > 0 && c.observedLoops > 0 && (!c.walkingRoute ||
            c.pathDistance > .3f && c.localDisplacement > .08f && c.walkFrames > 5 && c.walkBoneFrames > 0 && c.animatorStates >= 2)),
            "Crew full loops/walk/work/Animator/bone motion did not run.");
        messages.Add("PASS actual-frame boat phase differences and 43-second bounded crew paths; changing Animator time and bone rotations; finite skinned mesh.");
    }

    static bool ValidateSkin(CrewSample c)
    {
        var mesh = new Mesh();
        try {
            foreach (var skin in c.root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
                Need(skin.sharedMesh != null && skin.bones.All(b => b != null), "Missing crew skin/bones.");
                Need(skin.sharedMaterials.All(m => m != null && m.shader != null && m.shader.isSupported && !ShaderUtil.ShaderHasError(m.shader)), "Invalid crew material/shader.");
                skin.BakeMesh(mesh);
                Need(Finite(mesh.bounds.center) && Finite(mesh.bounds.size) && mesh.bounds.size.magnitude < 5f && mesh.vertices.All(Finite), "Crew skin stretched or became nonfinite.");
            }
            return true;
        }
        finally { Object.DestroyImmediate(mesh); }
    }

    static void NavigateToward(Vector3 target, float delta)
    {
        Vector3 p = sea.PlayerBoat.position;
        Vector3 direction = Vector3.ProjectOnPlane(target - p, Vector3.up);
        float targetYaw = direction.sqrMagnitude > .0001f ? Quaternion.LookRotation(direction).eulerAngles.y : sea.PlayerBoat.eulerAngles.y;
        float turn = Mathf.Clamp(Mathf.DeltaAngle(sea.PlayerBoat.eulerAngles.y, targetYaw) / (58f * delta), -1, 1);
        bool moved = sea.Navigate(Mathf.Abs(Mathf.DeltaAngle(sea.PlayerBoat.eulerAngles.y, targetYaw)) > 65 ? 0 : 1, turn, delta);
        float distance = Vector3.ProjectOnPlane(sea.PlayerBoat.position - p, Vector3.up).magnitude;
        float maximum = (4.2f + sea.OceanCurrent(p).magnitude * 1.45f) * delta + .06f;
        Need(distance <= maximum, "Navigate exceeded its collision-bounded displacement.");
        if (!moved) Need(distance < .02f, "Rejected Navigate moved the boat through a collision.");
        Need(Finite(sea.PlayerBoat.position), "Boat navigation produced nonfinite position.");
        routeSteps++; batch.navigationCalls++; batch.navigationDistance += distance;
    }

    static void CheckOriginalReferences()
    {
        var baseline = JsonUtility.FromJson<Baseline>(SessionState.GetString(Key + ".Baseline", ""));
        Need(BoatSignature(harbor) == baseline.boats && harbor.shippingLane == baseline.shippingLane &&
            NodePath(harbor.lateArrival != null ? harbor.lateArrival.transform : null) == baseline.arrival, "Original hull array/shipping lane/arrival reference changed.");
        Need(harbor.lateArrival == day && Mathf.Approximately(day.ShipArrival, 0), "Initial mission ShipArrival/reference changed.");
        var offset = typeof(HarborLife).GetMethod("ShippingOffset", AnyInstance);
        Need(offset != null && Mathf.Approximately((float)offset.Invoke(harbor, new object[] { Time.time }), 1f - Mathf.SmoothStep(0, 1, day.ShipArrival)), "Actual shipping offset no longer follows ShipArrival.");
        batch.residents = Object.FindObjectsByType<IssumResident>().Length;
        batch.playerControllers = Object.FindObjectsByType<PlayerController>().Length;
        batch.capsules = Object.FindObjectsByType<CharacterController>().Length;
        Need(batch.residents == 100 && batch.playerControllers == baseline.playerControllers && batch.capsules == baseline.capsules, "Original population/player counts changed.");
    }

    static void CaptureHarbor(string label)
    {
        CapturePlan plan;
        string planPath = Report + "/CapturePlan.json";
        if (File.Exists(planPath)) plan = JsonUtility.FromJson<CapturePlan>(File.ReadAllText(planPath));
        else {
            Vector3 center = harbor.boats.Aggregate(Vector3.zero, (s, t) => s + t.position) / 3f;
            plan = new CapturePlan { eye = center + new Vector3(15, 12, 22), target = center + Vector3.up * .8f,
                waterEye = center + new Vector3(9, 2.6f, 11), waterTarget = center + Vector3.up * .8f };
            File.WriteAllText(planPath, JsonUtility.ToJson(plan, true));
        }
        Capture(label + "-Harbor", plan.eye, plan.target, 48);
        Capture(label + "-Waterline", plan.waterEye, plan.waterTarget, 52);
    }

    static void CaptureCrew()
    {
        int i = 0;
        foreach (var c in crew.GroupBy(c => c.deck).Select(g => g.First())) {
            Vector3 center = c.root.position + Vector3.up * .28f;
            Capture("After-Crew-" + i++, center + c.deck.right * 1.35f + c.deck.forward * 1.2f + Vector3.up * .45f, center, 40);
        }
    }

    static void CaptureNativeModes()
    {
        var view = camera.GetComponent<IssumVillageCamera>();
        var fps = camera.GetComponent<IssumFirstPersonView>();
        Need(view != null && fps != null, "Original G camera components missing.");
        int previous = (int)view.Current;
        float yaw = fps.LookYaw;
        try {
            fps.AlignYaw(Quaternion.LookRotation(harbor.boats[0].position - day.notes.player.position).eulerAngles.y);
            view.SetMode(0);
            for (int i = 0; i < 3; i++) {
                Need((int)view.Current == i && camera.isActiveAndEnabled, "Native G view mode failed.");
                Capture("After-G-" + i, camera.transform.position, camera.transform.position + camera.transform.forward, camera.fieldOfView);
                view.NextMode();
            }
            Need((int)view.Current == 0, "Native G mode cycle did not wrap.");
            messages.Add("PASS native SetMode/NextMode 0→1→2→0; same gameplay camera, all three captured.");
        }
        finally { fps.AlignYaw(yaw); view.SetMode(previous); }
    }

    static void Capture(string name, Vector3 eye, Vector3 target, float fov)
    {
        var position = camera.transform.position; var rotation = camera.transform.rotation;
        float oldFov = camera.fieldOfView, oldAspect = camera.aspect;
        var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(1440, 900, 24);
        Texture2D pixels = null;
        try {
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
            camera.fieldOfView = fov; camera.aspect = 1440f / 900;
            var request = new RenderPipeline.StandardRequest { destination = rt };
            Need(RenderPipeline.SupportsRenderRequest(camera, request), "Active URP cannot capture the actual gameplay camera.");
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = rt;
            pixels = new Texture2D(1440, 900, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, 1440, 900), 0, 0); pixels.Apply();
            File.WriteAllBytes(Report + "/" + name + ".png", pixels.EncodeToPNG());
        }
        finally {
            camera.transform.SetPositionAndRotation(position, rotation); camera.fieldOfView = oldFov; camera.aspect = oldAspect;
            camera.targetTexture = oldTarget; RenderTexture.active = oldActive;
            RenderTexture.ReleaseTemporary(rt); if (pixels != null) Object.DestroyImmediate(pixels);
        }
    }

    static void RestoreRuntime()
    {
        if (day == null || day.notes == null || day.notes.player == null) return;
        try {
            if (sea != null && sea.IsBoarded) sea.Disembark();
            MovePlayer(savedPlayer - Vector3.up * .025f); day.notes.player.rotation = savedPlayerRotation;
            day.notes.player.GetComponent<PlayerController>().enabled = savedPlayerEnabled;
            day.atmosphere.townClock.currentMinute = savedMinute; Time.timeScale = savedTimeScale;
        }
        catch (Exception e) { messages.Add("Runtime restore: " + e.Message); }
    }

    static void StoreResult(bool passed)
    {
        if (batch == null) batch = new Batch { phase = before ? "Before" : "After", scene = ScenePath, unity = Application.unityVersion };
        batch.passed = passed; batch.runtimeErrors = errors; batch.notes = messages.ToArray(); batch.finishedUtc = DateTime.UtcNow.ToString("O");
        SessionState.SetString(Key + ".Result", JsonUtility.ToJson(batch));
    }

    static void Finish(bool passed)
    {
        if (finishing) return;
        finishing = true; StoreResult(passed);
        EditorApplication.ExitPlaymode();
    }

    static void FinalizeReport()
    {
        var result = JsonUtility.FromJson<Batch>(SessionState.GetString(Key + ".Result", "{}"));
        var baseline = JsonUtility.FromJson<Baseline>(SessionState.GetString(Key + ".Baseline", "{}"));
        var notes = new List<string>(result.notes ?? Array.Empty<string>());
        result.realSaveUnchanged = PlayerPrefs.HasKey(FirstDay.FinalSaveKey) == SessionState.GetBool(Key + ".HadSave", false) &&
            PlayerPrefs.GetString(FirstDay.FinalSaveKey, "") == SessionState.GetString(Key + ".Save", "");
        result.sceneUnchanged = Hash(ScenePath) == baseline.sceneHash && Residents() == baseline.residents;
        result.navUnchanged = NavigationFingerprint() == baseline.navigation && !NavigationDirty();
        result.cleanEditor = SceneManager.GetActiveScene().path == ScenePath && !SceneManager.GetActiveScene().isDirty;
        result.passed &= result.realSaveUnchanged && result.sceneUnchanged && result.navUnchanged && result.cleanEditor && result.runtimeErrors == 0;
        notes.Add("RealSaveUnchanged=" + result.realSaveUnchanged + "; SceneAndAssignmentsUnchanged=" + result.sceneUnchanged +
            "; NavigationAssetsUnchanged=" + result.navUnchanged + "; CleanEditor=" + result.cleanEditor);
        notes.Add("API-driven verification; keyboard/mouse input and manual harbor traversal are not simulated. Full ShipArrival/reload/reward sequence is covered by the separate existing day-one regression.");
        notes.Add("Passed=" + result.passed + "; RuntimeErrors=" + result.runtimeErrors);
        result.notes = notes.ToArray();
        string label = result.phase == "Before" ? "Before" : "Play";
        File.WriteAllText(Report + "/" + label + ".json", JsonUtility.ToJson(result, true));
        File.WriteAllLines(Report + "/" + label + ".txt", notes);
        SessionState.SetBool(Key + ".OK", result.passed);
        if (!result.passed) File.WriteAllLines(Report + "/QAFailure.txt", notes);
    }

    static void MovePlayer(Vector3 position)
    {
        var capsule = day.notes.player.GetComponent<CharacterController>();
        bool enabled = capsule.enabled; capsule.enabled = false;
        day.notes.player.position = position + Vector3.up * .025f;
        capsule.enabled = enabled; Physics.SyncTransforms();
    }
    static void Next(int value) { stage = value; at = EditorApplication.timeSinceStartup; }
    static object InvokeDay(string name, params object[] args) => typeof(FirstDay).GetMethod(name, AnyInstance).Invoke(day, args);
    static Transform AsTransform(object value) => value is Transform t ? t : value is GameObject g ? g.transform : value is Component c ? c.transform : null;
    static object Member(object value, params string[] names)
    {
        if (value == null) return null;
        foreach (string name in names) {
            var p = value.GetType().GetProperty(name, AnyInstance); if (p != null) return p.GetValue(value);
            var f = value.GetType().GetField(name, AnyInstance); if (f != null) return f.GetValue(value);
        }
        return null;
    }
    static float Number(object value) => value == null ? 0 : Convert.ToSingle(value, Invariant);
    static IEnumerable<Vector3> BoundsCorners(Bounds b)
    {
        foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 })
            yield return b.center + Vector3.Scale(b.extents, new Vector3(x, y, z));
    }
    static string BoatSignature(HarborLife h) => string.Join("|", h.boats.Select(NodePath));
    static string Residents() => string.Join("\n", Object.FindObjectsByType<IssumResident>()
        .OrderBy(r => NodePath(r.transform), StringComparer.Ordinal).Select(r => NodePath(r.transform) + "|" + r.job + "|" + NodePath(r.home) + "|" + NodePath(r.work)));
    static string NodePath(Transform t) => t == null ? "<null>" : t.parent == null ? t.name : NodePath(t.parent) + "/" + t.name;
    static string NavigationFingerprint() => string.Join("\n", AssetDatabase.FindAssets("t:NavMeshData")
        .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal).Select(p => p + "|" + Hash(p)));
    static bool NavigationDirty() => Resources.FindObjectsOfTypeAll<NavMeshData>().Any(EditorUtility.IsDirty);
    static string Hash(string path) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", ""); }
    static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
    static bool Finite(Quaternion q) => Finite(q.x) && Finite(q.y) && Finite(q.z) && Finite(q.w);
    static void Need(bool condition, string message) { if (!condition) throw new InvalidOperationException("Modern harbor QA: " + message); }
}
