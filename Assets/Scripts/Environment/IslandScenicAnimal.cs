using System;
using UnityEngine;

namespace IslandLife
{
    // Thú cảnh quan dùng tuyến nhỏ đo trên mesh thật. Không gây sát thương, không chiếm NavMesh.
    [DisallowMultipleComponent]
    public sealed class IslandScenicAnimal : MonoBehaviour
    {
        public string kind, island;
        public int seed;
        public Transform visual, player;
        public MeshCollider[] ground;
        public Vector3[] route;
        public float speed = .22f, minimumGround = 5.7f, maximumGround = 12.5f;
        public float travelled;
        public int completedLegs, motionSamples, rejectedMoves;
        private int destination = 1;
        private float wait, accumulated, phase;
        private Vector3 rest;
        private Quaternion rotation;
        private System.Random random;

        private void Awake()
        {
            random = new System.Random(seed);
            wait = .15f + (float)random.NextDouble();
            phase = (float)random.NextDouble() * Mathf.PI * 2;
            if (visual != null) { rest = visual.localPosition; rotation = visual.localRotation; }
            if (route != null && route.Length > 1) transform.position = route[0];
        }

        private void Update()
        {
            if (route == null || route.Length < 2 || visual == null || Time.deltaTime <= 0) return;
            accumulated += Time.deltaTime;
            bool near = player == null || (player.position - transform.position).sqrMagnitude < 35 * 35;
            if (!near && accumulated < .12f) return;
            float delta = accumulated;
            accumulated = 0;
            if (wait > 0)
            {
                wait -= delta;
                visual.localPosition = rest;
                visual.localRotation = rotation * Quaternion.Euler(Mathf.Sin(Time.time * 1.9f + phase) * 2, 0, 0);
                return;
            }
            var before = transform.position;
            var target = route[destination];
            float rate = speed;
            if (player != null && (player.position - before).sqrMagnitude < .7f * .7f) rate *= 1.4f;
            var next = Vector3.MoveTowards(before, target, rate * delta);
            if (!Project(next, out var projected))
            {
                rejectedMoves++;
                destination = (destination + 1) % route.Length;
                wait = 1;
                return;
            }
            transform.position = projected;
            var shift = projected - before;
            shift.y = 0;
            float moved = shift.magnitude;
            // Đếm cả bước rất nhỏ khi FPS cao; không dùng ngưỡng 1 mm làm mất chuyển động gần người chơi.
            travelled += moved;
            if (shift.sqrMagnitude > 1e-12f)
            {
                // Chuẩn hóa tường minh để Vector3.normalized không trả vector 0 ở bước dưới 0,00001 m.
                var look = Quaternion.LookRotation(shift / moved);
                if (kind == "Cua") look *= Quaternion.Euler(0, 90, 0);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, Mathf.Clamp01(delta * 8));
                motionSamples++;
            }
            float bounce = kind == "Thỏ" ? Mathf.Max(0, Mathf.Sin(Time.time * 13 + phase)) * .025f : Mathf.Sin(Time.time * 9 + phase) * .002f;
            visual.localPosition = rest + Vector3.up * bounce;
            visual.localRotation = rotation * Quaternion.Euler(kind == "Thỏ" ? Mathf.Sin(Time.time * 13 + phase) * 4 : 0, 0, 0);
            if (Vector2.Distance(new Vector2(projected.x, projected.z), new Vector2(target.x, target.z)) < .035f)
            {
                destination = (destination + 1) % route.Length;
                completedLegs++;
                wait = .7f + (float)random.NextDouble() * 2.2f;
                visual.localPosition = rest;
            }
        }

        public bool Project(Vector3 candidate, out Vector3 result)
        {
            result = candidate;
            float top = float.NegativeInfinity;
            if (ground == null) return false;
            foreach (var floor in ground)
                if (floor != null && floor.enabled && floor.Raycast(new Ray(new Vector3(candidate.x, 40, candidate.z), Vector3.down), out var hit, 55) &&
                    hit.normal.y > .84f && hit.point.y >= minimumGround && hit.point.y <= maximumGround && hit.point.y > top)
                { top = hit.point.y; result = hit.point; }
            return !float.IsNegativeInfinity(top) && Mathf.Abs(result.y - candidate.y) < .20f;
        }
    }
}
