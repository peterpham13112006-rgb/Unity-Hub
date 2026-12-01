using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using IslandLife;
using IslandLife.UI;
using Object = UnityEngine.Object;

// Xem trước bằng ô lưu riêng, không ghi Scene và không thay tiến độ người chơi.
[InitializeOnLoad]
public static class QuestGlassReview
{
    private const string Key = "IslandLife.QuestGlass.Review";
    private const string Report = "SketchfabReports/QuestLiquidGlass";
    private static double began;
    private static int stage, errors;
    private static FirstDay day;
    private static readonly List<string> lines = new List<string>();
    static QuestGlassReview() { EditorApplication.playModeStateChanged += Changed; EditorApplication.update += Requested; }
    private static void Requested()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Report + "/RunPreview.request")) return;
        try { File.Delete(Report + "/RunPreview.request"); }
        catch (IOException) { return; }
        EditorApplication.ExecuteMenuItem("Window/General/Game");
        Preview();
    }

    [MenuItem("Tools/Island Life/Review/Preview Liquid Glass (safe profile)")]
    public static void Preview()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "IslandLifeFinal")
            throw new InvalidOperationException("Mở IslandLifeFinal trước khi xem UI.");
        SessionState.SetBool(Key, true);
        SessionState.SetString("IslandLife.Final.SaveSuffix", ".glass-review");
        EditorApplication.EnterPlaymode();
    }
    private static void Changed(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            began = EditorApplication.timeSinceStartup; stage = errors = 0; lines.Clear();
            Application.logMessageReceived += Log; EditorApplication.update += Tick;
        }
        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            Application.logMessageReceived -= Log; EditorApplication.update -= Tick;
            PlayerPrefs.DeleteKey(FirstDay.FinalSaveKey + ".glass-review"); PlayerPrefs.Save();
        }
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseBool(Key); SessionState.EraseString("IslandLife.Final.SaveSuffix");
        }
    }
    private static void Log(string message, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
        { errors++; lines.Add(type + ": " + message); }
    }
    private static void Tick()
    {
        try
        {
            double elapsed = EditorApplication.timeSinceStartup - began;
            if (elapsed > 45) throw new Exception("Hết thời gian xem trước kính.");
            day = Object.FindAnyObjectByType<FirstDay>(); if (day == null) return;
            if (stage == 0)
            {
                typeof(FirstDay).GetMethod("StartFinalGame", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(day, new object[] { false });
                Time.timeScale = 0; Directory.CreateDirectory(Report); Audit(); stage = 1;
            }
            if (stage == 1 && elapsed > 4)
            {
                var glass = Object.FindAnyObjectByType<QuestLiquidGlass>();
                if (glass == null || glass.CapturedFrames < 3) return;
                lines.Add("BackdropFrames=" + glass.CapturedFrames + "; Panel=" + glass.Panel);
                glass.CompareOriginal = true; stage = 2;
            }
            if (stage == 2 && elapsed > 5)
            {
                ScreenCapture.CaptureScreenshot(Path.GetFullPath(Report + "/quest-glass-before.png")); stage = 3;
            }
            if (stage == 3 && elapsed > 6) { Object.FindAnyObjectByType<QuestLiquidGlass>().CompareOriginal = false; stage = 4; }
            if (stage == 4 && elapsed > 8)
            {
                ScreenCapture.CaptureScreenshot(Path.GetFullPath(Report + "/quest-glass-after.png")); stage = 5;
            }
            if (stage == 5 && elapsed > 11)
            {
                var shaders = new[] { "IslandLifeUI/QuestLiquidGlass", "IslandLifeUI/QuestGlassBlur" }.Select(Resources.Load<Shader>);
                bool supported = shaders.All(s => s != null && s.isSupported && !ShaderUtil.ShaderHasError(s));
                lines.Add("ShadersSupported=" + supported + "; RuntimeErrors=" + errors);
                lines.Add("Passed=" + (supported && errors == 0)); End();
            }
        }
        catch (Exception ex) { lines.Add(ex.ToString()); lines.Add("Passed=False"); End(); }
    }
    private static void End()
    {
        Directory.CreateDirectory(Report); File.WriteAllLines(Report + "/Review.txt", lines);
        EditorApplication.ExitPlaymode();
    }
    private static void Audit()
    {
        var audit = new List<string> { "Khảo sát chỉ đọc; không ghi Scene hoặc asset môi trường.",
            "Pipeline=" + GraphicsSettings.currentRenderPipeline?.name,
            "Quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()],
            "Skybox=" + RenderSettings.skybox?.name + "; Shader=" + RenderSettings.skybox?.shader.name };
        var sun = RenderSettings.sun;
        if (sun != null) audit.Add($"Sun={sun.name}; intensity={sun.intensity}; shadows={sun.shadows}; temperatureEnabled={sun.useColorTemperature}; temperature={sun.colorTemperature}");
        foreach (var volume in Object.FindObjectsByType<Volume>())
        {
            audit.Add($"Volume={volume.name}; global={volume.isGlobal}; priority={volume.priority}; weight={volume.weight}; profile={volume.sharedProfile?.name}");
            if (volume.sharedProfile != null) foreach (var component in volume.sharedProfile.components.Where(c => c != null))
                audit.Add("  " + component.GetType().Name + "; active=" + component.active);
        }
        var cabin = GameObject.Find("Nhà Gỗ Vọng Triều");
        var island = GameObject.Find("Issum • Đảo chính");
        if (island != null && island.TryGetComponent<Renderer>(out var ground))
            audit.Add("MainIslandBounds=" + ground.bounds + "; materials=" + string.Join(",", ground.sharedMaterials.Select(m => m.name)));
        if (cabin != null) foreach (var portal in Object.FindObjectsByType<FloatingIslandDefense.IssumRoomEntrance>()
            .Where(p => p.transform.position.y < 20 && !p.transform.IsChildOf(cabin.transform))
            .OrderBy(p => (p.transform.position - cabin.transform.position).sqrMagnitude).Take(2))
            audit.Add("NearbyHouse=" + portal.name + "; door=" + portal.transform.position);
        if (cabin != null) foreach (var material in cabin.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct())
        {
            string maps = string.Join("; ", new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }.Select(p => p + "=" + (material.HasProperty(p) ? material.GetTexture(p)?.name ?? "none" : "unsupported")));
            audit.Add("CabinMaterial=" + material.name + "; " + material.shader.name + "; " + maps);
        }
        File.WriteAllLines(Report + "/Environment-Step0.txt", audit);
    }
}
