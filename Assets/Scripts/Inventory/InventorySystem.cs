using System;
using System.Collections.Generic;
using UnityEngine;

namespace IslandSurvival.Inventory
{
    public class InventorySystem : MonoBehaviour
    {
        public static InventorySystem Instance { get; private set; }

        public const int HotbarSlotCount = 8;
        public const int MainSlotCount = 16;
        public const int TotalSlotCount = HotbarSlotCount + MainSlotCount;

        [SerializeField] private InventorySlot[] _slots;
        [SerializeField] private int _activeHotbarIndex = 0;

        public event Action OnInventoryChanged;
        public event Action<int, InventorySlot> OnActiveSlotChanged;

        public int ActiveHotbarIndex => _activeHotbarIndex;
        public InventorySlot ActiveSlot => _slots[_activeHotbarIndex];

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _slots = new InventorySlot[TotalSlotCount];
            for (int i = 0; i < TotalSlotCount; i++)
            {
                _slots[i] = new InventorySlot();
            }

            // Provide starting castaway equipment: Survival Axe, Bamboo Fishing Rod, Survival Torch, Coconuts, Worm Bait
            AddItem("axe", 1);
            AddItem("fishing_rod", 1);
            AddItem("torch", 1);
            AddItem("coconut", 5);
            AddItem("worm_bait", 5);
        }

        private void Update()
        {
            // Hotbar number key switching 1..8
            for (int i = 0; i < HotbarSlotCount; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    SetActiveSlot(i);
                    break;
                }
            }

            // The camera exclusively owns mouse-wheel input. Gear changes use
            // number keys or hotbar clicks, so zooming never changes the held item.
        }

        public void SetActiveSlot(int index)
        {
            if (index < 0 || index >= HotbarSlotCount) return;
            _activeHotbarIndex = index;
            OnActiveSlotChanged?.Invoke(_activeHotbarIndex, _slots[_activeHotbarIndex]);
        }

        public bool AddItem(string itemId, int amount)
        {
            if (string.IsNullOrEmpty(itemId) || amount <= 0) return false;

            var db = ItemDatabase.Instance;
            var entry = db != null ? db.GetItem(itemId) : null;
            int maxStack = entry != null ? entry.maxStack : 64;

            int remaining = amount;

            // 1. Stack into existing slots
            for (int i = 0; i < TotalSlotCount; i++)
            {
                if (_slots[i].itemId == itemId && _slots[i].count < maxStack)
                {
                    int space = maxStack - _slots[i].count;
                    int add = Mathf.Min(space, remaining);
                    _slots[i].count += add;
                    remaining -= add;
                    if (remaining <= 0) break;
                }
            }

            // 2. Add into empty slots
            if (remaining > 0)
            {
                for (int i = 0; i < TotalSlotCount; i++)
                {
                    if (_slots[i].IsEmpty)
                    {
                        int add = Mathf.Min(maxStack, remaining);
                        _slots[i].itemId = itemId;
                        _slots[i].count = add;
                        remaining -= add;
                        if (remaining <= 0) break;
                    }
                }
            }

            OnInventoryChanged?.Invoke();
            OnActiveSlotChanged?.Invoke(_activeHotbarIndex, _slots[_activeHotbarIndex]);

            return remaining < amount;
        }

        public bool RemoveItem(string itemId, int amount)
        {
            if (GetItemCount(itemId) < amount) return false;

            int remaining = amount;
            for (int i = TotalSlotCount - 1; i >= 0; i--)
            {
                if (_slots[i].itemId == itemId)
                {
                    if (_slots[i].count <= remaining)
                    {
                        remaining -= _slots[i].count;
                        _slots[i].Clear();
                    }
                    else
                    {
                        _slots[i].count -= remaining;
                        remaining = 0;
                    }
                    if (remaining <= 0) break;
                }
            }

            OnInventoryChanged?.Invoke();
            OnActiveSlotChanged?.Invoke(_activeHotbarIndex, _slots[_activeHotbarIndex]);
            return true;
        }

        public int GetItemCount(string itemId)
        {
            int total = 0;
            for (int i = 0; i < TotalSlotCount; i++)
            {
                if (_slots[i].itemId == itemId)
                {
                    total += _slots[i].count;
                }
            }
            return total;
        }

        public bool HasItem(string itemId, int amount = 1)
        {
            return GetItemCount(itemId) >= amount;
        }

        public InventorySlot GetSlot(int index)
        {
            if (index < 0 || index >= TotalSlotCount) return null;
            return _slots[index];
        }

        public void SwapSlots(int fromIndex, int toIndex)
        {
            if (fromIndex < 0 || fromIndex >= TotalSlotCount || toIndex < 0 || toIndex >= TotalSlotCount) return;
            var temp = _slots[fromIndex];
            _slots[fromIndex] = _slots[toIndex];
            _slots[toIndex] = temp;

            OnInventoryChanged?.Invoke();
            OnActiveSlotChanged?.Invoke(_activeHotbarIndex, _slots[_activeHotbarIndex]);
        }
    }
}
