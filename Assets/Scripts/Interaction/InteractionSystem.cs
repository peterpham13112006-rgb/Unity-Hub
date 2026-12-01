using UnityEngine;
using IslandSurvival.Inventory;
using IslandSurvival.Resource;
using IslandSurvival.Survival;
using IslandSurvival.Environment;
using IslandSurvival.Building;
using IslandSurvival.UI;

namespace IslandSurvival.Interaction
{
    public class InteractionSystem : MonoBehaviour
    {
        public static InteractionSystem Instance { get; private set; }

        [Tooltip("Keep enabled for the original survival map; disabled on the floating-island player copy.")]
        public bool useLegacySeaLevelHint = true;
        public float interactionRadius = 2.6f;
        public LayerMask interactionLayers = ~0;

        public string CurrentPrompt { get; private set; } = string.Empty;
        public bool HasInteractable => !string.IsNullOrEmpty(CurrentPrompt);

        // Target interactables detected this frame
        private ResourceSource _targetResource;
        private BoatController _targetBoat;
        private CropPlot _targetCrop;
        private StorageChest _targetChest;
        private RainCollector _targetCollector;
        private DoorController _targetDoor;
        private ScavengeContainer _targetScavenge;
        private bool _isNearWater;
        private bool _isNearCampfire;
        private bool _isNearWorkbench;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Update()
        {
            var player = GetComponent<IslandSurvival.Player.PlayerController>();
            if (player != null && player.firstPersonControls && (Cursor.lockState != CursorLockMode.Locked || !Application.isFocused))
            {
                CurrentPrompt = string.Empty;
                return;
            }
            ScanForInteractables();
            HandleInput();
        }

