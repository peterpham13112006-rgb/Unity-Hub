using System.Collections.Generic;
using UnityEngine;
using IslandSurvival.Inventory;
using IslandSurvival.UI;

namespace IslandSurvival.Interaction
{
    public class ScavengeContainer : MonoBehaviour
    {
        [Header("Container Info")]
        public string containerName = "Washed-up Cargo Crate";
        public bool isSearched = false;
        public bool isTreasureChest = false;

        [System.Serializable]
        public struct LootEntry
        {
            public string itemId;
            public int minCount;
            public int maxCount;
        }

        [Header("Loot Table")]
        public List<LootEntry> lootTable = new List<LootEntry>();

        [Header("Audio")]
        public AudioClip sfxOpen;

        private void Awake()
        {
            if (lootTable.Count == 0)
            {
                SetupDefaultLoot();
            }
        }

        private void SetupDefaultLoot()
        {
            if (isTreasureChest)
            {
                containerName = "Sunken Pirate Chest";
                lootTable.Add(new LootEntry { itemId = "crystal", minCount = 2, maxCount = 4 });
                lootTable.Add(new LootEntry { itemId = "iron_ore", minCount = 3, maxCount = 6 });
                lootTable.Add(new LootEntry { itemId = "sunstone", minCount = 1, maxCount = 2 });
            }
            else if (name.Contains("Barrel"))
            {
                containerName = "Drifted Supply Barrel";
                lootTable.Add(new LootEntry { itemId = "coconut", minCount = 2, maxCount = 3 });
                lootTable.Add(new LootEntry { itemId = "worm_bait", minCount = 3, maxCount = 6 });
                lootTable.Add(new LootEntry { itemId = "seed_wheat", minCount = 2, maxCount = 4 });
            }
            else
            {
                containerName = "Washed-up Cargo Crate";
                lootTable.Add(new LootEntry { itemId = "wood", minCount = 4, maxCount = 6 });
                lootTable.Add(new LootEntry { itemId = "fiber", minCount = 3, maxCount = 5 });
                lootTable.Add(new LootEntry { itemId = "stone", minCount = 2, maxCount = 4 });
                lootTable.Add(new LootEntry { itemId = "seed_berry", minCount = 1, maxCount = 2 });
            }
        }

        public bool TryScavenge()
        {
            if (isSearched)
            {
                if (SurvivalHUD.Instance != null)
                {
                    SurvivalHUD.Instance.ShowToast($"{containerName} is already empty.");
                }
                return false;
            }

            var inv = InventorySystem.Instance;
            if (inv == null) return false;

            isSearched = true;
            string scavengeSummary = "";

            foreach (var loot in lootTable)
            {
                int count = Random.Range(loot.minCount, loot.maxCount + 1);
                if (count > 0 && inv.AddItem(loot.itemId, count))
                {
                    scavengeSummary += $"{count}x {loot.itemId} ";
                }
            }

            if (SurvivalHUD.Instance != null)
            {
                SurvivalHUD.Instance.ShowToast($"Salvaged {containerName}: {scavengeSummary}");
            }

            // Animate or slightly tilt container to show it's opened/looted
            transform.Rotate(Vector3.up, 12f);
            transform.position += Vector3.down * 0.08f;

            Debug.Log($"[Scavenge] Successfully looted {containerName}: {scavengeSummary}");
            return true;
        }
    }
}
