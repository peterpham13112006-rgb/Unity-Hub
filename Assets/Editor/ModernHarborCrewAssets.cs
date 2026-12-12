using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FloatingIslandDefense.Residents;
using IslandSurvival.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

// Explicitly invoked by the harbor installer. Never polls, imports models, or modifies a source resident.
public static class ModernHarborCrewAssets
{
    private const string OwnedFolder = "Assets/IslandLifeFinal/ModernHarbor/Prefabs";
    private const string Owner = "ModernHarborCrewAssets:v1";

    public static GameObject[] Build(string assetFolder)
    {
        assetFolder = (assetFolder ?? "").Replace('\\', '/').TrimEnd('/');
        if (assetFolder != OwnedFolder) throw new InvalidOperationException("Crew assets must use " + OwnedFolder);
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Build crew assets before entering Play mode.");
        var residents = Object.FindObjectsByType<IssumResident>().OrderBy(r => r.identity, StringComparer.Ordinal).ToArray();
        if (residents.Length != 100) throw new InvalidOperationException("Expected the existing 100 residents before building harbor visuals.");
        var available = residents.Select(r => r.GetComponentsInChildren<IslandBlenderAvatar>(true)
            .FirstOrDefault(a => a.isActiveAndEnabled && a.player == null && a.animator != null && a.animator.runtimeAnimatorController != null))
            .Where(a => a != null).ToArray();
        if (available.Length != 100) throw new InvalidOperationException("A resident is missing its bound visual avatar.");
        var selected = available.GroupBy(VisualSignature).Select(g => g.First()).Take(3).ToList();
        foreach (var candidate in available)
            if (selected.Count < 3 && !selected.Contains(candidate)) selected.Add(candidate);
        bool identical = selected.Select(VisualSignature).Distinct().Count() == 1;
        EnsureFolder(assetFolder);
        var result = new GameObject[3];
        for (int i = 0; i < result.Length; i++)
        {
            string path = assetFolder + "/Crew-" + i + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                RequireOwner(path);
                Validate(existing);
                result[i] = existing;
                continue;
            }
            if (File.Exists(Path.GetFullPath(path))) throw new InvalidOperationException("Unloaded crew asset already exists; refusing to overwrite " + path);
            result[i] = BuildOne(selected[i], path, i, identical);
        }
        return result;
    }

    private static string VisualSignature(IslandBlenderAvatar avatar)
    {
        return string.Join("|", avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(r => r.enabled).SelectMany(r => r.sharedMaterials).Where(m => m != null)
            .Select(AssetDatabase.GetAssetPath).Distinct().OrderBy(p => p, StringComparer.Ordinal));
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = path.Substring(0, path.LastIndexOf('/'));
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(path.LastIndexOf('/') + 1));
    }

    private static void RequireOwner(string path)
    {
        var importer = AssetImporter.GetAtPath(path);
        if (importer == null || importer.userData != Owner)
            throw new InvalidOperationException("Existing asset is not owned by the harbor crew pass: " + path);
    }

    private static void MarkOwner(string path)
    {
        var importer = AssetImporter.GetAtPath(path);
        if (importer == null) throw new InvalidOperationException("Could not mark crew asset ownership: " + path);
        importer.userData = Owner;
        EditorUtility.SetDirty(importer);
        AssetDatabase.WriteImportSettingsIfDirty(path);
    }

    private static GameObject BuildOne(IslandBlenderAvatar source, string assetPath, int variant, bool tintClothes)
    {
        // The current production Animator sits on the visual root. Retain a wider visual root if needed.
        var sourceRoot = source.animator.transform;
        if (source.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => !r.transform.IsChildOf(sourceRoot)))
            sourceRoot = source.transform;
        string animatorPath = AnimationUtility.CalculateTransformPath(source.animator.transform, sourceRoot);
        var wrapper = new GameObject("Maritime crew " + variant);
        try
        {
            var visual = Object.Instantiate(sourceRoot.gameObject, wrapper.transform, false);
            visual.name = sourceRoot.name;
            if (PrefabUtility.IsPartOfPrefabInstance(visual))
                PrefabUtility.UnpackPrefabInstance(visual, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = sourceRoot.lossyScale;
            visual.SetActive(true);
            foreach (var work in visual.GetComponentsInChildren<IslandResidentWork>(true))
                if (work.gameObject != visual) Object.DestroyImmediate(work.gameObject);
            var components = visual.GetComponentsInChildren<Component>(true);
            for (int i = components.Length - 1; i >= 0; i--)
            {
                var component = components[i];
                if (component == null) throw new InvalidOperationException("Missing script in the crew source visual.");
                if (component is Transform || component is MeshRenderer || component is SkinnedMeshRenderer ||
                    component is MeshFilter || component is Animator || component is LODGroup) continue;
                Object.DestroyImmediate(component);
            }
            var animatorTransform = string.IsNullOrEmpty(animatorPath) ? visual.transform : visual.transform.Find(animatorPath);
            var animator = animatorTransform != null ? animatorTransform.GetComponent<Animator>() : null;
            if (animator == null) throw new InvalidOperationException("Animator hierarchy was not preserved.");
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.updateWhenOffscreen = true;
                for (int b = 0; b < skin.sharedMesh.blendShapeCount; b++)
                    if (skin.sharedMesh.GetBlendShapeName(b).IndexOf("blink", StringComparison.OrdinalIgnoreCase) >= 0)
                        skin.SetBlendShapeWeight(b, 0);
            }
            // Sample the isolated copy only. Generic NPC clips legitimately have no Avatar asset.
            animator.Rebind();
            animator.Play("Idle", 0, .27f);
            animator.Update(0);
            var bounds = BakedBounds(visual);
            if (bounds.size.y < .01f || bounds.size.y > 10f) throw new InvalidOperationException("Invalid copied crew bounds " + bounds);
            visual.transform.localScale *= .46f / bounds.size.y;
            bounds = BakedBounds(visual);
            visual.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            foreach (var lod in visual.GetComponentsInChildren<LODGroup>(true)) lod.RecalculateBounds();
            if (tintClothes) MaritimeClothes(visual, assetPath, variant);
            Validate(wrapper);
            var prefab = PrefabUtility.SaveAsPrefabAsset(wrapper, assetPath);
            if (prefab == null) throw new InvalidOperationException("Could not save crew prefab " + assetPath);
            MarkOwner(assetPath);
            Validate(prefab);
            return prefab;
        }
        finally { Object.DestroyImmediate(wrapper); }
    }

    private static Bounds BakedBounds(GameObject visual)
    {
        var baked = new Mesh();
        bool any = false;
        Bounds bounds = default;
        try
        {
            foreach (var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!skin.enabled || !skin.gameObject.activeInHierarchy || skin.sharedMesh == null) continue;
                skin.BakeMesh(baked);
                foreach (var vertex in baked.vertices)
                {
                    var point = skin.transform.TransformPoint(vertex);
                    if (!any) { bounds = new Bounds(point, Vector3.zero); any = true; }
                    else bounds.Encapsulate(point);
                }
                baked.Clear();
            }
        }
        finally { Object.DestroyImmediate(baked); }
        if (!any) throw new InvalidOperationException("No visible skinned geometry in copied crew.");
        return bounds;
    }

    private static void MaritimeClothes(GameObject visual, string prefabPath, int variant)
    {
        var palette = new Dictionary<Material, Material>();
        Color[] colors = { new(.10f, .19f, .28f), new(.73f, .70f, .58f), new(.19f, .32f, .37f) };
        foreach (var renderer in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var original = materials[i];
                if (original == null) continue;
                string name = original.name.ToLowerInvariant();
                if (!name.Contains("cloth") && !name.Contains("shirt") && !name.Contains("scarf")) continue;
                if (!palette.TryGetValue(original, out var replacement))
                {
                    string path = prefabPath.Replace(".prefab", "-Cloth-" + palette.Count + ".mat");
                    replacement = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (replacement != null) RequireOwner(path);
                    else
                    {
                        if (File.Exists(Path.GetFullPath(path))) throw new InvalidOperationException("Refusing to overwrite material " + path);
                        replacement = new Material(original) { name = "Maritime cloth " + variant + " " + palette.Count };
                        if (!replacement.shader.name.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal))
                            throw new InvalidOperationException("Crew source clothing needs a supported URP material.");
                        replacement.SetColor("_BaseColor", colors[variant]);
                        AssetDatabase.CreateAsset(replacement, path);
                        MarkOwner(path);
                    }
                    palette.Add(original, replacement);
                }
                materials[i] = replacement;
            }
            renderer.sharedMaterials = materials;
        }
    }

    public static void Validate(GameObject prefab)
    {
        if (prefab == null) throw new InvalidOperationException("Missing crew prefab.");
        if (prefab.GetComponentsInChildren<MonoBehaviour>(true).Length != 0 ||
            prefab.GetComponentsInChildren<Collider>(true).Length != 0 ||
            prefab.GetComponentsInChildren<Rigidbody>(true).Length != 0 ||
            prefab.GetComponentsInChildren<NavMeshAgent>(true).Length != 0 ||
            prefab.GetComponentsInChildren<AudioSource>(true).Length != 0)
            throw new InvalidOperationException("Crew prefab contains a gameplay or physics component.");
        var animators = prefab.GetComponentsInChildren<Animator>(true);
        if (animators.Length != 1 || animators[0].runtimeAnimatorController == null)
            throw new InvalidOperationException("Crew requires one existing bound Animator/controller.");
        var animator = animators[0];
        if (animator.avatar != null && !animator.avatar.isValid) throw new InvalidOperationException("Invalid crew Avatar.");
        if (animator.applyRootMotion || animator.cullingMode != AnimatorCullingMode.AlwaysAnimate)
            throw new InvalidOperationException("Crew animation settings are not isolated.");
        var controller = animator.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
        if (controller == null || !controller.layers[0].stateMachine.states.Any(s => s.state.name == "Walk") ||
            !controller.layers[0].stateMachine.states.Any(s => s.state.name == "Idle"))
            throw new InvalidOperationException("Crew controller is missing the existing Walk/Idle states.");
        var skins = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (skins.Length == 0) throw new InvalidOperationException("Crew prefab has no skinned model.");
        foreach (var skin in skins)
        {
            if (skin.sharedMesh == null || skin.bones.Length != skin.sharedMesh.bindposeCount ||
                skin.bones.Any(b => b == null || !b.IsChildOf(prefab.transform)) ||
                skin.rootBone == null || !skin.rootBone.IsChildOf(prefab.transform))
                throw new InvalidOperationException("Crew skin has an external or invalid bone binding: " + skin.name);
            if (skin.sharedMaterials.Any(m => m == null || m.shader == null || !m.shader.isSupported))
                throw new InvalidOperationException("Crew skin has a missing or unsupported material: " + skin.name);
        }
        foreach (var lod in prefab.GetComponentsInChildren<LODGroup>(true))
            if (lod.GetLODs().SelectMany(l => l.renderers).Any(r => r != null && !r.transform.IsChildOf(prefab.transform)))
                throw new InvalidOperationException("Crew LOD references a source resident renderer.");
    }
}
