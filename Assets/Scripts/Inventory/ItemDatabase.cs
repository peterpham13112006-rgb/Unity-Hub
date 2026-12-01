using System.Collections.Generic;
using UnityEngine;

namespace IslandSurvival.Inventory
{
    public class ItemDatabase : MonoBehaviour
    {
        public static ItemDatabase Instance { get; private set; }

        public List<ItemEntry> items = new List<ItemEntry>();
        private readonly Dictionary<string, ItemEntry> _itemDict = new Dictionary<string, ItemEntry>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            InitializeDefaultItems();
            BuildDictionary();
        }

        private void BuildDictionary()
        {
            _itemDict.Clear();
            foreach (var it in items)
            {
                if (!string.IsNullOrEmpty(it.id))
                {
                    _itemDict[it.id] = it;
                }
            }
        }

        private void InitializeDefaultItems()
        {
            if (items.Count > 0) return;

            // 1. Resources
            items.Add(new ItemEntry
            {
                id = "wood",
                displayName = "Palm Wood",
                description = "Sturdy timber chopped from island coconut palms and driftwood.",
                itemType = ItemType.Resource,
                maxStack = 64
            });

            items.Add(new ItemEntry
            {
                id = "stone",
                displayName = "Granite Stone",
                description = "Dense island rock suitable for tool crafting and shelter foundations.",
                itemType = ItemType.Resource,
                maxStack = 64
            });

            items.Add(new ItemEntry
            {
                id = "fiber",
                displayName = "Plant Fiber",
                description = "Strong fibrous leaves and vines for crafting cordage and nets.",
                itemType = ItemType.Resource,
                maxStack = 64
            });

            items.Add(new ItemEntry
            {
                id = "iron_ore",
                displayName = "Iron Ore",
                description = "Raw iron mined from mountain crevices and subterranean cave veins.",
                itemType = ItemType.Resource,
                maxStack = 64
            });

            items.Add(new ItemEntry
            {
                id = "crystal",
                displayName = "Cyan Crystal",
                description = "A luminescent island gem that pulses with mysterious ancient energy.",
                itemType = ItemType.Resource,
                maxStack = 32
            });

            items.Add(new ItemEntry
            {
                id = "sunstone",
                displayName = "Sunstone Ore",
                description = "Radiant golden crystal mined from the high northern mountain peak.",
                itemType = ItemType.Resource,
                maxStack = 32
            });

            items.Add(new ItemEntry
            {
                id = "seashell",
                displayName = "Scallop Shell",
                description = "Polished sea shell collected along the warm beach shore.",
                itemType = ItemType.Resource,
                maxStack = 64
            });

            items.Add(new ItemEntry
            {
                id = "worm_bait",
                displayName = "Fishing Bait",
                description = "Worms dug up from damp coastal soil, attracts tropical fish.",
                itemType = ItemType.Resource,
                maxStack = 64
            });

            // 2. Consumables
            items.Add(new ItemEntry
            {
                id = "coconut",
                displayName = "Ripe Coconut",
                description = "Crack open to drink fresh water and eat sweet coconut meat.",
                itemType = ItemType.Consumable,
                maxStack = 16,
                hungerRestore = 15f,
                thirstRestore = 25f,
                healthRestore = 5f
            });

            items.Add(new ItemEntry
            {
                id = "berry",
                displayName = "Tropical Berries",
                description = "Juicy wild berries picked from jungle undergrowth.",
                itemType = ItemType.Consumable,
                maxStack = 32,
                hungerRestore = 10f,
                thirstRestore = 12f,
                healthRestore = 2f
            });

            items.Add(new ItemEntry
            {
                id = "raw_fish",
                displayName = "Raw Fish",
                description = "Freshly caught coastal fish. Cook over a campfire before eating.",
                itemType = ItemType.Consumable,
                maxStack = 16,
                hungerRestore = 12f,
                healthRestore = -5f
            });

            items.Add(new ItemEntry
            {
                id = "cooked_fish",
                displayName = "Roasted Fish",
                description = "Tender fish roasted over embers. Highly nutritious.",
                itemType = ItemType.Consumable,
                maxStack = 16,
                hungerRestore = 45f,
                healthRestore = 20f,
                staminaRestore = 30f
            });

            items.Add(new ItemEntry
            {
                id = "water_flask",
                displayName = "Freshwater Flask",
                description = "Quenches deep thirst. Refillable at the freshwater lake.",
                itemType = ItemType.Consumable,
                maxStack = 4,
                thirstRestore = 50f
            });

            // 3. Tools
            items.Add(new ItemEntry
            {
                id = "axe",
                displayName = "Survival Axe",
                description = "Essential survival tool for felling palms and harvesting timber.",
                itemType = ItemType.Tool,
                toolType = ToolType.Axe,
                maxStack = 1
            });

            items.Add(new ItemEntry
            {
                id = "pickaxe",
                displayName = "Miner's Pickaxe",
                description = "Breaks boulders, iron ore, and cave crystals with ease.",
                itemType = ItemType.Tool,
                toolType = ToolType.Pickaxe,
                maxStack = 1
            });

            items.Add(new ItemEntry
            {
                id = "fishing_rod",
                displayName = "Bamboo Fishing Rod",
                description = "Cast into the lagoon, ocean, or lake to catch fish.",
                itemType = ItemType.Tool,
                toolType = ToolType.FishingRod,
                maxStack = 1
            });

            items.Add(new ItemEntry
            {
                id = "torch",
                displayName = "Survival Torch",
                description = "Illuminates dark nights and caves with a warm flame glow.",
                itemType = ItemType.Tool,
                toolType = ToolType.Torch,
                maxStack = 1
            });

            // 4. Placeables / Buildings
            items.Add(new ItemEntry
            {
                id = "campfire",
                displayName = "Campfire Pit",
                description = "Provides warm light, deters wildlife, and cooks raw fish.",
                itemType = ItemType.Placeable,
                maxStack = 5
            });

            items.Add(new ItemEntry
            {
                id = "shelter",
                displayName = "Tropical Hut Shelter",
                description = "Restores stamina and provides shelter through stormy nights.",
                itemType = ItemType.Placeable,
                maxStack = 1
            });

            items.Add(new ItemEntry
            {
                id = "workbench",
                displayName = "Crafting Workbench",
                description = "Enables advanced survival recipes and tool upgrades.",
                itemType = ItemType.Placeable,
                maxStack = 2
            });

            LoadIcons();
        }

        private void LoadIcons()
        {
            foreach (var it in items)
            {
                if (it.icon == null)
                {
                    it.icon = Resources.Load<Sprite>($"UI/Icons/icon_{it.id}");
                }
            }
        }

        public ItemEntry GetItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_itemDict.TryGetValue(id, out var entry))
                return entry;
            return null;
        }
    }
}
