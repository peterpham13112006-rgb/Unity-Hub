using System;
using System.Collections.Generic;
using UnityEngine;
using IslandSurvival.Inventory;
using IslandSurvival.Survival;

namespace IslandSurvival.Building
{
    [Serializable]
    public class BuildableItem
    {
        public string id;
        public string displayName;
        public string prefabResourcePath;
        public int woodCost;
        public int stoneCost;
        public int fiberCost;
    }

    public class BuildingSystem : MonoBehaviour
    {
        public static BuildingSystem Instance { get; private set; }

        public LayerMask buildableLayer = ~0;
        public float maxBuildDistance = 10.0f;
        public Material ghostValidMaterial;
        public Material ghostInvalidMaterial;

        public List<BuildableItem> buildables = new List<BuildableItem>();

        private GameObject _ghostInstance;
        private BuildableItem _currentBuildable;
        private float _currentRotY = 0f;
        private bool _canPlaceCurrent;

        public bool IsBuildingMode => _currentBuildable != null;
        public BuildableItem CurrentBuildable => _currentBuildable;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            CreateDefaultGhostMaterials();
            InitializeBuildables();
        }

        private void CreateDefaultGhostMaterials()
        {
            if (ghostValidMaterial == null)
            {
                ghostValidMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                ghostValidMaterial.color = new Color(0.2f, 0.9f, 0.35f, 0.50f);
            }
            if (ghostInvalidMaterial == null)
            {
                ghostInvalidMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                ghostInvalidMaterial.color = new Color(0.95f, 0.2f, 0.2f, 0.50f);
            }
        }

        private void InitializeBuildables()
        {
            if (buildables.Count > 0) return;

            // 1. Modular Architecture
            buildables.Add(new BuildableItem { id = "foundation", displayName = "Wood Foundation (4x4m)", prefabResourcePath = "Art/Buildings/Modular_Foundation_Wood", woodCost = 6, stoneCost = 2 });
            buildables.Add(new BuildableItem { id = "wall", displayName = "Timber Wall", prefabResourcePath = "Art/Buildings/Modular_Wall_Wood", woodCost = 4 });
            buildables.Add(new BuildableItem { id = "doorway", displayName = "Doorway & Hinged Door", prefabResourcePath = "Art/Buildings/Modular_Doorway_Wood", woodCost = 5 });
            buildables.Add(new BuildableItem { id = "roof", displayName = "Gable Roof Panel", prefabResourcePath = "Art/Buildings/Modular_Roof_Wood", woodCost = 4, fiberCost = 2 });
            buildables.Add(new BuildableItem { id = "stairs", displayName = "Wood Stairs", prefabResourcePath = "Art/Buildings/Modular_Stairs_Wood", woodCost = 4 });
            buildables.Add(new BuildableItem { id = "fence", displayName = "Perimeter Fence", prefabResourcePath = "Art/Buildings/Modular_Fence_Wood", woodCost = 2 });

            // 2. Functional Structures
            buildables.Add(new BuildableItem { id = "campfire", displayName = "Campfire Cooking Pit", prefabResourcePath = "Art/Props/CampfireCookingPit", woodCost = 6, stoneCost = 8 });
            buildables.Add(new BuildableItem { id = "storage_chest", displayName = "Storage Chest (16 Slots)", prefabResourcePath = "Art/Props/StorageChest_Base", woodCost = 8, stoneCost = 2 });
            buildables.Add(new BuildableItem { id = "rain_collector", displayName = "Rainwater Collector", prefabResourcePath = "Art/Props/RainwaterCollector", woodCost = 8, fiberCost = 6 });
            buildables.Add(new BuildableItem { id = "farm_plot", displayName = "Tilled Garden Plot", prefabResourcePath = "Art/Props/FarmingPlot_Base", woodCost = 4, stoneCost = 4 });
            buildables.Add(new BuildableItem { id = "shelter_hut", displayName = "Tropical Hut Shelter", prefabResourcePath = "Art/Buildings/BuildShelter_TropicalHut", woodCost = 16, fiberCost = 12 });
            buildables.Add(new BuildableItem { id = "workbench", displayName = "Crafting Workbench", prefabResourcePath = "Art/Props/CraftingWorkbench", woodCost = 10, stoneCost = 4 });
        }

