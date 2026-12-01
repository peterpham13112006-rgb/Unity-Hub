using UnityEngine;

namespace IslandSurvival.Environment
{
    public enum CreatureType
    {
        TropicalFish,
        BeachCrab,
        CoastalSeagull,
        JungleButterfly
    }

    public class CreatureAI : MonoBehaviour
    {
        public CreatureType creatureType = CreatureType.TropicalFish;

        [Header("Movement Behavior")]
        public float moveSpeed = 1.6f;
        public float patrolRadius = 6.0f;
        public float changeDirectionInterval = 4.0f;

        private Vector3 _origin;
        private Vector3 _targetPoint;
        private float _timer;
        private float _crabPauseTimer;

        private void Start()
        {
            _origin = transform.position;
            PickNewTarget();
        }

        private void Update()
        {
            switch (creatureType)
            {
                case CreatureType.TropicalFish:
                    UpdateFish();
                    break;
                case CreatureType.BeachCrab:
                    UpdateCrab();
                    break;
                case CreatureType.CoastalSeagull:
                    UpdateSeagull();
                    break;
                case CreatureType.JungleButterfly:
                    UpdateButterfly();
                    break;
            }
        }

        private void UpdateFish()
        {
            // Swim smoothly towards target under water with gentle fin wiggle
            _timer += Time.deltaTime;
            if (_timer >= changeDirectionInterval || Vector3.Distance(transform.position, _targetPoint) < 0.5f)
            {
                _timer = 0f;
                PickNewTarget();
            }

            Vector3 dir = (_targetPoint - transform.position).normalized;
            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                // Fish tail wiggle
                float wiggle = Mathf.Sin(Time.time * 8f) * 8f;
                targetRot *= Quaternion.Euler(0f, wiggle, 0f);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 4f * Time.deltaTime);
            }

            transform.position += transform.forward * moveSpeed * Time.deltaTime;
            // Keep fish submerged below sea level (Y between 11.5m and 13.8m)
            if (transform.position.y > 13.8f)
            {
                transform.position = new Vector3(transform.position.x, 13.5f, transform.position.z);
            }
        }

        private void UpdateCrab()
        {
            // Scuttles sideways, stops periodically to eat sand
            if (_crabPauseTimer > 0f)
            {
                _crabPauseTimer -= Time.deltaTime;
                return;
            }

            _timer += Time.deltaTime;
            if (_timer >= 3.0f || Vector3.Distance(transform.position, _targetPoint) < 0.4f)
            {
                _timer = 0f;
                _crabPauseTimer = Random.Range(1.5f, 3.5f); // Pause to forage
                PickNewTarget();
                return;
            }

            Vector3 dir = (_targetPoint - transform.position).normalized;
            if (dir.sqrMagnitude > 0.001f)
            {
                // Crab faces sideways to travel direction!
                Quaternion targetRot = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 6f * Time.deltaTime);
            }

            transform.position += dir * moveSpeed * Time.deltaTime;
        }

        private void UpdateSeagull()
        {
            // Circles gracefully overhead in sky
            float angle = Time.time * 0.4f;
            float radius = patrolRadius * 1.5f;
            Vector3 pos = _origin + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle * 1.5f) * 1.8f, Mathf.Sin(angle) * radius);
            Vector3 dir = (pos - transform.position).normalized;

            if (dir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 3f * Time.deltaTime);
            }
            transform.position = pos;
        }

        private void UpdateButterfly()
        {
            // Fluttery 3D chaotic sine motion
            float t = Time.time * 2.5f;
            Vector3 offset = new Vector3(
                Mathf.Sin(t * 1.1f) * patrolRadius * 0.5f,
                Mathf.Sin(t * 2.8f) * 0.45f + 0.8f,
                Mathf.Cos(t * 0.85f) * patrolRadius * 0.5f
            );
            Vector3 target = _origin + offset;
            Vector3 dir = (target - transform.position).normalized;

            if (dir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 5f * Time.deltaTime);
            }
            transform.position = Vector3.Lerp(transform.position, target, 2.5f * Time.deltaTime);
        }

        private void PickNewTarget()
        {
            Vector2 circle = Random.insideUnitCircle * patrolRadius;
            _targetPoint = _origin + new Vector3(circle.x, 0f, circle.y);

            if (creatureType == CreatureType.TropicalFish)
            {
                _targetPoint.y = Random.Range(12.0f, 13.7f);
            }
        }
    }
}
