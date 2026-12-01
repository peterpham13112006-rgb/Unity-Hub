using UnityEngine;
using UnityEngine.Rendering;
using IslandSurvival.Environment;

namespace IslandSurvival.Player
{
    // Reuses particles and ground marks instead of allocating materials every step.
    [DisallowMultipleComponent]
    public sealed class SurvivorFootstepEffects : MonoBehaviour
    {
        public enum Surface { Sand, Grass, Water, Solid }
        public float seaLevel = 14f;
        private sealed class Mark
        {
            public GameObject gameObject;
            public MeshRenderer renderer;
            public float elapsed, lifetime, startSize, endSize;
            public Color color;
        }

        private GameObject _world;
        private Material _markMaterial, _particleMaterial;
        private Texture2D _softDot;
        private Mesh _footMesh, _ringMesh;
        private ParticleSystem _dust, _splash;
        private Mark[] _prints, _ripples;
        private int _nextPrint, _nextRipple;
        private MaterialPropertyBlock _properties;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) { enabled = false; return; }
            _world = new GameObject("SurvivorFootsteps_World");
            _markMaterial = CreateTransparentMaterial(shader);
            _particleMaterial = CreateTransparentMaterial(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? shader);
            _softDot = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            _softDot.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float radius = new Vector2((x - 15.5f) / 15.5f, (y - 15.5f) / 15.5f).magnitude;
                    _softDot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1f - radius), 1.8f)));
                }
            _softDot.Apply(false, true);
            _particleMaterial.SetTexture("_BaseMap", _softDot);
            _footMesh = MakeMarkMesh(false);
            _ringMesh = MakeMarkMesh(true);
            _prints = MakePool("Footprint", _footMesh, 24);
            _ripples = MakePool("Ripple", _ringMesh, 10);
            _dust = MakeParticles("SandDust", false);
            _splash = MakeParticles("WaterSplash", true);
        }

        private static Material CreateTransparentMaterial(Shader shader)
        {
            var material = new Material(shader) { name = "SurvivorFootstepRuntime", renderQueue = 3000 };
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            return material;
        }

        private Mark[] MakePool(string name, Mesh mesh, int count)
        {
            var pool = new Mark[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject(name);
                go.transform.SetParent(_world.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _markMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                go.SetActive(false);
                pool[i] = new Mark { gameObject = go, renderer = renderer };
            }
            return pool;
        }

        private ParticleSystem MakeParticles(string name, bool water)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_world.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 80;
            main.startLifetime = water ? 0.4f : 0.55f;
            main.startSize = water ? 0.055f : 0.15f;
            main.gravityModifier = water ? 0.75f : -0.03f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _particleMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }

        public bool EmitStep(Vector3 foot, float yaw, bool running, out Surface surface)
        {
            surface = Surface.Solid;
            if (!enabled || _world == null) return false;
            var hits = Physics.RaycastAll(foot + Vector3.up * 0.65f, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore);
            bool found = false;
            RaycastHit ground = default;
            float nearest = float.MaxValue;
            foreach (var hit in hits)
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform) || hit.collider.gameObject.layer == 4) continue;
                if (hit.distance < nearest) { nearest = hit.distance; ground = hit; found = true; }
            }
            if (!found) return false;
            string groundName = ground.collider.name.ToLowerInvariant();
            bool soil = ground.collider is TerrainCollider || groundName.Contains("sand") || groundName.Contains("ground");
            // Reading a tag is safe even when the optional Grass tag has never been created.
            bool grass = ground.collider.gameObject.tag == "Grass" || groundName.Contains("grass") || (soil && ground.point.y > 17.5f);
            float level = seaLevel;
            if (IslandWaterEnvironment.Instance != null && IslandWaterEnvironment.Instance.SampleWater(ground.point, out float sampled, out _)) level = sampled;
            if (soil && ground.point.y < level - .025f)
            {
                surface = Surface.Water;
                bool night = DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight;
                Color color = night ? new Color(.15f, .85f, 1f, .6f) : new Color(.8f, .95f, 1f, .48f);
                ShowMark(_ripples[_nextRipple++ % _ripples.Length], new Vector3(ground.point.x, level + .025f, ground.point.z), Vector3.up, 0f, color, .8f, .25f, running ? 1.15f : .8f);
                EmitParticles(_splash, new Vector3(ground.point.x, level + .04f, ground.point.z), color, running ? 7 : 4, true);
            }
            else if (grass) surface = Surface.Grass;
            else if (soil)
            {
                surface = Surface.Sand;
                ShowMark(_prints[_nextPrint++ % _prints.Length], ground.point + ground.normal * .014f, ground.normal, yaw, new Color(.38f, .30f, .19f, .25f), 3.5f, 1f, 1f);
                EmitParticles(_dust, ground.point + Vector3.up * .04f, new Color(.84f, .75f, .57f, .28f), running ? 5 : 3, false);
            }
            return true;
        }

        private void ShowMark(Mark mark, Vector3 position, Vector3 normal, float yaw, Color color, float lifetime, float start, float end)
        {
            if (mark == null || mark.gameObject == null || mark.renderer == null) return;
            if (_properties == null) _properties = new MaterialPropertyBlock();
            mark.elapsed = 0; mark.lifetime = lifetime; mark.color = color; mark.startSize = start; mark.endSize = end;
            mark.gameObject.transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0, yaw, 0));
            mark.gameObject.transform.localScale = Vector3.one * start;
            mark.gameObject.SetActive(true);
            _properties.SetColor(BaseColor, color); mark.renderer.SetPropertyBlock(_properties);
        }

        private static void EmitParticles(ParticleSystem system, Vector3 position, Color color, int count, bool water)
        {
            if (system == null) return;
            for (int i = 0; i < count; i++)
            {
                var emit = new ParticleSystem.EmitParams
                {
                    position = position + Random.insideUnitSphere * .035f,
                    velocity = new Vector3(Random.Range(-.22f, .22f), water ? Random.Range(.45f, 1.1f) : Random.Range(.12f, .3f), Random.Range(-.22f, .22f)),
                    startColor = color
                };
                system.Emit(emit, 1);
            }
        }

        private void Update()
        {
            if (_prints == null || _world == null) return;
            if (_properties == null) _properties = new MaterialPropertyBlock();
            TickPool(_prints); TickPool(_ripples);
        }

        private void TickPool(Mark[] pool)
        {
            if (pool == null) return;
            foreach (var mark in pool)
            {
                if (mark == null || mark.gameObject == null || mark.renderer == null) continue;
                if (!mark.gameObject.activeSelf) continue;
                mark.elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(mark.elapsed / mark.lifetime);
                if (t >= 1f) { mark.gameObject.SetActive(false); continue; }
                Color color = mark.color; color.a *= 1f - t;
                _properties.SetColor(BaseColor, color); mark.renderer.SetPropertyBlock(_properties);
                mark.gameObject.transform.localScale = Vector3.one * Mathf.Lerp(mark.startSize, mark.endSize, t);
            }
        }

        public void EmitSwimmingWake(Vector3 position, bool moving)
        {
            if (_world == null || _ripples == null || _ripples.Length == 0 || _splash == null) return;
            bool night = DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight;
            var color = night ? new Color(.12f,.88f,1f,.65f) : new Color(.8f,.97f,1f,.5f);
            ShowMark(_ripples[_nextRipple++ % _ripples.Length], position + Vector3.up * .035f, Vector3.up, 0, color, 1.1f, .5f, moving ? 2f : 1.2f);
            if (moving) EmitParticles(_splash, position + Vector3.up * .05f, color, 4, true);
        }

        private static Mesh MakeMarkMesh(bool ring)
        {
            const int count = 24;
            var mesh = new Mesh { name = ring ? "FootstepRippleRing" : "FootstepSole" };
            var vertices = new Vector3[ring ? count * 2 : count + 1];
            var triangles = new int[ring ? count * 6 : count * 3];
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * Mathf.PI * i / count;
                if (ring)
                {
                    vertices[i * 2] = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * .5f;
                    vertices[i * 2 + 1] = vertices[i * 2] * .84f;
                    int next = (i + 1) % count;
                    int j = i * 6;
                    triangles[j] = i * 2; triangles[j + 1] = next * 2; triangles[j + 2] = i * 2 + 1;
                    triangles[j + 3] = next * 2; triangles[j + 4] = next * 2 + 1; triangles[j + 5] = i * 2 + 1;
                }
                else
                {
                    vertices[i + 1] = new Vector3(Mathf.Cos(angle) * .07f, 0, Mathf.Sin(angle) * .15f);
                    triangles[i * 3] = 0; triangles[i * 3 + 1] = (i + 1) % count + 1; triangles[i * 3 + 2] = i + 1;
                }
            }
            mesh.vertices = vertices; mesh.triangles = triangles; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            if (_world != null) Destroy(_world);
            if (_markMaterial != null) Destroy(_markMaterial);
            if (_particleMaterial != null) Destroy(_particleMaterial);
            if (_softDot != null) Destroy(_softDot);
            if (_footMesh != null) Destroy(_footMesh);
            if (_ringMesh != null) Destroy(_ringMesh);
        }
    }
}
