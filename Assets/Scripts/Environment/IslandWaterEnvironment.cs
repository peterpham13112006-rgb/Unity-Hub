using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace IslandSurvival.Environment
{
    [DisallowMultipleComponent]
    public sealed class IslandWaterEnvironment : MonoBehaviour
    {
        public static IslandWaterEnvironment Instance { get; private set; }
        public float seaLevel = 14f;
        private sealed class Surface
        {
            public Renderer renderer;
            public Material material;
            public Bounds bounds;
            public float height;
            public bool ocean;
        }
        private readonly List<Surface> _surfaces = new List<Surface>();
        private Terrain _terrain;
        private Texture2D _heightMap;
        private VolumeProfile _bloomProfile;

        public static IslandWaterEnvironment EnsureForCurrentScene()
        {
            if (Instance != null) return Instance;
            var existing = FindAnyObjectByType<IslandWaterEnvironment>();
            if (existing != null) return existing;
            return new GameObject("Island_Water_Environment").AddComponent<IslandWaterEnvironment>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _terrain = Terrain.activeTerrain;
            if (_terrain == null) _terrain = FindAnyObjectByType<Terrain>();
            RegisterSurface("Tropical_Ocean_Water", true);
            RegisterSurface("Freshwater_Lake_Water", false);
            BuildHeightMap();
            var camera = UnityEngine.Camera.main;
            if (camera != null)
            {
                var data = camera.GetComponent<UniversalAdditionalCameraData>();
                if (data != null) { data.requiresDepthTexture = true; data.renderPostProcessing = true; }
            }
            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true; volume.priority = 25;
            _bloomProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = _bloomProfile.Add<Bloom>();
            bloom.active = true; bloom.intensity.Override(.45f); bloom.threshold.Override(1f); bloom.scatter.Override(.55f);
            volume.sharedProfile = _bloomProfile;
        }

        private void RegisterSurface(string name, bool ocean)
        {
            var water = GameObject.Find(name);
            if (water == null) return;
            water.layer = 4;
            // A water plane is a visual surface, never a floor for CharacterController.
            foreach (var collider in water.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            var renderer = water.GetComponent<Renderer>();
            if (renderer == null || renderer.sharedMaterial == null) return;
            var material = new Material(renderer.sharedMaterial) { name = "Runtime_" + renderer.sharedMaterial.name };
            renderer.sharedMaterial = material;
            material.SetFloat("_FoamDistance", .48f);
            material.SetFloat("_DepthDistance", 5f);
            material.SetFloat("_WaveHeight", .025f);
            material.SetColor("_ShallowColor", ocean ? new Color(.19f,.74f,.68f,.30f) : new Color(.25f,.78f,.65f,.28f));
            material.SetColor("_DeepColor", new Color(.025f,.25f,.39f,.78f));
            var surface = new Surface { renderer = renderer, material = material, bounds = renderer.bounds, height = water.transform.position.y, ocean = ocean };
            _surfaces.Add(surface);
            if (ocean) seaLevel = surface.height;
        }

        private void BuildHeightMap()
        {
            if (_terrain == null || _terrain.terrainData == null) return;
            var terrainData = _terrain.terrainData;
            int sourceSize = terrainData.heightmapResolution;
            var heights = terrainData.GetHeights(0,0,sourceSize,sourceSize);
            const int size = 512;
            bool floatingPoint = SystemInfo.SupportsTextureFormat(TextureFormat.RFloat);
            _heightMap = new Texture2D(size,size,floatingPoint ? TextureFormat.RFloat : TextureFormat.RGBA32,false,true)
                { name = "IslandWaterBedDepth", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var values = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    values[y * size + x] = heights[Mathf.RoundToInt(y * (sourceSize - 1f) / (size - 1f)),Mathf.RoundToInt(x * (sourceSize - 1f) / (size - 1f))];
            if (floatingPoint) _heightMap.SetPixelData(values,0);
            else
            {
                var colors = new Color[values.Length];
                for (int i = 0; i < colors.Length; i++) colors[i] = new Color(values[i],0,0,1);
                _heightMap.SetPixels(colors);
            }
            _heightMap.Apply(false,true);
            var origin = _terrain.transform.position;
            foreach (var surface in _surfaces)
            {
                surface.material.SetTexture("_TerrainHeightMap",_heightMap);
                surface.material.SetVector("_TerrainOriginSize",new Vector4(origin.x,origin.z,terrainData.size.x,terrainData.size.z));
                surface.material.SetVector("_TerrainHeightRange",new Vector4(origin.y,terrainData.size.y,0,0));
                surface.material.SetFloat("_HasTerrainHeightMap",1f);
            }
        }

        public float GroundHeight(Vector3 point)
        {
            if (_terrain == null || _terrain.terrainData == null) return seaLevel - 35f;
            var local = point - _terrain.transform.position;
            var size = _terrain.terrainData.size;
            if (local.x < 0 || local.z < 0 || local.x > size.x || local.z > size.z) return seaLevel - 35f;
            return _terrain.SampleHeight(point) + _terrain.transform.position.y;
        }

        public bool SampleWater(Vector3 point, out float level, out float depth)
        {
            float bed = GroundHeight(point);
            level = seaLevel;
            foreach (var surface in _surfaces)
            {
                if (surface.renderer == null || surface.ocean) continue;
                if (point.x >= surface.bounds.min.x && point.x <= surface.bounds.max.x && point.z >= surface.bounds.min.z && point.z <= surface.bounds.max.z && bed < surface.height)
                    level = Mathf.Max(level,surface.height);
            }
            depth = level - bed;
            return depth > .015f;
        }

        private void Update()
        {
            float night = DayNightCycle.Instance != null ? DayNightCycle.Instance.NightFactor : 0f;
            foreach (var surface in _surfaces)
                if (surface.material != null) surface.material.SetFloat("_NightBioluminescence",night);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var surface in _surfaces) if (surface.material != null) Destroy(surface.material);
            if (_heightMap != null) Destroy(_heightMap);
            if (_bloomProfile != null) Destroy(_bloomProfile);
        }
    }
}
