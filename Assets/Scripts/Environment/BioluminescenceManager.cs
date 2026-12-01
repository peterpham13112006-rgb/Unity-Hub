using System.Collections.Generic;
using UnityEngine;

namespace IslandSurvival.Environment
{
    public class BioluminescenceManager : MonoBehaviour
    {
        public static BioluminescenceManager Instance { get; private set; }

        [Header("Materials to Glow at Night")]
        public Material waterMaterial;
        public List<Material> bioluminescentMaterials = new List<Material>();

        [Header("Particle Systems")]
        public ParticleSystem firefliesParticles;
        public ParticleSystem shorelineSparkleParticles;

        [Header("Audio")]
        public AudioSource dayAmbienceSource;
        public AudioSource nightAmbienceSource;

        private float _currentGlow = 0f;
        private readonly Dictionary<Material, Color> _baseEmission = new Dictionary<Material, Color>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            FindWaterMaterial();
            SetupAmbienceAudio();
        }

        private void FindWaterMaterial()
        {
            if (waterMaterial == null)
            {
                var ocean = GameObject.Find("Tropical_Ocean_Water");
                if (ocean != null)
                {
                    var rend = ocean.GetComponent<Renderer>();
                    if (rend != null) waterMaterial = rend.sharedMaterial;
                }
            }
        }

        private void SetupAmbienceAudio()
        {
            if (dayAmbienceSource == null)
            {
                var dayObj = new GameObject("DayAmbienceAudio");
                dayObj.transform.SetParent(transform);
                dayAmbienceSource = dayObj.AddComponent<AudioSource>();
                dayAmbienceSource.loop = true;
                dayAmbienceSource.playOnAwake = false;
                dayAmbienceSource.clip = Resources.Load<AudioClip>("Audio/sfx_jungle_wind_birds_loop");
                if (dayAmbienceSource.clip != null) dayAmbienceSource.Play();
            }

            if (nightAmbienceSource == null)
            {
                var nightObj = new GameObject("NightAmbienceAudio");
                nightObj.transform.SetParent(transform);
                nightAmbienceSource = nightObj.AddComponent<AudioSource>();
                nightAmbienceSource.loop = true;
                nightAmbienceSource.playOnAwake = false;
                nightAmbienceSource.clip = Resources.Load<AudioClip>("Audio/sfx_ocean_waves_loop");
                if (nightAmbienceSource.clip != null) nightAmbienceSource.Play();
            }
        }

        public void SetNightGlowFactor(float factor)
        {
            _currentGlow = Mathf.Clamp01(factor);

            // 1. Water shader bioluminescence
            if (waterMaterial != null)
            {
                waterMaterial.SetFloat("_NightBioluminescence", _currentGlow);
            }

            // 2. Bioluminescent emission on corals and mushrooms
            foreach (var mat in bioluminescentMaterials)
            {
                if (mat != null)
                {
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        if (!_baseEmission.TryGetValue(mat, out var baseEmiss))
                        {
                            baseEmiss = mat.GetColor("_EmissionColor");
                            if (baseEmiss.maxColorComponent < .01f) baseEmiss = mat.color * 1.5f;
                            _baseEmission.Add(mat, baseEmiss);
                        }
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", baseEmiss * _currentGlow);
                    }
                }
            }

            // 3. Fireflies and plankton particle systems
            if (firefliesParticles != null)
            {
                var em = firefliesParticles.emission;
                em.rateOverTime = 45f * _currentGlow;
                if (_currentGlow > 0.05f && !firefliesParticles.isPlaying) firefliesParticles.Play();
                else if (_currentGlow <= 0.01f && firefliesParticles.isPlaying) firefliesParticles.Stop();
            }

            if (shorelineSparkleParticles != null)
            {
                var em = shorelineSparkleParticles.emission;
                em.rateOverTime = 60f * _currentGlow;
                if (_currentGlow > 0.05f && !shorelineSparkleParticles.isPlaying) shorelineSparkleParticles.Play();
                else if (_currentGlow <= 0.01f && shorelineSparkleParticles.isPlaying) shorelineSparkleParticles.Stop();
            }

            // 4. Crossfade Day & Night ambience
            if (dayAmbienceSource != null)
            {
                dayAmbienceSource.volume = Mathf.Lerp(0.55f, 0.05f, _currentGlow);
            }
            if (nightAmbienceSource != null)
            {
                nightAmbienceSource.volume = Mathf.Lerp(0.20f, 0.65f, _currentGlow);
            }
        }
    }
}
