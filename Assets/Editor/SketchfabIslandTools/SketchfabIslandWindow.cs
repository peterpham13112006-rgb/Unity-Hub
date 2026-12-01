using System;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace FloatingIslandDefense.EditorTools
{
    public sealed class SketchfabIslandWindow : EditorWindow
    {
        [SerializeField] private string _version = SketchfabIslandFiles.SuggestedVersion;
        [SerializeField] private string _outputFolder = "";
        [SerializeField] private string _status = "No import or validation has been run by this window.";
        private AddRequest _install;
        private Vector2 _scroll;
        [MenuItem("Tools/Floating Island Defense/Sketchfab Island Importer")]
        private static void ShowWindow() { GetWindow<SketchfabIslandWindow>("Sketchfab Island"); }
        private void OnDisable() { EditorApplication.update -= PollInstall; }
        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("Sketchfab Island — isolated test scene", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("User-triggered tools only. Original scenes, map, character and PlayerController are not edited. Source model files are copied and checksum-checked.", MessageType.Info);
            EditorGUILayout.LabelField("Original source", SketchfabIslandFiles.SourceFolder, EditorStyles.wordWrappedLabel);
            var package = SketchfabIslandFiles.InstalledPackage();
            EditorGUILayout.LabelField("Unity", Application.unityVersion);
            EditorGUILayout.LabelField("glTFast", package != null ? package.version : "Not installed");
            bool busy = EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || _install != null;
            using (new EditorGUI.DisabledScope(busy))
            {
                if (GUILayout.Button("1. Verify original source files")) Perform(() =>
                {
                    var reference = SketchfabIslandFiles.VerifySource();
                    _status = "Source checksums verified: " + reference.meshCount + " meshes, " + reference.materialCount + " materials, " + reference.imageCount + " images. No Unity import/render has been validated yet.";
                });
                EditorGUILayout.Space();
                _version = EditorGUILayout.TextField("Official package version", _version);
                using (new EditorGUI.DisabledScope(package != null))
                    if (GUILayout.Button("2. Install official Unity glTFast")) Perform(Install);
                EditorGUILayout.HelpBox("Suggested stable candidate: 6.19.0. The package and its dependencies are installed only when you click this button. Compilation on Unity 6.6 still needs to be checked. You can also use Package Manager > Add package by name.", MessageType.None);
                using (new EditorGUI.DisabledScope(package == null))
                    if (GUILayout.Button("3. Copy, import and create SketchfabIslandTest")) Perform(() =>
                    {
                        var run = SketchfabIslandImport.Create(); _outputFolder = run.outputFolder;
                        _status = "Saved separate test assets: " + run.scenePath + ". Imported renderers: " + run.rendererCount + ". Validation and image review are still required.";
                    });
                EditorGUILayout.Space();
                _outputFolder = EditorGUILayout.TextField("Output run folder", _outputFolder);
                if (GUILayout.Button("4. Open the created test scene")) Perform(() => SketchfabIslandImport.Open(SketchfabIslandImport.LoadRun(_outputFolder)));
                if (GUILayout.Button("5. Validate scene + capture four views")) Perform(() =>
                {
                    var report = SketchfabIslandValidation.Run(SketchfabIslandImport.LoadRun(_outputFolder));
                    _status = "Report: " + report.reportFolder + ". Structural checks: " + (report.structuralChecksPassed ? "passed" : "errors/pending") + ". Inspect the captured images before accepting appearance.";
                    EditorUtility.RevealInFinder(report.reportFolder);
                });
                if (GUILayout.Button("Add static colliders to selected test-scene objects")) Perform(() => SketchfabIslandImport.AddSelectedColliders(SketchfabIslandImport.LoadRun(_outputFolder)));
                EditorGUILayout.HelpBox("Choose only ground/road/bridge/stair objects in the test scene before adding colliders. Transparent, skinned, unreadable or dynamic meshes are not used. Save the test scene after reviewing the result.", MessageType.None);
                if (GUILayout.Button("Show output asset folder") && SketchfabIslandFiles.IsOutputPath(_outputFolder))
                    EditorUtility.RevealInFinder(SketchfabIslandFiles.FullPath(_outputFolder));
            }
            if (busy) EditorGUILayout.HelpBox("Wait for package installation/import/compilation to finish and stop Play mode.", MessageType.Warning);
            EditorGUILayout.Space(); EditorGUILayout.LabelField(_status, EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }
        private void Perform(Action action)
        {
            try { action(); }
            catch (Exception exception) { _status = exception.Message; Debug.LogException(exception); }
            Repaint();
        }
        private void Install()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            if (!Regex.IsMatch(_version ?? "", @"^\d+\.\d+\.\d+$")) throw new InvalidOperationException("Enter a stable version such as 6.19.0, not a Git URL or third-party package.");
            _install = Client.Add(SketchfabIslandFiles.PackageName + "@" + _version);
            _status = "Requested the official glTFast package. Wait for Package Manager and script compilation before step 3.";
            EditorApplication.update += PollInstall;
        }
        private void PollInstall()
        {
            if (_install == null || !_install.IsCompleted) return;
            _status = _install.Status == StatusCode.Success
                ? "Package Manager completed the request. Wait for any compilation and inspect Console before importing."
                : "Package installation failed: " + (_install.Error != null ? _install.Error.message : "Unknown Package Manager error.");
            _install = null; EditorApplication.update -= PollInstall; Repaint();
        }
    }
}
