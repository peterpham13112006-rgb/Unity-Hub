using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IslandSurvival.Camera
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(120)]
    public sealed class CanopyVisibility : MonoBehaviour
    {
        private sealed class Fade
        {
            public Renderer renderer;
            public Material[] original, transparent;
            public Color[] colors;
            public float alpha = 1f;
            public int touched;
            public bool assigned;
        }
        private readonly RaycastHit[] _hits = new RaycastHit[64];
        private readonly Dictionary<Renderer, Fade> _fades = new Dictionary<Renderer, Fade>();
        private readonly Dictionary<Material, Material> _materials = new Dictionary<Material, Material>();
        private readonly List<Renderer> _dead = new List<Renderer>();
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private static readonly HashSet<MeshRenderer> Vegetation = new HashSet<MeshRenderer>();
        private static CanopyVisibility _active;
        private readonly List<MeshRenderer> _expiredVegetation = new List<MeshRenderer>();
        private Transform _target;
        private Vector3 _focus;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() { Vegetation.Clear(); _active=null; }

        private void Awake() { _active=this; }

        public static Material[] UnfadedMaterials(Renderer renderer)
        {
            if (_active != null && _active._fades.TryGetValue(renderer,out var fade)) return fade.original;
            return renderer.sharedMaterials;
        }

        public static void RegisterVegetation(Transform root)
        {
            if (root == null) return;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true)) Vegetation.Add(renderer);
        }

        private void Start()
        {
            // Canopy meshes often have only a small trunk collider. Track their
            // visible bounds too so the camera need not move through the leaves.
            foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                for (var parent = renderer.transform; parent != null; parent = parent.parent)
                {
                    string label = parent.name.ToLowerInvariant();
                    if (label.StartsWith("biome_") || label == "environment_biomes") break;
                    if (!label.Contains("tree") && !label.Contains("palm") && !label.Contains("canopy") && !label.Contains("bush") && !label.Contains("bamboo") && !label.Contains("banana")) continue;
                    Vegetation.Add(renderer); break;
                }
            }
        }

        public void SetFocus(Transform target, Vector3 focus) { _target = target; _focus = focus; }

        private void LateUpdate()
        {
            if (_target == null) return;
            Vector3 delta = transform.position - _focus;
            float length = delta.magnitude;
            if (length < .1f) return;
            var sight = new Ray(_focus, delta / length);
            _expiredVegetation.Clear();
            foreach (var renderer in Vegetation)
            {
                if (renderer == null) { _expiredVegetation.Add(renderer); continue; }
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.transform.IsChildOf(_target)) continue;
                Bounds bounds = renderer.bounds;
                bounds.Expand(.35f);
                if (bounds.IntersectRay(sight, out float entry) && entry < length) Touch(renderer);
            }
            foreach (var renderer in _expiredVegetation) Vegetation.Remove(renderer);
            int count = Physics.SphereCastNonAlloc(_focus, .7f, delta / length, _hits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var collider = _hits[i].collider;
                if (collider == null || collider is TerrainCollider || collider.transform.IsChildOf(_target)) continue;
                Transform plant = null;
                for (var t = collider.transform; t != null; t = t.parent)
                {
                    string name = t.name.ToLowerInvariant();
                    if (name.StartsWith("biome_") || name == "environment_biomes") break;
                    if (name.Contains("tree") || name.Contains("palm") || name.Contains("canopy") || name.Contains("bush")) plant = t;
                }
                if (plant == null) continue;
                foreach (var renderer in plant.GetComponentsInChildren<Renderer>()) Touch(renderer);
            }
            _dead.Clear();
            foreach (var pair in _fades)
            {
                var fade = pair.Value;
                if (fade.renderer == null) { _dead.Add(pair.Key); continue; }
                bool blocked = fade.touched == Time.frameCount;
                fade.alpha = Mathf.MoveTowards(fade.alpha, blocked ? .12f : 1f, Time.deltaTime * 4f);
                if (fade.alpha < .999f)
                {
                    if (!fade.assigned) { fade.renderer.sharedMaterials = fade.transparent; fade.assigned = true; }
                    for (int i = 0; i < fade.colors.Length; i++)
                    {
                        fade.renderer.GetPropertyBlock(_block, i);
                        var color = fade.colors[i]; color.a *= fade.alpha;
                        _block.SetColor(BaseColor, color); fade.renderer.SetPropertyBlock(_block, i);
                    }
                }
                else if (fade.assigned)
                {
                    fade.renderer.sharedMaterials = fade.original;
                    for (int i = 0; i < fade.colors.Length; i++) fade.renderer.SetPropertyBlock(null, i);
                    fade.assigned = false;
                }
                if (!blocked && !fade.assigned) _dead.Add(pair.Key);
            }
            foreach (var renderer in _dead) _fades.Remove(renderer);
        }

        private void Touch(Renderer renderer)
        {
            if (!(renderer is MeshRenderer) || !renderer.enabled || !renderer.gameObject.activeInHierarchy) return;
            if (!_fades.TryGetValue(renderer, out var fade))
            {
                var originals = renderer.sharedMaterials;
                fade = new Fade { renderer = renderer, original = originals, transparent = new Material[originals.Length], colors = new Color[originals.Length] };
                for (int i = 0; i < originals.Length; i++)
                {
                    var source = originals[i];
                    if (source == null) { fade.transparent[i] = null; fade.colors[i] = Color.white; continue; }
                    if (!_materials.TryGetValue(source, out var material))
                    {
                        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "CanopyFade_" + source.name, renderQueue = 3000 };
                        if (source.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
                        material.color = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white;
                        material.SetFloat("_Surface", 1); material.SetFloat("_AlphaClip", 0); material.SetFloat("_Cull", 0);
                        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        material.SetFloat("_ZWrite", 0); material.SetFloat("_Smoothness", .05f);
                        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); material.SetOverrideTag("RenderType", "Transparent");
                        material.SetShaderPassEnabled("ShadowCaster", false); _materials.Add(source, material);
                    }
                    fade.transparent[i] = material; fade.colors[i] = material.color;
                }
                _fades.Add(renderer, fade);
            }
            fade.touched = Time.frameCount;
        }

        private void OnDisable()
        {
            foreach (var fade in _fades.Values)
            {
                if (fade.renderer == null || !fade.assigned) continue;
                fade.renderer.sharedMaterials = fade.original;
                for (int i = 0; i < fade.colors.Length; i++) fade.renderer.SetPropertyBlock(null, i);
                fade.assigned = false;
            }
        }
        private void OnDestroy()
        {
            if (_active == this) _active=null;
            foreach (var material in _materials.Values) if (material != null) Destroy(material);
        }
    }
}
