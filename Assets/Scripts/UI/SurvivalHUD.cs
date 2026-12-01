using System;
using System.Collections.Generic;
using UnityEngine;
using IslandSurvival.Core;
using IslandSurvival.Inventory;
using IslandSurvival.Survival;
using IslandSurvival.Building;
using IslandSurvival.Interaction;
using IslandSurvival.Environment;
using IslandSurvival.Player;

namespace IslandSurvival.UI
{
    public class SurvivalHUD : MonoBehaviour
    {
        public static SurvivalHUD Instance { get; private set; }

        [Header("Modal Windows")]
        public bool showInventory = false;
        public bool showCrafting = false;
        public bool showBuilding = false;
        public bool showJournal = false;
        public bool showWorldMap = false;
        public bool showPauseMenu = false;

        private StorageChest _activeChest;
        public void SetActiveChest(StorageChest chest) { _activeChest = chest; }

        [Header("Survivor Speech / Thoughts")]
        public string survivorThought = "These eyes never leave me.";
        public float thoughtTimer = 35f;
        private float _thoughtCheckTimer = 2.0f;

        public void SetSurvivorThought(string thought, float duration = 8f)
        {
            survivorThought = thought;
            thoughtTimer = duration;
        }

        // GUI Styles
        private GUIStyle _panelStyle;
        private GUIStyle _slotStyle;
        private GUIStyle _activeSlotStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _promptStyle;
        private GUIStyle _barBgStyle;
        private GUIStyle _compassStyle;
        private GUIStyle _slotNumStyle;
        private GUIStyle _countStyle;
        private GUIStyle _speechBubbleStyle;

        // UI Textures
        private Texture2D _texDarkClusterBg;
        private Texture2D _texDarkBorder;
        private Texture2D _texWoodHotbarBg;
        private Texture2D _texWoodSlotBg;
        private Texture2D _texActiveSlotGlow;
        private Texture2D _texPillBg;
        private Texture2D _texSpeechBg;
        private Texture2D _texBarBg;
        private Texture2D _texHealth;
        private Texture2D _texHunger;
        private Texture2D _texThirst;
        private Texture2D _texStamina;
        private Texture2D _texMapIsland;

        // Procedural Icon Cache
        private readonly Dictionary<string, Texture2D> _iconCache = new Dictionary<string, Texture2D>();

        // Toast notifications
        private class Toast
        {
            public string text;
            public float timeRemaining;
        }
        private readonly List<Toast> _toasts = new List<Toast>();

        private struct LandmarkPin
        {
            public string name;
            public Vector2 worldPosXZ;
            public Color color;
        }

        private readonly LandmarkPin[] _landmarks = new LandmarkPin[]
        {
            new LandmarkPin { name = "1. Starting Beach & Shrine", worldPosXZ = new Vector2(-20f, -248f), color = new Color(0.95f, 0.85f, 0.45f) },
            new LandmarkPin { name = "2. Tribal Campsite & Jungle", worldPosXZ = new Vector2(-64f, -35f), color = new Color(0.35f, 0.85f, 0.35f) },
            new LandmarkPin { name = "3. Mountain Waterfall Ruins", worldPosXZ = new Vector2(45f, 185f), color = new Color(0.85f, 0.75f, 0.95f) },
            new LandmarkPin { name = "4. Freshwater Lake Dock", worldPosXZ = new Vector2(115f, 85f), color = new Color(0.35f, 0.85f, 0.95f) },
            new LandmarkPin { name = "5. Mysterious Cavern Grotto", worldPosXZ = new Vector2(-185f, 115f), color = new Color(0.45f, 0.95f, 0.85f) },
            new LandmarkPin { name = "6. Stilt Cabin Fishing Pier", worldPosXZ = new Vector2(230f, -210f), color = new Color(0.95f, 0.65f, 0.35f) },
            new LandmarkPin { name = "7. Coastal Cliff Lighthouse", worldPosXZ = new Vector2(245f, 95f), color = new Color(0.95f, 0.45f, 0.25f) }
        };

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            GenerateTextures();
        }

