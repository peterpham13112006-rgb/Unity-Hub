using UnityEngine;

namespace FloatingIslandDefense
{
    [DisallowMultipleComponent]
    public sealed class IssumDoor : MonoBehaviour
    {
        public Transform first, second;
        public BoxCollider firstBlocker, secondBlocker;
        public float firstAngle, secondAngle;
        public Vector3 outward;
        public Vector3 threshold;
        public bool throughPassage;
        public BoxCollider[] originalBlockers;
        public BoxCollider targetZone;
        public bool IsOpen { get; private set; }
        public bool IsMoving => Mathf.Abs(progress - (IsOpen ? 1f : 0f)) > .001f;
        private float progress;
        private float houseSwing = 1f;

        public bool TryToggle(CharacterController player)
        {
            if (IsMoving) return false;
            if (player != null)
            {
                if (second != null && PlayerInSwing(player)) return false;
                if (second == null && !IsOpen)
                {
                    houseSwing = PlayerInSwing(player) ? -1f : 1f;
                    if (LeafIntersectsPlayer(player, houseSwing, false))
                    {
                        houseSwing = -houseSwing;
                        if (LeafIntersectsPlayer(player, houseSwing, false)) return false;
                    }
                }
                else if (second == null && LeafIntersectsPlayer(player, houseSwing, true)) return false;
            }
            else if (!IsOpen) houseSwing = 1f;
            IsOpen = !IsOpen;
            return true;
        }

        private bool LeafIntersectsPlayer(CharacterController player, float swing, bool closing)
        {
            var hinge = first.parent;
            var center = hinge.InverseTransformPoint(player.transform.TransformPoint(player.center)) - first.localPosition;
            var bounds = firstBlocker;
            float radius = player.radius * .91f;
            if (Mathf.Abs(center.y - bounds.center.y) > player.height * .5f + bounds.size.y * .5f)
                return false;

            const int samples = 12;
            for (int i = closing ? 0 : 1; i < samples; i++)
            {
                float angle = firstAngle * swing * i / samples;
                var local = Quaternion.Euler(0f, -angle, 0f) * center - bounds.center;
                float dx = Mathf.Max(0f, Mathf.Abs(local.x) - bounds.size.x * .5f);
                float dz = Mathf.Max(0f, Mathf.Abs(local.z) - bounds.size.z * .5f);
                if (dx * dx + dz * dz < radius * radius) return true;
            }
            return false;
        }
        private bool PlayerInSwing(CharacterController player)
        {
            float reach = Mathf.Max(firstBlocker.size.x, secondBlocker != null ? secondBlocker.size.x : 0f);
            Vector3 feet = player.bounds.center - Vector3.up * player.bounds.extents.y;
            return Mathf.Abs(feet.y - threshold.y) < player.height &&
                Vector3.ProjectOnPlane(feet - threshold, Vector3.up).sqrMagnitude < reach * reach * .45f;
        }

        private void Update()
        {
            if (IsMoving) Advance(Time.deltaTime);
        }

        public void Advance(float seconds)
        {
            progress = Mathf.MoveTowards(progress, IsOpen ? 1f : 0f, seconds / .52f);
            float angle = Mathf.SmoothStep(0f, 1f, progress);
            first.localRotation = Quaternion.Euler(0f, firstAngle * angle * houseSwing, 0f);
            if (second != null) second.localRotation = Quaternion.Euler(0f, secondAngle * angle, 0f);
        }
    }
}





