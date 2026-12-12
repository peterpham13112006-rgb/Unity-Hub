using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using IslandLife;
using IslandSurvival.Player;
using Object = UnityEngine.Object;

// Editor-only, paired captures of real streets with the existing gameplay camera and volumes.
// Never opens/saves a scene, moves the player, starts gameplay, or changes physics settings.
[InitializeOnLoad]
public static class IslandNightLightingQA
{
    public const string Report = "SketchfabReports/NightLighting";
    const string Key = "IslandLife.NightLightingQA";
    const string SuffixKey = "IslandLife.Final.SaveSuffix";
    const int Width = 1280, Height = 720;
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly FieldInfo CoastalCloud = typeof(CoastalAtmosphere).GetField("cloudCover", Private);
    static readonly FieldInfo SkyCloud = typeof(IslandSkyAtmosphere).GetField("cover", Private);
    static readonly MethodInfo Lighting = typeof(CoastalAtmosphere).GetMethod("ApplyLighting", Private);
    static readonly PropertyInfo Hour = typeof(CoastalAtmosphere).GetProperty("Hour");
    static double nextPoll, deadline;
    static bool running, after, restored;
    static int frameIndex, settleFrames, errors;
    static FirstDay day;
    static IslandSkyAtmosphere sky;
    static IslandSettlementRevision settlements;
    static Camera camera;
    static Batch batch, before;
    static Snapshot original;
    static readonly List<string> messages = new List<string>();

    [Serializable] public sealed class Frame
    {
        public string label;
        public int region;
        public float hour, cloud;
        public Vector3 eye;
        public Quaternion rotation;
        public float fov, near, far, aspect;
        public int cullingMask;
        public bool postProcessing, hdr;
        public float geometryMedian, geometryMean, groundMedian, buildingMedian, blackShare;
        public int geometrySamples, groundSamples, buildingSamples;
        public float exposure, contrast, saturation, fogDensity, sunIntensity;
        public Color ambientSky, ambientEquator, ambientGround, fogColor, sunColor;
        public Quaternion sunRotation;
        public float pairedMeanPixelDifference, pairedMaxPixelDifference;
    }
    [Serializable] public sealed class Batch
    {
        public string phase, scene, sceneHash, sourceHash, unity, pipeline, cameraName, volumeDescription;
        public int width, height, runtimeErrors;
        public bool passed, playerUnmoved, physicsUnchanged;
        public Frame[] frames;
        public string[] notes;
    }
    sealed class Snapshot
    {
        public float minute, coastalCloud, skyCloud, hour, timeScale;
        public Vector3 playerPosition, eye;
        public Quaternion playerRotation, rotation, sunRotation;
        public Color skyAmbient, equatorAmbient, groundAmbient, fogColor, sunColor;
        public float fogDensity, sunIntensity, fov, aspect;
        public bool fog, autoSync;
        public Vector3 gravity;
        public FogMode fogMode;
        public Material skyMaterial;
        public RenderTexture target;
    }

    static IslandNightLightingQA()
    {
        EditorApplication.update += Poll;
        EditorApplication.playModeStateChanged += Mode;
    }

    public static void Before() { Run(false); }
    public static void After() { Run(true); }

