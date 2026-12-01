using System.Collections;
using UnityEngine;
using IslandSurvival.Inventory;

namespace IslandSurvival.Resource
{
    public enum HarvestType
    {
        Tree,
        RockOrOre,
        BushBerry,
        GroundForage,
        FreshwaterSource
    }

    public class ResourceSource : MonoBehaviour
    {
        [Header("Resource Details")]
        public HarvestType harvestType = HarvestType.Tree;
        public string dropItemId = "wood";
        public int dropMinAmount = 2;
        public int dropMaxAmount = 4;
        public string secondaryDropId = "coconut";
        public float secondaryDropChance = 0.35f;

        [Header("Harvest Requirements")]
        public ToolType requiredTool = ToolType.Axe;
        public int maxHits = 3;
        public float respawnTime = 120.0f;

        [Header("Audio & Effects")]
        public AudioClip hitSound;
        public AudioClip harvestCompleteSound;
        public GameObject hitParticlesPrefab;

        private int _currentHits;
        private bool _isHarvested;
        private Vector3 _originalScale;
        private Collider _collider;
        private Renderer[] _renderers;

        public bool IsHarvested => _isHarvested;

        private void Awake()
        {
            _originalScale = transform.localScale;
            _collider = GetComponent<Collider>();
            _renderers = GetComponentsInChildren<Renderer>();
        }

        public bool TryHarvest(ToolType toolUsed, Vector3 hitPoint)
        {
            if (_isHarvested) return false;

            // Check if correct tool is used (or if hand gather is allowed for forage/bushes)
            if (requiredTool != ToolType.None && toolUsed != requiredTool)
            {
                Debug.Log($"[Resource] Requires {requiredTool} to harvest!");
                return false;
            }

            _currentHits++;

            // Hit feedback: visual twitch / shake
            StartCoroutine(ShakeEffect());

            // Play audio
            if (hitSound != null)
            {
                AudioSource.PlayClipAtPoint(hitSound, transform.position, 0.75f);
            }

            if (_currentHits >= maxHits)
            {
                CompleteHarvest();
            }

            return true;
        }

        private void CompleteHarvest()
        {
            _isHarvested = true;

            int count = Random.Range(dropMinAmount, dropMaxAmount + 1);
            if (InventorySystem.Instance != null)
            {
                InventorySystem.Instance.AddItem(dropItemId, count);

                if (!string.IsNullOrEmpty(secondaryDropId) && Random.value <= secondaryDropChance)
                {
                    InventorySystem.Instance.AddItem(secondaryDropId, 1);
                }
            }

            if (harvestCompleteSound != null)
            {
                AudioSource.PlayClipAtPoint(harvestCompleteSound, transform.position, 0.85f);
            }

            // Temporarily hide mesh and disable collider while waiting for respawn
            if (_collider != null) _collider.enabled = false;
            foreach (var r in _renderers) r.enabled = false;

            if (respawnTime > 0f)
            {
                StartCoroutine(RespawnRoutine());
            }
        }

        private IEnumerator ShakeEffect()
        {
            float elapsed = 0f;
            float dur = 0.16f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float angle = Mathf.Sin(elapsed * 45f) * 2.5f;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
                yield return null;
            }
            transform.rotation = Quaternion.identity;
        }

        private IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(respawnTime);
            _currentHits = 0;
            _isHarvested = false;
            if (_collider != null) _collider.enabled = true;
            foreach (var r in _renderers) r.enabled = true;
            transform.localScale = _originalScale;
        }
    }
}
