using UnityEngine;
using IslandSurvival.Player;

namespace IslandSurvival.Environment
{
    public class BoatController : MonoBehaviour
    {
        public float rowSpeed = 5.5f;
        public float turnSpeed = 55.0f;
        public float waterLevelY = 14.0f;

        public bool isPlayerBoarded = false;
        private GameObject _player;
        private CharacterController _playerCC;

        private void Start()
        {
            var p = GameObject.FindWithTag("Player");
            if (p != null)
            {
                _player = p;
                _playerCC = p.GetComponent<CharacterController>();
            }
        }

        private void Update()
        {
            if (isPlayerBoarded)
            {
                HandleBoatInput();
            }

            // Keep boat floating on water surface with gentle bobbing
            float bob = Mathf.Sin(Time.time * 2.0f + transform.position.x * 0.5f) * 0.08f;
            transform.position = new Vector3(transform.position.x, waterLevelY - 0.25f + bob, transform.position.z);
        }

        private void HandleBoatInput()
        {
            float v = Input.GetAxisRaw("Vertical");
            float h = Input.GetAxisRaw("Horizontal");

            // Turn
            if (Mathf.Abs(h) > 0.01f)
            {
                transform.Rotate(Vector3.up, h * turnSpeed * Time.deltaTime);
            }

            // Move
            if (Mathf.Abs(v) > 0.01f)
            {
                transform.position += transform.forward * (v * rowSpeed * Time.deltaTime);
            }

            // Keep player attached to boat center
            if (_player != null)
            {
                _player.transform.position = transform.position + Vector3.up * 0.35f;
                _player.transform.rotation = transform.rotation;
            }

            // Disembark with [E] or Space near shore
            if (Input.GetKeyDown(KeyCode.E))
            {
                DisembarkPlayer();
            }
        }

        public void BoardPlayer()
        {
            if (_player == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p != null)
                {
                    _player = p;
                    _playerCC = p.GetComponent<CharacterController>();
                }
            }
            if (_player == null) return;

            isPlayerBoarded = true;
            if (_playerCC != null) _playerCC.enabled = false;
            _player.transform.position = transform.position + Vector3.up * 0.35f;
            Debug.Log("[Boat] Boarded wooden rowboat! Row with WASD, disembark with [E].");
        }

        public void DisembarkPlayer()
        {
            isPlayerBoarded = false;
            if (_player != null)
            {
                // Step out to side of boat
                Vector3 landSpot = transform.position + transform.right * 1.8f;
                landSpot.y = Mathf.Max(waterLevelY + 0.3f, Terrain.activeTerrain != null ? Terrain.activeTerrain.SampleHeight(landSpot) : waterLevelY);
                _player.transform.position = landSpot;
                if (_playerCC != null) _playerCC.enabled = true;
            }
            Debug.Log("[Boat] Disembarked boat onto shore!");
        }
    }
}
