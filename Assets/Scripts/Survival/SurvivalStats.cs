using System;
using UnityEngine;
using IslandSurvival.Inventory;

namespace IslandSurvival.Survival
{
    public class SurvivalStats : MonoBehaviour
    {
        public static SurvivalStats Instance { get; private set; }

        [Header("Current Stats")]
        [SerializeField] private float _health = 100f;
        [SerializeField] private float _hunger = 100f;
        [SerializeField] private float _thirst = 100f;
        [SerializeField] private float _stamina = 100f;

        [Header("Max Stats")]
        public float maxHealth = 100f;
        public float maxHunger = 100f;
        public float maxThirst = 100f;
        public float maxStamina = 100f;

        [Header("Depletion Rates (per second)")]
        public float hungerDecayRate = 0.28f;
        public float thirstDecayRate = 0.45f;
        public float staminaSprintCost = 15f;
        public float staminaRegenRate = 18f;
        public float starvationDamageRate = 2.5f;

        public event Action OnStatsChanged;

        public float Health => _health;
        public float Hunger => _hunger;
        public float Thirst => _thirst;
        public float Stamina => _stamina;

        public bool IsExhausted => _stamina <= 5f;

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
            float dt = Time.deltaTime;

            // Natural hunger and thirst decay
            _hunger = Mathf.Max(0f, _hunger - hungerDecayRate * dt);
            _thirst = Mathf.Max(0f, _thirst - thirstDecayRate * dt);

            // Health penalty if starving or dehydrated
            if (_hunger <= 0.01f || _thirst <= 0.01f)
            {
                TakeDamage(starvationDamageRate * dt);
            }
            else if (_hunger > 75f && _thirst > 75f && _health < maxHealth)
            {
                // Slow health regeneration when well fed and hydrated
                _health = Mathf.Min(maxHealth, _health + 1.2f * dt);
            }

            OnStatsChanged?.Invoke();
        }

        public bool ConsumeStamina(float amount)
        {
            if (_stamina >= amount)
            {
                _stamina = Mathf.Max(0f, _stamina - amount);
                OnStatsChanged?.Invoke();
                return true;
            }
            return false;
        }

        public void RegenerateStamina(float dt)
        {
            if (_stamina < maxStamina)
            {
                _stamina = Mathf.Min(maxStamina, _stamina + staminaRegenRate * dt);
                OnStatsChanged?.Invoke();
            }
        }

        public void TakeDamage(float dmg)
        {
            _health = Mathf.Max(0f, _health - dmg);
            OnStatsChanged?.Invoke();

            if (_health <= 0f)
            {
                OnPlayerFaint();
            }
        }

        public void Heal(float amount)
        {
            _health = Mathf.Min(maxHealth, _health + amount);
            OnStatsChanged?.Invoke();
        }

        public bool ConsumeItem(string itemId)
        {
            var db = ItemDatabase.Instance;
            if (db == null) return false;

            var entry = db.GetItem(itemId);
            if (entry == null || entry.itemType != ItemType.Consumable) return false;

            if (InventorySystem.Instance.RemoveItem(itemId, 1))
            {
                _hunger = Mathf.Clamp(_hunger + entry.hungerRestore, 0f, maxHunger);
                _thirst = Mathf.Clamp(_thirst + entry.thirstRestore, 0f, maxThirst);
                _health = Mathf.Clamp(_health + entry.healthRestore, 0f, maxHealth);
                _stamina = Mathf.Clamp(_stamina + entry.staminaRestore, 0f, maxStamina);
                OnStatsChanged?.Invoke();
                return true;
            }
            return false;
        }

        private void OnPlayerFaint()
        {
            Debug.Log("[Survival] Player passed out from exhaustion. Waking up at Starting Beach campfire...");
            _health = 50f;
            _hunger = 40f;
            _thirst = 40f;
            _stamina = 80f;

            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                // Starting Beach spawn coordinates
                player.transform.position = new Vector3(-40f, 15.6f, -255f);
            }
        }
    }
}
