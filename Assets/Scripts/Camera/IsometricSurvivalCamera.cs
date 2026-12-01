using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace IslandSurvival.Camera
{
    public class IsometricSurvivalCamera : MonoBehaviour
    {
        [Header("Target & Framing")]
        public Transform target;
        public Vector3 targetOffset = new Vector3(0f, 1.4f, 0f);

        [Header("Angles (Matching Reference Images 1-5)")]
        [Range(30f, 75f)] public float pitchAngle = 48.0f;
        [Range(-180f, 180f)] public float yawAngle = -42.0f;

        [Header("Distance & Zoom")]
        public float defaultDistance = 26.0f;
        public float minDistance = 14.0f;
        public float maxDistance = 45.0f;
        public float zoomSensitivity = 3.5f;

        [Header("Smooth Damping")]
        public float followSmoothTime = 0.16f;
        public float zoomSmoothTime = 0.10f;

        [Header("Collision & Clearance")]
        public LayerMask obstacleMask = ~0; // Avoid terrain, rocks, buildings
        public float cameraRadius = 0.4f;

        private float _currentDistance;
        private float _targetDistance;
        private Vector3 _currentVelocity;
        private float _zoomVelocity;
        private CanopyVisibility _canopy;

        private void Start()
        {
            _currentDistance = defaultDistance;
            _targetDistance = defaultDistance;
            _canopy = GetComponent<CanopyVisibility>();
            if (_canopy == null) _canopy = gameObject.AddComponent<CanopyVisibility>();
            var data = GetComponent<UniversalAdditionalCameraData>();
            if (data != null) data.requiresDepthTexture = true;

            if (target == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p != null) target = p.transform;
            }

            SnapToTarget();
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p != null) target = p.transform;
                else return;
            }

            HandleZoom();
            FollowTarget();
        }

        private void HandleZoom()
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.0001f)
            {
                _targetDistance = Mathf.Clamp(_targetDistance - scroll * zoomSensitivity * 4.0f, minDistance, maxDistance);
            }
            _currentDistance = Mathf.SmoothDamp(_currentDistance, _targetDistance, ref _zoomVelocity, zoomSmoothTime);
        }

        private void FollowTarget()
        {
            Vector3 focusPoint = target.position + targetOffset;

            // Compute ideal rotation and position
            Quaternion rotation = Quaternion.Euler(pitchAngle, yawAngle, 0f);
            Vector3 idealDirection = rotation * Vector3.back;

            // Distance is owned exclusively by the wheel. Trees never push the
            // camera toward the player; intervening canopy fades instead.
            Vector3 finalPosition = focusPoint + idealDirection * _currentDistance;
            var terrain = Terrain.activeTerrain;
            if (terrain != null)
            {
                Vector3 local = finalPosition - terrain.transform.position;
                Vector3 size = terrain.terrainData.size;
                if (local.x >= 0 && local.z >= 0 && local.x < size.x && local.z < size.z)
                    finalPosition.y = Mathf.Max(finalPosition.y, terrain.SampleHeight(finalPosition) + terrain.transform.position.y + cameraRadius + .2f);
            }
            transform.position = Vector3.SmoothDamp(transform.position, finalPosition, ref _currentVelocity, followSmoothTime);
            transform.rotation = Quaternion.LookRotation(focusPoint - transform.position, Vector3.up);
            if (_canopy != null) _canopy.SetFocus(target, focusPoint);
        }

        public void SnapToTarget()
        {
            if (target == null) return;
            _currentDistance = _targetDistance = Mathf.Clamp(defaultDistance, minDistance, maxDistance);
            _currentVelocity = Vector3.zero;
            _zoomVelocity = 0f;
            Vector3 focusPoint = target.position + targetOffset;
            Quaternion rotation = Quaternion.Euler(pitchAngle, yawAngle, 0f);
            transform.position = focusPoint + (rotation * Vector3.back) * _currentDistance;
            transform.rotation = rotation;
        }

        private void OnValidate()
        {
            minDistance = Mathf.Max(1f, minDistance);
            maxDistance = Mathf.Max(minDistance, maxDistance);
            defaultDistance = Mathf.Clamp(defaultDistance, minDistance, maxDistance);
            zoomSensitivity = Mathf.Max(.05f, zoomSensitivity);
            zoomSmoothTime = Mathf.Max(.01f, zoomSmoothTime);
        }
    }
}
