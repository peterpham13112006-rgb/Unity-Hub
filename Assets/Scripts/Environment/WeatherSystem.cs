using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace IslandSurvival.Environment
{
    public enum WeatherType
    {
        Sunny,
        Cloudy,
        Rain,
        Fog,
        Thunderstorm
    }

    public class WeatherSystem : MonoBehaviour
    {
        public static WeatherSystem Instance { get; private set; }

        [Header("Current Weather")]
        [SerializeField] private WeatherType _currentWeather = WeatherType.Sunny;
        public float weatherDuration = 360f; // 6 minutes per weather cycle

        [Header("Lighting & Visuals")]
        public Light mainSun;
        public ParticleSystem rainParticles;

        [Header("Audio")]
        public AudioSource weatherAudioSource;
        public AudioClip sfxRainLoop;
        public AudioClip sfxThunder;

        private float _weatherTimer;
        private Color _originalSunColor;
        private float _originalSunIntensity;

        public WeatherType CurrentWeather => _currentWeather;
        public bool IsRaining => _currentWeather == WeatherType.Rain || _currentWeather == WeatherType.Thunderstorm;

        public event Action<WeatherType> OnWeatherChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (mainSun == null)
            {
                var sunObj = GameObject.Find("Directional_Sun");
                if (sunObj != null) mainSun = sunObj.GetComponent<Light>();
            }

            if (mainSun != null)
            {
                _originalSunColor = mainSun.color;
                _originalSunIntensity = mainSun.intensity;
            }

            CreateRainParticleSystem();
            ApplyWeatherVisuals();
        }

        private void CreateRainParticleSystem()
        {
            if (rainParticles != null) return;

            var rainObj = new GameObject("RainParticleSystem");
            rainObj.transform.SetParent(transform);
            rainParticles = rainObj.AddComponent<ParticleSystem>();

            var main = rainParticles.main;
            main.loop = true;
            main.startSpeed = 24f;
            main.startSize = 0.08f;
            main.startLifetime = 1.2f;
            main.maxParticles = 2000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.85f, 0.92f, 1f, 0.45f);

            var emission = rainParticles.emission;
            emission.rateOverTime = 800f;

            var shape = rainParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(32f, 1f, 32f);

            var rend = rainParticles.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.035f;
            rend.lengthScale = 2.0f;
            rend.material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            rend.material.color = new Color(0.8f, 0.9f, 1f, 0.45f);

            rainParticles.Stop();
        }

        private void Update()
        {
            _weatherTimer += Time.deltaTime;
            if (_weatherTimer >= weatherDuration)
            {
                _weatherTimer = 0f;
                // Transition to next randomized weather
                int next = UnityEngine.Random.Range(0, 5);
                SetWeather((WeatherType)next);
            }

            // Shortcut keys for testing weather effects
            if (Input.GetKeyDown(KeyCode.Alpha7)) SetWeather(WeatherType.Fog);
            if (Input.GetKeyDown(KeyCode.Alpha8)) SetWeather(WeatherType.Sunny);
            if (Input.GetKeyDown(KeyCode.Alpha9)) SetWeather(WeatherType.Rain);
            if (Input.GetKeyDown(KeyCode.Alpha0)) SetWeather(WeatherType.Thunderstorm);

            // Follow camera with rain particles
            if (rainParticles != null && IsRaining && UnityEngine.Camera.main != null)
            {
                rainParticles.transform.position = UnityEngine.Camera.main.transform.position + Vector3.up * 14f;
            }
        }

        public void SetWeather(WeatherType newWeather)
        {
            _currentWeather = newWeather;
            ApplyWeatherVisuals();
            OnWeatherChanged?.Invoke(_currentWeather);
            Debug.Log($"[WeatherSystem] Weather changed to: {_currentWeather}");
        }

        private void ApplyWeatherVisuals()
        {
            RenderSettings.fog = true;

            switch (_currentWeather)
            {
                case WeatherType.Sunny:
                    RenderSettings.fogColor = new Color(0.72f, 0.88f, 0.98f);
                    RenderSettings.fogDensity = 0.0018f;
                    if (mainSun != null) { mainSun.color = _originalSunColor; mainSun.intensity = _originalSunIntensity; }
                    if (rainParticles != null) rainParticles.Stop();
                    if (weatherAudioSource != null) weatherAudioSource.Stop();
                    break;

                case WeatherType.Cloudy:
                    RenderSettings.fogColor = new Color(0.68f, 0.74f, 0.80f);
                    RenderSettings.fogDensity = 0.0035f;
                    if (mainSun != null) { mainSun.color = new Color(0.92f, 0.92f, 0.94f); mainSun.intensity = 1.0f; }
                    if (rainParticles != null) rainParticles.Stop();
                    if (weatherAudioSource != null) weatherAudioSource.Stop();
                    break;

                case WeatherType.Rain:
                    RenderSettings.fogColor = new Color(0.55f, 0.62f, 0.70f);
                    RenderSettings.fogDensity = 0.008f;
                    if (mainSun != null) { mainSun.color = new Color(0.75f, 0.80f, 0.85f); mainSun.intensity = 0.75f; }
                    if (rainParticles != null) rainParticles.Play();
                    if (weatherAudioSource != null && sfxRainLoop != null)
                    {
                        weatherAudioSource.clip = sfxRainLoop;
                        weatherAudioSource.loop = true;
                        weatherAudioSource.volume = 0.55f;
                        weatherAudioSource.Play();
                    }
                    break;

                case WeatherType.Fog:
                    RenderSettings.fogColor = new Color(0.78f, 0.82f, 0.86f);
                    RenderSettings.fogDensity = 0.022f; // Dense atmospheric mist
                    if (mainSun != null) { mainSun.color = new Color(0.85f, 0.88f, 0.90f); mainSun.intensity = 0.8f; }
                    if (rainParticles != null) rainParticles.Stop();
                    if (weatherAudioSource != null) weatherAudioSource.Stop();
                    break;

                case WeatherType.Thunderstorm:
                    RenderSettings.fogColor = new Color(0.38f, 0.42f, 0.48f);
                    RenderSettings.fogDensity = 0.012f;
                    if (mainSun != null) { mainSun.color = new Color(0.55f, 0.60f, 0.68f); mainSun.intensity = 0.45f; }
                    if (rainParticles != null) rainParticles.Play();
                    if (weatherAudioSource != null && sfxRainLoop != null)
                    {
                        weatherAudioSource.clip = sfxRainLoop;
                        weatherAudioSource.loop = true;
                        weatherAudioSource.volume = 0.75f;
                        weatherAudioSource.Play();
                    }
                    StopAllCoroutines();
                    StartCoroutine(ThunderstormRoutine());
                    break;
            }
        }

        private IEnumerator ThunderstormRoutine()
        {
            while (_currentWeather == WeatherType.Thunderstorm)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(6f, 15f));
                if (_currentWeather != WeatherType.Thunderstorm) break;

                // Lightning flash (rapid intensity burst)
                if (mainSun != null)
                {
                    float original = mainSun.intensity;
                    mainSun.intensity = 3.2f;
                    yield return new WaitForSeconds(0.08f);
                    mainSun.intensity = 0.3f;
                    yield return new WaitForSeconds(0.05f);
                    mainSun.intensity = 2.8f;
                    yield return new WaitForSeconds(0.12f);
                    mainSun.intensity = original;
                }

                // Thunder rumble
                if (sfxThunder != null && weatherAudioSource != null)
                {
                    weatherAudioSource.PlayOneShot(sfxThunder, 0.9f);
                }
            }
        }
    }
}
