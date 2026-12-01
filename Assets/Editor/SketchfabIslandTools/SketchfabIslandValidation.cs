using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static class SketchfabIslandValidation
    {
        internal static ValidationReport Run(ImportRun run)
        {
            SketchfabIslandFiles.RequireEditorIdle();
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != run.scenePath || !SketchfabIslandImport.IsTestScenePath(scene.path) || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open the created test scene with step 4 before validating. Keep it as the only loaded scene for isolated captures.");
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "IssumTown");
            var camera = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).FirstOrDefault();
            if (root == null || camera == null) throw new InvalidOperationException("The test-island root or overview camera is missing.");
            var report = new ValidationReport
            {
                unityVersion = Application.unityVersion, scenePath = scene.path,
                timestampUtc = DateTime.UtcNow.ToString("O"), actualUnityInspection = true,
                expectedSourceImages = run.reference.imageCount,
                reportFolder = SketchfabIslandFiles.ReportDirectory(run.outputFolder)
            };
            using (var logs = new SketchfabLogScope())
            {
                try
                {
                    Inspect(run, root, report);
                    Bounds bounds = SketchfabIslandFiles.BoundsOf(root);
                    report.importedBoundsSize = bounds.size;
                    report.geometryBoundsMeasured = GeometryBounds(root, out var geometry);
                    report.geometryBoundsSize = geometry.size;
                    if(report.geometryBoundsMeasured && (geometry.size-run.reference.sourceBoundsSize).magnitude < .1f)
                        report.warnings.Add("Baked/static geometry bounds match source; larger Renderer bounds are conservative skin/culling bounds, not proof of shifted geometry.");
                    for (int axis = 0; axis < 3; axis++)
                        if (Mathf.Abs(bounds.size[axis] - run.reference.sourceBoundsSize[axis]) > Mathf.Max(.1f, run.reference.sourceBoundsSize[axis] * .05f))
                            if(!report.geometryBoundsMeasured || Mathf.Abs(geometry.size[axis]-run.reference.sourceBoundsSize[axis]) > .1f)
                                report.warnings.Add("Unresolved geometry/source bounds mismatch on axis " + axis + ". Inspect the measured geometry, not only renderer bounds.");
                    var angles = new[] { new Vector2(30, -42), new Vector2(30, 48), new Vector2(30, 138), new Vector2(75, -42) };
                    for (int i = 0; i < angles.Length; i++)
                    {
                        EditorUtility.DisplayProgressBar("Sketchfab validation", "Rendering view " + (i + 1) + "/4...", (i + 1) / 6f);
                        report.captures.Add(Capture(camera, root, bounds, angles[i], Path.Combine(report.reportFolder, "view_" + (i + 1) + ".png")));
                    }
                    ProbeColliders(root, report);
                }
                catch (Exception exception) { report.errors.Add(exception.ToString()); }
                finally { EditorUtility.ClearProgressBar(); }
                report.messagesDuringOperation.AddRange(logs.Messages);
                if (logs.ErrorCount > 0) report.errors.Add("Unity emitted " + logs.ErrorCount + " error/assert/exception messages during this operation. See captured messages.");
            }
            report.textureBindingsVerified = report.matchedSourceImages == report.expectedSourceImages;
            report.colliderFeasibilityVerified = report.colliderProbes.Count > 0 && report.colliderProbes.All(p => p.readable && p.rayHit);
            report.structuralChecksPassed = report.errors.Count == 0 && report.captures.Count == 4 && report.textureBindingsVerified;
            WriteReport(report);
            Debug.Log("Sketchfab inspection report saved to " + report.reportFolder + ". Structural checks: " + report.structuralChecksPassed + ". Visual review is required; the pre-existing Console history was not cleared or declared clean.");
            return report;
        }

        private static void Inspect(ImportRun run, GameObject root, ValidationReport report)
        {
            SketchfabIslandFiles.VerifySource();
            foreach (var entry in run.reference.sourceFiles)
            {
                string relative = entry.path.Substring(SketchfabIslandFiles.SourceFolder.Length + 1);
                string copied = SketchfabIslandFiles.FullPath(run.outputFolder + "/Source/" + relative);
                if (!File.Exists(copied) || SketchfabIslandFiles.Hash(copied) != entry.sha256)
                    report.errors.Add("Derived source missing or changed: " + relative);
            }
            foreach (string changed in SketchfabIslandFiles.Changed(run.protectedBefore))
                report.errors.Add("Protected file differs from the import baseline: " + changed + ". This may also be a later user edit; review before changing it.");
            var renderers = root.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
            var importedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(run.sourceAssetPath);
            var alignment = root.transform.Find("AlignmentOffset");
            if (importedPrefab == null || alignment == null || alignment.childCount != 1)
                report.errors.Add("The imported prefab or its alignment wrapper is missing/changed.");
            else
            {
                CompareHierarchy(importedPrefab.transform, alignment.GetChild(0), report, "ImportedRoot");
                if (report.comparedTransforms < run.reference.nodeCount)
                    report.warnings.Add("Imported transform count is lower than source nodes. Review importer hierarchy optimization before accepting completeness.");
            }
            var meshes = new HashSet<Mesh>(); var materials = new HashSet<Material>(); var sourceImageNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var gltf = JsonUtility.FromJson<SourceGltf>(File.ReadAllText(SketchfabIslandFiles.FullPath(run.sourceAssetPath)));
            foreach (var renderer in renderers)
            {
                var mesh = SketchfabIslandFiles.MeshOf(renderer);
                if (mesh == null) report.errors.Add("Missing mesh: " + renderer.name);
                else
                {
                    meshes.Add(mesh);
                    report.vertices += mesh.vertexCount;
                    if (mesh.vertexCount == 0 || mesh.subMeshCount == 0) report.errors.Add("Empty mesh: " + mesh.name);
                    for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    {
                        if (mesh.GetTopology(sub) == MeshTopology.Triangles && mesh.GetIndexCount(sub) % 3 != 0)
                            report.errors.Add("Invalid triangle index count: " + mesh.name);
                        if (mesh.GetTopology(sub) == MeshTopology.Triangles) report.triangles += (int)(mesh.GetIndexCount(sub) / 3);
                    }
                    if (renderer.sharedMaterials.Length != mesh.subMeshCount) report.warnings.Add("Material slot/submesh count differs: " + renderer.name);
                }
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material == null) report.errors.Add("Missing material on: " + renderer.name);
                    else materials.Add(material);
                }
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    report.skinnedRenderers++;
                    var bones = skinned.bones ?? Array.Empty<Transform>();
                    if (bones.Length == 0 || bones.Any(b => b == null)) report.errors.Add("Missing skin bones: " + renderer.name);
                    if (skinned.sharedMesh != null && skinned.sharedMesh.bindposes.Length != bones.Length) report.errors.Add("Skin bind-pose/bone count mismatch: " + renderer.name);
                }
            }
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                if (!SketchfabIslandFiles.Finite(transform.position) || !SketchfabIslandFiles.Finite(transform.lossyScale)) report.errors.Add("Invalid transform: " + transform.name);
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) > 0) report.errors.Add("Missing script: " + transform.name);
                if (PrefabUtility.GetPrefabAssetType(transform.gameObject) == PrefabAssetType.MissingAsset) report.errors.Add("Missing prefab asset: " + transform.name);
            }
            foreach (var material in materials)
            {
                var shader = material.shader;
                if (shader == null || !shader.isSupported || shader.name == "Hidden/InternalErrorShader" || ShaderUtil.ShaderHasError(shader))
                    report.errors.Add("Missing/unsupported/error shader on material: " + material.name);
                foreach (string property in material.GetTexturePropertyNames())
                {
                    var texture = material.GetTexture(property); if (texture == null) continue;
                    string texturePath = AssetDatabase.GetAssetPath(texture);
                    foreach (var image in gltf.images)
                    {
                        string expected = Path.GetFileNameWithoutExtension(image.uri);
                        if (texturePath == run.outputFolder + "/Source/" + image.uri ||
                            (texturePath == run.sourceAssetPath && (texture.name == expected || texture.name == Path.GetFileName(image.uri)))) sourceImageNames.Add(image.uri);
                    }
                }
            }
            report.renderers = renderers.Length; report.uniqueMeshes = meshes.Count; report.materials = materials.Count; report.matchedSourceImages = sourceImageNames.Count;
            if (renderers.Length != run.reference.meshCount) report.errors.Add("Expected " + run.reference.meshCount + " mesh renderers, found " + renderers.Length + ".");
            if (materials.Count != run.reference.materialCount) report.errors.Add("Expected " + run.reference.materialCount + " used materials, found " + materials.Count + ".");
            if (report.skinnedRenderers != run.reference.skinCount) report.errors.Add("Skinned renderer count differs from source.");
            if (meshes.Count != run.reference.meshCount) report.warnings.Add("Unique Unity mesh count differs from source mesh definitions; check importer reuse or merging.");
            if (report.triangles != run.reference.triangleCount) report.warnings.Add("Rendered triangle total differs from source: " + report.triangles + " versus " + run.reference.triangleCount + ". Review importer optimization or lost geometry.");
            foreach (var image in gltf.images)
                if (!sourceImageNames.Contains(image.uri)) report.warnings.Add("Could not prove the source image is bound by material property/path: " + image.uri + ". The importer may rename/convert it; inspect manually.");
            foreach (var collider in root.GetComponentsInChildren<MeshCollider>(true))
            {
                report.staticColliders++;
                if (collider.sharedMesh == null) report.errors.Add("Missing collider mesh: " + collider.name);
            }
            if (report.staticColliders == 0) report.warnings.Add("No persistent walkable colliders have been added. Temporary feasibility probes do not define walkable areas.");
            report.warnings.Add("Texture color, transparency, all buildings/trees and shader appearance require review of the actual PNG captures. Missing optional texture slots are not treated as missing required textures.");
        }

        private static bool GeometryBounds(GameObject root,out Bounds bounds)
        {
            bounds=new Bounds();bool any=false;
            foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if(!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer))continue;
                Mesh temporary=null;var mesh=SketchfabIslandFiles.MeshOf(renderer);
                try
                {
                    if(renderer is SkinnedMeshRenderer skin) {temporary=new Mesh();skin.BakeMesh(temporary);mesh=temporary;}
                    if(mesh==null || !mesh.isReadable)return false;
                    foreach(var local in mesh.vertices)
                    {
                        var point=renderer.transform.TransformPoint(local);
                        if(!any){bounds=new Bounds(point,Vector3.zero);any=true;}else bounds.Encapsulate(point);
                    }
                }
                finally {if(temporary!=null)Object.DestroyImmediate(temporary);}
            }
            return any;
        }

        private static void CompareHierarchy(Transform source, Transform instance, ValidationReport report, string path)
        {
            report.comparedTransforms++;
            if ((source.localPosition - instance.localPosition).sqrMagnitude > .000001f ||
                (source.localScale - instance.localScale).sqrMagnitude > .000001f || Quaternion.Angle(source.localRotation, instance.localRotation) > .01f)
                report.errors.Add("Local transform differs from the imported prefab: " + path + "/" + source.name);
            if (source.childCount != instance.childCount) report.errors.Add("Hierarchy child count differs from imported prefab: " + path);
            for (int i = 0; i < Math.Min(source.childCount, instance.childCount); i++)
                CompareHierarchy(source.GetChild(i), instance.GetChild(i), report, path + "/" + i);
        }

        private static CaptureResult Capture(Camera source, GameObject root, Bounds bounds, Vector2 angles, string output)
        {
            GameObject temporary = null; RenderTexture target = null; Texture2D pixels = null;
            RenderTexture oldActive = RenderTexture.active;
            try
            {
                temporary = new GameObject("Temporary Sketchfab Capture Camera") { hideFlags = HideFlags.HideAndDontSave };
                var camera = temporary.AddComponent<Camera>(); camera.CopyFrom(source); camera.enabled = false;
                camera.aspect = 16f / 9f; camera.useOcclusionCulling = false;
                SketchfabIslandFiles.Frame(camera, bounds, angles.x, angles.y);
                target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32); target.Create(); camera.targetTexture = target;
                if (GraphicsSettings.currentRenderPipeline != null)
                {
                    var request = new RenderPipeline.StandardRequest { destination = target };
                    if (!RenderPipeline.SupportsRenderRequest(camera, request)) throw new InvalidOperationException("The active pipeline does not support this capture request. No pipeline was changed.");
                    RenderPipeline.SubmitRenderRequest(camera, request);
                }
                else camera.Render();
                RenderTexture.active = target; pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); pixels.Apply();
                File.WriteAllBytes(output, pixels.EncodeToPNG());
                Color32[] colors = pixels.GetPixels32(); Color32 background = colors[0]; int foreground = 0, magenta = 0;
                foreach (var color in colors)
                {
                    if (Math.Abs(color.r - background.r) + Math.Abs(color.g - background.g) + Math.Abs(color.b - background.b) > 25) foreground++;
                    if (color.r > 180 && color.b > 180 && color.g < 80) magenta++;
                }
                var planes = GeometryUtility.CalculateFrustumPlanes(camera);
                int outside = root.GetComponentsInChildren<Renderer>(true).Count(r => (r is MeshRenderer || r is SkinnedMeshRenderer) && !GeometryUtility.TestPlanesAABB(planes, r.bounds));
                return new CaptureResult { file = output, renderersOutsideFrustum = outside, nonBackgroundFraction = foreground / (float)colors.Length, magentaLikeFraction = magenta / (float)colors.Length };
            }
            finally
            {
                RenderTexture.active = oldActive;
                if (temporary != null) Object.DestroyImmediate(temporary);
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                if (pixels != null) Object.DestroyImmediate(pixels);
            }
        }

        private static void ProbeColliders(GameObject root, ValidationReport report)
        {
            var allowed = new HashSet<string>(SketchfabIslandStage15.PhysicalMeshNames());
            var candidates = root.GetComponentsInChildren<MeshFilter>(true)
                .Where(f => f.sharedMesh != null && f.GetComponent<MeshRenderer>() != null && allowed.Contains(f.sharedMesh.name))
                .OrderByDescending(f => f.GetComponent<MeshRenderer>().bounds.size.sqrMagnitude).Take(3).ToArray();
            foreach (var filter in candidates)
            {
                var result = new ColliderProbe { mesh = filter.sharedMesh.name, readable = filter.sharedMesh.isReadable };
                report.colliderProbes.Add(result);
                if (!result.readable) { result.result = "Skipped: mesh is not readable. Enable Read/Write on the derived import to test collider cooking."; continue; }
                GameObject temporary = null; Mesh mesh = null;
                try
                {
                    mesh = Object.Instantiate(filter.sharedMesh); mesh.name = "TemporaryCollider_" + mesh.name;
                    var vertices = mesh.vertices; var matrix = filter.transform.localToWorldMatrix;
                    for (int i = 0; i < vertices.Length; i++) vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
                    mesh.vertices = vertices; mesh.RecalculateBounds();
                    temporary = new GameObject("Temporary Static Collider Probe") { hideFlags = HideFlags.HideAndDontSave };
                    var collider = temporary.AddComponent<MeshCollider>(); collider.convex = false; collider.sharedMesh = mesh;
                    Physics.SyncTransforms();
                    int[] indices = mesh.triangles;
                    for (int i = 0; i + 2 < indices.Length && i < 600; i += 3)
                    {
                        Vector3 a = vertices[indices[i]], b = vertices[indices[i + 1]], c = vertices[indices[i + 2]];
                        Vector3 normal = Vector3.Cross(b - a, c - a); if (normal.sqrMagnitude < .00000001f) continue;
                        normal.Normalize(); Vector3 center = (a + b + c) / 3f;
                        result.rayHit = collider.Raycast(new Ray(center + normal * .3f, -normal), out _, .6f) || collider.Raycast(new Ray(center - normal * .3f, normal), out _, .6f);
                        if (result.rayHit) break;
                    }
                    result.result = result.rayHit ? "Static collider created; a triangle-targeted ray hit succeeded. Temporary collider removed." : "Collider was created but sample rays did not hit; inspect cooking/geometry messages.";
                }
                catch (Exception exception) { result.result = exception.Message; report.warnings.Add("Collider probe: " + exception.Message); }
                finally
                {
                    if (temporary != null) Object.DestroyImmediate(temporary);
                    if (mesh != null) Object.DestroyImmediate(mesh);
                }
            }
        }

        internal static void WriteReport(ValidationReport report)
        {
            foreach (var capture in report.captures)
            {
                if (capture.renderersOutsideFrustum > 0) report.errors.Add("Capture has renderers outside the camera frustum: " + capture.file);
                if (capture.nonBackgroundFraction < .01f) report.errors.Add("Capture may be blank: " + capture.file);
                if (capture.magentaLikeFraction > .02f) report.warnings.Add("Magenta-like pixels detected. Check for pink/error shaders: " + capture.file);
            }
            report.structuralChecksPassed = report.errors.Count == 0 && report.captures.Count == 4 && report.textureBindingsVerified;
            File.WriteAllText(Path.Combine(report.reportFolder, "ValidationReport.json"), JsonUtility.ToJson(report, true));
            var lines = new List<string>
            {
                "# Sketchfab Island — Unity validation", "", "UTC: " + report.timestampUtc, "Scene: " + report.scenePath,
                "Unity: " + report.unityVersion, "", "Actual Unity inspection: " + report.actualUnityInspection,
                "Structural checks passed: " + report.structuralChecksPassed,
                "Texture bindings verified: " + report.textureBindingsVerified + "; temporary collider feasibility verified: " + report.colliderFeasibilityVerified,
                "Visual review required: true. Review all captures before accepting colors, transparency and completeness.", "",
                "Renderers: " + report.renderers + "; unique meshes: " + report.uniqueMeshes + "; materials: " + report.materials + "; source images matched by bindings: " + report.matchedSourceImages,
                "Skinned renderers: " + report.skinnedRenderers + "; persistent mesh colliders: " + report.staticColliders,
                "Compared transforms: " + report.comparedTransforms + "; vertices: " + report.vertices + "; triangles: " + report.triangles,
                "Renderer bounds: " + report.importedBoundsSize + "; measured static/baked geometry bounds: " + report.geometryBoundsSize, "", "## Errors", ""
            };
            lines.AddRange(report.errors.Count == 0 ? new[] { "None detected in the checks executed." } : report.errors.Select(e => "- " + e));
            lines.AddRange(new[] { "", "## Warnings / pending checks", "" }); lines.AddRange(report.warnings.Select(w => "- " + w));
            lines.AddRange(new[] { "", "## Four rendered views", "" });
            foreach (var capture in report.captures) lines.Add("![Rendered view](" + Path.GetFileName(capture.file) + ")");
            lines.AddRange(new[] { "", "## Collider feasibility probes (not a walkability certification)", "" });
            lines.AddRange(report.colliderProbes.Select(p => "- " + p.mesh + ": " + p.result));
            lines.AddRange(new[] { "", "## Console messages captured during this operation", "", "Pre-existing Console history was not cleared and is not declared error-free.", "" });
            lines.AddRange(report.messagesDuringOperation.Select(m => "```text\n" + m + "\n```"));
            File.WriteAllLines(Path.Combine(report.reportFolder, "ValidationReport.md"), lines);
        }
    }
}