    public static void Run(bool changed)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("Night lighting QA requires idle Edit Mode.");
        if (SceneManager.GetActiveScene().path != "Assets/Scenes/IslandLifeFinal.unity" || SceneManager.GetActiveScene().isDirty)
            throw new InvalidOperationException("Open the saved IslandLifeFinal scene before this check.");
        Directory.CreateDirectory(Report);
        if (changed && !File.Exists(Report + "/Before.json"))
            throw new InvalidOperationException("Capture Before before changing night lighting.");
        SessionState.SetBool(Key, true);
        SessionState.SetBool(Key + ".After", changed);
        SessionState.SetBool(Key + ".PreviousPlayTest", SessionState.GetBool("IslandLife.Final.PlayTest", false));
        SessionState.SetString(Key + ".PreviousSuffix", SessionState.GetString(SuffixKey, ""));
        SessionState.SetBool(Key + ".Background", Application.runInBackground);
        SessionState.SetBool("IslandLife.Final.PlayTest", false);
        // A fresh, unused profile: no gameplay/save operation is invoked by this check.
        SessionState.SetString(SuffixKey, ".night-lighting-qa-" + Guid.NewGuid().ToString("N"));
        Application.runInBackground = true;
        SessionState.SetBool(Key + ".OK", false);
        EditorApplication.EnterPlaymode();
    }

    static void Poll()
    {
        if (running) { Tick(); return; }
        if (EditorApplication.timeSinceStartup < nextPoll || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        nextPoll = EditorApplication.timeSinceStartup + .35;
        string request = Report + "/Action.request";
        if (!File.Exists(request)) return;
        string action;
        try { action = File.ReadAllText(request).Trim(); File.Delete(request); }
        catch (IOException) { return; } // A writer may still hold the atomically published request.
        try
        {
            if (action == "Before") Before();
            else if (action == "After") After();
            else throw new ArgumentException("Expected Before or After.");
            AtomicText(Report + "/LastAction.txt", action + " accepted");
        }
        catch (Exception e) { AtomicText(Report + "/Failure.txt", e.ToString()); Debug.LogException(e); }
    }

    static void Mode(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            after = SessionState.GetBool(Key + ".After", false);
            running = true; restored = false; original = null; batch = null;
            frameIndex = settleFrames = errors = 0; messages.Clear();
            deadline = EditorApplication.timeSinceStartup + 120;
            Application.logMessageReceived += Log;
        }
        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            Restore(); running = false; Application.logMessageReceived -= Log;
        }
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            Application.runInBackground = SessionState.GetBool(Key + ".Background", false);
            SessionState.SetString(SuffixKey, SessionState.GetString(Key + ".PreviousSuffix", ""));
            SessionState.SetBool("IslandLife.Final.PlayTest", SessionState.GetBool(Key + ".PreviousPlayTest", false));
            SessionState.EraseBool(Key);
        }
    }

    static void Log(string message, string stack, LogType type)
    {
        if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && !stack.Contains("UnityEditor.Search"))
        { errors++; messages.Add(type + ": " + message); }
    }

    static void Tick()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "Night lighting QA timed out.");
            if (original == null)
            {
                day = Object.FindAnyObjectByType<FirstDay>();
                sky = Object.FindAnyObjectByType<IslandSkyAtmosphere>();
                settlements = Object.FindAnyObjectByType<IslandSettlementRevision>();
                if (day == null || sky == null || day.atmosphere.playerView == null || CoastalSeafaring.Active == null) return;
                Require(settlements != null && settlements.districts.Length == 6, "Six live settlements are required.");
                camera = day.atmosphere.playerView;
                SnapshotState();
                Time.timeScale = 0;
                before = after ? JsonUtility.FromJson<Batch>(File.ReadAllText(Report + "/Before.json")) : null;
                batch = new Batch {
                    phase = after ? "After" : "Before", scene = SceneManager.GetActiveScene().path,
                    sceneHash = Hash(SceneManager.GetActiveScene().path),
                    sourceHash = Hash("Assets/Scripts/Environment/IslandSkyAtmosphere.cs"),
                    unity = Application.unityVersion, pipeline = GraphicsSettings.currentRenderPipeline?.name,
                    cameraName = camera.name, width = Width, height = Height,
                    volumeDescription = string.Join("; ", Object.FindObjectsByType<Volume>(FindObjectsSortMode.None)
                        .Select(v => v.name + " priority=" + v.priority + " weight=" + v.weight + " profile=" + v.sharedProfile?.name))
                };
                if (after)
                {
                    Require(before.passed, "The Before capture did not pass.");
                    Require(before.sceneHash == batch.sceneHash, "Scene changed between Before and After.");
                    Require(before.width == Width && before.height == Height && before.pipeline == batch.pipeline, "Render configuration changed.");
                    batch.frames = before.frames.Select(ClonePose).ToArray();
                }
                else batch.frames = MakeFrames();
                Require(batch.frames.Length == 15, "Expected 15 bounded paired frames.");
                Prepare(batch.frames[0]); return;
            }
            if (++settleFrames < 3) return;
            var frame = batch.frames[frameIndex];
            Apply(frame);
            Capture(frame);
            if (++frameIndex < batch.frames.Length) { Prepare(batch.frames[frameIndex]); return; }
            batch.playerUnmoved = day.notes.player.position == original.playerPosition && day.notes.player.rotation == original.playerRotation;
            batch.physicsUnchanged = Physics.gravity == original.gravity && Physics.autoSyncTransforms == original.autoSync;
            Require(batch.playerUnmoved && batch.physicsUnchanged, "A check moved the player or changed physics.");
            Require(Hash(batch.scene) == batch.sceneHash, "The scene file changed during capture.");
            Require(errors == 0, "Runtime errors occurred during lighting capture.");
            if (after) CompareDay();
            Finish(true);
        }
        catch (Exception e) { messages.Add(e.ToString()); Finish(false); }
    }

    static void SnapshotState()
    {
        var a = day.atmosphere;
        original = new Snapshot {
            minute = a.townClock.currentMinute, hour = a.Hour, coastalCloud = (float)CoastalCloud.GetValue(a),
            skyCloud = (float)SkyCloud.GetValue(sky), timeScale = Time.timeScale,
            playerPosition = day.notes.player.position, playerRotation = day.notes.player.rotation,
            eye = camera.transform.position, rotation = camera.transform.rotation, target = camera.targetTexture,
            fov = camera.fieldOfView, aspect = camera.aspect,
            skyAmbient = RenderSettings.ambientSkyColor, equatorAmbient = RenderSettings.ambientEquatorColor,
            groundAmbient = RenderSettings.ambientGroundColor, fog = RenderSettings.fog,
            fogMode = RenderSettings.fogMode, fogDensity = RenderSettings.fogDensity, fogColor = RenderSettings.fogColor,
            sunRotation = a.sun.transform.rotation, sunColor = a.sun.color, sunIntensity = a.sun.intensity,
            gravity = Physics.gravity, autoSync = Physics.autoSyncTransforms,
            skyMaterial = new Material(RenderSettings.skybox)
        };
    }

    static Frame[] MakeFrames()
    {
        var frames = new List<Frame>();
        var capsule = day.notes.player.GetComponent<CharacterController>();
        var firstPerson = camera.GetComponent<IssumFirstPersonView>();
        Require(capsule != null, "Gameplay capsule is required for a physical eye height.");
        float footLocal = capsule.center.y - capsule.height * .5f;
        float eyeLocal = firstPerson != null ? firstPerson.eyeLocalPosition.y - footLocal : capsule.height * .82f;
        float eyeHeight = Mathf.Clamp(day.notes.player.TransformVector(Vector3.up * eyeLocal).magnitude, .25f, .5f);
        messages.Add("Street capture eye height=" + eyeHeight.ToString("F6") + "m from the gameplay first-person eye/capsule.");
        for (int region = 0; region < 6; region++)
        {
            var d = settlements.districts.Single(x => x.index == region);
            Require(d.street.Length > 1 && d.homes.Length > 0, "Missing live streets/homes for " + d.name);
            // Look from a real street toward a nearby facade, leaving the foreground road in frame.
            var road = d.street.OrderBy(p => Vector3.ProjectOnPlane(p - d.center, Vector3.up).sqrMagnitude).First();
            bool supported = false;
            foreach (var ground in d.ground)
                if (ground != null && ground.Raycast(new Ray(new Vector3(road.x, 70, road.z), Vector3.down), out var hit, 100))
                { road.y = hit.point.y; supported = true; break; }
            Require(supported, "Street pose needs real ground in region " + region);
            var home = d.homes.Where(h => h != null).OrderBy(h => (h.position - road).sqrMagnitude).First();
            var rs = home.GetComponentsInChildren<Renderer>(true);
            var bounds = new Bounds(home.position, Vector3.zero);
            foreach (var r in rs) bounds.Encapsulate(r.bounds);
            var eye = road + Vector3.up * eyeHeight;
            var toward = bounds.center; toward.y = Mathf.Min(bounds.center.y, eye.y + .25f);
            var rotation = Quaternion.LookRotation(toward - eye);
            frames.Add(NewFrame(region, "midnight-clear", 0, 0, eye, rotation));
            frames.Add(NewFrame(region, "midnight-cloudy", 0, 1, eye, rotation));
        }
        var main = frames[0];
        frames.Add(NewFrame(0, "dusk", 18f + 40f / 60f, 0, main.eye, main.rotation));
        frames.Add(NewFrame(0, "dawn", 5f + 20f / 60f, 0, main.eye, main.rotation));
        frames.Add(NewFrame(0, "noon", 12, 0, main.eye, main.rotation));
        return frames.ToArray();
    }

    static Frame NewFrame(int region, string label, float hour, float cloud, Vector3 eye, Quaternion rotation)
    {
        return new Frame { label = label, region = region, hour = hour, cloud = cloud, eye = eye, rotation = rotation,
            fov = camera.fieldOfView, near = camera.nearClipPlane, far = camera.farClipPlane,
            aspect = (float)Width / Height, cullingMask = camera.cullingMask,
            postProcessing = camera.GetUniversalAdditionalCameraData().renderPostProcessing, hdr = camera.allowHDR };
    }
    static Frame ClonePose(Frame f)
    {
        return new Frame { label = f.label, region = f.region, hour = f.hour, cloud = f.cloud, eye = f.eye, rotation = f.rotation,
            fov = f.fov, near = f.near, far = f.far, aspect = f.aspect, cullingMask = f.cullingMask,
            postProcessing = f.postProcessing, hdr = f.hdr };
    }

    static void Prepare(Frame f) { settleFrames = 0; Apply(f); }
    static void Apply(Frame f)
    {
        Time.timeScale = 0;
        day.atmosphere.townClock.currentMinute = f.hour * 60;
        CoastalCloud.SetValue(day.atmosphere, f.cloud);
        SkyCloud.SetValue(sky, f.cloud);
        Hour.SetValue(day.atmosphere, f.hour);
        Lighting.Invoke(day.atmosphere, new object[] { false });
        sky.Apply(f.hour, f.cloud);
    }

    static void Capture(Frame f)
    {
        var u = camera.GetUniversalAdditionalCameraData();
        Require(camera.cullingMask == f.cullingMask && camera.allowHDR == f.hdr && u.renderPostProcessing == f.postProcessing,
            "Existing gameplay camera/URP settings changed.");
        var eye = camera.transform.position; var rotation = camera.transform.rotation;
        var oldTarget = camera.targetTexture; float oldAspect = camera.aspect, oldFov = camera.fieldOfView;
        var active = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false, false);
        try
        {
            camera.transform.SetPositionAndRotation(f.eye, f.rotation);
            camera.aspect = f.aspect; camera.fieldOfView = f.fov; camera.targetTexture = rt;
            Require(camera.nearClipPlane == f.near && camera.farClipPlane == f.far, "Camera clipping changed.");
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = rt });
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); texture.Apply();
            File.WriteAllBytes(ImagePath(batch.phase, f), texture.EncodeToPNG());
            Measure(f, texture);
            var colors = VolumeManager.instance.stack.GetComponent<ColorAdjustments>();
            f.exposure = colors.postExposure.value; f.contrast = colors.contrast.value; f.saturation = colors.saturation.value;
            f.ambientSky = RenderSettings.ambientSkyColor; f.ambientEquator = RenderSettings.ambientEquatorColor;
            f.ambientGround = RenderSettings.ambientGroundColor; f.fogColor = RenderSettings.fogColor; f.fogDensity = RenderSettings.fogDensity;
            f.sunIntensity = day.atmosphere.sun.intensity; f.sunColor = day.atmosphere.sun.color; f.sunRotation = day.atmosphere.sun.transform.rotation;
            if (after)
            {
                var old = new Texture2D(2, 2, TextureFormat.RGB24, false, false);
                try
                {
                    Require(old.LoadImage(File.ReadAllBytes(ImagePath("Before", f))), "Unable to load paired frame.");
                    var a = texture.GetPixels32(); var b = old.GetPixels32();
                    Require(a.Length == b.Length, "Paired frame dimensions changed.");
                    double sum = 0; int max = 0;
                    for (int i = 0; i < a.Length; i++)
                    {
                        int r = Math.Abs(a[i].r - b[i].r), g = Math.Abs(a[i].g - b[i].g), bl = Math.Abs(a[i].b - b[i].b);
                        sum += r + g + bl; max = Math.Max(max, Math.Max(r, Math.Max(g, bl)));
                    }
                    f.pairedMeanPixelDifference = (float)(sum / (a.Length * 3 * 255.0));
                    f.pairedMaxPixelDifference = max / 255f;
                }
                finally { Object.DestroyImmediate(old); }
            }
        }
        finally
        {
            camera.transform.SetPositionAndRotation(eye, rotation);
            camera.targetTexture = oldTarget; camera.aspect = oldAspect; camera.fieldOfView = oldFov;
            RenderTexture.active = active; RenderTexture.ReleaseTemporary(rt); Object.DestroyImmediate(texture);
        }
    }

    static void Measure(Frame f, Texture2D texture)
    {
        var geometry = new List<float>(); var ground = new List<float>(); var buildings = new List<float>();
        var homes = new HashSet<Transform>(settlements.districts.Single(d => d.index == f.region).homes);
        for (int y = 0; y < 24; y++) for (int x = 0; x < 48; x++)
        {
            float vx = .03f + (x + .5f) / 48f * .94f, vy = .04f + (y + .5f) / 24f * .64f;
            if (!Physics.Raycast(camera.ViewportPointToRay(new Vector3(vx, vy, 0)), out var hit, 90, camera.cullingMask, QueryTriggerInteraction.Ignore)) continue;
            var color = texture.GetPixel(Mathf.FloorToInt(vx * Width), Mathf.FloorToInt(vy * Height)).linear;
            float luminance = color.r * .2126f + color.g * .7152f + color.b * .0722f;
            bool home = false;
            for (var t = hit.transform; t != null; t = t.parent) if (homes.Contains(t)) { home = true; break; }
            if (home) buildings.Add(luminance);
            else if (hit.normal.y > .65f && hit.point.y < f.eye.y + .3f) ground.Add(luminance);
            else continue;
            geometry.Add(luminance);
        }
        f.geometrySamples = geometry.Count; f.groundSamples = ground.Count; f.buildingSamples = buildings.Count;
        Require(ground.Count >= 12 && buildings.Count >= 12, "Pose must include measurable road and building surfaces: " + f.region + "/" + f.label);
        f.geometryMedian = Median(geometry); f.geometryMean = geometry.Average();
        f.groundMedian = Median(ground); f.buildingMedian = Median(buildings);
        f.blackShare = geometry.Count(v => v < .002f) / (float)geometry.Count;
    }

    static void CompareDay()
    {
        var a = batch.frames.Single(f => f.label == "noon"); var b = before.frames.Single(f => f.label == "noon");
        Require(a.ambientSky == b.ambientSky && a.ambientEquator == b.ambientEquator && a.ambientGround == b.ambientGround,
            "Daytime ambient changed.");
        Require(a.sunIntensity == b.sunIntensity && a.sunColor == b.sunColor && Quaternion.Angle(a.sunRotation, b.sunRotation) < .001f,
            "Daytime directional light changed.");
        Require(a.fogColor == b.fogColor && a.fogDensity == b.fogDensity && a.exposure == b.exposure,
            "Daytime fog/exposure changed.");
        messages.Add("Daytime ambient, directional light, fog and exposure identical. Mean/max paired RGB difference=" +
            a.pairedMeanPixelDifference.ToString("F6") + "/" + a.pairedMaxPixelDifference.ToString("F6") + ".");
        foreach (var f in batch.frames.Where(v => v.label.StartsWith("midnight")))
        {
            var old = before.frames.Single(v => v.region == f.region && v.label == f.label);
            messages.Add(IslandRegionContext.RegionName(f.region) + " " + f.label + " linear road median " + old.groundMedian.ToString("F5") + " -> " + f.groundMedian.ToString("F5") +
                "; building " + old.buildingMedian.ToString("F5") + " -> " + f.buildingMedian.ToString("F5") + "; black share " + old.blackShare.ToString("F3") + " -> " + f.blackShare.ToString("F3"));
        }
    }

    static void Restore()
    {
        if (restored || original == null || day == null) return;
        restored = true;
        day.atmosphere.townClock.currentMinute = original.minute;
        Hour.SetValue(day.atmosphere, original.hour); CoastalCloud.SetValue(day.atmosphere, original.coastalCloud); SkyCloud.SetValue(sky, original.skyCloud);
        camera.transform.SetPositionAndRotation(original.eye, original.rotation); camera.targetTexture = original.target;
        camera.fieldOfView = original.fov; camera.aspect = original.aspect;
        day.atmosphere.sun.transform.rotation = original.sunRotation; day.atmosphere.sun.color = original.sunColor; day.atmosphere.sun.intensity = original.sunIntensity;
        RenderSettings.ambientSkyColor = original.skyAmbient; RenderSettings.ambientEquatorColor = original.equatorAmbient; RenderSettings.ambientGroundColor = original.groundAmbient;
        RenderSettings.fog = original.fog; RenderSettings.fogMode = original.fogMode; RenderSettings.fogDensity = original.fogDensity; RenderSettings.fogColor = original.fogColor;
        if (RenderSettings.skybox != null && original.skyMaterial != null) RenderSettings.skybox.CopyPropertiesFromMaterial(original.skyMaterial);
        if (original.skyMaterial != null) Object.DestroyImmediate(original.skyMaterial);
        Time.timeScale = original.timeScale;
    }

    static void Finish(bool passed)
    {
        running = false;
        try
        {
            if (batch == null) batch = new Batch { phase = after ? "After" : "Before" };
            batch.runtimeErrors = errors; batch.passed = passed; batch.notes = messages.ToArray();
            AtomicText(Report + "/" + batch.phase + ".json", JsonUtility.ToJson(batch, true));
            var lines = new List<string> { "Passed=" + passed, "RuntimeErrors=" + errors, "Existing gameplay camera; URP postprocessing/volumes retained; 1280x720; fixed Before poses reused by After.",
                "PlayerUnmoved=" + batch.playerUnmoved + "; PhysicsUnchanged=" + batch.physicsUnchanged, "SceneSHA256=" + batch.sceneHash,
                "phase,region,label,roadMedianLinear,buildingMedianLinear,geometryMedianLinear,blackShare,exposure" };
            if (batch.frames != null) lines.AddRange(batch.frames.Where(f => f.geometrySamples > 0).Select(f => batch.phase + "," + f.region + "," + f.label + "," + f.groundMedian.ToString("F6") + "," +
                f.buildingMedian.ToString("F6") + "," + f.geometryMedian.ToString("F6") + "," + f.blackShare.ToString("F4") + "," + f.exposure.ToString("F3")));
            lines.AddRange(messages); AtomicText(Report + "/" + batch.phase + "-Summary.txt", string.Join("\n", lines));
            SessionState.SetBool(Key + ".OK", passed);
        }
        finally { Restore(); EditorApplication.ExitPlaymode(); }
    }

    static string ImagePath(string phase, Frame f) { return Report + "/" + phase + "-" + f.region + "-" + f.label + ".png"; }
    static float Median(List<float> values) { if (values.Count == 0) return 0; values.Sort(); return values[values.Count / 2]; }
    static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    static string Hash(string path) { using (var stream = File.OpenRead(path)) using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", ""); }
    static void AtomicText(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temporary = path + ".tmp"; File.WriteAllText(temporary, content);
        if (File.Exists(path)) File.Delete(path); File.Move(temporary, path);
    }
}
