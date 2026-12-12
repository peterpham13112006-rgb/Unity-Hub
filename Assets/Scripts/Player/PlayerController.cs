using System.Collections.Generic;
using UnityEngine;
using IslandSurvival.Inventory;
using IslandSurvival.Survival;
using IslandSurvival.UI;
using IslandSurvival.Fishing;
using IslandSurvival.Environment;

namespace IslandSurvival.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        [Header("Optional Issum First-Person Mode")]
        [Tooltip("Enabled only on the gameplay-scene copy. Legacy scenes keep their current movement and environment setup.")]
        public bool firstPersonControls = false;
        [Min(.1f)] public float firstPersonJumpHeight = 1.1f;
        public int FirstPersonJumpTakeoffs { get; private set; }

        [Header("Movement Settings")]
        public float walkSpeed = 3.6f;
        public float runSpeed = 6.4f;
        public float rotationSpeed = 12.0f;
        public float gravity = -20.0f;

        [Header("Locomotion Feel")]
        [Min(0.1f)] public float acceleration = 16f;
        [Min(0.1f)] public float deceleration = 22f;
        [Min(0.01f)] public float animationBlendTime = 0.12f;
        [Min(0.1f)] public float walkAnimationReferenceSpeed = 2.2f;
        [Min(0.1f)] public float runAnimationReferenceSpeed = 4.6f;
        [Header("Wading and Swimming")]
        [Min(.1f)] public float swimSpeed = 2.2f;
        [Min(.1f)] public float fastSwimSpeed = 3.2f;
        [Min(.1f)] public float wadeSpeed = 2.1f;
        public float startSwimmingDepth = 1f;
        private IslandWaterEnvironment _water;
        private IslandLife.CoastalFieldNotes _coastalInteractions;
        private float _standingHeight, _standingStepOffset, _nextSwimWake;
        private Vector3 _standingCenter;
        private readonly RaycastHit[] _supportHits = new RaycastHit[16];

        [Header("Equipped Gear Mounts")]
        public Transform headMount;
        public Transform backMount;
        public Transform rightHandMount;

        [Header("Audio")]
        public AudioSource footstepSource;
        public AudioSource toolSource;
        public AudioClip sfxFootstepSand;
        public AudioClip sfxFootstepGrass;
        public AudioClip sfxFootstepWater;
        public AudioClip sfxChop;
        public AudioClip sfxMine;
        public AudioClip sfxPickup;

        private CharacterController _controller;
        private Animator _animator;
        private UnityEngine.Camera _mainCamera;
        private IssumFirstPersonView _issumView;
        private Vector3 _velocity;
        private Vector3 _horizontalVelocity;
        private SurvivorFootstepEffects _footstepEffects;
        private Transform _leftFoot;
        private Transform _rightFoot;
        private float _lastFootstepTime = -1f;
        private readonly HashSet<int> _animatorParameters = new HashSet<int>();
        private string _equippedToolId = string.Empty;
        private GameObject _currentHeldToolInstance;
        private bool _isActionLocked = false;

        // Animator hash IDs for performance
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int IsRunningHash = Animator.StringToHash("IsRunning");
        private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int IsSittingHash = Animator.StringToHash("IsSitting");
        private static readonly int IsSwimmingHash = Animator.StringToHash("IsSwimming");
        private static readonly int PlaybackRateHash = Animator.StringToHash("PlaybackRate");
        private static readonly int ChopTriggerHash = Animator.StringToHash("Chop");
        private static readonly int MineTriggerHash = Animator.StringToHash("Mine");
        private static readonly int PickUpTriggerHash = Animator.StringToHash("PickUp");
        private static readonly int FishingTriggerHash = Animator.StringToHash("Fishing");

        public bool IsMoving { get; private set; }
        public bool IsRunning { get; private set; }
        public bool IsSitting { get; private set; }
        public float CurrentPlanarSpeed { get; private set; }
        public bool IsSwimming { get; private set; }
        public bool IsWading { get; private set; }
        public float WaterDepth { get; private set; }
        public string EquippedToolId => _equippedToolId;
        public Vector3 LookDirection { get; private set; } = Vector3.forward;
        public Quaternion MovementBasis => _issumView != null && _issumView.VillageCamera != null ?
            Quaternion.Euler(0f,_issumView.LookYaw,0f) : transform.rotation;

        public void ResetMovement()
        {
            _horizontalVelocity = Vector3.zero;
            _velocity = Vector3.zero;
            IsMoving = false;
            IsRunning = false;
        }

        public void ToggleSit()
        {
            IsSitting = !IsSitting;
            // The Animator is on the player root: sitting must change the pose,
            // not move the whole player to the world origin.
            SetAnimatorBool(IsSittingHash, IsSitting);
            if (SurvivalStats.Instance != null && IsSitting)
            {
                SurvivalHUD.Instance?.ShowToast("Resting on the ground. Stamina recovers faster.");
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _controller = GetComponent<CharacterController>();
            _standingHeight = _controller.height;
            _standingCenter = _controller.center;
            _standingStepOffset = _controller.stepOffset;
            _water = firstPersonControls ? null : IslandWaterEnvironment.EnsureForCurrentScene();
            _animator = GetComponentInChildren<Animator>();
            _mainCamera = UnityEngine.Camera.main;
            if (firstPersonControls) _issumView = GetComponentInChildren<IssumFirstPersonView>();
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var parameter in _animator.parameters)
                    _animatorParameters.Add(parameter.nameHash);
            }
            foreach (var bone in GetComponentsInChildren<Transform>(true))
            {
                if (bone.name == "foot.l") _leftFoot = bone;
                else if (bone.name == "foot.r") _rightFoot = bone;
            }
            _footstepEffects = GetComponent<SurvivorFootstepEffects>();
            if (_footstepEffects == null) _footstepEffects = gameObject.AddComponent<SurvivorFootstepEffects>();
            if (GetComponent<SurvivorAppearance>() == null) gameObject.AddComponent<SurvivorAppearance>();
            if (GetComponent<SurvivorSwimPose>() == null) gameObject.AddComponent<SurvivorSwimPose>();

            if (footstepSource == null)
            {
                footstepSource = gameObject.AddComponent<AudioSource>();
                footstepSource.playOnAwake = false;
                footstepSource.spatialBlend = 0.5f;
            }

            if (toolSource == null)
            {
                toolSource = gameObject.AddComponent<AudioSource>();
                toolSource.playOnAwake = false;
                toolSource.spatialBlend = 0.5f;
            }

            LoadDefaultAudioClips();
        }

        private void LoadDefaultAudioClips()
        {
            if (sfxFootstepSand == null) sfxFootstepSand = Resources.Load<AudioClip>("Audio/sfx_footstep_sand") ?? Resources.Load<AudioClip>("sfx_footstep_sand");
            if (sfxFootstepGrass == null) sfxFootstepGrass = Resources.Load<AudioClip>("Audio/sfx_footstep_grass") ?? Resources.Load<AudioClip>("sfx_footstep_grass");
            if (sfxFootstepWater == null) sfxFootstepWater = Resources.Load<AudioClip>("Audio/sfx_water_splash") ?? Resources.Load<AudioClip>("sfx_water_splash");
            if (sfxChop == null) sfxChop = Resources.Load<AudioClip>("Audio/sfx_chop_wood") ?? Resources.Load<AudioClip>("sfx_chop_wood");
            if (sfxMine == null) sfxMine = Resources.Load<AudioClip>("Audio/sfx_mine_rock") ?? Resources.Load<AudioClip>("sfx_mine_rock");
            if (sfxPickup == null) sfxPickup = Resources.Load<AudioClip>("Audio/sfx_pickup_chime") ?? Resources.Load<AudioClip>("sfx_pickup_chime");
        }

        private void Start()
        {
            if (firstPersonControls)
            {
                var notes = FindFirstObjectByType<IslandLife.CoastalFieldNotes>();
                if (notes != null && notes.player == transform) _coastalInteractions = notes;
            }
            if (!firstPersonControls)
            {
                JungleAtmosphere.EnsureForCurrentScene();
                MarineEcology.EnsureForCurrentScene();
            }
            // Subscribe to active hotbar slot change to update held tool
            if (InventorySystem.Instance != null)
            {
                InventorySystem.Instance.OnActiveSlotChanged += OnActiveSlotChanged;
                // Defensively clean any static child mesh before equipping the active item
                ClearEquippedTool();
                OnActiveSlotChanged(InventorySystem.Instance.ActiveHotbarIndex, InventorySystem.Instance.ActiveSlot);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (InventorySystem.Instance != null)
            {
                InventorySystem.Instance.OnActiveSlotChanged -= OnActiveSlotChanged;
            }
        }

        private void Update()
        {
            HandleMovement();
            HandleActions();
        }

        private void HandleMovement()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _controller == null) return;
            if (!_controller.enabled) { SetSwimmingState(false); return; }
            Vector2 input = Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
            bool fpsInputAllowed = !firstPersonControls || (Cursor.lockState == CursorLockMode.Locked && Application.isFocused);
            if (!fpsInputAllowed) input = Vector2.zero;
            bool hasInput = input.sqrMagnitude > 0.01f;
            if (IsSitting && hasInput) ToggleSit();
            if (_mainCamera == null) _mainCamera = UnityEngine.Camera.main;

            Vector3 forward = _mainCamera != null ? _mainCamera.transform.forward : Vector3.forward;
            Vector3 right = _mainCamera != null ? _mainCamera.transform.right : Vector3.right;
            if (_issumView != null && _issumView.VillageCamera != null)
            {
                Quaternion basis = MovementBasis;
                forward = basis * Vector3.forward;
                right = basis * Vector3.right;
            }
            forward.y = 0f; right.y = 0f;
            forward.Normalize(); right.Normalize();
            Vector3 direction = Vector3.ClampMagnitude(right * input.x + forward * input.y, 1f);
            var stats = SurvivalStats.Instance;
            float waterLevel = _water != null ? _water.seaLevel : 14f;
            float depth = 0f;
            var coast = firstPersonControls ? IslandLife.CoastalSeafaring.Active : null;
            bool inWater = coast != null
                ? coast.SampleWater(transform.position,out waterLevel,out depth)
                : !firstPersonControls && _water != null && _water.SampleWater(transform.position,out waterLevel,out depth);
            if (inWater && HasDrySupport(waterLevel)) inWater = false;
            WaterDepth = inWater ? depth : 0f;
            float swimDepth = coast != null ? _standingHeight*.71f : startSwimmingDepth;
            bool swimming = inWater && WaterDepth > (IsSwimming ? swimDepth * .68f : swimDepth) && transform.position.y < waterLevel + .5f;
            SetSwimmingState(swimming);
            IsWading = inWater && !IsSwimming && WaterDepth > .04f && transform.position.y < waterLevel + .25f;
            if (IsSwimming && IsSitting) ToggleSit();
            bool wantsRun = hasInput && !IsSitting && Input.GetKey(KeyCode.LeftShift) && (stats == null || !stats.IsExhausted);
            if (coast != null && IsSwimming && !coast.SwimCanSprint) wantsRun=false;
            float speed = IsSwimming ? (wantsRun ? fastSwimSpeed : swimSpeed) : IsWading ? wadeSpeed : wantsRun ? runSpeed : walkSpeed;
            if (coast != null && inWater)
                speed = IsSwimming ? runSpeed * (wantsRun ? .84f : .66f) : walkSpeed * .69f;
            Vector3 desiredVelocity = IsSitting ? Vector3.zero : direction * speed;
            float changeRate = desiredVelocity.sqrMagnitude > _horizontalVelocity.sqrMagnitude ? acceleration : deceleration;
            _horizontalVelocity = IsSitting ? Vector3.zero : Vector3.MoveTowards(_horizontalVelocity, desiredVelocity, Mathf.Max(0.1f, changeRate) * dt);

            if (firstPersonControls) LookDirection = transform.forward;
            bool movementFacing = !firstPersonControls ||
                (_issumView != null && _issumView.VillageCamera != null && _issumView.VillageCamera.FollowMovement);
            if (hasInput && !IsSitting && movementFacing)
            {
                LookDirection = direction.normalized;
                float turn = 1f - Mathf.Exp(-Mathf.Max(0.1f, rotationSpeed) * dt);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(LookDirection), turn);
            }
            if (IsSwimming)
            {
                float floatingHeight = waterLevel - .26f + Mathf.Sin(Time.time * 2.1f) * .025f;
                if (coast != null)
                {
                    floatingHeight = waterLevel - _standingHeight*.72f + Mathf.Sin(Time.time*2.45f)*.018f;
                    if (fpsInputAllowed && Input.GetKey(KeyCode.Space)) floatingHeight += .105f;
                    if (fpsInputAllowed && Input.GetKey(KeyCode.LeftControl))
                        floatingHeight = Mathf.Max(coast.MinimumDiveHeight(depth),
                            transform.position.y - .22f);
                }
                _velocity.y = Mathf.Clamp((floatingHeight - transform.position.y) * 6f,-3f,3f);
            }
            else
            {
                if (_controller.isGrounded && _velocity.y < 0f) _velocity.y = -2f;
                if (firstPersonControls && fpsInputAllowed && _controller.isGrounded && Input.GetKeyDown(KeyCode.Space))
                {
                    _velocity.y = Mathf.Sqrt(2f * Mathf.Abs(gravity) * firstPersonJumpHeight);
                    FirstPersonJumpTakeoffs++;
                }
                _velocity.y += gravity * dt;
            }
            Vector3 previousPosition = transform.position;
            Vector3 current=coast!=null && IsSwimming ? coast.OceanCurrent(previousPosition) : Vector3.zero;
            _controller.Move((_horizontalVelocity + current + Vector3.up * _velocity.y) * dt);
            Vector3 displacement = transform.position - previousPosition;
            displacement.y = 0f;
            CurrentPlanarSpeed = displacement.magnitude / dt;
            IsMoving = !IsSitting && CurrentPlanarSpeed > 0.06f;
            IsRunning = IsMoving && wantsRun && !IsSwimming && !IsWading && CurrentPlanarSpeed > walkSpeed * 1.08f;
            if(coast!=null) coast.AdvanceSwimStamina(dt,IsSwimming,wantsRun&&IsMoving,
                !IsWading&&!IsSwimming&&_controller.isGrounded,current);

            if (stats != null)
            {
                if (wantsRun && IsMoving && !IsWading) stats.ConsumeStamina(stats.staminaSprintCost * dt * (IsSwimming ? .65f : 1f));
                else stats.RegenerateStamina(dt * (IsSitting ? 2.5f : 1f));
            }
            // Use displacement after collision resolution so feet stop when blocked by a wall.
            float blend = CurrentPlanarSpeed <= walkSpeed
                ? CurrentPlanarSpeed / Mathf.Max(0.1f, walkSpeed)
                : 1f + (CurrentPlanarSpeed - walkSpeed) / Mathf.Max(0.1f, runSpeed - walkSpeed);
            if (!IsMoving || IsSwimming) blend = 0f;
            SetAnimatorFloat(SpeedHash, Mathf.Clamp(blend, 0f, 2f), animationBlendTime);
            float walkRate = walkSpeed / Mathf.Max(0.1f, walkAnimationReferenceSpeed);
            float runRate = runSpeed / Mathf.Max(0.1f, runAnimationReferenceSpeed);
            float playback = !IsMoving ? 1f : (blend <= 1f
                ? Mathf.Clamp(CurrentPlanarSpeed / Mathf.Max(0.1f, walkAnimationReferenceSpeed), 0.65f, 2f)
                : Mathf.Lerp(walkRate, runRate, Mathf.Clamp01(blend - 1f)));
            SetAnimatorFloat(PlaybackRateHash, Mathf.Clamp(playback, 0.65f, 2f), 0.1f);
            SetAnimatorBool(IsRunningHash, IsRunning);
            SetAnimatorBool(IsGroundedHash, _controller.isGrounded || IsSwimming);
            SetAnimatorBool(IsSittingHash, IsSitting);
            SetAnimatorBool(IsSwimmingHash,IsSwimming);
            if (IsSwimming && _footstepEffects != null && Time.time >= _nextSwimWake)
            {
                _nextSwimWake = Time.time + (IsMoving ? .24f : .8f);
                _footstepEffects.EmitSwimmingWake(new Vector3(transform.position.x,waterLevel,transform.position.z),IsMoving);
            }
        }

        private bool HasDrySupport(float level)
        {
            int count = Physics.RaycastNonAlloc(transform.position + Vector3.up * .6f,Vector3.down,_supportHits,1.3f,~(1 << 4),QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = _supportHits[i];
                if (hit.collider == null || hit.collider is TerrainCollider || hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
                float lowerMargin = firstPersonControls ? .018f : .08f;
                if (hit.point.y > level - lowerMargin && hit.point.y <= transform.position.y + .15f) return true;
            }
            return false;
        }

        private void SetSwimmingState(bool swimming)
        {
            if (IsSwimming == swimming) return;
            IsSwimming = swimming;
            _velocity.y = 0f;
            if (_controller != null)
            {
                _controller.stepOffset = 0f;
                _controller.height = swimming && !firstPersonControls ? Mathf.Max(.7f,_controller.radius * 2f) : _standingHeight;
                _controller.center = swimming && !firstPersonControls ? new Vector3(0,.2f,.35f) : _standingCenter;
                if (!swimming) _controller.stepOffset = _standingStepOffset;
            }
            if (_currentHeldToolInstance != null) _currentHeldToolInstance.SetActive(!swimming);
            if (swimming && FishingSystem.Instance != null && FishingSystem.Instance.IsFishing) FishingSystem.Instance.CancelFishing();
        }

        // Called by contact events in the walk/run clips. 0 = left, 1 = right.
        public void OnAnimationFootstep(int footIndex)
        {
            if (!IsMoving || IsSitting || IsSwimming || _controller == null || !_controller.isGrounded || _footstepEffects == null) return;
            // Both blend-tree children can emit the same contact during a transition.
            if (Time.time - _lastFootstepTime < 0.10f) return;
            Transform foot = footIndex == 0 ? _leftFoot : _rightFoot;
            Vector3 point = foot != null ? foot.position : transform.position + transform.right * (footIndex == 0 ? -0.13f : 0.13f);
            if (!_footstepEffects.EmitStep(point, transform.eulerAngles.y, IsRunning, out var surface)) return;
            _lastFootstepTime = Time.time;
            AudioClip clip = surface == SurvivorFootstepEffects.Surface.Water ? sfxFootstepWater
                : surface == SurvivorFootstepEffects.Surface.Grass ? sfxFootstepGrass : sfxFootstepSand;
            if (clip == null) clip = sfxFootstepSand;
            if (clip != null && footstepSource != null)
            {
                footstepSource.pitch = Random.Range(0.94f, 1.06f);
                footstepSource.PlayOneShot(clip, IsRunning ? 0.55f : 0.34f);
            }
        }

        private void SetAnimatorFloat(int hash, float value, float damping)
        {
            if (_animator != null && _animatorParameters.Contains(hash))
                _animator.SetFloat(hash, value, Mathf.Max(0.01f, damping), Time.deltaTime);
        }

        private void SetAnimatorBool(int hash, bool value)
        {
            if (_animator != null && _animatorParameters.Contains(hash)) _animator.SetBool(hash, value);
        }

        private void SetAnimatorTrigger(int hash)
        {
            if (_animator != null && _animatorParameters.Contains(hash)) _animator.SetTrigger(hash);
        }

        private void ResetAnimatorTrigger(int hash)
        {
            if (_animator != null && _animatorParameters.Contains(hash)) _animator.ResetTrigger(hash);
        }

        private void HandleActions()
        {
            if (IslandLife.CoastalFieldNotes.BlocksGameplayInput) return;
            if (IsSwimming || (firstPersonControls && (Cursor.lockState != CursorLockMode.Locked || !Application.isFocused))) return;
            // In FPS mode E belongs to InteractionSystem; left click still uses the equipped tool.
            if (Input.GetMouseButtonDown(0) || (!firstPersonControls && Input.GetKeyDown(KeyCode.E)))
            {
                TriggerToolAction();
            }

            // Island Life reserves RMB for island travel. Legacy scenes retain RMB consumption.
            var issumDoor = GetComponent<FloatingIslandDefense.IssumDoorInteraction>();
            if ((_coastalInteractions == null && Input.GetMouseButtonDown(1)) || (Input.GetKeyDown(KeyCode.F) &&
                (issumDoor == null || (issumDoor.Focused == null && !issumDoor.ConsumedThisFrame)) &&
                (_coastalInteractions == null || !_coastalInteractions.ClaimsInteraction)))
            {
                TryConsumeActiveItem();
            }
        }

        private void TriggerToolAction()
        {
            if (_isActionLocked) return;

            var activeSlot = InventorySystem.Instance != null ? InventorySystem.Instance.ActiveSlot : null;
            if (activeSlot == null || activeSlot.IsEmpty)
            {
                // Unarmed gather
                SetAnimatorTrigger(PickUpTriggerHash);
                return;
            }

            var entry = ItemDatabase.Instance != null ? ItemDatabase.Instance.GetItem(activeSlot.itemId) : null;
            if (entry == null) return;

            if (entry.toolType == ToolType.Axe)
            {
                SetAnimatorTrigger(ChopTriggerHash);
                if (toolSource != null && sfxChop != null) toolSource.PlayOneShot(sfxChop);
            }
            else if (entry.toolType == ToolType.Pickaxe)
            {
                SetAnimatorTrigger(_animatorParameters.Contains(MineTriggerHash) ? MineTriggerHash : ChopTriggerHash);
                if (toolSource != null && sfxMine != null) toolSource.PlayOneShot(sfxMine);
            }
            else if (entry.toolType == ToolType.FishingRod)
            {
                SetAnimatorTrigger(FishingTriggerHash);
            }
            else if (entry.itemType == ItemType.Consumable)
            {
                TryConsumeActiveItem();
            }
        }

        private void TryConsumeActiveItem()
        {
            var activeSlot = InventorySystem.Instance != null ? InventorySystem.Instance.ActiveSlot : null;
            if (activeSlot != null && !activeSlot.IsEmpty)
            {
                if (SurvivalStats.Instance != null && SurvivalStats.Instance.ConsumeItem(activeSlot.itemId))
                {
                    if (toolSource != null && sfxPickup != null) toolSource.PlayOneShot(sfxPickup);
                }
            }
        }

        public void ClearEquippedTool()
        {
            // Cancel active fishing sequence
            if (FishingSystem.Instance != null && FishingSystem.Instance.IsFishing)
            {
                FishingSystem.Instance.CancelFishing();
            }

            // Destroy current held instance
            if (_currentHeldToolInstance != null)
            {
                DestroySafe(_currentHeldToolInstance);
                _currentHeldToolInstance = null;
            }

            // Defensively destroy ANY existing children in rightHandMount to prevent tool overlapping
            if (rightHandMount != null)
            {
                for (int i = rightHandMount.childCount - 1; i >= 0; i--)
                {
                    DestroySafe(rightHandMount.GetChild(i).gameObject);
                }
            }

            _equippedToolId = string.Empty;

            // Reset any animation triggers
            if (_animator != null)
            {
                ResetAnimatorTrigger(ChopTriggerHash);
                ResetAnimatorTrigger(MineTriggerHash);
                ResetAnimatorTrigger(FishingTriggerHash);
                ResetAnimatorTrigger(PickUpTriggerHash);
            }
        }

        private static void DestroySafe(GameObject obj)
        {
            if (obj == null) return;
            obj.SetActive(false);
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        public void EquipTool(string newToolId)
        {
            if (string.IsNullOrEmpty(newToolId))
            {
                ClearEquippedTool();
                return;
            }

            // Prevent redundant re-instantiation
            if (newToolId == _equippedToolId && _currentHeldToolInstance != null)
            {
                return;
            }

            // Guaranteed clean slate before equipping
            ClearEquippedTool();

            if (rightHandMount == null) return;

            _equippedToolId = newToolId;
            GameObject toolObj = null;

            if (_equippedToolId == "axe")
            {
                var prefab = Resources.Load<GameObject>("Art/Characters/Gear/SurvivalAxe_CC0");
                if (prefab != null)
                {
                    toolObj = Instantiate(prefab, rightHandMount);
                    toolObj.transform.localPosition = new Vector3(0.02f, 0.04f, 0f);
                    toolObj.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    toolObj.transform.localScale = Vector3.one * 1.0f;
                }
            }
            else if (_equippedToolId == "fishing_rod")
            {
                var prefab = Resources.Load<GameObject>("Art/Characters/Gear/BambooFishingRod");
                if (prefab != null)
                {
                    toolObj = Instantiate(prefab, rightHandMount);
                    toolObj.transform.localPosition = new Vector3(0.04f, 0.05f, 0f);
                    toolObj.transform.localRotation = Quaternion.Euler(-35f, 25f, -15f);
                    toolObj.transform.localScale = Vector3.one * 0.95f;
                }
            }
            else if (_equippedToolId == "pickaxe")
            {
                var prefab = Resources.Load<GameObject>("Art/Characters/Gear/MinerPickaxe");
                if (prefab != null)
                {
                    toolObj = Instantiate(prefab, rightHandMount);
                    toolObj.transform.localPosition = new Vector3(0.02f, 0.04f, 0f);
                    toolObj.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    toolObj.transform.localScale = Vector3.one * 0.95f;
                }
            }
            else if (_equippedToolId == "torch")
            {
                toolObj = CreateTorchGameObject(rightHandMount);
            }

            if (toolObj != null)
            {
                toolObj.name = $"Held_{_equippedToolId}";
                // Strip all colliders so held gear never pushes the player
                foreach (var c in toolObj.GetComponentsInChildren<Collider>())
                {
                    Destroy(c);
                }
                _currentHeldToolInstance = toolObj;
                toolObj.SetActive(!IsSwimming);
            }
        }

        private GameObject CreateTorchGameObject(Transform parent)
        {
            var torchObj = new GameObject("Held_SurvivalTorch");
            torchObj.transform.SetParent(parent);
            torchObj.transform.localPosition = new Vector3(0.03f, 0.06f, 0f);
            torchObj.transform.localRotation = Quaternion.Euler(15f, 75f, -10f);
            torchObj.transform.localScale = Vector3.one * 1.0f;

            // 1. Wooden handle
            var handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            handle.name = "TorchHandle";
            handle.transform.SetParent(torchObj.transform);
            handle.transform.localPosition = Vector3.zero;
            handle.transform.localRotation = Quaternion.identity;
            handle.transform.localScale = new Vector3(0.05f, 0.28f, 0.05f);
            Destroy(handle.GetComponent<Collider>());
            var hRend = handle.GetComponent<Renderer>();
            var woodMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            woodMat.color = new Color(0.38f, 0.24f, 0.15f); // Dark weathered wood
            woodMat.SetFloat("_Smoothness", 0.15f);
            hRend.material = woodMat;

            // 2. Wrapped cloth tip
            var tip = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tip.name = "TorchTip";
            tip.transform.SetParent(torchObj.transform);
            tip.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            tip.transform.localRotation = Quaternion.identity;
            tip.transform.localScale = new Vector3(0.09f, 0.07f, 0.09f);
            Destroy(tip.GetComponent<Collider>());
            var tRend = tip.GetComponent<Renderer>();
            var clothMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            clothMat.color = new Color(0.25f, 0.20f, 0.18f); // Burnt cloth
            clothMat.SetFloat("_Smoothness", 0.05f);
            tRend.material = clothMat;

            // 3. Warm Flickering Point Light
            var lightObj = new GameObject("TorchPointLight");
            lightObj.transform.SetParent(torchObj.transform);
            lightObj.transform.localPosition = new Vector3(0f, 0.32f, 0f);
            var pl = lightObj.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(1.0f, 0.62f, 0.24f); // Warm flame orange
            pl.intensity = 2.4f;
            pl.range = 12.0f;
            pl.shadows = LightShadows.Soft;
            lightObj.AddComponent<TorchFlickerLight>();

            // 4. Rising Flame & Ember Particle System
            var psObj = new GameObject("TorchFlameParticles");
            psObj.transform.SetParent(torchObj.transform);
            psObj.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            var ps = psObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startSpeed = 0.8f;
            main.startSize = 0.18f;
            main.startLifetime = 0.45f;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(1.0f, 0.65f, 0.15f, 0.85f);

            var emission = ps.emission;
            emission.rateOverTime = 25f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.04f;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            rend.material.color = new Color(1.0f, 0.7f, 0.2f, 0.8f);

            return torchObj;
        }

        private void OnActiveSlotChanged(int index, InventorySlot slot)
        {
            string newToolId = slot != null && !slot.IsEmpty ? slot.itemId : string.Empty;
            EquipTool(newToolId);
        }
    }
}

