using UnityEngine;
using UnityEngine.Rendering;

namespace IslandSurvival.Environment
{
    public class DayNightCycle : MonoBehaviour
    {
        public static DayNightCycle Instance { get; private set; }

        [Header("Time Settings")]
        [Tooltip("Full 24-hour cycle duration in real seconds (e.g. 480s = 8 minutes)")]
        public float dayDurationInSeconds = 480.0f;
        [Range(0f, 24f)] public float timeOfDay = 10.5f; // Starts at 10:30 AM
        public float timeScale = 1.0f;

        [Header("Sun & Moon Directional Light")]
        public Light directionalSun;

        [Header("Day & Night Colors")]
        public Color daySunColor = new Color(1.0f, 0.96f, 0.88f);
        public Color sunsetSunColor = new Color(0.98f, 0.54f, 0.26f);
        public Color nightMoonColor = new Color(0.25f, 0.38f, 0.58f);

        public Color dayAmbientSky = new Color(0.75f, 0.88f, 0.98f);
        public Color dayAmbientEquator = new Color(0.65f, 0.78f, 0.70f);
        public Color dayAmbientGround = new Color(0.40f, 0.45f, 0.35f);

        public Color nightAmbientSky = new Color(0.08f, 0.14f, 0.25f);
        public Color nightAmbientEquator = new Color(0.06f, 0.10f, 0.18f);
        public Color nightAmbientGround = new Color(0.04f, 0.06f, 0.10f);

        public Color dayFogColor = new Color(0.72f, 0.88f, 0.98f);
        public Color nightFogColor = new Color(0.06f, 0.11f, 0.20f);

        public bool IsNight => timeOfDay < 5.5f || timeOfDay > 18.5f;
        public float NightFactor { get; private set; } = 0f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (directionalSun == null)
            {
                var sunObj = GameObject.Find("Directional_Sun");
                if (sunObj != null) directionalSun = sunObj.GetComponent<Light>();
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
        }

        private void Update()
        {
            // Advance time
            timeOfDay += (Time.deltaTime * timeScale / dayDurationInSeconds) * 24.0f;
            if (timeOfDay >= 24.0f) timeOfDay -= 24.0f;

            // Shortcut key [L] to quickly toggle Noon (12:00) and Midnight (00:00)
            if (Input.GetKeyDown(KeyCode.L))
            {
                timeOfDay = IsNight ? 12.0f : 0.0f;
                Debug.Log($"[DayNight] Toggled time of day to {timeOfDay:F1}h (IsNight={IsNight})");
            }

            CalculateNightFactor();
            UpdateLightingAndAtmosphere();

            if (BioluminescenceManager.Instance != null)
            {
                BioluminescenceManager.Instance.SetNightGlowFactor(NightFactor);
            }
        }

        private void CalculateNightFactor()
        {
            // Dawn: 5:00 - 7:00 (fade from 1 to 0)
            if (timeOfDay >= 5.0f && timeOfDay <= 7.0f)
            {
                NightFactor = 1.0f - Mathf.SmoothStep(0f, 1f, (timeOfDay - 5.0f) / 2.0f);
            }
            // Daytime: 7:00 - 17.5:00 (0)
            else if (timeOfDay > 7.0f && timeOfDay < 17.5f)
            {
                NightFactor = 0f;
            }
            // Dusk: 17.5:00 - 19.5:00 (fade from 0 to 1)
            else if (timeOfDay >= 17.5f && timeOfDay <= 19.5f)
            {
                NightFactor = Mathf.SmoothStep(0f, 1f, (timeOfDay - 17.5f) / 2.0f);
            }
            // Night: 19.5:00 - 5:00 (1)
            else
            {
                NightFactor = 1.0f;
            }
        }

        private void UpdateLightingAndAtmosphere()
        {
            float norm = timeOfDay / 24.0f;
            float sunAngle = (norm * 360.0f) - 90.0f;

            if (directionalSun != null)
            {
                if (NightFactor > 0.5f)
                {
                    // Moon shines down at night with soft blue moonlight
                    directionalSun.transform.rotation = Quaternion.Euler(52.0f, -40.0f, 0f);
                    directionalSun.color = nightMoonColor;
                    directionalSun.intensity = 0.32f;
                    directionalSun.shadows = LightShadows.Soft;
                }
                else
                {
                    directionalSun.transform.rotation = Quaternion.Euler(sunAngle, 50.0f, 0f);

                    // Blend sun color: Day -> Sunset -> Night
                    Color targetLightCol = daySunColor;
                    float targetIntensity = 1.25f;

                    if (timeOfDay >= 16.5f && timeOfDay <= 18.5f) // Sunset
                    {
                        float t = (timeOfDay - 16.5f) / 2.0f;
                        targetLightCol = Color.Lerp(daySunColor, sunsetSunColor, t);
                        targetIntensity = Mathf.Lerp(1.25f, 0.95f, t);
                    }
                    else if (NightFactor > 0.01f) // Night / Moon
                    {
                        targetLightCol = Color.Lerp(daySunColor, nightMoonColor, NightFactor);
                        targetIntensity = Mathf.Lerp(1.25f, 0.35f, NightFactor);
                    }

                    directionalSun.color = targetLightCol;
                    directionalSun.intensity = targetIntensity;
                    directionalSun.shadows = LightShadows.Soft;
                }
            }

            // Ambient sky, equator, ground
            RenderSettings.ambientSkyColor = Color.Lerp(dayAmbientSky, nightAmbientSky, NightFactor);
            RenderSettings.ambientEquatorColor = Color.Lerp(dayAmbientEquator, nightAmbientEquator, NightFactor);
            RenderSettings.ambientGroundColor = Color.Lerp(dayAmbientGround, nightAmbientGround, NightFactor);

            // Fog color and density
            RenderSettings.fogColor = Color.Lerp(dayFogColor, nightFogColor, NightFactor);
            RenderSettings.fogDensity = Mathf.Lerp(0.0020f, 0.0040f, NightFactor);
        }

        public void SetTimeDirectly(float hour)
        {
            timeOfDay = Mathf.Repeat(hour, 24.0f);
            CalculateNightFactor();
            UpdateLightingAndAtmosphere();
            if (BioluminescenceManager.Instance != null)
            {
                BioluminescenceManager.Instance.SetNightGlowFactor(NightFactor);
            }
        }
    }
}
