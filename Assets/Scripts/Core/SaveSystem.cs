using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using IslandSurvival.Inventory;
using IslandSurvival.Survival;
using IslandSurvival.Environment;

namespace IslandSurvival.Core
{
    [Serializable]
    public class SaveData
    {
        public string saveTimestamp;
        public float playerPosX;
        public float playerPosY;
        public float playerPosZ;
        public float playerRotY;

        public float health;
        public float hunger;
        public float thirst;
        public float stamina;

        public float timeOfDay;
        public int weatherType;

        public List<SlotSaveData> inventorySlots = new List<SlotSaveData>();
        public List<string> completedQuests = new List<string>();
        public string activeQuestId;
        public int activeQuestStep;

        public List<BuiltObjectSaveData> builtObjects = new List<BuiltObjectSaveData>();
        public List<CropSaveData> crops = new List<CropSaveData>();
    }

    [Serializable]
    public class SlotSaveData
    {
        public int slotIndex;
        public string itemId;
        public int count;
    }

    [Serializable]
    public class BuiltObjectSaveData
    {
        public string prefabId;
        public float posX, posY, posZ;
        public float rotY;
    }

    [Serializable]
    public class CropSaveData
    {
        public float posX, posY, posZ;
        public string seedId;
        public float growthProgress;
        public float moisture;
    }

    public static class SaveSystem
    {
        private static readonly string SaveFilePath = Path.Combine(Application.persistentDataPath, "IslandSurvival_SaveSlot1.json");

        public static bool SaveExists()
        {
            return File.Exists(SaveFilePath);
        }

        public static bool SaveGame()
        {
            try
            {
                var data = new SaveData
                {
                    saveTimestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                };

                // 1. Player Transform & Stats
                var player = GameObject.FindWithTag("Player");
                if (player != null)
                {
                    data.playerPosX = player.transform.position.x;
                    data.playerPosY = player.transform.position.y;
                    data.playerPosZ = player.transform.position.z;
                    data.playerRotY = player.transform.eulerAngles.y;
                }

                var stats = SurvivalStats.Instance;
                if (stats != null)
                {
                    data.health = stats.Health;
                    data.hunger = stats.Hunger;
                    data.thirst = stats.Thirst;
                    data.stamina = stats.Stamina;
                }

                // 2. Inventory
                var inv = InventorySystem.Instance;
                if (inv != null)
                {
                    for (int i = 0; i < InventorySystem.TotalSlotCount; i++)
                    {
                        var s = inv.GetSlot(i);
                        if (s != null && !s.IsEmpty)
                        {
                            data.inventorySlots.Add(new SlotSaveData
                            {
                                slotIndex = i,
                                itemId = s.itemId,
                                count = s.count
                            });
                        }
                    }
                }

                // 3. Environment & Weather
                var dn = DayNightCycle.Instance;
                if (dn != null) data.timeOfDay = dn.timeOfDay;

                var ws = WeatherSystem.Instance;
                if (ws != null) data.weatherType = (int)ws.CurrentWeather;

                // 4. Quests
                var qm = QuestManager.Instance;
                if (qm != null)
                {
                    data.activeQuestId = qm.ActiveQuestId;
                    data.activeQuestStep = qm.ActiveQuestStep;
                    data.completedQuests = new List<string>(qm.CompletedQuests);
                }

                // Serialize to JSON
                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(SaveFilePath, json);
                Debug.Log($"[SaveSystem] Game saved successfully to: {SaveFilePath}");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystem] Failed to save game: {ex}");
                return false;
            }
        }

        public static bool LoadGame()
        {
            try
            {
                if (!SaveExists())
                {
                    Debug.LogWarning("[SaveSystem] No save file found.");
                    return false;
                }

                string json = File.ReadAllText(SaveFilePath);
                var data = JsonUtility.FromJson<SaveData>(json);
                if (data == null) return false;

                // 1. Restore Player Transform
                var player = GameObject.FindWithTag("Player");
                if (player != null)
                {
                    var cc = player.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    player.transform.position = new Vector3(data.playerPosX, data.playerPosY, data.playerPosZ);
                    player.transform.rotation = Quaternion.Euler(0f, data.playerRotY, 0f);
                    if (cc != null) cc.enabled = true;
                }

                // 2. Restore Survival Stats
                var stats = SurvivalStats.Instance;
                if (stats != null)
                {
                    stats.Heal(data.health - stats.Health);
                }

                // 3. Restore Inventory
                var inv = InventorySystem.Instance;
                if (inv != null)
                {
                    for (int i = 0; i < InventorySystem.TotalSlotCount; i++)
                    {
                        inv.GetSlot(i)?.Clear();
                    }
                    foreach (var s in data.inventorySlots)
                    {
                        var slot = inv.GetSlot(s.slotIndex);
                        if (slot != null)
                        {
                            slot.itemId = s.itemId;
                            slot.count = s.count;
                        }
                    }
                    inv.SetActiveSlot(inv.ActiveHotbarIndex);
                }

                // 4. Restore Environment
                var dn = DayNightCycle.Instance;
                if (dn != null) dn.timeOfDay = data.timeOfDay;

                var ws = WeatherSystem.Instance;
                if (ws != null) ws.SetWeather((WeatherType)data.weatherType);

                // 5. Restore Quests
                var qm = QuestManager.Instance;
                if (qm != null)
                {
                    qm.LoadSavedProgress(data.activeQuestId, data.activeQuestStep, data.completedQuests);
                }

                Debug.Log("[SaveSystem] Game loaded successfully!");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveSystem] Failed to load game: {ex}");
                return false;
            }
        }
    }
}
