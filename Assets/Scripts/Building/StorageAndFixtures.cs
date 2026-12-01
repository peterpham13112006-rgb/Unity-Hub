using System.Collections.Generic;
using UnityEngine;
using IslandSurvival.Inventory;
using IslandSurvival.Survival;
using IslandSurvival.Environment;

namespace IslandSurvival.Building
{
    public class RainCollector : MonoBehaviour
    {
        public float currentWater = 25f;
        public float maxWater = 100f;
        public float fillRateRain = 8.0f; // Liters per second during rain

        private void Update()
        {
            if (WeatherSystem.Instance != null && WeatherSystem.Instance.IsRaining)
            {
                currentWater = Mathf.Min(maxWater, currentWater + fillRateRain * Time.deltaTime);
            }
        }

        public bool TryDrinkOrFillFlask()
        {
            if (currentWater < 10f) return false;

            var stats = SurvivalStats.Instance;
            if (stats != null)
            {
                stats.Heal(5f);
                currentWater -= 15f;
                Debug.Log($"[RainCollector] Drank pure fresh rainwater! ({currentWater:F1}L remaining)");
                return true;
            }
            return false;
        }
    }

    public class StorageChest : MonoBehaviour
    {
        public const int ChestSlotCount = 16;
        public InventorySlot[] slots;
        public Transform lidTransform;
        public bool isOpen = false;

        private void Awake()
        {
            slots = new InventorySlot[ChestSlotCount];
            for (int i = 0; i < ChestSlotCount; i++)
            {
                slots[i] = new InventorySlot();
            }
        }

        public void ToggleChest()
        {
            isOpen = !isOpen;
            if (lidTransform != null)
            {
                lidTransform.localRotation = Quaternion.Euler(isOpen ? -75f : 0f, 0f, 0f);
            }
        }
    }

    public class DoorController : MonoBehaviour
    {
        public Transform doorHinge;
        public bool isOpen = false;
        public float openAngle = 90.0f;

        public void ToggleDoor()
        {
            isOpen = !isOpen;
            if (doorHinge != null)
            {
                doorHinge.localRotation = Quaternion.Euler(0f, isOpen ? openAngle : 0f, 0f);
            }
        }
    }
}
