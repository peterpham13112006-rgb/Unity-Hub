using UnityEngine;

namespace IslandLife
{
    public sealed class HarborLife : MonoBehaviour
    {
        public CoastalAtmosphere atmosphere;
        public Light[] lamps;
        public Transform[] boats;
        public Vector3 shippingLane;
        public FirstDay lateArrival;
        private Vector3[] positions;
        private Quaternion[] rotations;

        private void Awake()
        {
            positions = new Vector3[boats.Length];
            rotations = new Quaternion[boats.Length];
            for (int i = 0; i < boats.Length; i++)
            {
                positions[i] = boats[i].localPosition;
                rotations[i] = boats[i].localRotation;
            }
        }

        private void Update()
        {
            float t = Time.time;
            bool night = atmosphere != null && (atmosphere.Hour < 6.4f || atmosphere.Hour >= 18.1f);
            foreach (var lamp in lamps) lamp.enabled = night;
            for (int i = 0; i < boats.Length; i++)
            {
                float phase = Mathf.Repeat(t / 48f + .27f, 1);
                float distance = Mathf.SmoothStep(0f,1f,Mathf.Clamp01(phase * 4f - 1f));
                distance *= Mathf.SmoothStep(0f,1f,Mathf.Clamp01(4f - phase * 4f));
                float offset = lateArrival == null ? distance : 1f - Mathf.SmoothStep(0f, 1f, lateArrival.ShipArrival);
                Vector3 travel = i == 2 ? shippingLane * offset : Vector3.zero;
                boats[i].localPosition = positions[i] + travel + Vector3.up * (Mathf.Sin(t * 1.35f + i) * .046f);
                boats[i].localRotation = rotations[i] * Quaternion.Euler(Mathf.Sin(t+i)*2f,0,Mathf.Cos(t * .78f+i)*3f);
            }
        }
    }
}
