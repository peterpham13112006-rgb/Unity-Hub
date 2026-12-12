using FloatingIslandDefense;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace IslandLife
{
    [DefaultExecutionOrder(-30)]
    public sealed partial class FirstDay : MonoBehaviour
    {
        public CoastalFieldNotes notes;
        public CoastalAtmosphere atmosphere;
        public IssumMinimap minimap;
        public Transform guide, dockmaster, beacon;
        public Transform[] cargo, discoveries;
        public string[] discoveryNames;
        public Light beaconLight;
        public GameObject treasureChest;

        public enum Chapter { Welcome, Cargo, Delivery, Explore, Beacon, Complete, FishingBrief, Fishing, SellFish, Guard, Secret }
        public Chapter State { get; private set; }
        public int Collected { get; private set; }
        public int Visited { get; private set; }
        public bool ClaimsInput { get; private set; }
        public const int Reward = 50;

        private int cargoMask;
        private float noticeUntil;
        private string notice = "Chào mừng đến ISLAND LIFE";
        private string prompt;
        private float eveningAt = -1;
        private const float TwilightSeconds = 5f;
        private float twilightStart;
        private IssumDoorInteraction door;
        private GUIStyle text, title, centered, interactionText;
        private const string SaveKey = "IslandLife.Playable.FirstDay.v1";
        private bool Extended => gameObject.scene.name == "IslandLifePlayable";
        private int fish, experience;
        private bool rod, treasure, equipmentUsed, roam, menu, journal, lanternFuel;
        private float biteAt = -1f;
        private Transform FishingPoint => finalRoute ? fishingSpot : notes.landingPoints[0];
        private Transform TreasurePoint => treasureChest != null ? treasureChest.transform : null;

        [System.Serializable]
        private sealed class Progress
        {
            public Chapter chapter;
            public int cargoMask, visited, coins, fish, experience, dock;
            public bool rod, treasure, equipmentUsed, lanternFuel;
            public int version;
            public float minute;
        }

        private void Start()
        {
            door = notes.player.GetComponent<IssumDoorInteraction>();
            if (finalRoute) { StartFinal(); return; }
            if (Extended) LoadProgress();
            noticeUntil = Time.unscaledTime + 6f;
        }

        public Transform Objective
        {
            get
            {
                if (finalRoute) return FinalObjective();
                switch (State)
                {
                    case Chapter.Welcome: return guide;
                    case Chapter.Cargo:
                        for (int i = 0; i < cargo.Length; i++)
                            if ((cargoMask & (1 << i)) == 0) return cargo[i];
                        break;
                    case Chapter.Delivery: return dockmaster;
                    case Chapter.FishingBrief:
                    case Chapter.SellFish: return dockmaster;
                    case Chapter.Guard: return NearestDock() == 0 ? dockmaster : notes.landingPoints[NearestDock()];
                    case Chapter.Fishing: return FishingPoint;
                    case Chapter.Secret:
                        int secretDock = NearestDock();
                        return secretDock == 4 ? null : notes.landingPoints[secretDock];
                    case Chapter.Explore:
                        return NearestDock() == Visited + 1 ? discoveries[Visited] : notes.landingPoints[NearestDock()];
                    case Chapter.Beacon:
                        int dock = NearestDock();
                        return dock == 0 ? beacon : notes.landingPoints[dock];
                }
                return null;
            }
        }

        private int NearestDock()
        {
            int closest = 0;
            for (int i = 1; i < notes.landingPoints.Length; i++)
                if ((notes.player.position - notes.landingPoints[i].position).sqrMagnitude <
                    (notes.player.position - notes.landingPoints[closest].position).sqrMagnitude)
                    closest = i;
            return closest;
        }

        private void Update()
        {
            ClaimsInput = false;
            prompt = null;
            if (finalRoute) { UpdateFinal(); return; }
            if (Extended && Input.GetKeyDown(KeyCode.J)) journal = !journal;
            if (State == Chapter.Complete && !roam)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }
            if (eveningAt >= 0f)
            {
                float elapsed = 1f - Mathf.Clamp01((eveningAt - Time.unscaledTime) / TwilightSeconds);
                atmosphere.townClock.currentMinute = Mathf.Lerp(twilightStart,1150f,Mathf.SmoothStep(0f,1f,elapsed));
                if (elapsed < 1f) return;
                eveningAt = -1f;
                State = Chapter.Complete;
                if (Extended) notes.AddCoins(25);
                Time.timeScale = 0f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                SaveProgress();
                return;
            }
            if (notes.player.position.y < 1f && IssumRoomEntrance.Active == null && notes.Travel(NearestDock()))
                Notify("Đã trở về bến an toàn.");
            ObserveDiscovery();
            if (biteAt >= 0 && (!Near(FishingPoint,1.6f) || Time.time > biteAt + 4f))
            {
                biteAt = -1f;
                Notify("Cá đã thoát. Bấm F để thả câu lại.");
            }
            if (!Application.isFocused || Cursor.lockState != CursorLockMode.Locked ||
                (door != null && door.Focused != null)) return;
            if (Extended && treasure && !equipmentUsed && Input.GetKeyDown(KeyCode.U))
            {
                equipmentUsed = true;
                notes.AddCoins(10);
                Notify("Đã dùng Bùa biển  •  +10 xu");
                SaveProgress();
            }
            var point = InteractionTarget(out prompt);
            ClaimsInput = point != null;
            if (ClaimsInput && Input.GetKeyDown(KeyCode.F))
                Interact(point);
            else if (Extended && Input.GetKeyDown(KeyCode.F) && Near(Objective,3f) &&
                !Near(notes.landingPoints[NearestDock()],1.2f))
                Notify("Tiến gần dấu nhiệm vụ để tương tác.");
        }

        private bool Near(Transform point, float range = 1.35f) =>
            point != null && IssumRoomEntrance.Active == null &&
            (notes.player.position - point.position).sqrMagnitude <= range * range;

        private Transform InteractionTarget(out string label)
        {
            label = null;
            if (State == Chapter.Welcome && Near(guide)) { label = "Nói chuyện với người hướng dẫn"; return guide; }
            if (State == Chapter.Delivery && Near(dockmaster)) { label = "Giao 3 thùng hàng"; return dockmaster; }
            if (State == Chapter.FishingBrief && Near(dockmaster)) { label = "Nhận cần câu từ ngư dân"; return dockmaster; }
            if (State == Chapter.Fishing && Near(FishingPoint))
            {
                label = biteAt < 0f ? "Thả câu" : Time.time >= biteAt ? "Cá cắn câu! Kéo cần" : "Đang chờ cá cắn câu";
                return FishingPoint;
            }
            if (State == Chapter.SellFish && Near(dockmaster)) { label = "Bán 2 con cá"; return dockmaster; }
            if (State == Chapter.Guard && Near(dockmaster)) { label = "Nhận việc thắp hải đăng"; return dockmaster; }
            if (Extended && !treasure && (Visited >= 1 || State == Chapter.Secret) && Near(TreasurePoint))
                { label = "Mở rương bí mật"; return TreasurePoint; }
            if (State == Chapter.Beacon && eveningAt < 0f && Near(beacon)) { label = Extended && Mathf.Repeat(atmosphere.Minutes,1440f) >= 360f && Mathf.Repeat(atmosphere.Minutes,1440f) < 1080f ? "Nghỉ tới tối tại hải đăng" : "Dùng dầu thắp đèn hải đăng"; return beacon; }
            if (State != Chapter.Cargo) return null;
            for (int i = 0; i < cargo.Length; i++)
                if ((cargoMask & (1 << i)) == 0 && Near(cargo[i])) { label = "Nhặt thùng hàng"; return cargo[i]; }
            return null;
        }

        public bool Interact(Transform point)
        {
            if (finalRoute) return InteractFinal(point);
            if (point == null || InteractionTarget(out _) != point) return false;
            if (Extended && point == TreasurePoint && !treasure)
            {
                treasure = true;
                if (treasureChest != null) treasureChest.SetActive(false);
                if (State == Chapter.Secret) State = Chapter.Guard;
                Notify("Đã nhặt Bùa biển. Bấm U để dùng và nhận 10 xu.");
                SaveProgress();
                return true;
            }
            switch (State)
            {
                case Chapter.Welcome:
                    State = Chapter.Cargo;
                    Notify(Extended ? "Trưởng làng: Chào mừng đến Issum! Giúp tôi giao 3 thùng hàng cho quản cảng." :
                        "Người hướng dẫn: Hãy mang 3 thùng hàng đến quản cảng.");
                    break;
                case Chapter.Cargo:
                    int index = System.Array.IndexOf(cargo, point);
                    cargoMask |= 1 << index;
                    point.gameObject.SetActive(false);
                    Collected++;
                    if (Collected == cargo.Length) State = Chapter.Delivery;
                    Notify("Đã thu hàng  •  " + Collected + "/" + cargo.Length);
                    break;
                case Chapter.Delivery:
                    State = Extended ? Chapter.FishingBrief : Chapter.Explore;
                    notes.AddCoins(Reward);
                    Notify("Hoàn thành giao hàng  •  +50 xu");
                    break;
                case Chapter.FishingBrief:
                    rod = true;
                    State = Chapter.Fishing;
                    Notify("Đã nhận cần câu. Hãy thử câu tại cầu tàu.");
                    break;
                case Chapter.Fishing:
                    if (biteAt < 0f)
                    {
                        biteAt = Time.time + 3f + fish;
                        Notify("Đã thả câu. Chờ cá cắn rồi bấm F.");
                        return true;
                    }
                    if (Time.time < biteAt)
                    {
                        biteAt = -1f;
                        Notify("Kéo quá sớm! Cá đã thoát. Bấm F để thử lại.");
                        return false;
                    }
                    if (Time.time > biteAt + 4f)
                    {
                        biteAt = -1f;
                        Notify("Kéo quá muộn! Bấm F để thử lại.");
                        return false;
                    }
                    biteAt = -1f;
                    fish++;
                    if (fish == 2) State = Chapter.SellFish;
                    Notify("Đã câu được cá  •  " + fish + "/2");
                    break;
                case Chapter.SellFish:
                    fish -= 2;
                    notes.AddCoins(20);
                    experience += 10;
                    State = Chapter.Explore;
                    Notify("Thương nhân: +20 xu, +10 KN. Nghe nói có rương gần bia cổ trên Đảo Bí Ẩn…");
                    break;
                case Chapter.Guard:
                    lanternFuel = true;
                    State = Chapter.Beacon;
                    Notify("Quản cảng: Cầm bình dầu này tới hải đăng. Chờ tối rồi thắp đèn đón tàu.");
                    break;
                case Chapter.Beacon:
                    if (Extended && !lanternFuel) { Notify("Bạn cần nhận dầu từ quản cảng."); return false; }
                    float hour = Mathf.Repeat(atmosphere.Minutes / 60f, 24f);
                    if (Extended && hour >= 6f && hour < 18f)
                    {
                        atmosphere.townClock.currentMinute = 1080f;
                        Notify("Bạn nghỉ tại tháp tới 18:00. Bấm F lần nữa để dùng dầu thắp đèn.");
                        SaveProgress();
                        return true;
                    }
                    lanternFuel = false;
                    twilightStart = atmosphere.Minutes;
                    atmosphere.townClock.currentMinute = twilightStart;
                    if (beaconLight != null) beaconLight.enabled = true;
                    eveningAt = Time.unscaledTime + TwilightSeconds;
                    Notify(Extended ? "Hải đăng đã sáng. Tàu có thể tìm đường về cảng." :
                        "Đèn hải đăng đã sáng. Issum bước vào buổi tối.");
                    return true;
                default: return false;
            }
            SaveProgress();
            return true;
        }

        public void ObserveDiscovery()
        {
            if (State != Chapter.Explore || !Near(discoveries[Visited], 2.0f)) return;
            string place = discoveryNames[Visited++];
            if (Visited == discoveries.Length)
                State = Extended && treasureChest != null && !treasure ? Chapter.Secret : Extended ? Chapter.Guard : Chapter.Beacon;
            if (Extended) notes.AddCoins(5);
            Notify("Đã khám phá " + place + "  •  " + Visited + "/" + discoveries.Length + (Extended ? "  •  +5 xu" : ""));
            SaveProgress();
        }

        private void Notify(string value)
        {
            notice = value;
            noticeUntil = Time.unscaledTime + 4.5f;
        }

        private void SaveProgress()
        {
            if (finalRoute) { SaveFinal(); return; }
            if (!Extended) return;
            var data = new Progress
            {
                chapter = State, cargoMask = cargoMask, visited = Visited, coins = notes.Coins,
                fish = fish, experience = experience, rod = rod, treasure = treasure,
                equipmentUsed = equipmentUsed, dock = NearestDock(), minute = atmosphere.Minutes,
                lanternFuel = lanternFuel || eveningAt >= 0f, version = 2
            };
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        private void LoadProgress()
        {
            if (!PlayerPrefs.HasKey(SaveKey)) return;
            Progress data;
            try { data = JsonUtility.FromJson<Progress>(PlayerPrefs.GetString(SaveKey)); }
            catch (System.ArgumentException) { return; }
            if (data == null || !System.Enum.IsDefined(typeof(Chapter),data.chapter) ||
                data.visited < 0 || data.visited > discoveries.Length ||
                (data.chapter == Chapter.Explore && data.visited == discoveries.Length) ||
                data.coins < 0 || data.fish < 0 || data.fish > 2) return;
            State = data.chapter;
            cargoMask = data.cargoMask;
            for (int i = 0; i < cargo.Length; i++)
                if ((cargoMask & (1 << i)) != 0) { cargo[i].gameObject.SetActive(false); Collected++; }
            Visited = data.visited;
            notes.AddCoins(data.coins);
            fish = data.fish;
            rod = data.rod;
            experience = data.experience;
            treasure = data.treasure;
            if (!treasure && treasureChest != null && (State == Chapter.Guard || State == Chapter.Beacon))
                State = Chapter.Secret;
            if (treasureChest != null) treasureChest.SetActive(!treasure);
            equipmentUsed = data.equipmentUsed;
            lanternFuel = data.lanternFuel || (data.version < 2 && State == Chapter.Beacon);
            if (data.dock > 0 && data.dock < notes.landingPoints.Length) notes.Travel(data.dock);
            if (!float.IsNaN(data.minute) && !float.IsInfinity(data.minute)) atmosphere.townClock.currentMinute = data.minute;
            if (State == Chapter.Complete)
            {
                beaconLight.enabled = true;
                Time.timeScale = 0;
            }
            notice = "Đã khôi phục tiến trình.";
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && notes != null && atmosphere != null) SaveProgress();
        }

        private void OnApplicationQuit()
        {
            #if !UNITY_EDITOR
            if (notes != null && atmosphere != null) SaveProgress();
#endif
        }

        private void OnDestroy()
        {
            StoryScreenActive=false;
            DisposeStoryArt();
            if (finalRoute || State == Chapter.Complete) Time.timeScale = 1f;
        }

        private void OnGUI()
        {
            if (text == null)
            {
                text = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
                text.normal.textColor = new Color(.95f,.94f,.89f);
                title = new GUIStyle(text) { fontSize = 18, fontStyle = FontStyle.Bold };
                title.normal.textColor = new Color(1f,.83f,.42f);
                centered = new GUIStyle(text) { alignment = TextAnchor.MiddleCenter };
                interactionText = new GUIStyle(centered) { fontStyle = FontStyle.Bold };
                interactionText.normal.textColor = new Color(.065f,.085f,.115f);
            }
            GUI.depth = -20;
            if (finalRoute) { DrawFinal(); return; }
            if (State == Chapter.Complete && !roam)
            {
                Rect panel = new Rect(Screen.width * .5f - 195, Screen.height * .5f - 84, 390, 168);
                Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.025f,.042f,.062f,.67f));
                Fill(panel,new Color(.063f,.095f,.12f,1));
                GUI.Label(new Rect(panel.x + 20,panel.y + 19,350,34),menu ? "ISLAND LIFE" : "HOÀN THÀNH NGÀY ĐẦU TIÊN",title);
                GUI.Label(new Rect(panel.x + 20,panel.y + 57,350,35),
                    Extended ? $"5 nhiệm vụ  •  {Visited}/3 điểm  •  {notes.Coins} xu  •  {experience} KN" :
                    "Đã giao 3 thùng hàng, thăm 3 đảo và thắp đèn.  •  " + notes.Coins + " xu",text);
                if (Extended)
                {
                    if (GUI.Button(new Rect(panel.x+20,panel.y+110,170,35),"Tiếp tục"))
                    {
                        roam = true;
                        menu = false;
                        Time.timeScale = 1;
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                    }
                    if (GUI.Button(new Rect(panel.x+200,panel.y+110,170,35),menu ? "Ngày mới" : "Menu"))
                    {
                        if (menu)
                        {
                            PlayerPrefs.DeleteKey(SaveKey);
                            PlayerPrefs.Save();
                            Time.timeScale = 1;
                            Restart();
                        }
                        else menu = true;
                    }
                }
                else if (GUI.Button(new Rect(panel.x + 20,panel.y + 110,350,35),"Chơi lại"))
                {
                    Time.timeScale = 1;
                    Restart();
                }
                return;
            }
            if (Event.current.type != EventType.Repaint) return;
            var panelArea = new Rect(18,18,Mathf.Min(345,Screen.width*.55f),107);
            Fill(panelArea,new Color(.055f,.086f,.115f,.94f));
            string heading = State == Chapter.Welcome ? "GẶP TRƯỞNG LÀNG" :
                State == Chapter.Cargo || State == Chapter.Delivery ? "GIAO HÀNG" :
                State == Chapter.FishingBrief || State == Chapter.Fishing || State == Chapter.SellFish ? "NGƯ DÂN TẬP SỰ" :
                State == Chapter.Guard || State == Chapter.Beacon ? "NGỌN HẢI ĐĂNG" : "KHÁM PHÁ HÒN ĐẢO";
            int minute = Mathf.FloorToInt(Mathf.Repeat(atmosphere.Minutes,1440));
            GUI.Label(new Rect(30,25,panelArea.width-24,26),heading,title);
            GUI.Label(new Rect(30,53,panelArea.width-24,47),Instruction(),text);
            GUI.Label(new Rect(30,99,panelArea.width-24,22),Extended
                ? $"{notes.Coins} xu   •   {minute/60:00}:{minute%60:00}   •   J Nhật ký" : notes.Coins + " xu",text);
            if (ClaimsInput && !string.IsNullOrEmpty(prompt))
                InteractionBanner();
            if (Time.unscaledTime < noticeUntil)
                Banner(Screen.height*.84f,notice);
            if (Extended && journal)
            {
                Fill(new Rect(18,134,Mathf.Min(345,Screen.width*.55f),116),new Color(.055f,.086f,.115f,.94f));
                GUI.Label(new Rect(30,141,panelArea.width-24,100),
                    $"Nhật ký · {heading}\nHàng đã gom: {Collected}/3 · Cá trong túi: {fish}\nCần câu: {(rod ? "Có" : "Chưa có")} · KN: {experience}\nBùa biển: {(equipmentUsed ? "Đã dùng" : treasure ? "Có · U để dùng" : "Chưa tìm thấy")}",text);
            }
            Marker();
        }

        private void Restart()
        {
#if UNITY_EDITOR
            if (SceneUtility.GetBuildIndexByScenePath(gameObject.scene.path) < 0)
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    gameObject.scene.path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            SceneManager.LoadScene(gameObject.scene.name);
        }

        private string Instruction()
        {
            switch (State)
            {
                case Chapter.Welcome: return Extended ? "Gặp trưởng làng ở chợ cảng.\nWASD di chuyển · Chuột nhìn · F tương tác." :
                    "Theo dấu vàng đến người hướng dẫn ở chợ cảng.";
                case Chapter.Cargo: return $"Tìm thùng hàng quanh chợ và nông trại.  {Collected}/{cargo.Length}";
                case Chapter.Delivery: return $"Giao hàng cho quản cảng.  {Collected}/{cargo.Length}";
                case Chapter.FishingBrief: return "Gặp ngư dân tại quầy quản cảng.";
                case Chapter.Fishing: return $"Câu tại cầu tàu  •  {fish}/2\nF thả câu, F kéo khi cá cắn.";
                case Chapter.SellFish: return "Đem 2 cá đến quầy quản cảng để bán.";
                case Chapter.Guard: return "Về Issum gặp quản cảng nhận việc cuối ngày.";
                case Chapter.Secret: return "Manh mối: tìm quanh bia cổ trên Đảo Bí Ẩn.\n[F] tại bến, chọn Đảo Bí Ẩn bằng phím 5.";
                case Chapter.Complete: return "Đã hoàn thành ngày đầu tiên. Bạn có thể khám phá tiếp.";
                case Chapter.Explore:
                    return $"Thăm {discoveryNames[Visited]}  •  {Visited}/{discoveries.Length}\n[F] tại bến, chọn đảo bằng phím số.";
                default: return "Mang dầu tới hải đăng. F để nghỉ tới tối; F lần nữa thắp đèn.";
            }
        }

        private void Marker()
        {
            var target = Objective;
            if (target == null || IssumRoomEntrance.Active != null) return;
            Rect map = IssumMinimap.Layout(Screen.width,Screen.height);
            Vector2 normalized = minimap.PositionFor(target.position);
            if (finalRoute)
                normalized = Vector2.one * .5f + Vector2.ClampMagnitude(normalized - Vector2.one * .5f, .44f);
            Vector2 point = map.position + normalized * map.width;
            if (finalRoute)
            {
                float radius = Mathf.Clamp(map.width*.035f,5f,8f);
                Matrix4x4 matrix=GUI.matrix;
                GUIUtility.RotateAroundPivot(45f,point);
                Fill(new Rect(point.x-radius,point.y-radius,2*radius,2*radius),new Color(.075f,.12f,.13f,.98f));
                Fill(new Rect(point.x-radius+2,point.y-radius+2,2*radius-4,2*radius-4),new Color(1f,.79f,.32f));
                GUI.matrix=matrix;
            }
            else
                Fill(new Rect(point.x-5,point.y-5,10,10),new Color(1f,.76f,.25f));
            if (IslandLife.UI.IslandMissionDistanceHUD.ReplacesWorldMarker(this)) return;
            Camera view = atmosphere.playerView;
            Vector3 world = view.WorldToScreenPoint(target.position + Vector3.up * 1.35f);
            if (world.z <= 0 || world.x < 20 || world.x > Screen.width - 20 || world.y < 20 || world.y > Screen.height - 20) return;
            GUI.Label(new Rect(world.x-48,Screen.height-world.y-12,96,24),
                "◆ " + Mathf.RoundToInt(Vector3.Distance(notes.player.position,target.position)) + " m",centered);
        }

        private void Banner(float y, string message)
        {
            float width = Mathf.Min(515,Screen.width*.91f);
            var rect = new Rect((Screen.width-width)*.5f,y,width,37);
            Fill(rect,new Color(.055f,.086f,.115f,.94f));
            GUI.Label(rect,message,centered);
        }

        private void InteractionBanner()
        {
            float width = Mathf.Min(300,Screen.width*.85f);
            var rect = new Rect((Screen.width-width)*.5f,Screen.height*.5f+28,width,38);
            GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0f,new Color(1f,1f,1f,.94f),0f,8f);
            GUI.Label(rect,"[F]  " + prompt,interactionText);
        }

        private static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
