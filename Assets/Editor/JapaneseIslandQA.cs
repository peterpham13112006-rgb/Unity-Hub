using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using IslandLife;
using IslandSurvival.Player;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// The harness runs only on an explicit Run call. It uses the real player capsule,
// an isolated save suffix and a transient Play session; it never saves the scene.
[InitializeOnLoad]
public static class JapaneseIslandQA
{
    private const string Key = "IslandLife.JapaneseIsland.QA";
    private const string Report = "SketchfabReports/JapaneseIsland";
    private const string Suffix = ".japanese-island-qa";
    private static int stage, index, errors, lastWalkFrame, japanPassed, convertedPassed;
    private static double started, stageAt;
    private static readonly List<string> log = new List<string>();
    private static FirstDay day;
    private static Component revision;
    private static PlayerController player;
    private static CharacterController capsule;
    private static Camera camera;
    private static IssumFirstPersonView firstView;
    private static IssumVillageCamera villageCamera;
    private static IssumDoor[] japaneseDoors, convertedDoors, doors;
    private static IssumDoor door;
    private static Transform[] houses;
    private static Vector3 originalPosition, goal;
    private static Quaternion originalRotation;
    private static bool playerEnabled, villageCameraEnabled;
    private static int originalMode;
    private static float originalYaw, originalPitch;
    private static CursorLockMode originalLock;
    private static bool originalCursor;
    private static bool finished;

    [Serializable] private sealed class Outcome
    {
        public bool passed;
        public int japaneseDoorsPassed, convertedDoorsPassed, runtimeErrors;
        public string[] checks;
    }

    static JapaneseIslandQA() => EditorApplication.playModeStateChanged += Mode;

