using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static partial class ArchipelagoExpansionPass
{
    // Invoked explicitly by the integration pass. Does not refresh, run Play or save the scene.
    static void FixConiferLODs()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Repair conifer LOD ownership outside Play Mode.");
        int assets = 0, removed = 0, stripped = 0, unpacked = 0;
        string backup = "Backups/ConiferLOD-" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var report = new List<string>();
        for (int i = 0; i < 3; i++)
        {
            string path = "Assets/IslandLifeFinal/OpenWorld/Conifer" + i + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                throw new InvalidOperationException("Missing in-use conifer prefab: " + path);
            var content = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var groups = content.GetComponentsInChildren<LODGroup>(true);
                if (!ConiferLODHasDuplicateOwners(groups)) continue;
                Directory.CreateDirectory(backup);
                File.Copy(path, backup + "/Conifer" + i + ".prefab", false);
                int beforeRemoved = removed, beforeStripped = stripped;
                ConiferLODRepairGroups(groups, ref removed, ref stripped, ref unpacked);
                if (ConiferLODHasDuplicateOwners(content.GetComponentsInChildren<LODGroup>(true)))
                    throw new InvalidOperationException("Duplicate LOD renderer remains in " + path);
                PrefabUtility.SaveAsPrefabAsset(content, path);
                assets++;
                report.Add(path + " removedGroups=" + (removed - beforeRemoved) +
                    " removedDuplicateAssignments=" + (stripped - beforeStripped));
            }
            finally { PrefabUtility.UnloadPrefabContents(content); }
        }
        if (assets > 0) AssetDatabase.SaveAssets();

        // PrefabUtility.InstantiatePrefab instances inherit the repaired asset; older Object.Instantiate
        // clones have no connection and require their own scene component repair.
        var scene = SceneManager.GetActiveScene();
        int sceneRemovedBefore = removed, sceneStrippedBefore = stripped;
        if (scene.IsValid() && scene.isLoaded && scene.name == "IslandLifeFinal")
        {
            var groups = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<LODGroup>(true)).ToArray();
            if (ConiferLODHasDuplicateOwners(groups))
            {
                ConiferLODRepairGroups(groups, ref removed, ref stripped, ref unpacked);
                var after = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<LODGroup>(true)).ToArray();
                if (ConiferLODHasDuplicateOwners(after))
                    throw new InvalidOperationException("A renderer is still owned by multiple scene LOD groups.");
                EditorSceneManager.MarkSceneDirty(scene);
            }
        }
        string summary = "Conifer LOD repair: prefabAssets=" + assets + "; removedGroups=" + removed +
            "; duplicateAssignments=" + stripped + "; unpackedInstances=" + unpacked +
            "; sceneGroupsRemoved=" + (removed - sceneRemovedBefore) +
            "; sceneAssignmentsRemoved=" + (stripped - sceneStrippedBefore);
        lines.Add(summary);
        report.Add(summary);
        report.Add("Outer/highest hierarchy LOD ownership retained. Mesh assets, transforms, materials and LOD thresholds unchanged.");
        report.Add("Prefab backup=" + (assets > 0 ? Path.GetFullPath(backup) : "not needed; prefab assets already clean"));
        report.Add("Scene repairs marked dirty only; caller must save the scene or invoke this after its clean-scene guard.");
        Directory.CreateDirectory(Report);
        File.WriteAllLines(Report + "/ConiferLODRepair.txt", report);
    }

    static int ConiferLODDepth(Transform t)
    {
        int count = 0;
        while (t.parent != null) { count++; t = t.parent; }
        return count;
    }

    static bool ConiferLODHasDuplicateOwners(IEnumerable<LODGroup> groups)
    {
        var claimed = new Dictionary<Renderer, LODGroup>();
        foreach (var group in groups)
            if (group != null)
                foreach (var lod in group.GetLODs())
                    foreach (var renderer in lod.renderers)
                        if (renderer != null)
                        {
                            if (claimed.TryGetValue(renderer, out var owner))
                            {
                                if (owner != group) return true;
                            }
                            else claimed.Add(renderer, group);
                        }
        return false;
    }

    static void ConiferLODMakeEditable(LODGroup group, ref int unpacked)
    {
        if (group == null || !PrefabUtility.IsPartOfPrefabInstance(group)) return;
        // Model prefab components cannot be removed as ordinary scene overrides. Unpacking the
        // instance preserves its geometry references and all transforms; no FBX asset is modified.
        var instance = PrefabUtility.GetOutermostPrefabInstanceRoot(group.gameObject);
        if (instance == null) return;
        PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        unpacked++;
    }

    static void ConiferLODRepairGroups(IEnumerable<LODGroup> input, ref int removed, ref int stripped, ref int unpacked)
    {
        var groups = input.Where(g => g != null).OrderBy(g => ConiferLODDepth(g.transform)).ToArray();
        var claimed = new Dictionary<Renderer, LODGroup>();
        foreach (var group in groups)
        {
            if (group == null) continue;
            var levels = group.GetLODs();
            bool changed = false;
            int retained = 0;
            for (int level = 0; level < levels.Length; level++)
            {
                var renderers = new List<Renderer>();
                foreach (var renderer in levels[level].renderers)
                {
                    if (renderer == null) continue;
                    // A renderer may intentionally be a fallback in several levels of ONE group.
                    // Only registration in a DIFFERENT group is the ownership conflict repaired here.
                    if (claimed.TryGetValue(renderer, out var owner) && owner != group)
                    { stripped++; changed = true; }
                    else
                    {
                        if (!claimed.ContainsKey(renderer)) claimed.Add(renderer, group);
                        renderers.Add(renderer);
                        retained++;
                    }
                }
                levels[level].renderers = renderers.ToArray();
            }
            if (!changed) continue;
            ConiferLODMakeEditable(group, ref unpacked);
            if (retained == 0)
            {
                Object.DestroyImmediate(group);
                removed++;
            }
            else
            {
                group.SetLODs(levels);
                EditorUtility.SetDirty(group);
                if (PrefabUtility.IsPartOfPrefabInstance(group))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(group);
            }
        }
    }
}
