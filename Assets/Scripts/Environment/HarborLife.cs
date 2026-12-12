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
        private IssumModernLaunch modernLaunch;

        private void Awake()
        {
            int count = boats == null ? 0 : boats.Length;
            positions = new Vector3[count];
            rotations = new Quaternion[count];
            for (int i = 0; i < count; i++)
            {
                var boat = boats[i];
                if (boat == null) continue;
                positions[i] = boat.localPosition;
                rotations[i] = boat.localRotation;
            }
            if (count >= 2 && gameObject.scene.name == "IslandLifeFinal" && gameObject.name == "Issum Harbor District" &&
                FindAnyObjectByType<ModernHarborRecord>() == null)
                modernLaunch = IssumModernLaunch.Create(transform, boats[0], boats[1]);
        }

        private void OnDestroy()
        {
            modernLaunch?.Release();
        }

        private void Update()
        {
            float t = Time.time;
            bool night = atmosphere != null && (atmosphere.Hour < 6.4f || atmosphere.Hour >= 18.1f);
            if (lamps != null)
            {
                foreach (var lamp in lamps)
                    if (lamp != null && lamp.enabled != night) lamp.enabled = night;
            }

            modernLaunch?.Rock(t);
            if (boats == null) return;
            int count = Mathf.Min(boats.Length, positions.Length);
            float shippingOffset = count > 2 ? ShippingOffset(t) : 0f;
            for (int i = 0; i < count; i++)
            {
                var boat = boats[i];
                if (boat == null) continue;

                bool cargo = i == 2;
                // The small moored boats answer different wave periods; the heavy ship
                // moves more slowly and settles as it pulls into the sheltered berth.
                float phase = t * (cargo ? .82f : 1.13f + i * .21f) + i * 1.93f;
                float swell = .72f * Mathf.Sin(phase) + .28f * Mathf.Sin(phase * .53f + 1.4f);
                float roll = .8f * Mathf.Sin(phase * .79f + .7f) + .2f * Mathf.Sin(phase * .37f);
                float settle = cargo ? Mathf.Lerp(.44f, 1f, shippingOffset) : 1f;
                float heave = (cargo ? .039f : i == 0 ? .062f : .046f) * swell * settle;
                float pitch = Mathf.Cos(phase * .87f) * (cargo ? 1.1f : 1.7f) * settle;
                float bank = roll * (cargo ? 1.6f : i == 0 ? 3f : 2.55f) * settle;

                Vector3 travel = cargo ? shippingLane * shippingOffset : Vector3.zero;
                boat.localPosition = positions[i] + travel + Vector3.up * heave;
                boat.localRotation = rotations[i] * Quaternion.Euler(pitch, 0f, bank);
            }
        }

        private float ShippingOffset(float time)
        {
            if (lateArrival != null)
                return 1f - Mathf.SmoothStep(0f, 1f, lateArrival.ShipArrival);

            float phase = Mathf.Repeat(time / 48f + .27f, 1f);
            float outgoing = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(phase * 4f - 1f));
            float returning = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(4f - phase * 4f));
            return outgoing * returning;
        }
    }
}
