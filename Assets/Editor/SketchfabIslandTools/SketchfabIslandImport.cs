using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static class SketchfabIslandImport
    {
        internal static ImportRun Create()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var package = SketchfabIslandFiles.InstalledPackage();
            if (package == null) throw new InvalidOperationException("Install the official Unity glTFast package first, then wait for compilation to finish.");
            var reference = SketchfabIslandFiles.VerifySource();
            var run = new ImportRun
            {
                unityVersion = Application.unityVersion, gltfastVersion = package.version,
                createdUtc = DateTime.UtcNow.ToString("O"), reference = reference,
                protectedBefore = SketchfabIslandFiles.Snapshot(reference)
            };
            SketchfabIslandFiles.EnsureAssetFolder(SketchfabIslandFiles.OutputBase);
            run.outputFolder = AssetDatabase.GenerateUniqueAssetPath(SketchfabIslandFiles.OutputBase + "/IssumTown_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));
            SketchfabIslandFiles.EnsureAssetFolder(run.outputFolder);
            string sourceFolder = run.outputFolder + "/Source";
            run.sourceAssetPath = sourceFolder + "/scene.gltf";
            run.prefabPath = run.outputFolder + "/IssumTown.prefab";
            run.scenePath = File.Exists(SketchfabIslandFiles.FullPath("Assets/Scenes/SketchfabIslandTest.unity"))
                ? run.outputFolder + "/SketchfabIslandTest.unity" : "Assets/Scenes/SketchfabIslandTest.unity";
            Scene originalActive = SceneManager.GetActiveScene(); Scene test = default;
            using (var logs = new SketchfabLogScope())
            {
                try
                {
                    EditorUtility.DisplayProgressBar("Sketchfab Island", "Copying the source into a separate output folder...", .15f);
                    AssetDatabase.StartAssetEditing();
                    try
                    {
                        foreach (var entry in reference.sourceFiles)
                        {
                            string relative = entry.path.Substring(SketchfabIslandFiles.SourceFolder.Length + 1);
                            string destination = SketchfabIslandFiles.FullPath(sourceFolder + "/" + relative);
                            Directory.CreateDirectory(Path.GetDirectoryName(destination));
                            File.Copy(SketchfabIslandFiles.FullPath(entry.path), destination, false);
                            if (SketchfabIslandFiles.Hash(destination) != entry.sha256)
                                throw new IOException("Copied source checksum mismatch: " + relative);
                        }
                    }
                    finally { AssetDatabase.StopAssetEditing(); }
                    EditorUtility.DisplayProgressBar("Sketchfab Island", "Importing the copied glTF using the installed importer...", .4f);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    AssetDatabase.ImportAsset(run.sourceAssetPath, ImportAssetOptions.ForceSynchronousImport);
                    var importer = AssetImporter.GetAtPath(run.sourceAssetPath);
                    if (importer == null || importer.GetType().FullName.IndexOf("gltf", StringComparison.OrdinalIgnoreCase) < 0)
                        throw new InvalidOperationException("No glTF importer is handling the copied scene.gltf. Check Package Manager and Console.");
                    var imported = AssetDatabase.LoadAssetAtPath<GameObject>(run.sourceAssetPath);
                    if (imported == null) throw new InvalidOperationException("glTFast did not produce a prefab. See the importer and Console errors.");

                    test = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                    SceneManager.SetActiveScene(test);
                    var wrapper = new GameObject("IssumTown");
                    var alignment = new GameObject("AlignmentOffset"); alignment.transform.SetParent(wrapper.transform, false);
                    var instance = PrefabUtility.InstantiatePrefab(imported, test) as GameObject;
                    if (instance == null) throw new InvalidOperationException("Could not instantiate the imported prefab.");
                    instance.transform.SetParent(alignment.transform, false);
                    foreach (var skinned in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skinned.updateWhenOffscreen = true;
                    Bounds originalBounds = SketchfabIslandFiles.BoundsOf(wrapper);
                    run.sourcePivotOffset = originalBounds.center;
                    alignment.transform.localPosition = -originalBounds.center;
                    Bounds bounds = SketchfabIslandFiles.BoundsOf(wrapper); run.importedSize = bounds.size;
                    var renderers = wrapper.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
                    run.rendererCount = renderers.Length;
                    run.uniqueMeshCount = renderers.Select(SketchfabIslandFiles.MeshOf).Where(m => m != null).Distinct().Count();
                    run.materialCount = renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().Count();
                    if (PrefabUtility.SaveAsPrefabAssetAndConnect(wrapper, run.prefabPath, InteractionMode.AutomatedAction) == null)
                        throw new IOException("Saving the derived prefab failed.");

                    var sun = new GameObject("Test Directional Light").AddComponent<Light>();
                    sun.type = LightType.Directional; sun.color = new Color(1f, .96f, .89f); sun.intensity = 1.15f;
                    sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(50f, -30f, 0);
                    RenderSettings.ambientMode = AmbientMode.Trilight;
                    RenderSettings.ambientSkyColor = new Color(.62f, .67f, .74f);
                    RenderSettings.ambientEquatorColor = new Color(.43f, .44f, .46f);
                    RenderSettings.ambientGroundColor = new Color(.23f, .25f, .28f);
                    RenderSettings.fog = false; RenderSettings.skybox = null;
                    var camera = new GameObject("Island Overview Camera").AddComponent<Camera>();
                    camera.tag = "MainCamera"; camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color(.16f, .21f, .28f); camera.fieldOfView = 42f;
                    camera.aspect = 16f / 9f; camera.allowHDR = true; camera.useOcclusionCulling = false;
                    camera.gameObject.AddComponent<AudioListener>();
                    SketchfabIslandFiles.Frame(camera, bounds, 30f, -42f);
                    SketchfabIslandFiles.EnsureAssetFolder("Assets/Scenes");
                    EditorUtility.DisplayProgressBar("Sketchfab Island", "Saving the separate test scene...", .8f);
                    if (!EditorSceneManager.SaveScene(test, run.scenePath)) throw new IOException("Saving the new test scene failed.");
                    run.importExecutedInUnity = true;
                    File.WriteAllText(SketchfabIslandFiles.FullPath(run.outputFolder + "/CREDITS.txt"),
                        File.ReadAllText(SketchfabIslandFiles.FullPath(SketchfabIslandFiles.SourceFolder + "/license.txt")));
                }
                catch (Exception exception)
                {
                    File.WriteAllText(SketchfabIslandFiles.FullPath(run.outputFolder + "/IMPORT_FAILED.txt"), exception.ToString());
                    throw;
                }
                finally
                {
                    if (originalActive.IsValid() && originalActive.isLoaded) SceneManager.SetActiveScene(originalActive);
                    if (test.IsValid() && test.isLoaded) EditorSceneManager.CloseScene(test, true);
                    run.protectedChanges = SketchfabIslandFiles.Changed(run.protectedBefore);
                    run.importMessages = logs.Messages;
                    File.WriteAllText(SketchfabIslandFiles.FullPath(run.outputFolder + "/ImportRun.json"), JsonUtility.ToJson(run, true));
                    EditorUtility.ClearProgressBar();
                }
                if (logs.ErrorCount > 0) throw new InvalidOperationException("Unity logged errors during import. The run was saved for inspection, but is not validated: " + run.outputFolder);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (run.protectedChanges.Length > 0) throw new InvalidOperationException("Protected file changes were detected. Review ImportRun.json before continuing.");
            return run;
        }

        internal static ImportRun LoadRun(string folder)
        {
            if (!SketchfabIslandFiles.IsOutputPath(folder)) throw new InvalidOperationException("Select an output folder under " + SketchfabIslandFiles.OutputBase);
            var run = JsonUtility.FromJson<ImportRun>(File.ReadAllText(SketchfabIslandFiles.FullPath(folder + "/ImportRun.json")));
            if (run == null || run.outputFolder != folder || !IsTestScenePath(run.scenePath) || !run.importExecutedInUnity)
                throw new InvalidDataException("This folder does not contain a completed test-scene import.");
            return run;
        }
        internal static bool IsTestScenePath(string path)
        {
            return path == "Assets/Scenes/FloatingIslandGameplay.unity" || path == "Assets/Scenes/SketchfabIslandTest.unity" || path == "Assets/Scenes/SketchfabIslandGameplayPrep.unity" ||
                (SketchfabIslandFiles.IsOutputPath(path) && (Path.GetFileName(path) == "SketchfabIslandTest.unity" || Path.GetFileName(path) == "SketchfabIslandGameplayPrep.unity"));
        }
        internal static void Open(ImportRun run)
        {
            SketchfabIslandFiles.RequireEditorIdle();
            if (!IsTestScenePath(run.scenePath)) throw new InvalidOperationException("This is not the separate test scene.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(run.scenePath, OpenSceneMode.Single);
        }
        internal static void AddSelectedColliders(ImportRun run)
        {
            SketchfabIslandFiles.RequireEditorIdle();
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != run.scenePath || !IsTestScenePath(scene.path)) throw new InvalidOperationException("Open the separate test scene before adding colliders.");
            int added = 0, skipped = 0;
            var processed = new HashSet<MeshFilter>();
            Undo.IncrementCurrentGroup(); Undo.SetCurrentGroupName("Add selected test-island colliders"); int group = Undo.GetCurrentGroup();
            foreach (var selected in Selection.gameObjects)
                foreach (var filter in selected.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!processed.Add(filter) || filter.gameObject.scene != scene || filter.sharedMesh == null || filter.GetComponent<MeshCollider>() != null) continue;
                    var renderer = filter.GetComponent<MeshRenderer>();
                    var body = filter.GetComponentInParent<Rigidbody>();
                    if (!filter.sharedMesh.isReadable || !filter.gameObject.activeInHierarchy || renderer == null ||
                        renderer.sharedMaterials.Any(m => m != null && m.renderQueue >= 2500) || (body != null && !body.isKinematic)) { skipped++; continue; }
                    var collider = Undo.AddComponent<MeshCollider>(filter.gameObject); collider.convex = false; collider.sharedMesh = filter.sharedMesh; added++;
                }
            Undo.CollapseUndoOperations(group); Physics.SyncTransforms();
            if (added > 0) EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("Sketchfab test colliders added: " + added + "; skipped: " + skipped + ". Review the selection and save only the test scene with Ctrl+S. Unreadable meshes need Read/Write enabled on the derived import.");
        }
    }
}
