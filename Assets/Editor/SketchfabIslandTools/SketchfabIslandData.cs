using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FloatingIslandDefense.EditorTools
{
    [Serializable] internal sealed class FileHash { public string path; public string sha256; }
    [Serializable] internal sealed class SourceReference
    {
        public int meshCount, materialCount, imageCount, nodeCount, vertexCount, triangleCount, skinCount;
        public Vector3 sourceBoundsSize;
        public FileHash[] sourceFiles;
        public string[] protectedProjectFiles;
    }
    [Serializable] internal sealed class SourceImage { public string uri; }
    [Serializable] internal sealed class SourceBuffer { public string uri; public int byteLength; }
    [Serializable] internal sealed class SourceMaterial { public string name; public string alphaMode; }
    [Serializable] internal sealed class SourceGltf
    {
        public SourceImage[] images;
        public SourceBuffer[] buffers;
        public SourceMaterial[] materials;
    }
    [Serializable] internal sealed class ImportRun
    {
        public string unityVersion, gltfastVersion, outputFolder, scenePath, prefabPath, sourceAssetPath, createdUtc;
        public bool importExecutedInUnity;
        public bool visualReviewRequired = true;
        public Vector3 importedSize, sourcePivotOffset;
        public int rendererCount, uniqueMeshCount, materialCount;
        public SourceReference reference;
        public FileHash[] protectedBefore;
        public string[] protectedChanges;
        public string[] importMessages;
    }
    [Serializable] internal sealed class CaptureResult
    {
        public string file;
        public int renderersOutsideFrustum;
        public float nonBackgroundFraction, magentaLikeFraction;
    }
    [Serializable] internal sealed class ColliderProbe
    {
        public string mesh, result;
        public bool readable, rayHit;
    }
    [Serializable] internal sealed class ValidationReport
    {
        public string unityVersion, scenePath, timestampUtc, reportFolder;
        public bool actualUnityInspection, structuralChecksPassed;
        public bool textureBindingsVerified, colliderFeasibilityVerified;
        public bool visualReviewRequired = true;
        public string visualStatus = "Images must be reviewed by the user; no automatic visual-success claim.";
        public int renderers, uniqueMeshes, materials, matchedSourceImages, expectedSourceImages, staticColliders, skinnedRenderers;
        public int comparedTransforms, vertices, triangles;
        public Vector3 importedBoundsSize, geometryBoundsSize;
        public bool geometryBoundsMeasured;
        public List<string> errors = new List<string>();
        public List<string> warnings = new List<string>();
        public List<string> messagesDuringOperation = new List<string>();
        public List<CaptureResult> captures = new List<CaptureResult>();
        public List<ColliderProbe> colliderProbes = new List<ColliderProbe>();
    }

    internal static class SketchfabIslandFiles
    {
        internal const string ToolFolder = "Assets/Editor/SketchfabIslandTools";
        internal const string SourceFolder = "Assets/ImportedAssets/Sketchfab/issum_the_town_on_capital_isle";
        internal const string OutputBase = "Assets/Experiments/FloatingIslandDefense";
        internal const string PackageName = "com.unity.cloud.gltfast";
        internal const string SuggestedVersion = "6.19.0";
        internal const string SceneName = "SketchfabIslandTest";
        internal static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;
        internal static string FullPath(string relative) => Path.GetFullPath(Path.Combine(ProjectRoot, relative));

        internal static void RequireEditorIdle()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Stop Play mode and wait until Unity finishes compiling/importing before using this tool.");
        }
        internal static UnityEditor.PackageManager.PackageInfo InstalledPackage()
        {
            return UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().FirstOrDefault(p => p.name == PackageName);
        }
        internal static string Hash(string fullPath)
        {
            using (var stream = File.OpenRead(fullPath))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        internal static SourceReference VerifySource()
        {
            string referenceFile = FullPath(ToolFolder + "/SourceReference.json");
            var reference = JsonUtility.FromJson<SourceReference>(File.ReadAllText(referenceFile));
            if (reference == null || reference.sourceFiles == null || reference.sourceFiles.Length == 0)
                throw new InvalidDataException("The source reference manifest is missing or invalid.");
            foreach (var entry in reference.sourceFiles)
            {
                string full = FullPath(entry.path);
                if (!full.StartsWith(FullPath(SourceFolder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Source reference points outside the original model folder.");
                if (!File.Exists(full) || Hash(full) != entry.sha256)
                    throw new InvalidDataException("Source file changed or missing: " + entry.path + ". Re-inspect the model before importing.");
            }
            var source = JsonUtility.FromJson<SourceGltf>(File.ReadAllText(FullPath(SourceFolder + "/scene.gltf")));
            if (source == null || source.images == null || source.buffers == null)
                throw new InvalidDataException("Invalid glTF source.");
            foreach (var image in source.images) CheckLocalUri(image.uri);
            foreach (var buffer in source.buffers)
            {
                string path = CheckLocalUri(buffer.uri);
                if (new FileInfo(path).Length != buffer.byteLength)
                    throw new InvalidDataException("Buffer length mismatch: " + buffer.uri);
            }
            return reference;
        }
        private static string CheckLocalUri(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || Path.IsPathRooted(value) || Uri.TryCreate(value, UriKind.Absolute, out _))
                throw new InvalidDataException("Only local relative buffer/image URIs are allowed in this model.");
            string path = FullPath(SourceFolder + "/" + Uri.UnescapeDataString(value));
            if (!path.StartsWith(FullPath(SourceFolder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
                throw new InvalidDataException("Missing or unsafe local URI: " + value);
            return path;
        }
        internal static FileHash[] Snapshot(SourceReference reference)
        {
            return reference.sourceFiles.Select(f => f.path).Concat(reference.protectedProjectFiles ?? Array.Empty<string>())
                .Distinct().Where(p => File.Exists(FullPath(p))).Select(p => new FileHash { path = p, sha256 = Hash(FullPath(p)) }).ToArray();
        }
        internal static string[] Changed(FileHash[] before)
        {
            return before.Where(f => !File.Exists(FullPath(f.path)) || Hash(FullPath(f.path)) != f.sha256).Select(f => f.path).ToArray();
        }
        internal static void EnsureAssetFolder(string path)
        {
            string[] segments = path.Split('/'); string current = segments[0];
            if (current != "Assets") throw new InvalidOperationException("Output folder must be under Assets.");
            for (int i = 1; i < segments.Length; i++)
            {
                string next = current + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, segments[i]);
                current = next;
            }
        }
        internal static bool IsOutputPath(string path)
        {
            return !string.IsNullOrEmpty(path) && path.StartsWith(OutputBase + "/", StringComparison.Ordinal) &&
                   FullPath(path).StartsWith(FullPath(OutputBase) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
        internal static Bounds BoundsOf(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
            if (renderers.Length == 0) throw new InvalidOperationException("No mesh renderers were imported.");
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            if (!Finite(bounds.center) || !Finite(bounds.size) || bounds.size.sqrMagnitude < .00001f)
                throw new InvalidDataException("Imported bounds are empty or non-finite.");
            return bounds;
        }
        internal static bool Finite(Vector3 p)
        {
            return !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z) &&
                   !float.IsInfinity(p.x) && !float.IsInfinity(p.y) && !float.IsInfinity(p.z);
        }
        internal static Mesh MeshOf(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
            var filter = renderer.GetComponent<MeshFilter>(); return filter != null ? filter.sharedMesh : null;
        }
        internal static void Frame(Camera camera, Bounds bounds, float pitch, float yaw)
        {
            float radius = Mathf.Max(1f, bounds.extents.magnitude);
            float vertical = camera.fieldOfView * Mathf.Deg2Rad;
            float horizontal = 2f * Mathf.Atan(Mathf.Tan(vertical * .5f) * camera.aspect);
            float distance = radius / Mathf.Sin(Mathf.Min(vertical, horizontal) * .5f) * 1.15f;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0);
            camera.transform.SetPositionAndRotation(bounds.center + rotation * Vector3.back * distance, rotation);
            if (camera.orthographic)
            {
                Vector3 e=bounds.extents;Vector3 up=rotation*Vector3.up,right=rotation*Vector3.right;
                float h=Mathf.Abs(up.x)*e.x+Mathf.Abs(up.y)*e.y+Mathf.Abs(up.z)*e.z;
                float w=Mathf.Abs(right.x)*e.x+Mathf.Abs(right.y)*e.y+Mathf.Abs(right.z)*e.z;
                camera.orthographicSize=Mathf.Max(h,w/camera.aspect)*1.12f;
            }
            camera.nearClipPlane = .1f; camera.farClipPlane = distance + radius * 4f;
        }
        internal static string ReportDirectory(string outputFolder)
        {
            string folder = FullPath("SketchfabReports/" + Path.GetFileName(outputFolder) + "/" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff"));
            Directory.CreateDirectory(folder); return folder;
        }
    }

    internal sealed class SketchfabLogScope : IDisposable
    {
        private readonly object _gate = new object();
        private readonly List<string> _messages = new List<string>();
        private int _errorCount;
        internal int ErrorCount { get { lock (_gate) return _errorCount; } }
        internal string[] Messages { get { lock (_gate) return _messages.ToArray(); } }
        internal SketchfabLogScope() { Application.logMessageReceivedThreaded += Record; }
        private void Record(string message, string trace, LogType type)
        {
            if (type != LogType.Warning && type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            lock (_gate)
            {
                if (type != LogType.Warning) _errorCount++;
                if (_messages.Count < 500) _messages.Add(type + ": " + message + "\n" + trace);
            }
        }
        public void Dispose() { Application.logMessageReceivedThreaded -= Record; }
    }
}