        private void ScanForInteractables()
        {
            _targetResource = null;
            _targetBoat = null;
            _targetCrop = null;
            _targetChest = null;
            _targetCollector = null;
            _targetDoor = null;
            _targetScavenge = null;
            _isNearWater = false;
            _isNearCampfire = false;
            _isNearWorkbench = false;
            CurrentPrompt = string.Empty;

            // Check if player is already in boat
            var boat = Object.FindAnyObjectByType<BoatController>();
            if (boat != null && boat.isPlayerBoarded)
            {
                CurrentPrompt = "Rowing Boat [WASD] | Press [E]: Disembark to Shore";
                return;
            }

            var fpsPlayer=GetComponent<IslandSurvival.Player.PlayerController>();
            var capsule=fpsPlayer!=null&&fpsPlayer.firstPersonControls ? GetComponent<CharacterController>() : null;
            Vector3 scanOrigin = transform.position + Vector3.up * (capsule!=null ? capsule.center.y : .8f);
            Collider[] hits = Physics.OverlapSphere(scanOrigin, interactionRadius, interactionLayers);

            foreach (var col in hits)
            {
                if (col.isTrigger)
                {
                    if (col.CompareTag("Water") || col.gameObject.name.Contains("Water") || col.gameObject.name.Contains("Ocean") || col.gameObject.name.Contains("Lake"))
                    {
                        _isNearWater = true;
                    }
                    continue;
                }

                // 1. Boat
                var b = col.GetComponentInParent<BoatController>();
                if (b != null)
                {
                    _targetBoat = b;
                    break;
                }

                // 2. Scavenge Crate / Chest
                var scav = col.GetComponentInParent<ScavengeContainer>();
                if (scav != null && !scav.isSearched)
                {
                    _targetScavenge = scav;
                    break;
                }

                // 3. Storage Chest
                var chest = col.GetComponentInParent<StorageChest>();
                if (chest != null)
                {
                    _targetChest = chest;
                    break;
                }

                // 4. Crop Plot
                var crop = col.GetComponentInParent<CropPlot>();
                if (crop != null)
                {
                    _targetCrop = crop;
                    break;
                }

                // 5. Rain Collector
                var collector = col.GetComponentInParent<RainCollector>();
                if (collector != null)
                {
                    _targetCollector = collector;
                    break;
                }

                // 6. Door Controller
                var door = col.GetComponentInParent<DoorController>();
                if (door != null)
                {
                    _targetDoor = door;
                    break;
                }

                // 7. Resource Source
                var res = col.GetComponentInParent<ResourceSource>();
                if (res != null && !res.IsHarvested)
                {
                    _targetResource = res;
                    break;
                }

                // Campfire & Workbench
                if (col.name.Contains("Campfire") || col.name.Contains("Cooking"))
                {
                    _isNearCampfire = true;
                }
                else if (col.name.Contains("Workbench") || col.name.Contains("Crafting"))
                {
                    _isNearWorkbench = true;
                }
            }

            // Also check if standing near water level (Sea level is 14.0m)
            if (useLegacySeaLevelHint && transform.position.y <= 15.2f)
            {
                _isNearWater = true;
            }

            // Build dynamic prompt string matching Reference Images 2, 3, 4, 5
            var activeSlot = InventorySystem.Instance != null ? InventorySystem.Instance.ActiveSlot : null;
            var activeItem = activeSlot != null && !activeSlot.IsEmpty && ItemDatabase.Instance != null
                ? ItemDatabase.Instance.GetItem(activeSlot.itemId)
                : null;

            if (_targetBoat != null)
            {
                CurrentPrompt = "Press [E]: Board Wooden Rowboat";
            }
            else if (_targetScavenge != null)
            {
                CurrentPrompt = $"Press [E]: Scavenge {_targetScavenge.containerName}";
            }
            else if (_targetChest != null)
            {
                CurrentPrompt = _targetChest.isOpen ? "Press [E]: Close Storage Chest" : "Press [E]: Open Storage Chest";
            }
            else if (_targetCrop != null)
            {
                if (_targetCrop.growthStage == 2)
                {
                    CurrentPrompt = "Press [E]: Harvest Mature Crops";
                }
                else if (string.IsNullOrEmpty(_targetCrop.plantedCropId))
                {
                    bool hasSeed = (InventorySystem.Instance != null) && (InventorySystem.Instance.HasItem("seed_wheat", 1) || InventorySystem.Instance.HasItem("seed_berry", 1));
                    CurrentPrompt = hasSeed ? "Press [E]: Plant Seeds in Soil" : "Requires Seeds (Wheat or Berry) to Plant";
                }
                else if (_targetCrop.moisture < 50f)
                {
                    CurrentPrompt = $"Press [E]: Water Dry Crops (Moisture {_targetCrop.moisture:F0}%)";
                }
                else
                {
                    CurrentPrompt = $"Crops Growing: {_targetCrop.plantedCropId} (Stage {_targetCrop.growthStage + 1}/3)";
                }
            }
            else if (_targetCollector != null)
            {
                CurrentPrompt = $"Press [E]: Drink Clean Rainwater ({_targetCollector.currentWater:F0}L)";
            }
            else if (_targetDoor != null)
            {
                CurrentPrompt = _targetDoor.isOpen ? "Press [E]: Close Door" : "Press [E]: Open Door";
            }
            else if (_targetResource != null)
            {
                if (_targetResource.harvestType == HarvestType.Tree)
                {
                    CurrentPrompt = activeItem != null && activeItem.toolType == ToolType.Axe
                        ? "Press [E] or Left Click: Chop Palm Tree"
                        : "Requires Axe: Chop Palm Tree";
                }
                else if (_targetResource.harvestType == HarvestType.RockOrOre)
                {
                    CurrentPrompt = activeItem != null && activeItem.toolType == ToolType.Pickaxe
                        ? "Press [E] or Left Click: Mine Mineral Node"
                        : "Requires Pickaxe: Mine Mineral Node";
                }
                else if (_targetResource.harvestType == HarvestType.BushBerry)
                {
                    CurrentPrompt = "Press [E]: Harvest Wild Berries & Fiber";
                }
                else
                {
                    CurrentPrompt = "Press [E]: Pick Up";
                }
            }
            else if (_isNearCampfire)
            {
                bool hasFish = (InventorySystem.Instance != null) && InventorySystem.Instance.HasItem("raw_fish", 1);
                CurrentPrompt = hasFish ? "Press [E]: Roast Fresh Fish over Fire" : "Campfire Pit: Place Raw Fish to cook";
            }
            else if (_isNearWorkbench)
            {
                CurrentPrompt = "Press [C] or [K]: Open Crafting Workbench";
            }
            else if (_isNearWater)
            {
                if (activeItem != null && activeItem.toolType == ToolType.FishingRod)
                {
                    CurrentPrompt = "Press [Space] or Left Click: Cast Fishing Line";
                }
                else
                {
                    CurrentPrompt = "Equip Bamboo Fishing Rod (Press 2) to fish";
                }
            }
        }

