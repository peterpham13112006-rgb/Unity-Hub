using UnityEngine;

namespace IslandSurvival.Environment
{
    public class WaterRippleFade : MonoBehaviour
    {
        public float lifetime = 0.9f;
        public float startScale = 0.2f;
        public float endScale = 1.1f;

        private float _elapsed = 0f;
        private Material _material;
        private Color _initColor;

        private void Start()
        {
            var r = GetComponent<Renderer>();
            if (r != null)
            {
                _material = r.material;
                _initColor = _material.color;
            }
            transform.localScale = Vector3.one * startScale;
            Destroy(gameObject, lifetime);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / lifetime);
            float scale = Mathf.Lerp(startScale, endScale, t);
            transform.localScale = new Vector3(scale, 0.01f, scale);

            if (_material != null)
            {
                Color c = _initColor;
                c.a = _initColor.a * (1.0f - t);
                _material.color = c;
            }
        }
    }
}