        private void Update()
        {
            if (IsBuildingMode)
            {
                // Rotate with [R]
                if (Input.GetKeyDown(KeyCode.R))
                {
                    _currentRotY = (_currentRotY + 45f) % 360f;
                }

                UpdateGhostPosition();

                // Left click to place
                if (Input.GetMouseButtonDown(0) && _canPlaceCurrent)
                {
                    PlaceStructure();
                }

                // Right click or [Q] to cancel building
                if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Q))
                {
                    CancelBuilding();
                }
            }
        }

        public void StartBuilding(BuildableItem item)
        {
            CancelBuilding();
            _currentBuildable = item;
            _currentRotY = 0f;

            if (!string.IsNullOrEmpty(item.prefabResourcePath))
            {
                var prefab = Resources.Load<GameObject>(item.prefabResourcePath);
                if (prefab != null)
                {
                    _ghostInstance = Instantiate(prefab);
                    _ghostInstance.name = "BuildGhost_" + item.id;
                    foreach (var c in _ghostInstance.GetComponentsInChildren<Collider>())
                    {
                        c.enabled = false;
                    }
                }
            }
        }

        public void CancelBuilding()
        {
            _currentBuildable = null;
            if (_ghostInstance != null)
            {
                Destroy(_ghostInstance);
                _ghostInstance = null;
            }
        }

        private void UpdateGhostPosition()
        {
            if (_ghostInstance == null || UnityEngine.Camera.main == null) return;

            Ray ray = UnityEngine.Camera.main.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 100f, buildableLayer))
            {
                Vector3 targetPos = hit.point;
                _ghostInstance.transform.position = targetPos;
                _ghostInstance.transform.rotation = Quaternion.Euler(0f, _currentRotY, 0f);

                // Placement check: slope < 28 degrees, above sea level Y=14.0m
                float slope = Vector3.Angle(hit.normal, Vector3.up);
                bool affordable = HasResourcesFor(_currentBuildable);
                _canPlaceCurrent = (slope < 28f) && (targetPos.y >= 13.9f) && affordable;

                Material mat = _canPlaceCurrent ? ghostValidMaterial : ghostInvalidMaterial;
                foreach (var r in _ghostInstance.GetComponentsInChildren<Renderer>())
                {
                    r.material = mat;
                }
            }
        }

        private bool HasResourcesFor(BuildableItem item)
        {
            if (item == null) return false;
            var inv = InventorySystem.Instance;
            if (inv == null) return true;

            if (item.woodCost > 0 && !inv.HasItem("wood", item.woodCost)) return false;
            if (item.stoneCost > 0 && !inv.HasItem("stone", item.stoneCost)) return false;
            if (item.fiberCost > 0 && !inv.HasItem("fiber", item.fiberCost)) return false;
            return true;
        }

        private void PlaceStructure()
        {
            if (_ghostInstance == null || !_canPlaceCurrent || _currentBuildable == null) return;

            var inv = InventorySystem.Instance;
            if (inv != null)
            {
                if (_currentBuildable.woodCost > 0) inv.RemoveItem("wood", _currentBuildable.woodCost);
                if (_currentBuildable.stoneCost > 0) inv.RemoveItem("stone", _currentBuildable.stoneCost);
                if (_currentBuildable.fiberCost > 0) inv.RemoveItem("fiber", _currentBuildable.fiberCost);
            }

            Vector3 pos = _ghostInstance.transform.position;
            Quaternion rot = _ghostInstance.transform.rotation;

            var original = Resources.Load<GameObject>(_currentBuildable.prefabResourcePath);
            if (original != null)
            {
                var built = Instantiate(original, pos, rot);
                built.name = $"Built_{_currentBuildable.id}";
                foreach (var c in built.GetComponentsInChildren<Collider>())
                {
                    c.enabled = true;
                }

                // If placing a crop plot, attach CropPlot script
                if (_currentBuildable.id == "farm_plot")
                {
                    built.AddComponent<CropPlot>();
                }
                // If placing a storage chest, attach StorageChest script
                else if (_currentBuildable.id == "storage_chest")
                {
                    built.AddComponent<StorageChest>();
                }
                // If placing a rain collector, attach RainCollector script
                else if (_currentBuildable.id == "rain_collector")
                {
                    built.AddComponent<RainCollector>();
                }
                // If placing a doorway, attach DoorController
                else if (_currentBuildable.id == "doorway")
                {
                    built.AddComponent<DoorController>();
                }

                Debug.Log($"[Building] Constructed {_currentBuildable.displayName} at {pos}!");
            }

            // Keep building mode active if player still has resources
            if (!HasResourcesFor(_currentBuildable))
            {
                CancelBuilding();
            }
        }
    }
}