        private void HandleInput()
        {
            if (Input.GetKeyDown(KeyCode.E))
            {
                if (_targetBoat != null)
                {
                    _targetBoat.BoardPlayer();
                }
                else if (_targetScavenge != null)
                {
                    _targetScavenge.TryScavenge();
                }
                else if (_targetChest != null)
                {
                    _targetChest.ToggleChest();
                    if (SurvivalHUD.Instance != null)
                    {
                        SurvivalHUD.Instance.SetActiveChest(_targetChest.isOpen ? _targetChest : null);
                    }
                }
                else if (_targetCrop != null)
                {
                    if (_targetCrop.growthStage == 2)
                    {
                        _targetCrop.TryHarvest();
                    }
                    else if (string.IsNullOrEmpty(_targetCrop.plantedCropId))
                    {
                        var inv = InventorySystem.Instance;
                        if (inv != null)
                        {
                            if (inv.HasItem("seed_berry", 1))
                            {
                                inv.RemoveItem("seed_berry", 1);
                                _targetCrop.TryPlant("seed_berry");
                            }
                            else if (inv.HasItem("seed_wheat", 1))
                            {
                                inv.RemoveItem("seed_wheat", 1);
                                _targetCrop.TryPlant("seed_wheat");
                            }
                        }
                    }
                    else
                    {
                        _targetCrop.TryWater();
                    }
                }
                else if (_targetCollector != null)
                {
                    _targetCollector.TryDrinkOrFillFlask();
                }
                else if (_targetDoor != null)
                {
                    _targetDoor.ToggleDoor();
                }
                else if (_targetResource != null)
                {
                    var activeSlot = InventorySystem.Instance != null ? InventorySystem.Instance.ActiveSlot : null;
                    var activeItem = activeSlot != null && !activeSlot.IsEmpty && ItemDatabase.Instance != null
                        ? ItemDatabase.Instance.GetItem(activeSlot.itemId)
                        : null;

                    ToolType tool = activeItem != null ? activeItem.toolType : ToolType.None;
                    _targetResource.TryHarvest(tool, _targetResource.transform.position);
                }
                else if (_isNearCampfire)
                {
                    CookFishAtCampfire();
                }
            }
        }

        private void CookFishAtCampfire()
        {
            if (InventorySystem.Instance != null && InventorySystem.Instance.HasItem("raw_fish", 1))
            {
                InventorySystem.Instance.RemoveItem("raw_fish", 1);
                InventorySystem.Instance.AddItem("cooked_fish", 1);
                if (SurvivalHUD.Instance != null)
                {
                    SurvivalHUD.Instance.ShowToast("Cooked 1 Raw Fish into delicious Roasted Fish (+35 Hunger)!");
                }
                Debug.Log("[Survival] Cooked 1 Raw Fish into delicious Roasted Fish!");
            }
            else
            {
                if (SurvivalHUD.Instance != null)
                {
                    SurvivalHUD.Instance.ShowToast("No raw fish to cook. Catch fish first using Fishing Rod!");
                }
            }
        }
    }
}
