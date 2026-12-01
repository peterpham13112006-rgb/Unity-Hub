using System;
using UnityEngine;

namespace IslandSurvival.Inventory
{
    public enum ItemType
    {
        Resource,
        Tool,
        Consumable,
        Placeable
    }

    public enum ToolType
    {
        None,
        Axe,
        Pickaxe,
        FishingRod,
        Weapon,
        Torch
    }

    [System.Serializable]
    public class ItemEntry
    {
        public string id;
        public string displayName;
        public string description;
        public ItemType itemType;
        public ToolType toolType;
        public int maxStack = 64;
        public Sprite icon;
        public GameObject worldPrefab;
        public GameObject heldPrefab;

        [Header("Consumable Stats")]
        public float healthRestore;
        public float hungerRestore;
        public float thirstRestore;
        public float staminaRestore;

        [Header("Placeable")]
        public GameObject placeablePrefab;
    }

    [System.Serializable]
    public class InventorySlot
    {
        public string itemId;
        public int count;

        public bool IsEmpty => string.IsNullOrEmpty(itemId) || count <= 0;

        public InventorySlot()
        {
            itemId = string.Empty;
            count = 0;
        }

        public InventorySlot(string id, int amount)
        {
            itemId = id;
            count = amount;
        }

        public void Clear()
        {
            itemId = string.Empty;
            count = 0;
        }
    }
}
