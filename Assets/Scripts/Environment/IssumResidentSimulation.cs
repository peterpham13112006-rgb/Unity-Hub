using UnityEngine;

namespace FloatingIslandDefense.Residents
{
    [DisallowMultipleComponent]
    public sealed class IssumResidentSimulation : MonoBehaviour
    {
        public IssumResident[] residents;
        public Transform player;
        public MeshCollider[] ground;
        [Min(.01f)] public float minutesPerSecond = 2f;
        public float startingMinute = 425f;
        public float nearRadius = 6f;
        public float currentMinute;
        public int millGoods;

        private void Awake()
        {
            currentMinute = startingMinute;
        }

        private void Update()
        {
            currentMinute += Time.deltaTime * minutesPerSecond;
            foreach (var resident in residents)
            {
                if (resident == null || !resident.isActiveAndEnabled) continue;
                bool near = player != null && (resident.transform.position - player.position).sqrMagnitude <= nearRadius * nearRadius;
                resident.ObserveMotion(this, near);
                resident.Tick(this, Time.time, currentMinute, near);
            }
        }

        public bool HasGround(Vector3 point, float height)
        {
            var ray = new Ray(point + Vector3.up * (height * .40f), Vector3.down);
            foreach (var collider in ground)
                if (collider != null && collider.bounds.SqrDistance(point) <= height * height &&
                    collider.Raycast(ray, out RaycastHit hit, height * .70f) && hit.normal.y > .45f)
                    return true;
            return false;
        }

        public bool Deliver(IssumResident carrier)
        {
            if (millGoods == 0) return false;
            foreach (var resident in residents)
            {
                if (resident.job != ResidentJob.Merchant || resident.stock >= 8) continue;
                millGoods--;
                resident.stock++;
                carrier.delivered++;
                return true;
            }
            return false;
        }
    }
}

