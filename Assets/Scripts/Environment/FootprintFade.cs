using UnityEngine;

namespace IslandSurvival.Environment
{
    public class FootprintFade : MonoBehaviour
    {
        public float lifetime = 3.5f;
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
            Destroy(gameObject, lifetime);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            if (_material != null)
            {
                float alpha = Mathf.Clamp01(1.0f - (_elapsed / lifetime));
                Color c = _initColor;
                c.a = _initColor.a * alpha;
                _material.color = c;
            }
        }
    }
}
