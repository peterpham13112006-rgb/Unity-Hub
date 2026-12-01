using UnityEngine;

namespace FloatingIslandDefense
{
    public sealed class IssumCloudDrift : MonoBehaviour
    {
        public Transform[] clusters;
        private Vector3[] origins;
        public float drift = 1.7f;

        private void Awake()
        {
            origins = new Vector3[clusters.Length];
            for (int i = 0; i < origins.Length; i++) origins[i] = clusters[i].localPosition;
        }

        private void Update()
        {
            float time = Time.time * .095f;
            for (int i = 0; i < origins.Length; i++)
            {
                float phase = time + i * 1.23f;
                clusters[i].localPosition = origins[i] + new Vector3(Mathf.Sin(phase) * drift,
                    Mathf.Sin(phase * .66f) * .27f, Mathf.Cos(phase) * drift * .69f);
            }
        }
    }
}
