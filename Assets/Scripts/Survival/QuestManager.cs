using System;
using System.Collections.Generic;
using UnityEngine;
using IslandSurvival.Inventory;

namespace IslandSurvival.Survival
{
    [System.Serializable]
    public class QuestObjective
    {
        public string id;
        public string title;
        public string description;
        public string targetItemId;
        public int requiredCount;
        public int currentCount;
        public bool isCompleted;
    }

    public class QuestManager : MonoBehaviour
    {
        public static QuestManager Instance { get; private set; }

        public List<QuestObjective> quests = new List<QuestObjective>();
        private int _currentQuestIndex = 0;
        private readonly HashSet<string> _completedQuests = new HashSet<string>();

        public event Action<QuestObjective> OnQuestUpdated;
        public event Action<QuestObjective> OnQuestCompleted;

        public QuestObjective CurrentQuest => (_currentQuestIndex >= 0 && _currentQuestIndex < quests.Count) ? quests[_currentQuestIndex] : null;
        public string ActiveQuestId => CurrentQuest != null ? CurrentQuest.id : "";
        public int ActiveQuestStep => _currentQuestIndex;
        public IEnumerable<string> CompletedQuests => _completedQuests;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            InitializeQuests();
        }

        private void InitializeQuests()
        {
            if (quests.Count > 0) return;

            quests.Add(new QuestObjective
            {
                id = "q1_awakening",
                title = "1. The Castaway Awakening",
                description = "You survived the shipwreck. Quench your thirst by drinking a fresh coconut (Press 3, then Right-Click to drink).",
                targetItemId = "coconut",
                requiredCount = 1
            });

            quests.Add(new QuestObjective
            {
                id = "q2_forage_wood",
                title = "2. Beach Scavenger",
                description = "Gather 4 pieces of driftwood and stones washed ashore along the beach.",
                targetItemId = "wood",
                requiredCount = 4
            });

            quests.Add(new QuestObjective
            {
                id = "q3_craft_axe",
                title = "3. First Tool of Survival",
                description = "Open the Crafting Menu [C] and craft a Survival Axe (4 Wood, 3 Stone).",
                targetItemId = "axe",
                requiredCount = 1
            });

            quests.Add(new QuestObjective
            {
                id = "q4_chop_palm",
                title = "4. Timber for the Fire",
                description = "Equip the Survival Axe (Press 1), approach a coconut palm and chop it down [E] to collect palm logs.",
                targetItemId = "wood",
                requiredCount = 8
            });

            quests.Add(new QuestObjective
            {
                id = "q5_build_campfire",
                title = "5. Warmth & Cooking",
                description = "Open Building Menu [B] or Crafting [C] to construct a Campfire Cooking Pit at your beach campsite.",
                targetItemId = "campfire",
                requiredCount = 1
            });

            quests.Add(new QuestObjective
            {
                id = "q6_catch_fish",
                title = "6. Angler of the Bay",
                description = "Equip the Bamboo Fishing Rod (Press 2), stand at the water edge, press [Space] to cast, and catch a fresh fish!",
                targetItemId = "raw_fish",
                requiredCount = 1
            });

            quests.Add(new QuestObjective
            {
                id = "q7_roast_fish",
                title = "7. Savory Meal",
                description = "Approach the Campfire Cooking Pit and press [E] to roast your freshly caught fish into nutritious food.",
                targetItemId = "cooked_fish",
                requiredCount = 1
            });

            quests.Add(new QuestObjective
            {
                id = "q8_ancient_shrine",
                title = "8. The Ancient Mystery",
                description = "Explore the glowing Cyan Crystal Shrine near the beach cove and investigate its secrets.",
                targetItemId = "crystal",
                requiredCount = 1
            });

            quests.Add(new QuestObjective
            {
                id = "q9_jungle_trek",
                title = "9. Jungle Expedition",
                description = "Head north into the deep Tropical Jungle and gather wild berries and plant fibers.",
                targetItemId = "berry",
                requiredCount = 4
            });

            quests.Add(new QuestObjective
            {
                id = "q10_mountain_waterfall",
                title = "10. Ascent to the Falls",
                description = "Follow the mountain trail to the northern massif and discover the cascading Waterfall and lake basin.",
                targetItemId = "sunstone",
                requiredCount = 1
            });

            quests.Add(new QuestObjective
            {
                id = "q11_mysterious_cave",
                title = "11. Into the Grotto",
                description = "Enter the archway of the Mysterious Cave and mine Iron Ore veins inside the subterranean dome.",
                targetItemId = "iron_ore",
                requiredCount = 3
            });

            quests.Add(new QuestObjective
            {
                id = "q12_fishing_village",
                title = "12. The Abandoned Village",
                description = "Travel to the eastern peninsula and discover the Abandoned Fishing Village and its long wooden pier.",
                targetItemId = "wood",
                requiredCount = 1
            });

            quests.Add(new QuestObjective
            {
                id = "q13_repair_beacon",
                title = "13. Signal Tower Repair",
                description = "Collect 6 Iron Ore and 4 Cyan Crystals to repair the Radio Signal Tower transmitter.",
                targetItemId = "iron_ore",
                requiredCount = 6
            });

            quests.Add(new QuestObjective
            {
                id = "q14_rescue_beacon",
                title = "14. A Beacon of Hope",
                description = "Activate the Radio Beacon transmitter at the village tower to broadcast the SOS rescue signal across the ocean!",
                targetItemId = "crystal",
                requiredCount = 4
            });
        }

        public void AdvanceQuest()
        {
            if (CurrentQuest != null)
            {
                CurrentQuest.isCompleted = true;
                _completedQuests.Add(CurrentQuest.id);
                OnQuestCompleted?.Invoke(CurrentQuest);
                Debug.Log($"[Quest] COMPLETED: {CurrentQuest.title}!");

                _currentQuestIndex++;
                if (_currentQuestIndex < quests.Count)
                {
                    OnQuestUpdated?.Invoke(CurrentQuest);
                    Debug.Log($"[Quest] NEW OBJECTIVE: {CurrentQuest.title}");
                }
            }
        }

        public void LoadSavedProgress(string activeId, int step, List<string> completed)
        {
            _currentQuestIndex = Mathf.Clamp(step, 0, quests.Count);
            _completedQuests.Clear();
            if (completed != null)
            {
                foreach (var c in completed) _completedQuests.Add(c);
            }
            OnQuestUpdated?.Invoke(CurrentQuest);
        }
    }
}
