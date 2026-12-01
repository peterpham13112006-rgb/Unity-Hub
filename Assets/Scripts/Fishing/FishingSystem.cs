using System.Collections;
using UnityEngine;
using IslandSurvival.Inventory;
using IslandSurvival.Player;
using IslandSurvival.UI;

namespace IslandSurvival.Fishing
{
    public enum FishingState
    {
        Idle,
        Casting,
        WaitingForBite,
        Biting,
        Reeling,
        CatchSuccess
    }

    public class FishingSystem : MonoBehaviour
    {
        public static FishingSystem Instance { get; private set; }

        [Header("Fishing Parameters")]
        public float minWaitTime = 2.0f;
        public float maxWaitTime = 5.0f;
        public float biteWindow = 2.8f;
        public float castDistance = 7.0f;

        [Header("Audio")]
        public AudioSource audioSource;
        public AudioClip sfxCast;
        public AudioClip sfxBiteAlert;
        public AudioClip sfxSplash;
        public AudioClip sfxCatchSuccess;

        [Header("Line Visual")]
        public LineRenderer lineRenderer;
        public Transform bobberPrefab;

        private FishingState _state = FishingState.Idle;
        private Transform _activeBobber;
        private float _biteTimer;
        private Coroutine _fishingRoutine;
        private PlayerController _player;

        public FishingState State => _state;
        public bool IsFishing => _state != FishingState.Idle;
        public bool IsBiting => _state == FishingState.Biting;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _player = GetComponent<PlayerController>();

            if (lineRenderer == null)
            {
                var lineObj = new GameObject("FishingLineRenderer");
                lineObj.transform.SetParent(transform);
                lineRenderer = lineObj.AddComponent<LineRenderer>();
                lineRenderer.startWidth = 0.02f;
                lineRenderer.endWidth = 0.015f;
                lineRenderer.material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                lineRenderer.material.color = new Color(0.9f, 0.95f, 1f, 0.8f);
                lineRenderer.positionCount = 2;
                lineRenderer.enabled = false;
            }
        }

        private void Update()
        {
            // Check if active slot is Fishing Rod
            var activeSlot = InventorySystem.Instance != null ? InventorySystem.Instance.ActiveSlot : null;
            bool hasRod = activeSlot != null && !activeSlot.IsEmpty && activeSlot.itemId == "fishing_rod";

            if (!hasRod)
            {
                if (IsFishing) CancelFishing();
                return;
            }

            // Cast line with Space or Left Click when near water
            if (_state == FishingState.Idle)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
                {
                    // Check if standing near water (sea level 14.0m)
                    if (transform.position.y <= 15.6f)
                    {
                        TryCast();
                    }
                }
            }
            else if (_state == FishingState.WaitingForBite)
            {
                // Reeled in too early with [V] or [Escape]
                if (Input.GetKeyDown(KeyCode.V) || Input.GetKeyDown(KeyCode.Escape))
                {
                    CancelFishing();
                    if (SurvivalHUD.Instance != null)
                    {
                        SurvivalHUD.Instance.ShowToast("Reeled in too early - no fish on the hook.");
                    }
                }
            }
            else if (_state == FishingState.Biting)
            {
                // Exact key matching Ref Image 3: [V] Reel line in, [Space] / Left Click: Strike / Catch
                if (Input.GetKeyDown(KeyCode.V) || Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
                {
                    CatchFish();
                }
            }

            UpdateLineVisual();
        }

        private void TryCast()
        {
            Vector3 castTarget = transform.position + transform.forward * castDistance;
            castTarget.y = 14.0f; // Sea level

            if (_fishingRoutine != null) StopCoroutine(_fishingRoutine);
            _fishingRoutine = StartCoroutine(PerformCast(castTarget));
        }

        private IEnumerator PerformCast(Vector3 targetPos)
        {
            _state = FishingState.Casting;

            if (sfxCast != null && audioSource != null)
                audioSource.PlayOneShot(sfxCast, 0.7f);

            yield return new WaitForSeconds(0.4f);

            // Spawn or place bobber in water
            if (_activeBobber == null)
            {
                var bobberObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bobberObj.name = "FishingBobber";
                bobberObj.transform.localScale = Vector3.one * 0.24f;
                var bRend = bobberObj.GetComponent<Renderer>();
                bRend.material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                bRend.material.color = new Color(0.92f, 0.28f, 0.22f); // Red fishing bobber like Ref Image 3!
                _activeBobber = bobberObj.transform;
            }

            _activeBobber.position = targetPos;
            _activeBobber.gameObject.SetActive(true);
            if (lineRenderer != null) lineRenderer.enabled = true;

            if (sfxSplash != null && audioSource != null)
                audioSource.PlayOneShot(sfxSplash, 0.6f);

            _state = FishingState.WaitingForBite;

            float waitTime = Random.Range(minWaitTime, maxWaitTime);
            yield return new WaitForSeconds(waitTime);

            if (_state == FishingState.WaitingForBite)
            {
                _state = FishingState.Biting;
                if (sfxBiteAlert != null && audioSource != null)
                    audioSource.PlayOneShot(sfxBiteAlert, 0.9f);

                // Bobber bobs under water during bite
                float elapsed = 0f;
                while (elapsed < biteWindow && _state == FishingState.Biting)
                {
                    elapsed += Time.deltaTime;
                    if (_activeBobber != null)
                    {
                        float bobY = 14.0f - Mathf.Abs(Mathf.Sin(elapsed * 12f)) * 0.22f;
                        _activeBobber.position = new Vector3(_activeBobber.position.x, bobY, _activeBobber.position.z);
                    }
                    yield return null;
                }

                // If bite window expires without reel
                if (_state == FishingState.Biting)
                {
                    CancelFishing();
                    if (SurvivalHUD.Instance != null)
                    {
                        SurvivalHUD.Instance.ShowToast("The fish got away!");
                    }
                }
            }
        }

        private void CatchFish()
        {
            _state = FishingState.CatchSuccess;

            if (sfxCatchSuccess != null && audioSource != null)
                audioSource.PlayOneShot(sfxCatchSuccess, 0.85f);

            // Reward fish item
            if (InventorySystem.Instance != null)
            {
                bool hadBait = InventorySystem.Instance.RemoveItem("worm_bait", 1);
                int count = hadBait ? 2 : 1;
                InventorySystem.Instance.AddItem("raw_fish", count);
                if (SurvivalHUD.Instance != null)
                {
                    SurvivalHUD.Instance.ShowToast($"Strike! Caught {count}x Raw Tropical Fish!" + (hadBait ? " (Worm bait bonus!)" : ""));
                }
            }

            Debug.Log("[Fishing] Strike! Caught fresh fish!");
            StartCoroutine(FinishCatchSequence());
        }

        private IEnumerator FinishCatchSequence()
        {
            yield return new WaitForSeconds(0.6f);
            CancelFishing();
        }

        public void CancelFishing()
        {
            _state = FishingState.Idle;
            if (_activeBobber != null) _activeBobber.gameObject.SetActive(false);
            if (lineRenderer != null) lineRenderer.enabled = false;
        }

        private void UpdateLineVisual()
        {
            if (lineRenderer != null && lineRenderer.enabled && _activeBobber != null && _activeBobber.gameObject.activeSelf)
            {
                Vector3 rodTip = transform.position + transform.forward * 0.8f + Vector3.up * 1.6f;
                lineRenderer.SetPosition(0, rodTip);
                lineRenderer.SetPosition(1, _activeBobber.position);
            }
        }
    }
}
