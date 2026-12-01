using System;
using System.Collections.Generic;
using UnityEngine;
using IslandSurvival.Inventory;

namespace IslandSurvival.Survival
{
    [System.Serializable]
    public class CraftingRecipe
    {
        public string resultItemId;
        public int resultAmount = 1;
        public string displayName;
        public List<Ingredient> ingredients = new List<Ingredient>();
        public bool requiresWorkbench = false;

        [System.Serializable]
        public class Ingredient
        {
            public string itemId;
            public int amount;
        }
    }

    public class CraftingSystem : MonoBehaviour
    {
        public static CraftingSystem Instance { get; private set; }

        public List<CraftingRecipe> recipes = new List<CraftingRecipe>();
        public AudioClip sfxCraftSuccess;

        public event Action OnRecipesUpdated;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            InitializeDefaultRecipes();
        }

        private void InitializeDefaultRecipes()
        {
            if (recipes.Count > 0) return;

            recipes.Add(new CraftingRecipe
            {
                resultItemId = "axe",
                resultAmount = 1,
                displayName = "Survival Axe",
                ingredients = new List<CraftingRecipe.Ingredient>
                {
                    new CraftingRecipe.Ingredient { itemId = "wood", amount = 4 },
                    new CraftingRecipe.Ingredient { itemId = "stone", amount = 3 }
                }
            });

            recipes.Add(new CraftingRecipe
            {
                resultItemId = "pickaxe",
                resultAmount = 1,
                displayName = "Miner's Pickaxe",
                ingredients = new List<CraftingRecipe.Ingredient>
                {
                    new CraftingRecipe.Ingredient { itemId = "wood", amount = 4 },
                    new CraftingRecipe.Ingredient { itemId = "stone", amount = 4 }
                }
            });

            recipes.Add(new CraftingRecipe
            {
                resultItemId = "fishing_rod",
                resultAmount = 1,
                displayName = "Bamboo Fishing Rod",
                ingredients = new List<CraftingRecipe.Ingredient>
                {
                    new CraftingRecipe.Ingredient { itemId = "wood", amount = 3 },
                    new CraftingRecipe.Ingredient { itemId = "fiber", amount = 4 }
                }
            });

            recipes.Add(new CraftingRecipe
            {
                resultItemId = "torch",
                resultAmount = 1,
                displayName = "Survival Torch",
                ingredients = new List<CraftingRecipe.Ingredient>
                {
                    new CraftingRecipe.Ingredient { itemId = "wood", amount = 1 },
                    new CraftingRecipe.Ingredient { itemId = "fiber", amount = 2 }
                }
            });

            recipes.Add(new CraftingRecipe
            {
                resultItemId = "campfire",
                resultAmount = 1,
                displayName = "Campfire Pit",
                ingredients = new List<CraftingRecipe.Ingredient>
                {
                    new CraftingRecipe.Ingredient { itemId = "wood", amount = 6 },
                    new CraftingRecipe.Ingredient { itemId = "stone", amount = 8 }
                }
            });

            recipes.Add(new CraftingRecipe
            {
                resultItemId = "shelter",
                resultAmount = 1,
                displayName = "Tropical Hut Shelter",
                requiresWorkbench = true,
                ingredients = new List<CraftingRecipe.Ingredient>
                {
                    new CraftingRecipe.Ingredient { itemId = "wood", amount = 16 },
                    new CraftingRecipe.Ingredient { itemId = "fiber", amount = 12 }
                }
            });

            recipes.Add(new CraftingRecipe
            {
                resultItemId = "workbench",
                resultAmount = 1,
                displayName = "Crafting Workbench",
                ingredients = new List<CraftingRecipe.Ingredient>
                {
                    new CraftingRecipe.Ingredient { itemId = "wood", amount = 10 },
                    new CraftingRecipe.Ingredient { itemId = "stone", amount = 4 }
                }
            });

            recipes.Add(new CraftingRecipe
            {
                resultItemId = "water_flask",
                resultAmount = 1,
                displayName = "Freshwater Flask",
                ingredients = new List<CraftingRecipe.Ingredient>
                {
                    new CraftingRecipe.Ingredient { itemId = "coconut", amount = 2 },
                    new CraftingRecipe.Ingredient { itemId = "fiber", amount = 3 }
                }
            });
        }

        public bool CanCraft(CraftingRecipe recipe, bool nearWorkbench)
        {
            if (recipe == null) return false;
            if (recipe.requiresWorkbench && !nearWorkbench) return false;

            var inv = InventorySystem.Instance;
            if (inv == null) return false;

            foreach (var ing in recipe.ingredients)
            {
                if (!inv.HasItem(ing.itemId, ing.amount))
                {
                    return false;
                }
            }
            return true;
        }

        public bool TryCraft(CraftingRecipe recipe, bool nearWorkbench)
        {
            if (!CanCraft(recipe, nearWorkbench)) return false;

            var inv = InventorySystem.Instance;
            foreach (var ing in recipe.ingredients)
            {
                inv.RemoveItem(ing.itemId, ing.amount);
            }

            inv.AddItem(recipe.resultItemId, recipe.resultAmount);

            if (sfxCraftSuccess != null && UnityEngine.Camera.main != null)
            {
                AudioSource.PlayClipAtPoint(sfxCraftSuccess, UnityEngine.Camera.main.transform.position, 0.8f);
            }

            Debug.Log($"[Crafting] Successfully crafted {recipe.displayName}!");
            return true;
        }
    }
}