        private void Update()
        {
            // Toggle Modals
            if (Input.GetKeyDown(KeyCode.Tab)) ToggleModal(ref showInventory);
            if (Input.GetKeyDown(KeyCode.K))   ToggleModal(ref showCrafting);
            if (Input.GetKeyDown(KeyCode.B))   ToggleModal(ref showBuilding);
            if (Input.GetKeyDown(KeyCode.J))   ToggleModal(ref showJournal);
            if (Input.GetKeyDown(KeyCode.M))   ToggleModal(ref showWorldMap);
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_activeChest != null)
                {
                    _activeChest.ToggleChest();
                    _activeChest = null;
                }
                else
                {
                    ToggleModal(ref showPauseMenu);
                }
            }

            // Quick Sit / Stand up with [C] when no modal is open
            if (Input.GetKeyDown(KeyCode.C))
            {
                if (!showInventory && !showCrafting && !showBuilding && !showWorldMap && !showJournal)
                {
                    var p = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
                    if (p != null) p.ToggleSit();
                }
            }

            // Quick Save (F5) and Quick Load (F9)
            if (Input.GetKeyDown(KeyCode.F5))
            {
                if (SaveSystem.SaveGame()) ShowToast("Game Quick-Saved!");
            }
            if (Input.GetKeyDown(KeyCode.F9))
            {
                if (SaveSystem.LoadGame()) ShowToast("Game Quick-Loaded!");
            }

            // Update thought timer
            if (thoughtTimer > 0f)
            {
                thoughtTimer -= Time.deltaTime;
            }

            // Periodic landmark thought check
            _thoughtCheckTimer -= Time.deltaTime;
            if (_thoughtCheckTimer <= 0f)
            {
                _thoughtCheckTimer = 3.5f;
                UpdateContextualThoughts();
            }

            // Update toasts
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                _toasts[i].timeRemaining -= Time.deltaTime;
                if (_toasts[i].timeRemaining <= 0f) _toasts.RemoveAt(i);
            }
        }

        private void UpdateContextualThoughts()
        {
            if (thoughtTimer > 2.0f) return;

            var player = GameObject.FindWithTag("Player");
            if (player == null) return;

            Vector3 pos = player.transform.position;
            bool isNight = DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight;

            if (isNight && pos.z < -220f)
            {
                SetSurvivorThought("Wow, the sea is glowing tonight!", 8f);
            }
            else if (Vector3.Distance(pos, new Vector3(-24f, 15f, -232f)) < 12f)
            {
                SetSurvivorThought("The ancient shrine crystal glows with calm warmth...", 8f);
            }
            else if (Vector3.Distance(pos, new Vector3(-64f, 22f, -35f)) < 16f)
            {
                SetSurvivorThought("A tribal campfire circle... someone survived here before me.", 8f);
            }
            else if (Vector3.Distance(pos, new Vector3(45f, 22f, 185f)) < 16f)
            {
                SetSurvivorThought("Ancient carved tablets and ruins beneath the crystal waterfall...", 8f);
            }
            else if (Vector3.Distance(pos, new Vector3(245f, 24f, 95f)) < 18f)
            {
                SetSurvivorThought("A stone lighthouse atop the cliff... looking out across shipwreck reef.", 8f);
            }
            else if (Vector3.Distance(pos, new Vector3(230f, 15f, -210f)) < 16f)
            {
                SetSurvivorThought("An abandoned cabin over the water... with a cobalt blue door.", 8f);
            }
            else if (Vector3.Distance(pos, new Vector3(-185f, 25f, 115f)) < 18f)
            {
                SetSurvivorThought("Cold sea wind blows from inside the grotto...", 8f);
            }
            else if (pos.z < -230f && pos.x < 10f)
            {
                SetSurvivorThought("These eyes never leave me.", 8f);
            }
        }

        public void ShowToast(string message)
        {
            _toasts.Add(new Toast { text = message, timeRemaining = 3.2f });
            if (_toasts.Count > 5) _toasts.RemoveAt(0);
        }

        private void ToggleModal(ref bool targetModal)
        {
            bool wasOpen = targetModal;
            showInventory = false;
            showCrafting = false;
            showBuilding = false;
            showJournal = false;
            showWorldMap = false;
            showPauseMenu = false;
            targetModal = !wasOpen;
        }

        private void GenerateTextures()
        {
            // Stylized Dark Slate Containers (Matching Ref Images 1, 2, 3, 4, 5)
            _texDarkClusterBg = MakeBorderedTex(32, 32, new Color(0.10f, 0.14f, 0.13f, 0.88f), new Color(0.25f, 0.32f, 0.30f, 0.95f), 2);
            _texDarkBorder = MakeTex(2, 2, new Color(0.24f, 0.30f, 0.28f, 0.95f));

            // Carved Wood Hotbar Frame & Slots
            _texWoodHotbarBg = MakeBorderedTex(32, 32, new Color(0.38f, 0.26f, 0.18f, 0.96f), new Color(0.55f, 0.40f, 0.28f, 1.0f), 2);
            _texWoodSlotBg = MakeBorderedTex(32, 32, new Color(0.22f, 0.15f, 0.10f, 0.96f), new Color(0.14f, 0.09f, 0.06f, 1.0f), 1);
            _texActiveSlotGlow = MakeBorderedTex(32, 32, new Color(0.98f, 0.78f, 0.25f, 0.30f), new Color(1.0f, 0.88f, 0.35f, 1.0f), 3);

            // Translucent dark pills for prompt, compass, sit button
            _texPillBg = MakeBorderedTex(32, 32, new Color(0.08f, 0.12f, 0.10f, 0.88f), new Color(0.22f, 0.28f, 0.25f, 0.85f), 1);
            _texSpeechBg = MakeBorderedTex(32, 32, new Color(0.96f, 0.93f, 0.84f, 0.96f), new Color(0.30f, 0.22f, 0.15f, 0.90f), 2);

            // Status Bars
            _texBarBg = MakeTex(2, 2, new Color(0.14f, 0.18f, 0.17f, 0.95f));
            _texHealth = MakeTex(2, 2, new Color(0.88f, 0.24f, 0.22f, 1f));
            _texHunger = MakeTex(2, 2, new Color(0.94f, 0.56f, 0.18f, 1f));
            _texThirst = MakeTex(2, 2, new Color(0.20f, 0.68f, 0.90f, 1f));
            _texStamina = MakeTex(2, 2, new Color(0.38f, 0.82f, 0.32f, 1f));

            // Procedural Circular Minimap Texture with Wood Compass Rim
            _texMapIsland = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2(64f, 64f);
            for (int y = 0; y < 128; y++)
            {
                for (int x = 0; x < 128; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);
                    if (d > 62f)
                    {
                        _texMapIsland.SetPixel(x, y, Color.clear);
                    }
                    else if (d > 57f)
                    {
                        // Wooden circular compass border
                        _texMapIsland.SetPixel(x, y, new Color(0.48f, 0.34f, 0.22f, 1.0f));
                    }
                    else if (d > 55f)
                    {
                        // Inner dark rim
                        _texMapIsland.SetPixel(x, y, new Color(0.18f, 0.12f, 0.08f, 1.0f));
                    }
                    else
                    {
                        // Island Terrain
                        float nx = (x - 64f) / 55f;
                        float ny = (y - 64f) / 55f;
                        float dist = Mathf.Sqrt(nx * nx + ny * ny);
                        float angle = Mathf.Atan2(ny, nx);
                        float blob = 0.68f + 0.14f * Mathf.Sin(angle * 3f) + 0.08f * Mathf.Cos(angle * 5f);

                        if (dist < blob * 0.78f)
                            _texMapIsland.SetPixel(x, y, new Color(0.36f, 0.70f, 0.28f, 0.95f)); // Lush Jungle
                        else if (dist < blob)
                            _texMapIsland.SetPixel(x, y, new Color(0.92f, 0.82f, 0.54f, 0.95f)); // Golden Sand
                        else if (dist < blob + 0.12f)
                            _texMapIsland.SetPixel(x, y, new Color(0.32f, 0.82f, 0.80f, 0.85f)); // Turquoise Lagoon
                        else
                            _texMapIsland.SetPixel(x, y, new Color(0.10f, 0.40f, 0.55f, 0.80f)); // Deep Ocean
                    }
                }
            }
            _texMapIsland.Apply();
        }

        private Texture2D MakeTex(int w, int h, Color c)
        {
            Color[] pix = new Color[w * h];
            for (int i = 0; i < pix.Length; i++) pix[i] = c;
            Texture2D t = new Texture2D(w, h);
            t.SetPixels(pix);
            t.Apply();
            return t;
        }

        private Texture2D MakeBorderedTex(int w, int h, Color fill, Color border, int bWidth)
        {
            Texture2D t = new Texture2D(w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool isBorder = (x < bWidth || x >= w - bWidth || y < bWidth || y >= h - bWidth);
                    t.SetPixel(x, y, isBorder ? border : fill);
                }
            }
            t.Apply();
            return t;
        }

        private void InitStyles()
        {
            if (_panelStyle != null) return;

            _panelStyle = new GUIStyle(GUI.skin.box);
            _panelStyle.normal.background = _texDarkClusterBg;
            _panelStyle.normal.textColor = Color.white;
            _panelStyle.fontSize = 13;
            _panelStyle.fontStyle = FontStyle.Bold;

            _slotStyle = new GUIStyle(GUI.skin.box);
            _slotStyle.normal.background = _texWoodSlotBg;
            _slotStyle.normal.textColor = Color.white;
            _slotStyle.fontSize = 11;
            _slotStyle.fontStyle = FontStyle.Bold;
            _slotStyle.alignment = TextAnchor.LowerRight;

            _activeSlotStyle = new GUIStyle(_slotStyle);
            _activeSlotStyle.normal.background = _texActiveSlotGlow;

            _labelStyle = new GUIStyle(GUI.skin.label);
            _labelStyle.normal.textColor = new Color(0.96f, 0.94f, 0.90f);
            _labelStyle.fontSize = 12;
            _labelStyle.fontStyle = FontStyle.Bold;

            _headerStyle = new GUIStyle(_labelStyle);
            _headerStyle.fontSize = 14;
            _headerStyle.fontStyle = FontStyle.Bold;
            _headerStyle.normal.textColor = new Color(1.0f, 0.92f, 0.70f);

            _promptStyle = new GUIStyle(GUI.skin.box);
            _promptStyle.normal.background = _texPillBg;
            _promptStyle.normal.textColor = new Color(0.96f, 0.96f, 0.96f);
            _promptStyle.fontSize = 13;
            _promptStyle.fontStyle = FontStyle.Bold;
            _promptStyle.alignment = TextAnchor.MiddleCenter;

            _speechBubbleStyle = new GUIStyle(GUI.skin.box);
            _speechBubbleStyle.normal.background = _texSpeechBg;
            _speechBubbleStyle.normal.textColor = new Color(0.18f, 0.12f, 0.08f);
            _speechBubbleStyle.fontSize = 13;
            _speechBubbleStyle.fontStyle = FontStyle.Bold;
            _speechBubbleStyle.alignment = TextAnchor.MiddleCenter;

            _barBgStyle = new GUIStyle(GUI.skin.box);
            _barBgStyle.normal.background = _texBarBg;

            _compassStyle = new GUIStyle(GUI.skin.box);
            _compassStyle.normal.background = _texPillBg;
            _compassStyle.normal.textColor = new Color(0.85f, 0.95f, 0.88f);
            _compassStyle.fontSize = 11;
            _compassStyle.fontStyle = FontStyle.Bold;
            _compassStyle.alignment = TextAnchor.MiddleCenter;

            _slotNumStyle = new GUIStyle(GUI.skin.label);
            _slotNumStyle.normal.textColor = new Color(0.85f, 0.85f, 0.85f, 0.85f);
            _slotNumStyle.fontSize = 10;
            _slotNumStyle.fontStyle = FontStyle.Bold;
            _slotNumStyle.alignment = TextAnchor.UpperLeft;

            _countStyle = new GUIStyle(GUI.skin.label);
            _countStyle.normal.textColor = Color.white;
            _countStyle.fontSize = 11;
            _countStyle.fontStyle = FontStyle.Bold;
            _countStyle.alignment = TextAnchor.LowerRight;
        }

        private void OnGUI()
        {
            InitStyles();

            // 1. Top-Left: Survival Stat Bars (HP, Hunger, Thirst, Stamina)
            DrawSurvivalStatBars();

            // 2. Top-Left: Quest Tracker Widget
            DrawQuestTrackerWidget();

            // 3. Top-Center: Compass Capsule
            DrawCompassBar();

            // 4. Top-Right: Circular Minimap with Shortcut Pills
            DrawMinimapWidget();

            // 5. Center-Bottom: Action Prompt Bar (above hotbar)
            DrawActionPromptBar();

            // 6. Bottom-Center: 8-slot Carved Wooden Hotbar
            DrawHotbar();

            // 7. Bottom-Left: Sit Button Pill
            DrawSitButtonWidget();

            // 8. Overhead Speech Bubble
            DrawSpeechBubble();

            // 9. Floating / Action HUDs
            DrawFishingHUD();
            DrawToastNotifications();

            // 10. Modal Windows
            if (_activeChest != null) DrawChestStorageWindow();
            if (showInventory) DrawInventoryWindow();
            if (showCrafting)  DrawCraftingWindow();
            if (showBuilding)  DrawBuildingWindow();
            if (showJournal)   DrawJournalWindow();
            if (showWorldMap)  DrawWorldMapWindow();
            if (showPauseMenu) DrawPauseMenuWindow();
        }

        // =========================================================================
        // 1. SURVIVAL STAT BARS (Top-Left Cluster, Ref Image 1 & 2)
        // =========================================================================
        private void DrawSurvivalStatBars()
        {
            var stats = SurvivalStats.Instance;
            if (stats == null) return;

            float x = 20f;
            float y = 20f;
            float panelW = 260f;
            float panelH = 112f;

            // Rounded Slate Container
            GUI.Box(new Rect(x, y, panelW, panelH), GUIContent.none, _panelStyle);

            float startY = y + 10f;
            float barW = 145f;
            float barH = 18f;
            float gap = 24f;

            DrawPillBar(x + 12f, startY, barW, barH, "❤  HP", stats.Health, stats.maxHealth, _texHealth);
            DrawPillBar(x + 12f, startY + gap, barW, barH, "🍗  HUNGER", stats.Hunger, stats.maxHunger, _texHunger);
            DrawPillBar(x + 12f, startY + gap * 2, barW, barH, "💧  THIRST", stats.Thirst, stats.maxThirst, _texThirst);
            DrawPillBar(x + 12f, startY + gap * 3, barW, barH, "⚡  STAMINA", stats.Stamina, stats.maxStamina, _texStamina);
        }

        private void DrawPillBar(float x, float y, float w, float h, string iconLabel, float val, float maxVal, Texture2D fill)
        {
            // Bar Background
            GUI.Box(new Rect(x, y, w, h), GUIContent.none, _barBgStyle);

            // Bar Fill
            float pct = Mathf.Clamp01(val / maxVal);
            if (pct > 0.01f)
            {
                GUI.DrawTexture(new Rect(x + 2, y + 2, (w - 4) * pct, h - 4), fill);
            }

            // Label inside / beside bar
            GUI.Label(new Rect(x + 6, y - 1, 95, h), iconLabel, _labelStyle);
            GUI.Label(new Rect(x + w + 8, y - 1, 80, h), $"{Mathf.CeilToInt(val)}", _labelStyle);
        }

        // =========================================================================
        // 2. QUEST TRACKER WIDGET (Top-Left under Stats, Ref Image 1 & 2)
        // =========================================================================
        private void DrawQuestTrackerWidget()
        {
            var qm = QuestManager.Instance;
            if (qm == null || qm.CurrentQuest == null) return;

            var q = qm.CurrentQuest;
            float x = 20f;
            float y = 140f;
            float w = 260f;
            float h = 90f;

            GUI.Box(new Rect(x, y, w, h), GUIContent.none, _panelStyle);
            GUI.Label(new Rect(x + 12, y + 8, w - 46, 22), q.title, _headerStyle);
            GUI.Label(new Rect(x + w - 32, y + 8, 24, 22), "📖", _headerStyle);

            var descStyle = new GUIStyle(_labelStyle)
            {
                fontSize = 11,
                wordWrap = true,
                fontStyle = FontStyle.Normal
            };
            GUI.Label(new Rect(x + 12, y + 30, w - 24, 52), q.description, descStyle);
        }

        // =========================================================================
        // 3. COMPASS CAPSULE (Top-Center, Ref Image 1 & 2)
        // =========================================================================
        private void DrawCompassBar()
        {
            var player = GameObject.FindWithTag("Player");
            float yaw = player != null ? player.transform.eulerAngles.y : 0f;

            string[] cardinals = new string[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            int idx = Mathf.RoundToInt(yaw / 45f) % 8;
            string heading = cardinals[idx];

            float barW = 220f;
            float x = (Screen.width - barW) * 0.5f;
            float y = 16f;
            GUI.Box(new Rect(x, y, barW, 26f), $"|   COMPASS: {heading} ({Mathf.RoundToInt(yaw)}°)   |", _compassStyle);
        }

        // =========================================================================
        // 4. CIRCULAR MINIMAP WIDGET (Top-Right, Ref Image 1 & 2)
        // =========================================================================
        private void DrawMinimapWidget()
        {
            float size = 132f;
            float x = Screen.width - size - 20f;
            float y = 18f;

            // Draw circular island texture with wooden rim
            GUI.DrawTexture(new Rect(x, y, size, size), _texMapIsland);

            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                // Map coordinates: island center (0,0), radius 400m
                float px = Mathf.Clamp01((player.transform.position.x + 400f) / 800f) * (size - 24f) + 12f;
                float pz = Mathf.Clamp01((player.transform.position.z + 400f) / 800f) * (size - 24f) + 12f;
                float blipY = size - pz;

                // Bright red player marker pin
                GUI.color = new Color(1.0f, 0.2f, 0.2f);
                GUI.DrawTexture(new Rect(x + px - 4, y + blipY - 4, 8, 8), _texActiveSlotGlow);
                GUI.color = Color.white;
            }

            // Shortcut pills underneath the minimap (Ref Image 1 & 2)
            float pillY = y + size + 6f;
            var miniPillStyle = new GUIStyle(_labelStyle)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleCenter
            };

            GUI.Box(new Rect(x, pillY, size, 18f), "[M] Map  [B] Build", _promptStyle);
            GUI.Box(new Rect(x, pillY + 20f, size, 18f), "[C] Craft  [Tab] Bag", _promptStyle);
        }

        // =========================================================================
        // 5. ACTION PROMPT BAR (Above Hotbar, Ref Images 1, 2, 3, 4, 5)
        // =========================================================================
        private void DrawActionPromptBar()
        {
            var interact = InteractionSystem.Instance;
            var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            bool isNight = DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight;

            string promptText;

            if (interact != null && interact.HasInteractable)
            {
                promptText = interact.CurrentPrompt;
            }
            else if (isNight)
            {
                promptText = "Equip Torch (Press 3) to explore the dark";
            }
            else if (player != null && player.transform.position.z < -240f && player.transform.position.x < -18f)
            {
                promptText = "Equip Bamboo Fishing Rod (Press 2) to fish";
            }
            else
            {
                promptText = "Equip Survival Axe (Press 1) to harvest | [C] Sit down";
            }

            float w = Mathf.Max(320f, promptText.Length * 9.5f + 30f);
            float h = 32f;
            float x = (Screen.width - w) * 0.5f;
            float y = Screen.height - 118f;

            GUI.Box(new Rect(x, y, w, h), promptText, _promptStyle);
        }

        // =========================================================================
        // 6. 8-SLOT CARVED WOODEN HOTBAR (Bottom-Center, Ref Image 1 & 2)
        // =========================================================================
        private void DrawHotbar()
        {
            var inv = InventorySystem.Instance;
            if (inv == null) return;

            float slotSize = 52f;
            float gap = 6f;
            float framePad = 6f;
            float totalSlotsW = (slotSize + gap) * InventorySystem.HotbarSlotCount - gap;
            float frameW = totalSlotsW + framePad * 2f;
            float frameH = slotSize + framePad * 2f;
            float frameX = (Screen.width - frameW) * 0.5f;
            float frameY = Screen.height - frameH - 16f;

            // Carved Wood Outer Frame
            GUI.Box(new Rect(frameX, frameY, frameW, frameH), GUIContent.none, new GUIStyle { normal = { background = _texWoodHotbarBg } });

            for (int i = 0; i < InventorySystem.HotbarSlotCount; i++)
            {
                var slot = inv.GetSlot(i);
                bool isActive = (i == inv.ActiveHotbarIndex);
                Rect slotRect = new Rect(frameX + framePad + i * (slotSize + gap), frameY + framePad, slotSize, slotSize);

                // Slot background
                GUI.Box(slotRect, GUIContent.none, isActive ? _activeSlotStyle : _slotStyle);

                // Click slot to activate
                if (GUI.Button(slotRect, GUIContent.none, GUIStyle.none))
                {
                    inv.SetActiveSlot(i);
                }

                // Slot number in top-left
                GUI.Label(new Rect(slotRect.x + 3, slotRect.y + 2, 16, 16), $"{i + 1}", _slotNumStyle);

                // Draw Item Graphic Icon
                if (slot != null && !slot.IsEmpty)
                {
                    DrawItemIconGraphic(slotRect, slot.itemId);

                    // Item Stack Count in bottom-right
                    if (slot.count > 1)
                    {
                        // Drop shadow
                        GUI.color = Color.black;
                        GUI.Label(new Rect(slotRect.x + 1, slotRect.y + 1, slotRect.width - 4, slotRect.height - 2), $"{slot.count}", _countStyle);
                        GUI.color = Color.white;
                        GUI.Label(new Rect(slotRect.x, slotRect.y, slotRect.width - 4, slotRect.height - 2), $"{slot.count}", _countStyle);
                    }
                }
            }
        }

        // =========================================================================
        // 7. SIT BUTTON WIDGET (Bottom-Left, Ref Image 1 & 2)
        // =========================================================================
        private void DrawSitButtonWidget()
        {
            var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            if (player == null) return;

            float w = 110f;
            float h = 32f;
            float x = 20f;
            float y = Screen.height - 62f;

            string label = player.IsSitting ? "[C] Stand up" : "[C] Sit down";
            if (GUI.Button(new Rect(x, y, w, h), label, _promptStyle))
            {
                player.ToggleSit();
            }
        }

        // =========================================================================
        // 8. OVERHEAD SPEECH BUBBLE (Ref Image 2 & 5)
        // =========================================================================
        private void DrawSpeechBubble()
        {
            if (string.IsNullOrEmpty(survivorThought) || thoughtTimer <= 0f) return;

            var player = GameObject.FindWithTag("Player");
            if (player == null || UnityEngine.Camera.main == null) return;

            Vector3 headWorld = player.transform.position + Vector3.up * 2.3f;
            Vector3 screenPos = UnityEngine.Camera.main.WorldToScreenPoint(headWorld);

            if (screenPos.z > 0.5f)
            {
                float bubbleW = Mathf.Max(200f, survivorThought.Length * 9.0f);
                float bubbleH = 34f;
                float bx = screenPos.x - bubbleW * 0.5f;
                float by = Screen.height - screenPos.y - bubbleH - 12f;

                GUI.Box(new Rect(bx, by, bubbleW, bubbleH), survivorThought, _speechBubbleStyle);
            }
        }

        // =========================================================================
        // 9. FISHING HUD (Ref Image 3)
        // =========================================================================
        private void DrawFishingHUD()
        {
            var fishing = IslandSurvival.Fishing.FishingSystem.Instance;
            if (fishing == null || !fishing.IsFishing) return;

            // Bait indicator in bottom left matching Ref Image 3
            float baitX = 20f;
            float baitY = Screen.height - 110f;
            var inv = InventorySystem.Instance;
            int wormCount = inv != null ? inv.GetItemCount("worm_bait") : 0;
            string baitLabel = wormCount > 0 ? $"Bait: Worm ({wormCount})" : "Bait: None (Lesser Catch)";
            GUI.Box(new Rect(baitX, baitY, 160f, 32f), baitLabel, _slotStyle);

            // Center control bar matching Ref Image 3
            float barW = 380f;
            float barH = 38f;
            float barX = (Screen.width - barW) * 0.5f;
            float barY = Screen.height - 82f;

            if (fishing.IsBiting)
            {
                GUI.color = new Color(1f, 0.92f, 0.35f);
                GUI.Box(new Rect(barX - 20, barY - 6, barW + 40, barH + 12), "FISH ON THE HOOK! Press [Space] or Left Click to STRIKE!", _promptStyle);
                GUI.color = Color.white;
            }
            else
            {
                GUI.Box(new Rect(barX, barY, barW, barH), "[Space/Click] Cast  |  [V] Reel in  |  Waiting for fish...", _promptStyle);
            }
        }

        private void DrawToastNotifications()
        {
            float y = Screen.height - 180f;
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                var toast = _toasts[i];
                float w = 240f;
                float x = 20f;
                GUI.Box(new Rect(x, y, w, 28f), toast.text, _promptStyle);
                y -= 34f;
            }
        }

        // =========================================================================
        // 10. GAMEPLAY MODAL WINDOWS (Inventory, Crafting, Building, Journal, World Map)
        // =========================================================================
        private void DrawInventoryWindow()
        {
            var inv = InventorySystem.Instance;
            if (inv == null) return;

            float w = 380f;
            float h = 340f;
            float x = (Screen.width - w) * 0.5f;
            float y = (Screen.height - h) * 0.5f;

            GUI.Box(new Rect(x, y, w, h), "SURVIVAL BACKPACK [Tab to Close]", _panelStyle);

            float slotSize = 52f;
            float gap = 6f;
            int cols = 4;
            float startX = x + 24f;
            float startY = y + 42f;

            for (int i = 0; i < InventorySystem.MainSlotCount; i++)
            {
                int slotIndex = InventorySystem.HotbarSlotCount + i;
                var slot = inv.GetSlot(slotIndex);
                int row = i / cols;
                int col = i % cols;
                Rect rect = new Rect(startX + col * (slotSize + gap), startY + row * (slotSize + gap), slotSize, slotSize);

                if (GUI.Button(rect, GUIContent.none, _slotStyle))
                {
                    inv.SwapSlots(slotIndex, inv.ActiveHotbarIndex);
                }

                if (slot != null && !slot.IsEmpty)
                {
                    DrawItemIconGraphic(rect, slot.itemId);
                    if (slot.count > 1)
                    {
                        GUI.Label(new Rect(rect.x, rect.y, rect.width - 4, rect.height - 2), $"{slot.count}", _countStyle);
                    }
                }
            }
        }

        private void DrawCraftingWindow()
        {
            var craft = CraftingSystem.Instance;
            if (craft == null) return;

            float w = 460f;
            float h = 420f;
            float x = (Screen.width - w) * 0.5f;
            float y = (Screen.height - h) * 0.5f;

            GUI.Box(new Rect(x, y, w, h), "SURVIVAL CRAFTING [K to Close]", _panelStyle);

            float rowH = 44f;
            float curY = y + 42f;

            foreach (var recipe in craft.recipes)
            {
                bool canCraft = craft.CanCraft(recipe, false);
                GUI.enabled = canCraft;

                string label = $"{recipe.displayName} (";
                for (int i = 0; i < recipe.ingredients.Count; i++)
                {
                    var ing = recipe.ingredients[i];
                    label += $"{ing.amount}x {ing.itemId}" + (i < recipe.ingredients.Count - 1 ? ", " : "");
                }
                label += ")";

                if (GUI.Button(new Rect(x + 18, curY, w - 36, rowH - 6), label, _slotStyle))
                {
                    craft.TryCraft(recipe, false);
                    ShowToast($"Crafted {recipe.displayName}!");
                }

                curY += rowH;
            }

            GUI.enabled = true;
        }

        private void DrawBuildingWindow()
        {
            var bs = BuildingSystem.Instance;
            if (bs == null) return;

            float w = 480f;
            float h = 440f;
            float x = (Screen.width - w) * 0.5f;
            float y = (Screen.height - h) * 0.5f;

            GUI.Box(new Rect(x, y, w, h), "BASE BUILDING & STRUCTURES [B to Close]", _panelStyle);

            float rowH = 34f;
            float curY = y + 40f;

            foreach (var b in bs.buildables)
            {
                string cost = $"{b.woodCost} Wood";
                if (b.stoneCost > 0) cost += $", {b.stoneCost} Stone";
                if (b.fiberCost > 0) cost += $", {b.fiberCost} Fiber";

                string label = $"{b.displayName}  ({cost})";
                if (GUI.Button(new Rect(x + 20, curY, w - 40, rowH - 4), label, _slotStyle))
                {
                    bs.StartBuilding(b);
                    showBuilding = false;
                    ShowToast($"Selected {b.displayName} - Left Click to place, [R] rotate, [Q] cancel");
                }
                curY += rowH;
            }
        }

        private void DrawJournalWindow()
        {
            var qm = QuestManager.Instance;
            if (qm == null) return;

            float w = 520f;
            float h = 460f;
            float x = (Screen.width - w) * 0.5f;
            float y = (Screen.height - h) * 0.5f;

            GUI.Box(new Rect(x, y, w, h), "EXPEDITION QUEST JOURNAL [J to Close]", _panelStyle);

            float curY = y + 42f;
            for (int i = 0; i < qm.quests.Count; i++)
            {
                var q = qm.quests[i];
                string status = (i < qm.ActiveQuestStep) ? "[DONE] " : (i == qm.ActiveQuestStep ? "[ACTIVE] " : "[LOCKED] ");
                Color c = (i < qm.ActiveQuestStep) ? Color.gray : (i == qm.ActiveQuestStep ? new Color(0.2f, 0.85f, 0.4f) : Color.white);

                GUI.color = c;
                GUI.Label(new Rect(x + 20, curY, w - 40, 22), status + q.title, _headerStyle);
                GUI.color = Color.white;
                curY += 26f;
            }
        }

        private void DrawWorldMapWindow()
        {
            float size = Mathf.Min(Screen.height * 0.85f, 620f);
            float x = (Screen.width - size) * 0.5f;
            float y = (Screen.height - size) * 0.5f;

            GUI.Box(new Rect(x - 12, y - 12, size + 24, size + 62), "800m x 800m ISLAND SURVIVAL MAP [M to Close]", _panelStyle);
            GUI.DrawTexture(new Rect(x, y, size, size), _texMapIsland);

            foreach (var lm in _landmarks)
            {
                float lx = Mathf.Clamp01((lm.worldPosXZ.x + 400f) / 800f) * size;
                float lz = Mathf.Clamp01((lm.worldPosXZ.y + 400f) / 800f) * size;
                float pinY = size - lz;

                GUI.color = lm.color;
                GUI.DrawTexture(new Rect(x + lx - 6, y + pinY - 6, 12, 12), _texActiveSlotGlow);
                GUI.color = Color.white;
                GUI.Label(new Rect(x + lx + 8, y + pinY - 8, 160, 20), lm.name, _labelStyle);
            }

            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                float px = Mathf.Clamp01((player.transform.position.x + 400f) / 800f) * size;
                float pz = Mathf.Clamp01((player.transform.position.z + 400f) / 800f) * size;
                float blipY = size - pz;

                GUI.color = Color.red;
                GUI.DrawTexture(new Rect(x + px - 7, y + blipY - 7, 14, 14), _texActiveSlotGlow);
                GUI.color = Color.white;
                GUI.Label(new Rect(x + px + 10, y + blipY - 9, 140, 20), "YOU ARE HERE", _headerStyle);

                GUI.Label(new Rect(x + 12, y + size + 16, 340, 22),
                    $"Player Coords: X: {player.transform.position.x:F1}m | Z: {player.transform.position.z:F1}m | Alt: {player.transform.position.y:F1}m",
                    _labelStyle);
            }
        }

        private void DrawPauseMenuWindow()
        {
            float w = 320f;
            float h = 300f;
            float x = (Screen.width - w) * 0.5f;
            float y = (Screen.height - h) * 0.5f;

            GUI.Box(new Rect(x, y, w, h), "PAUSE & SETTINGS [Esc]", _panelStyle);

            float btnW = 240f;
            float btnH = 38f;
            float btnX = x + (w - btnW) * 0.5f;

            if (GUI.Button(new Rect(btnX, y + 50f, btnW, btnH), "Resume Game", _slotStyle))
            {
                showPauseMenu = false;
            }

            if (GUI.Button(new Rect(btnX, y + 100f, btnW, btnH), "Save Game [F5]", _slotStyle))
            {
                if (SaveSystem.SaveGame()) ShowToast("Game Saved Successfully!");
            }

            if (GUI.Button(new Rect(btnX, y + 150f, btnW, btnH), "Load Game [F9]", _slotStyle))
            {
                if (SaveSystem.LoadGame()) ShowToast("Game Loaded Successfully!");
            }

            GUI.Label(new Rect(btnX, y + 210f, btnW, 24f), "Audio: Master Volume 100%", _labelStyle);
            GUI.Label(new Rect(btnX, y + 235f, btnW, 24f), "Island Survival 3D v2.0 (Unity 6.6 URP)", _labelStyle);
        }

        private void DrawChestStorageWindow()
        {
            if (_activeChest == null) return;

            float w = 540f;
            float h = 380f;
            float x = (Screen.width - w) * 0.5f;
            float y = (Screen.height - h) * 0.5f;

            GUI.Box(new Rect(x, y, w, h), "STORAGE CHEST [E or Esc to Close]", _panelStyle);

            float slotSize = 52f;
            float gap = 6f;
            int cols = 4;
            float startX = x + 24f;
            float startY = y + 42f;

            for (int i = 0; i < StorageChest.ChestSlotCount; i++)
            {
                var slot = _activeChest.slots != null && i < _activeChest.slots.Length ? _activeChest.slots[i] : null;
                int row = i / cols;
                int col = i % cols;
                Rect rect = new Rect(startX + col * (slotSize + gap), startY + row * (slotSize + gap), slotSize, slotSize);

                if (GUI.Button(rect, GUIContent.none, _slotStyle))
                {
                    if (slot != null && !slot.IsEmpty && InventorySystem.Instance != null)
                    {
                        if (InventorySystem.Instance.AddItem(slot.itemId, slot.count))
                        {
                            slot.Clear();
                            ShowToast("Transferred item to backpack.");
                        }
                    }
                }

                if (slot != null && !slot.IsEmpty)
                {
                    DrawItemIconGraphic(rect, slot.itemId);
                    if (slot.count > 1)
                    {
                        GUI.Label(new Rect(rect.x, rect.y, rect.width - 4, rect.height - 2), $"{slot.count}", _countStyle);
                    }
                }
            }

            if (GUI.Button(new Rect(x + 280f, y + 50f, 230f, 38f), "Deposit Active Item into Chest", _slotStyle))
            {
                var activeSlot = InventorySystem.Instance != null ? InventorySystem.Instance.ActiveSlot : null;
                if (activeSlot != null && !activeSlot.IsEmpty)
                {
                    bool deposited = false;
                    for (int i = 0; i < StorageChest.ChestSlotCount; i++)
                    {
                        if (_activeChest.slots[i].IsEmpty)
                        {
                            _activeChest.slots[i].itemId = activeSlot.itemId;
                            _activeChest.slots[i].count = activeSlot.count;
                            activeSlot.Clear();
                            ShowToast("Deposited item into chest.");
                            deposited = true;
                            break;
                        }
                    }
                    if (!deposited) ShowToast("Chest is full!");
                }
            }

            if (GUI.Button(new Rect(x + 280f, y + 100f, 230f, 38f), "Close Chest [E]", _slotStyle))
            {
                _activeChest.ToggleChest();
                _activeChest = null;
            }
        }

        // =========================================================================
        // PROCEDURAL ICON GENERATOR & RENDERER (Clean Stylized Icons!)
        // =========================================================================
        private void DrawItemIconGraphic(Rect rect, string itemId)
        {
            var tex = GetOrCreateItemIcon(itemId);
            if (tex != null)
            {
                float pad = 6f;
                GUI.DrawTexture(new Rect(rect.x + pad, rect.y + pad, rect.width - pad * 2, rect.height - pad * 2), tex, ScaleMode.ScaleToFit);
            }
            else
            {
                string shortName = itemId.Length > 5 ? itemId.Substring(0, 5) : itemId;
                GUI.Label(new Rect(rect.x + 2, rect.y + 14, rect.width - 4, 20), shortName, _labelStyle);
            }
        }

        private Texture2D GetOrCreateItemIcon(string itemId)
        {
            if (_iconCache.TryGetValue(itemId, out var cachedTex))
            {
                return cachedTex;
            }

            int size = 48;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = Color.clear;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, clear);

            switch (itemId)
            {
                case "axe":
                    DrawAxeIcon(tex, size);
                    break;
                case "fishing_rod":
                    DrawFishingRodIcon(tex, size);
                    break;
                case "torch":
                    DrawTorchIcon(tex, size);
                    break;
                case "coconut":
                    DrawCoconutIcon(tex, size);
                    break;
                case "worm_bait":
                    DrawWormIcon(tex, size);
                    break;
                case "wood":
                    DrawWoodIcon(tex, size);
                    break;
                case "stone":
                    DrawStoneIcon(tex, size);
                    break;
                case "fiber":
                    DrawFiberIcon(tex, size);
                    break;
                case "iron_ore":
                    DrawOreIcon(tex, size, new Color(0.6f, 0.35f, 0.25f));
                    break;
                case "crystal":
                    DrawCrystalIcon(tex, size, new Color(0.15f, 0.9f, 1.0f));
                    break;
                case "sunstone":
                    DrawCrystalIcon(tex, size, new Color(1.0f, 0.8f, 0.2f));
                    break;
                case "raw_fish":
                case "fish":
                    DrawFishIcon(tex, size, new Color(0.2f, 0.65f, 0.95f));
                    break;
                case "cooked_fish":
                    DrawFishIcon(tex, size, new Color(0.85f, 0.55f, 0.25f));
                    break;
                default:
                    DrawGenericIcon(tex, size, new Color(0.8f, 0.7f, 0.5f));
                    break;
            }

            tex.Apply();
            _iconCache[itemId] = tex;
            return tex;
        }

        private void DrawAxeIcon(Texture2D tex, int s)
        {
            // Diagonal wooden shaft
            Color handleCol = new Color(0.48f, 0.32f, 0.18f);
            Color bladeCol = new Color(0.78f, 0.82f, 0.86f);
            Color edgeCol = new Color(0.95f, 0.98f, 1.0f);

            for (int i = 8; i < s - 8; i++)
            {
                tex.SetPixel(i, i, handleCol);
                tex.SetPixel(i + 1, i, handleCol);
                tex.SetPixel(i, i + 1, handleCol);
            }
            // Steel axe blade at top-right
            for (int y = s - 18; y < s - 6; y++)
            {
                for (int x = s - 22; x < s - 6; x++)
                {
                    if (Vector2.Distance(new Vector2(x, y), new Vector2(s - 12, s - 12)) < 7f)
                    {
                        tex.SetPixel(x, y, (x > s - 10) ? edgeCol : bladeCol);
                    }
                }
            }
        }

        private void DrawFishingRodIcon(Texture2D tex, int s)
        {
            Color rodCol = new Color(0.82f, 0.68f, 0.35f);
            Color lineCol = new Color(0.9f, 0.9f, 0.9f, 0.8f);
            Color bobberCol = new Color(0.95f, 0.25f, 0.2f);

            // Curved bamboo rod
            for (int i = 6; i < s - 10; i++)
            {
                int y = i + (int)(Mathf.Sin((i / (float)s) * Mathf.PI) * 4f);
                tex.SetPixel(i, y, rodCol);
                tex.SetPixel(i + 1, y, rodCol);
            }
            // Dangling line & bobber
            int tipX = s - 10;
            int tipY = s - 10;
            for (int y = tipY; y > tipY - 14; y--)
            {
                tex.SetPixel(tipX, y, lineCol);
            }
            tex.SetPixel(tipX, tipY - 14, bobberCol);
            tex.SetPixel(tipX - 1, tipY - 14, bobberCol);
            tex.SetPixel(tipX, tipY - 15, bobberCol);
        }

        private void DrawTorchIcon(Texture2D tex, int s)
        {
            Color woodCol = new Color(0.42f, 0.28f, 0.16f);
            Color flameInner = new Color(1.0f, 0.95f, 0.40f);
            Color flameOuter = new Color(0.95f, 0.45f, 0.15f);

            // Diagonal wood torch
            for (int i = 8; i < s - 16; i++)
            {
                tex.SetPixel(i, i, woodCol);
                tex.SetPixel(i + 1, i, woodCol);
                tex.SetPixel(i, i + 1, woodCol);
            }
            // Blazing flame tip at top-right
            Vector2 flameCenter = new Vector2(s - 14, s - 14);
            for (int y = s - 22; y < s - 4; y++)
            {
                for (int x = s - 22; x < s - 4; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), flameCenter);
                    if (d < 4f) tex.SetPixel(x, y, flameInner);
                    else if (d < 7f) tex.SetPixel(x, y, flameOuter);
                }
            }
        }

        private void DrawCoconutIcon(Texture2D tex, int s)
        {
            Color cocoShell = new Color(0.42f, 0.28f, 0.16f);
            Color cocoHusk = new Color(0.55f, 0.38f, 0.22f);
            Color leafCol = new Color(0.35f, 0.75f, 0.30f);
            Vector2 center = new Vector2(s * 0.5f, s * 0.45f);

            for (int y = 6; y < s - 10; y++)
            {
                for (int x = 6; x < s - 6; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);
                    if (d < 12f)
                    {
                        tex.SetPixel(x, y, (d > 9f) ? cocoHusk : cocoShell);
                    }
                }
            }
            // Green leaf on top
            tex.SetPixel(s / 2, s - 10, leafCol);
            tex.SetPixel(s / 2 + 1, s - 9, leafCol);
            tex.SetPixel(s / 2 + 2, s - 8, leafCol);
        }

        private void DrawWormIcon(Texture2D tex, int s)
        {
            Color wormCol = new Color(0.88f, 0.45f, 0.42f);
            Color segCol = new Color(0.72f, 0.32f, 0.30f);

            for (int x = 10; x < s - 10; x++)
            {
                int y = (int)(s * 0.5f + Mathf.Sin(x * 0.4f) * 6f);
                Color c = (x % 3 == 0) ? segCol : wormCol;
                tex.SetPixel(x, y, c);
                tex.SetPixel(x, y + 1, c);
                tex.SetPixel(x, y - 1, c);
            }
        }

        private void DrawWoodIcon(Texture2D tex, int s)
        {
            Color bark = new Color(0.38f, 0.24f, 0.14f);
            Color grain = new Color(0.78f, 0.62f, 0.42f);
            Vector2 c = new Vector2(s * 0.5f, s * 0.5f);

            for (int y = 8; y < s - 8; y++)
            {
                for (int x = 8; x < s - 8; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    if (d < 14f)
                    {
                        tex.SetPixel(x, y, (d > 11f || (int)d == 6) ? bark : grain);
                    }
                }
            }
        }

        private void DrawStoneIcon(Texture2D tex, int s)
        {
            Color rock = new Color(0.60f, 0.64f, 0.62f);
            Color high = new Color(0.80f, 0.84f, 0.82f);
            Vector2 c = new Vector2(s * 0.5f, s * 0.5f);

            for (int y = 10; y < s - 10; y++)
            {
                for (int x = 10; x < s - 10; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    if (d < 12f)
                    {
                        tex.SetPixel(x, y, (x > c.x && y > c.y) ? high : rock);
                    }
                }
            }
        }

        private void DrawFiberIcon(Texture2D tex, int s)
        {
            Color fiberCol = new Color(0.75f, 0.82f, 0.35f);
            for (int i = 10; i < s - 10; i++)
            {
                tex.SetPixel(i, i + 2, fiberCol);
                tex.SetPixel(i, i - 2, fiberCol);
                tex.SetPixel(i, s - i, fiberCol);
            }
        }

        private void DrawOreIcon(Texture2D tex, int s, Color oreColor)
        {
            Color stone = new Color(0.45f, 0.48f, 0.50f);
            Vector2 c = new Vector2(s * 0.5f, s * 0.5f);

            for (int y = 10; y < s - 10; y++)
            {
                for (int x = 10; x < s - 10; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    if (d < 12f)
                    {
                        tex.SetPixel(x, y, ((x + y) % 4 == 0) ? oreColor : stone);
                    }
                }
            }
        }

        private void DrawCrystalIcon(Texture2D tex, int s, Color cryCol)
        {
            Color core = Color.white;
            int cx = s / 2;
            for (int y = 8; y < s - 8; y++)
            {
                int w = (y < s / 2) ? (y - 8) / 2 : (s - 8 - y) / 2;
                for (int x = cx - w; x <= cx + w; x++)
                {
                    tex.SetPixel(x, y, (x == cx) ? core : cryCol);
                }
            }
        }

        private void DrawFishIcon(Texture2D tex, int s, Color fishCol)
        {
            Vector2 c = new Vector2(s * 0.5f, s * 0.5f);
            for (int y = 12; y < s - 12; y++)
            {
                for (int x = 10; x < s - 10; x++)
                {
                    float dx = (x - c.x) / 14f;
                    float dy = (y - c.y) / 7f;
                    if (dx * dx + dy * dy < 1f)
                    {
                        tex.SetPixel(x, y, fishCol);
                    }
                }
            }
            // Tail fin
            for (int y = (int)c.y - 6; y <= (int)c.y + 6; y++)
            {
                tex.SetPixel(s - 12, y, fishCol);
                tex.SetPixel(s - 10, y, fishCol);
            }
        }

        private void DrawGenericIcon(Texture2D tex, int s, Color col)
        {
            for (int y = 12; y < s - 12; y++)
            {
                for (int x = 12; x < s - 12; x++)
                {
                    tex.SetPixel(x, y, col);
                }
            }
        }
    }
}
