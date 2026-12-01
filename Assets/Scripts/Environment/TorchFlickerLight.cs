using UnityEngine;

namespace IslandSurvival.Environment
{
    public class TorchFlickerLight : MonoBehaviour
    {
        public Light targetLight;
        public float baseIntensity = 2.4f;
        public float flickerRange = 0.45f;
        public float flickerSpeed = 10.0f;

        private float _seed;

        private void Awake()
        {
            if (targetLight == null) targetLight = GetComponent<Light>();
            _seed = Random.Range(0f, 100f);
        }

        private void Update()
        {
            if (targetLight != null)
            {
                float noise = Mathf.PerlinNoise(_seed, Time.time * flickerSpeed);
                targetLight.intensity = baseIntensity + (noise - 0.5f) * (flickerRange * 2f);
            }
        }
    }
}
