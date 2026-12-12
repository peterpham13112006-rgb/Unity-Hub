using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace FloatingIslandDefense.EditorTools
{
    // Mathematical checks use a transient camera, never a test scene or saved object.
    public static class JapanesePortalPerspectiveChecks
    {
        [Serializable] private sealed class Result
        {
            public int passed;
            public int failed;
            public string[] checks;
        }

        [MenuItem("Island Survival/Japanese Island/Check portal perspective")]
        public static void Run() => Debug.Log(RunProjectionChecks());

        public static string RunProjectionChecks()
        {
            var checks = new List<string>();
            int passed = 0, failed = 0;
            var type = typeof(IssumRoomPreview).Assembly.GetType("FloatingIslandDefense.IssumPortalProjection");
            var configure = type?.GetMethod("Configure", BindingFlags.Static | BindingFlags.NonPublic);
            if (configure == null) throw new InvalidOperationException("Portal projection helper was not compiled.");
            var item = new GameObject("Portal perspective verification") { hideFlags = HideFlags.HideAndDontSave };
            var camera = item.AddComponent<Camera>();
            camera.enabled = false;
            try
            {
                Vector3 origin = new Vector3(102, 18, -44);
                Quaternion rotation = Quaternion.Euler(0, 37, 0);
                Vector3[] localEyes = { new Vector3(0, .58f, -.9f), new Vector3(.22f, .72f, -1.4f), new Vector3(-.28f, 1.4f, -2.4f) };
                Vector3[] corners = { new Vector3(-.27f, .015f, 0), new Vector3(.27f, .015f, 0), new Vector3(-.27f, .79f, 0), new Vector3(.27f, .79f, 0) };
                Vector2[] expected = { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
                float previousParallax = 0;
                for (int i = 0; i < localEyes.Length; i++)
                {
                    bool valid = (bool)configure.Invoke(null, new object[] { camera, origin + rotation * localEyes[i],
                        origin + rotation * corners[0], origin + rotation * corners[1], origin + rotation * corners[2], 32f });
                    Check(valid, "Eye " + i + " has valid frustum", checks, ref passed, ref failed);
                    for (int corner = 0; corner < 4; corner++)
                    {
                        Vector3 projected = camera.WorldToViewportPoint(origin + rotation * corners[corner]);
                        Check(Vector2.Distance(new Vector2(projected.x, projected.y), expected[corner]) < .001f && projected.z > 0,
                            "Eye " + i + ": corner " + corner + " remains on its texture corner", checks, ref passed, ref failed);
                    }
                    float parallax = camera.WorldToViewportPoint(origin + rotation * new Vector3(0, .4f, .9f)).x;
                    if (i > 0) Check(Mathf.Abs(parallax - previousParallax) > .01f,
                        "Eye " + i + ": room furniture shows real parallax", checks, ref passed, ref failed);
                    previousParallax = parallax;
                    Check(camera.nearClipPlane > -localEyes[i].z,
                        "Eye " + i + ": geometry behind facade is clipped", checks, ref passed, ref failed);
                }
                bool behind = (bool)configure.Invoke(null, new object[] { camera, origin + rotation * new Vector3(0, .4f, .1f),
                    origin + rotation * corners[0], origin + rotation * corners[1], origin + rotation * corners[2], 32f });
                Check(!behind, "Viewer behind opening is rejected", checks, ref passed, ref failed);
            }
            finally { UnityEngine.Object.DestroyImmediate(item); }
            var result = new Result { passed = passed, failed = failed, checks = checks.ToArray() };
            string report = JsonUtility.ToJson(result, true);
            string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../SketchfabReports/JapaneseIsland"));
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "PortalPerspectiveChecks.json"), report);
            if (failed > 0) throw new InvalidOperationException(report);
            return report;
        }

        private static void Check(bool valid, string label, List<string> checks, ref int passed, ref int failed)
        {
            if (valid) passed++; else failed++;
            checks.Add((valid ? "PASS " : "FAIL ") + label);
        }
    }
}
