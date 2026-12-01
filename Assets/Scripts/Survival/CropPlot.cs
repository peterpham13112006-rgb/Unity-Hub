using UnityEngine;
using IslandSurvival.Inventory;
using IslandSurvival.Environment;

namespace IslandSurvival.Survival
{
    public class CropPlot : MonoBehaviour
    {
        [Header("Crop State")]
        public string plantedCropId = ""; // "seed_wheat", "seed_berry"
        public int growthStage = 0;       // 0: Seed, 1: Sprout, 2: Mature
        public float growthProgress = 0f;
        public float stageDuration = 35.0f; // 35 seconds per stage
        public float moisture = 100f;       // 0 to 100%

        [Header("Prefabs / Child Meshes")]
        public GameObject sproutMesh;
        public GameObject matureMesh;

        private void Start()
        {
            UpdateVisuals();
        }

        private void Update()
        {
            // If it is raining, soil stays 100% watered!
            if (WeatherSystem.Instance != null && WeatherSystem.Instance.IsRaining)
            {
                moisture = 100f;
            }
            else
            {
                moisture = Mathf.Max(0f, moisture - Time.deltaTime * 0.45f);
            }

            // Only grow if planted and soil has moisture
            if (!string.IsNullOrEmpty(plantedCropId) && growthStage < 2 && moisture > 5f)
            {
                growthProgress += Time.deltaTime;
                if (growthProgress >= stageDuration)
                {
                    growthProgress = 0f;
                    growthStage++;
                    UpdateVisuals();
                }
            }
        }

        public bool TryPlant(string seedId)
        {
            if (!string.IsNullOrEmpty(plantedCropId)) return false;

            plantedCropId = seedId;
            growthStage = 0;
            growthProgress = 0f;
            moisture = 100f;
            UpdateVisuals();
            return true;
        }

        public bool TryWater()
        {
            if (moisture >= 95f) return false;
            moisture = 100f;
            Debug.Log("[Farming] Garden plot watered!");
            return true;
        }

        public bool TryHarvest()
        {
            if (growthStage < 2) return false;

            var inv = InventorySystem.Instance;
            if (inv != null)
            {
                if (plantedCropId.Contains("berry"))
                {
                    inv.AddItem("berry", 3);
                    inv.AddItem("seed_berry", 1);
                }
                else
                {
                    inv.AddItem("fiber", 4);
                    inv.AddItem("seed_wheat", 2);
                }
            }

            // Reset plot
            plantedCropId = "";
            growthStage = 0;
            growthProgress = 0f;
            UpdateVisuals();
            Debug.Log("[Farming] Harvested fresh crops!");
            return true;
        }

        public void UpdateVisuals()
        {
            if (sproutMesh != null) sproutMesh.SetActive(growthStage == 1);
            if (matureMesh != null) matureMesh.SetActive(growthStage == 2);
        }
    }
}