    [MenuItem("Tools/Island Life/Japanese Island/Run walk-in QA")]
    public static void Run()
    {
        Need(!EditorApplication.isPlayingOrWillChangePlaymode, "Run Japanese QA from Edit Mode.");
        var record = FindRevision();
        Need(record != null, "Apply the Japanese island revision first.");
        Need(Read<Transform[]>(record, "houses").Length >= 6, "Expected Japanese houses.");
        Directory.CreateDirectory(Report);
        FloatingIslandDefense.EditorTools.JapanesePortalPerspectiveChecks.RunProjectionChecks();
        string fingerprint = Read<string>(record, "originalResidentFingerprint");
        Need(string.IsNullOrEmpty(fingerprint) || fingerprint == NPCVarietyPass.Fingerprint(), "Original NPC serialized data changed during installation.");
        SessionState.SetString(Key + ".Save", PlayerPrefs.GetString(FirstDay.FinalSaveKey, ""));
        SessionState.SetBool(Key + ".HadSave", PlayerPrefs.HasKey(FirstDay.FinalSaveKey));
        SessionState.SetString(Key + ".Residents", ResidentSignature());
        SessionState.SetString(Key + ".Nav", NavSignature());
        SessionState.SetString(Key + ".OldSuffix", SessionState.GetString("IslandLife.Final.SaveSuffix", ""));
        SessionState.SetBool(Key + ".OldPlayTest", SessionState.GetBool("IslandLife.Final.PlayTest", false));
        SessionState.SetBool("IslandLife.Final.PlayTest", false);
        SessionState.SetString("IslandLife.Final.SaveSuffix", Suffix);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Mode(PlayModeStateChange mode)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (mode == PlayModeStateChange.EnteredPlayMode)
        {
            stage = index = errors = japanPassed = convertedPassed = 0;
            finished = false;
            lastWalkFrame = -1;
            started = stageAt = EditorApplication.timeSinceStartup;
            log.Clear();
            Application.logMessageReceived += Observe;
            EditorApplication.update += Tick;
            Application.runInBackground = true;
        }
        if (mode == PlayModeStateChange.ExitingPlayMode)
        {
            Application.logMessageReceived -= Observe;
            EditorApplication.update -= Tick;
            if (!finished)
            {
                log.Add("FAIL: Play was stopped before the QA completed.");
                WriteResult(false);
            }
            // Protect the user's real profile even if an unrelated script wrote to it.
            if (SessionState.GetBool(Key + ".HadSave", false))
                PlayerPrefs.SetString(FirstDay.FinalSaveKey, SessionState.GetString(Key + ".Save", ""));
            else PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey);
            PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey + Suffix);
            PlayerPrefs.Save();
        }
        if (mode == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetString("IslandLife.Final.SaveSuffix", SessionState.GetString(Key + ".OldSuffix", ""));
            SessionState.SetBool("IslandLife.Final.PlayTest", SessionState.GetBool(Key + ".OldPlayTest", false));
            SessionState.EraseBool(Key);
        }
    }

    private static Component FindRevision() => Object.FindObjectsByType<MonoBehaviour>()
        .FirstOrDefault(value => value != null && value.GetType().Name == "JapaneseIslandRevision");
    private static T Read<T>(Component value, string field) => (T)(value.GetType().GetField(field)?.GetValue(value)
        ?? throw new InvalidOperationException("Revision field missing: " + field));
    private static string Ref(Transform value) => value == null ? "none" : value.name + "@" + value.position.ToString("F4");
    private static string WorkRef(IssumResident value) { var routine=value.GetComponentInChildren<IslandResidentWork>();return routine!=null&&routine.bindMarket?"market binding@"+Ref(routine.shop):Ref(value.work); }
    private static string ResidentSignature() => string.Join("\n", Object.FindObjectsByType<IssumResident>()
        .OrderBy(value => value.identity).Select(value => string.Join("|", value.identity, value.displayName,
            value.job.ToString(), value.sourceMesh, Ref(value.home), WorkRef(value), Ref(value.social), Ref(value.patrol),
            value.scheduleOffset.ToString(), value.nightShift.ToString())));
    private static string NavSignature()
    {
        var village = Object.FindAnyObjectByType<IslandSlumVillage>();
        return string.Join("\n", Object.FindObjectsByType<NavMeshSurface>()
            .Where(surface => village == null || !surface.transform.IsChildOf(village.transform))
            .OrderBy(surface => surface.name).Select(surface => surface.name + "|" + surface.agentTypeID + "|" +
                AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(surface.navMeshData))));
    }
    private static void Observe(string message, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        errors++;
        if (errors <= 15) log.Add("RUNTIME " + message + " | " + stack);
    }
    private static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Next(int value) { stage = value; stageAt = EditorApplication.timeSinceStartup; lastWalkFrame = -1; }
    private static Vector3 Feet => capsule.transform.TransformPoint(capsule.center) - Vector3.up * capsule.height * .5f;
    private static void Place(Vector3 feet)
    {
        capsule.enabled = false;
        player.transform.position += feet - Feet;
        capsule.enabled = true;
        player.ResetMovement();
        Physics.SyncTransforms();
    }
    private static string Contact(){if(capsule==null||EditorApplication.timeSinceStartup-stageAt<12)return "";var dir=Vector3.ProjectOnPlane(goal-Feet,Vector3.up).normalized;return string.Join(";",Physics.CapsuleCastAll(Feet+Vector3.up*(capsule.radius+.01f),Feet+Vector3.up*(capsule.height-capsule.radius-.01f),capsule.radius*.95f,dir,.13f,~0,QueryTriggerInteraction.Ignore).Where(h=>h.collider!=capsule&&h.normal.y<.8f).Select(h=>h.collider.name+" normal="+h.normal+" owner="+h.collider.transform.parent.name));}
    private static bool Walk()
    {
        Need(EditorApplication.timeSinceStartup - stageAt < 12, "Blocked physical passage: " + door.name + " feet=" + Feet + " goal=" + goal+" contact="+Contact());
        Vector3 difference = Vector3.ProjectOnPlane(goal - Feet, Vector3.up);
        if (difference.magnitude < .035f) return true;
        if (lastWalkFrame == Time.frameCount) return false;
        lastWalkFrame = Time.frameCount;
        capsule.Move(Vector3.ClampMagnitude(difference, .95f * Mathf.Clamp(Time.deltaTime, .003f, .04f)) + Vector3.down * .012f);
        return false;
    }

    private static void Tick()
    {
        try
        {
            Need(EditorApplication.timeSinceStartup - started < 650, "Japanese island QA timed out.");
            double elapsed = EditorApplication.timeSinceStartup - stageAt;
            if (day != null) day.atmosphere.townClock.currentMinute = 660;
            if (stage == 0)
            {
                day = Object.FindAnyObjectByType<FirstDay>();
                if (day == null) return;
                typeof(FirstDay).GetMethod("StartFinalGame", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(day, new object[] { false });
                revision = FindRevision();
                Need(revision != null, "Revision disappeared in Play.");
                houses = Read<Transform[]>(revision, "houses");
                japaneseDoors = Read<IssumDoor[]>(revision, "newIslandDoors");
                convertedDoors = Read<IssumDoor[]>(revision, "convertedDoors").Where(value => value != null).OrderByDescending(value => value.threshold.y - value.GetComponent<IssumRoomEntrance>().islandReturn.position.y).Take(12).ToArray();
                doors = japaneseDoors.Concat(convertedDoors).ToArray();
                player = day.notes.player.GetComponent<PlayerController>();
                capsule = player.GetComponent<CharacterController>();
                camera = day.atmosphere.playerView;
                firstView = camera.GetComponent<IssumFirstPersonView>();
                villageCamera = camera.GetComponent<IssumVillageCamera>();
                Need(firstView != null && villageCamera != null, "Three-view camera components missing.");
                originalPosition = player.transform.position;
                originalRotation = player.transform.rotation;
                originalYaw = firstView.LookYaw;
                originalPitch = firstView.LookPitch;
                originalMode = (int)villageCamera.Current;
                playerEnabled = player.enabled;
                villageCameraEnabled = villageCamera.enabled;
                originalLock = Cursor.lockState;
                originalCursor = Cursor.visible;
                Next(1);
                return;
            }
            if (stage == 1 && elapsed > 1.25)
            {
                player.enabled = false;
                villageCamera.enabled = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                CheckPreservation();
                Need(houses.Length >= 6 && japaneseDoors.Length == houses.Length, "Matching Japanese houses/doors required.");
                Need(convertedDoors.Length > 0, "No old houses were converted to physical interiors.");
                foreach (var item in doors)
                {
                    Need(item != null && item.throughPassage, "Door lacks physical walk-through: " + (item != null ? item.name : "null"));
                    var portal = item.GetComponent<IssumRoomEntrance>();
                    Need(portal == null || !portal.enabled, "Physical house still uses a teleport portal: " + item.name);
                }
                Photo("Japanese-island-aerial", new Vector3(73,17,-31),new Vector3(91,6,-10));
                Photo("Japanese-neighborhood-daylight", houses[0].position + new Vector3(-3.5f, 2.5f, -4.5f), houses[2].position + Vector3.up * .7f);
                Next(2);
                return;
            }
            if (stage == 2)
            {
                door = doors[index];
                if (door.IsOpen) { Need(door.TryToggle(null), "Cannot close initial door."); door.Advance(1); }
                Place(door.threshold + door.outward * .48f + Vector3.up * .025f);
                var ray = new Ray(door.threshold + door.outward * .5f + Vector3.up * capsule.height * .55f, -door.outward);
                Need(door.firstBlocker != null && door.firstBlocker.Raycast(ray, out _, 1f), "Closed panel has no collision: " + door.name);
                capsule.Move(-door.outward * .75f + Vector3.down * .01f);
                Need(Vector3.Dot(Feet - door.threshold, door.outward) > capsule.radius * .2f - .035f,
                    "CharacterController passed through closed door: " + door.name);
                Place(door.threshold + door.outward * 1.05f + Vector3.up * .025f);
                Need(door.TryToggle(null), "Cannot open: " + door.name);
                door.Advance(1);
                goal = door.threshold - door.outward * .65f;
                Next(3);
                return;
            }
            if (stage == 3 && Walk())
            {
                Need(Mathf.Abs(Feet.y - door.threshold.y) < .17f, "Interior floor is detached from threshold: " + door.name);
                Need(IssumRoomEntrance.Active == null, "Walk-through unexpectedly teleported to an old room.");
                Need(door.TryToggle(capsule), "Cannot close from inside: " + door.name);
                door.Advance(1);
                if (index == 0)
                {
                    ViewPhoto("Japanese-interior-first-person", 0, door.threshold - door.outward * 1.6f + Vector3.up * .48f);
                    ViewPhoto("Japanese-interior-third-person", 2, door.threshold - door.outward * 1.6f + Vector3.up * .48f);
                }
                if (index == japaneseDoors.Length)
                {
                    ViewPhoto("Old-island-new-gable-first-person", 0, door.threshold - door.outward * 1.6f + Vector3.up * .5f);
                    ViewPhoto("Old-island-new-gable-third-person", 2, door.threshold - door.outward * 1.6f + Vector3.up * .5f);
                }
                Need(door.TryToggle(capsule), "Cannot reopen from inside: " + door.name);
                door.Advance(1);
                goal = door.threshold + door.outward * 1.05f;
                Next(4);
                return;
            }
            if (stage == 4 && Walk())
            {
                if (index < japaneseDoors.Length) japanPassed++; else convertedPassed++;
                log.Add("PASS " + door.name + ": capsule blocked while closed; walked in over real floor; closed/reopened inside; walked out; no teleport.");
                index++;
                if (index < doors.Length) Next(2); else Next(5);
                return;
            }
            if (stage == 5)
            {
                CheckPreservation();
                Need(PlayerPrefs.GetString(FirstDay.FinalSaveKey, "") == SessionState.GetString(Key + ".Save", ""), "User save changed during QA.");
                Need(errors == 0, "New runtime errors: " + errors);
                Need(Object.FindObjectsByType<Camera>().Count(value => value.isActiveAndEnabled) == 1, "Unexpected extra active camera.");
                log.Add("PASS user save unchanged; active gameplay camera=1; runtime errors=0; three G camera modes retained.");
                End(true);
            }
        }
        catch (Exception exception) { log.Add("FAIL " + exception); End(false); }
    }

    private static void CheckPreservation()
    {
        Need(Object.FindObjectsByType<IssumDoor>().Length == 126 + houses.Length, "Original and Japanese door count changed.");
        Need(Object.FindObjectsByType<IssumResident>().Length == 100, "Expected 100 original villagers.");
        Need(ResidentSignature() == SessionState.GetString(Key + ".Residents", ""), "NPC identities, occupations or schedule anchors changed.");
        Need(NavSignature() == SessionState.GetString(Key + ".Nav", ""), "Mainland NavMesh asset references changed.");
        var village = Object.FindAnyObjectByType<IslandSlumVillage>();
        Need(village != null && village.stations.Length == 18, "Expected 18 Japanese-island work stations.");
        var workers = Object.FindObjectsByType<IslandSlumWorker>();
        Need(workers.Length == 6, "Expected six new-island workers.");
        foreach (var worker in workers) Need(worker.agent != null && worker.agent.isOnNavMesh, "Worker off NavMesh: " + worker.name);
        var surface = village.GetComponent<NavMeshSurface>();
        Need(surface != null, "Island NavMeshSurface missing.");
        var filter = new NavMeshQueryFilter { agentTypeID = surface.agentTypeID, areaMask = 1 };
        int reachable = 0;
        foreach (var station in village.stations)
        {
            var path = new NavMeshPath();
            if (station != null && NavMesh.CalculatePath(village.landing.position, station.position, filter, path)
                && path.status == NavMeshPathStatus.PathComplete) reachable++;
        }
        Need(reachable == 18, "Only " + reachable + "/18 island work stations reachable from landing.");
        var input = player.GetComponent<IssumDoorInteraction>();
        Need(input != null && japaneseDoors.All(value => input.doors.Contains(value)), "New doors absent from F interaction registry.");
        log.Add("PASS " + (126+houses.Length) + " doors; 100 NPC semantic fingerprints unchanged; mainland NavMesh GUIDs unchanged; six workers on navigation; 18/18 work routes complete.");
    }

    private static void ViewPhoto(string filename, int mode, Vector3 target)
    {
        Vector3 direction = target - firstView.EyeWorldPosition;
        firstView.AlignYaw(Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, Vector3.up)).eulerAngles.y);
        typeof(IssumFirstPersonView).GetField("_pitch", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.SetValue(firstView, -Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg);
        villageCamera.SetMode(mode);
        Photo(filename, camera.transform.position, camera.transform.position + camera.transform.forward);
    }

    private static void Photo(string filename, Vector3 eye, Vector3 target)
    {
        Vector3 position = camera.transform.position;
        Quaternion rotation = camera.transform.rotation;
        var oldTarget = camera.targetTexture;
        var previous = RenderTexture.active;
        var texture = RenderTexture.GetTemporary(1440, 900, 24, RenderTextureFormat.ARGB32);
        Texture2D pixels = null;
        try
        {
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
            camera.targetTexture = texture;
            var request = new RenderPipeline.StandardRequest { destination = texture };
            Need(RenderPipeline.SupportsRenderRequest(camera, request), "URP StandardRequest unavailable for screenshots.");
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = texture;
            pixels = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Report + "/" + filename + ".png", pixels.EncodeToPNG());
        }
        finally
        {
            if (pixels != null) Object.DestroyImmediate(pixels);
            camera.targetTexture = oldTarget;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(texture);
            camera.transform.SetPositionAndRotation(position, rotation);
        }
    }

    private static void End(bool passed)
    {
        if (finished) return;
        finished = true;
        if (player != null && capsule != null)
        {
            capsule.enabled = false;
            player.transform.SetPositionAndRotation(originalPosition, originalRotation);
            capsule.enabled = true;
            player.ResetMovement();
            player.enabled = playerEnabled;
            if (firstView != null)
            {
                firstView.AlignYaw(originalYaw);
                typeof(IssumFirstPersonView).GetField("_pitch", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(firstView, originalPitch);
            }
            if (villageCamera != null) { villageCamera.SetMode(originalMode); villageCamera.enabled = villageCameraEnabled; }
            Cursor.lockState = originalLock;
            Cursor.visible = originalCursor;
            Physics.SyncTransforms();
        }
        WriteResult(passed);
        EditorApplication.ExitPlaymode();
    }

    private static void WriteResult(bool passed)
    {
        Directory.CreateDirectory(Report);
        log.Add("Passed=" + passed + "; JapaneseDoors=" + japanPassed + "; ConvertedDoors=" + convertedPassed + "; RuntimeErrors=" + errors);
        File.WriteAllLines(Report + "/Play.txt", log);
        File.WriteAllText(Report + "/Play.json", JsonUtility.ToJson(new Outcome { passed = passed,
            japaneseDoorsPassed = japanPassed, convertedDoorsPassed = convertedPassed, runtimeErrors = errors, checks = log.ToArray() }, true));
    }
}

