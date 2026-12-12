using System;
using FloatingIslandDefense;
using IslandSurvival.Player;
using UnityEngine;
using UnityEngine.AI;

namespace IslandLife
{
    public sealed partial class FirstDay
    {
        public const string FinalSaveKey = "IslandLife.Final.FirstDay.v1";
#if UNITY_EDITOR
        private static string FinalProfile => UnityEditor.SessionState.GetBool("IslandLife.Final.PlayTest", false)
            ? FinalSaveKey + ".qa" : FinalSaveKey + UnityEditor.SessionState.GetString("IslandLife.Final.SaveSuffix", "");
#else
        private const string FinalProfile = FinalSaveKey;
#endif
        private const float Sunset = 1080f;
        private const float ArrivalSeconds = 12f;
        private const int BeaconReward = 25;

        public bool finalRoute;
        public Transform fishingTeacher, fishingSpot, fishMerchant, lighthouseSweep;
        public GameObject deliveredShipment;
        public AudioClip deliveryChime;
        public NavMeshAgent[] coastalAgents = Array.Empty<NavMeshAgent>();
        public int SeaCatch { get; private set; }
        public CoastalExpedition expedition;
        public IssumMysteryTrail mysteryTrail;
        public IssumPotteryTrade potteryTrade;
        public IssumVillageRestoration villageRestoration;
        public IssumNightwatch nightwatch;
        public int ExpeditionStage { get; private set; }
        public void AddSeaCatch() { SeaCatch = Mathf.Min(SeaCatch+1,999); careers?.RecordCatch(); SaveFinal(); }
        public int SellSeaCatch()
        {
            int sold = SeaCatch;
            SeaCatch = 0;
            RewardCoins(sold*6);
            SaveFinal();
            return sold;
        }
        public bool BeaconLit => State == Chapter.Complete || eveningAt >= 0f;
        public float ShipArrival => State == Chapter.Complete ? 1f :
            BeaconLit ? Mathf.Clamp01(1f - (eveningAt - Time.time) / ArrivalSeconds) : 0f;

        private enum ScreenMode { Title, Playing, Paused, Settings, Summary }
        private enum Task { None, Guide, Cargo, Dock, FishLesson, Fish, Sale, Chest, Light, IslandRelic, RoyalGate, Mystery, Pottery, Night }
        private ScreenMode screenMode, returnScreen;
        private bool finalStarted, prepared, soldFish, trackingFish;
        private int dayNumber = 1, discoveryMask;
        private float finalSensitivity;
        private FinalProgress pendingSave;
        private int recentReward;
        private float rewardUntil;
        private IssumVillageCamera villageCamera;
        private bool residentsPage;

        private void RewardCoins(int amount, bool playChime = true)
        {
            if (amount <= 0) return;
            notes.AddCoins(amount);
            recentReward = (Time.unscaledTime < rewardUntil ? recentReward : 0) + amount;
            rewardUntil = Time.unscaledTime + 1.55f;
            if (playChime && deliveryChime != null)
                AudioSource.PlayClipAtPoint(deliveryChime, atmosphere.playerView.transform.position, .27f);
        }

        [Serializable]
        private sealed class FinalProgress
        {
            public int version, day, cargo, discovery, coins, fish, experience, samples, seaCatch, expeditionStage, mysteryState;
            public Chapter chapter;
            public float minute, yaw, arrival;
            public Vector3 position;
            public bool hasRod, fishSold, chestOpened, lampPrepared, lampLit, surveyFinished;
            public IssumPotteryTrade.ProgressData pottery;
            public IssumVillageRestoration.ProgressData village;
            public IssumNightwatch.ProgressData night;
            public int viewMode;
            public IslandResidentSocial.ProgressData careers;
            public int[] regionalJourney;
            public IslandExpeditionContracts.ProgressData islandContracts;
        }

        private void StartFinal()
        {
            foreach (var agent in coastalAgents)
            {
                if (agent == null || agent.enabled) continue;
                var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                if (!NavMesh.SamplePosition(agent.transform.position, out var floor, .6f, filter))
                {
                    Debug.LogWarning("No coastal NavMesh near " + agent.name, agent);
                    continue;
                }
                agent.transform.position = floor.position;
                agent.enabled = true;
            }
            pendingSave = ReadFinal();
            if (gameObject.scene.name == "IslandLifeFinal") CoastalSeafaring.Install(this);
            var view = atmosphere.playerView.GetComponent<IssumFirstPersonView>();
            villageCamera = view.GetComponent<IssumVillageCamera>();
            finalSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat("IslandLife.Final.Mouse", view.sensitivity), .5f, 5f);
            view.sensitivity = finalSensitivity;
            ShowScreen(ScreenMode.Title);
        }

        private void StartFinalGame(bool resume)
        {
            FinalProgress data = resume ? pendingSave : null;
            if (resume && data == null) return;
            finalStarted = true;
            ShowScreen(ScreenMode.Playing);
            if (data != null) RestoreFinal(data);
            else { if(careers!=null)careers.Restore(null);GetComponent<IslandRegionalJourney>()?.Restore(null);GetComponent<IslandExpeditionContracts>()?.Restore(null);if(nightwatch!=null)nightwatch.Restore(default); }
            Notify(data == null ? "Theo dấu vàng đến bảng tuyển người và gặp trưởng làng." : "Đã khôi phục tiến trình.");
            SaveFinal();
        }

        private void ShowScreen(ScreenMode mode)
        {
            screenMode = mode;
            StoryScreenActive=OpeningStoryVisible;
            bool playing = mode == ScreenMode.Playing;
            Time.timeScale = playing ? 1f : 0f;
            SetFinalCursor(playing);
        }

        private static void SetFinalCursor(bool playing)
        {
            Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !playing;
        }

        private void UpdateFinal()
        {
            EnsureFinalInterface();
            UpdateOpeningStory();
            if(CoastalFieldNotes.BlocksGameplayInput){ClaimsInput=true;return;}
            if(IslandResidentSocial.BlocksGameplayInput){ClaimsInput=true;return;}
            if (IslandLife.UI.IslandWorldMap.BlocksGameplayInput) { ClaimsInput=true; return; }
            if (IslandPlayModes.MenuOpen) { ClaimsInput=true; return; }
            if (screenMode != ScreenMode.Playing)
            {
                SetFinalCursor(false);
                if (screenMode == ScreenMode.Paused && Input.GetKeyDown(KeyCode.Escape))
                    ShowScreen(ScreenMode.Playing);
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                ShowScreen(ScreenMode.Paused);
                SaveFinal();
                return;
            }
            if (Input.GetKeyDown(KeyCode.J)) journal = !journal;
            if (journal && villageRestoration != null && Input.GetKeyDown(KeyCode.Tab)) residentsPage = !residentsPage;
            if (villageCamera != null && Input.GetKeyDown(KeyCode.G))
            {
                villageCamera.NextMode();
                Notify("Góc nhìn · "+villageCamera.Label);
                SaveFinal();
            }
            if (Input.GetKeyDown(villageCamera != null ? KeyCode.V : KeyCode.G) && potteryTrade != null)
            {
                potteryTrade.SetTracking(!potteryTrade.Tracked);
                if (potteryTrade.Tracked && mysteryTrail != null && mysteryTrail.Tracked) mysteryTrail.ToggleTracking();
                SaveFinal();
            }
            if (Input.GetKeyDown(KeyCode.M) && mysteryTrail!=null)
            {
                mysteryTrail.ToggleTracking();
                if (mysteryTrail.Tracked && potteryTrade != null) potteryTrade.SetTracking(false);
                SaveFinal();
            }
            if (Input.GetKeyDown(villageCamera != null ? KeyCode.K : KeyCode.V) && SideJobsOpen && !soldFish)
            {
                trackingFish = !trackingFish;
                if (trackingFish && potteryTrade != null) potteryTrade.SetTracking(false);
            }
            if (potteryTrade != null && potteryTrade.Tick(Time.deltaTime,out int potteryReward,out string potteryNotice))
            {
                RewardCoins(potteryReward);
                Notify(potteryNotice);
                SaveFinal();
            }
            int kilnIncome = villageRestoration != null ? villageRestoration.CollectAtDawn() : 0;
            if (kilnIncome > 0)
            {
                RewardCoins(kilnIncome);
                Notify($"Lò gốm vào buổi sáng · +{kilnIncome} xu");
                SaveFinal();
            }
            if (nightwatch != null) ApplyNightOutcome(nightwatch.Tick(Time.deltaTime));

            if (BeaconLit)
            {
                if (lighthouseSweep != null)
                    lighthouseSweep.localRotation = Quaternion.Euler(4f, Mathf.Sin(Time.time * .65f) * 66f, 0f);
                if (eveningAt >= 0f && Time.time >= eveningAt)
                {
                    eveningAt = -1f;
                    State = Chapter.Complete;
                    RewardCoins(BeaconReward);
                    ShowScreen(ScreenMode.Summary);
                    SaveFinal();
                    return;
                }
            }
            if (notes.player.position.y < 1f && IssumRoomEntrance.Active == null && notes.Travel(NearestDock()))
                Notify("Đã trở về bến an toàn.");
            MarkFinalDiscoveries();
            if (biteAt >= 0 && (!Near(FishingPoint, 1.6f) || Time.time > biteAt + 4f))
            {
                biteAt = -1f;
                Notify("Cá đã thoát. Bấm F để thả câu lại.");
            }
            if (!Application.isFocused || Cursor.lockState != CursorLockMode.Locked ||
                (door != null && (door.Focused != null || door.ConsumedThisFrame))) return;
            var task = FinalTarget(out var target, out prompt);
            ClaimsInput = task != Task.None;
            if (ClaimsInput && Input.GetKeyDown(KeyCode.F)) DoFinalTask(task, target);
        }

        private bool SideJobsOpen => State == Chapter.Guard || State == Chapter.Beacon || State == Chapter.Complete;

        private Transform FinalObjective()
        {
            if (HasLocalIslandMission && LocalContracts.HasActiveContract) return LocalContracts.LocalMissionObjective;
            if (careers != null && careers.ActiveJob != IslandResidentSocial.Job.None) return careers.Objective;
            if (HasTrackedPotteryMission) return potteryTrade.Objective(notes.Coins);
            if (HasLocalIslandMission) return LocalContracts.LocalMissionObjective;
            if (potteryTrade != null && potteryTrade.Tracked) return potteryTrade.Objective(notes.Coins);
            var clue=mysteryTrail!=null ? mysteryTrail.Objective(notes.player.position) : null;
            if(clue!=null) return clue;
            if (trackingFish && SideJobsOpen && !soldFish)
            {
                if (!rod) return fishingTeacher;
                return fish < 2 ? FishingPoint : fishMerchant;
            }
            switch (State)
            {
                case Chapter.Welcome: return guide;
                case Chapter.Cargo:
                    foreach (var crate in cargo)
                        if (crate.gameObject.activeSelf) return crate;
                    return null;
                case Chapter.Delivery:
                case Chapter.Guard: return dockmaster;
                case Chapter.Beacon: return BeaconLit ? null : beacon;
                default: return expedition != null ? expedition.Objective : null;
            }
        }

        private Task FinalTarget(out Transform target, out string label)
        {
            if (State == Chapter.Complete && expedition != null && expedition.Objective != null &&
                Near(expedition.Objective,1.15f))
            {
                target=expedition.Objective;
                label=ExpeditionStage==0 ? "Nhặt ấn cổ ở Đảo Rừng" : "Đặt ấn và mở cổng thành";
                return ExpeditionStage==0 ? Task.IslandRelic : Task.RoyalGate;
            }
            if (State == Chapter.Welcome && Near(guide))
            {
                target = guide; label = "Nói chuyện với trưởng làng"; return Task.Guide;
            }
            if (State == Chapter.Cargo)
                foreach (var crate in cargo)
                    if (crate.gameObject.activeSelf && Near(crate, .92f))
                    {
                        target = crate; label = "Nhặt thùng hàng"; return Task.Cargo;
                    }
            if (State != Chapter.Welcome && Near(dockmaster))
            {
                target = dockmaster;
                label = State == Chapter.Cargo || State == Chapter.Delivery ? "Giao hàng" : "Nói chuyện với quản cảng";
                return Task.Dock;
            }
            if (Near(beacon))
            {
                target = beacon;
                label = !BeaconLit && !prepared && lanternFuel ? "Châm dầu vào đèn" :
                    BeaconLit || !prepared ? "Kiểm tra công tắc hải đăng" :
                    IsDaylight ? "Chờ đến hoàng hôn" : "Thắp đèn hải đăng";
                return Task.Light;
            }
            if (SideJobsOpen && !soldFish)
            {
                if (!rod && Near(fishingTeacher))
                {
                    target = fishingTeacher; label = "Học câu cá"; return Task.FishLesson;
                }
                if (rod && fish < 2 && Near(FishingPoint, 1.15f))
                {
                    target = FishingPoint;
                    label = biteAt < 0f ? "Thả câu" : Time.time >= biteAt ? "Cá cắn câu! Kéo cần" : "Đang chờ cá cắn câu";
                    return Task.Fish;
                }
                if (Near(fishMerchant))
                {
                    target = fishMerchant; label = "Nói chuyện với người bán cá"; return Task.Sale;
                }
            }
            if (SideJobsOpen && !treasure && Near(TreasurePoint))
            {
                target = TreasurePoint; label = "Mở rương bí mật"; return Task.Chest;
            }
            if (mysteryTrail!=null && mysteryTrail.FindTarget(notes.player.position,out target,out label))
                return Task.Mystery;
            if (IssumRoomEntrance.Active == null && potteryTrade != null &&
                potteryTrade.FindTarget(notes.player.position,notes.Coins,out target,out label))
                return Task.Pottery;
            if (nightwatch != null && nightwatch.FindTarget(notes.player.position,out target,out label))
                return Task.Night;
            target = null;
            label = null;
            return Task.None;
        }

        private bool InteractFinal(Transform point)
        {
            if (!finalStarted || screenMode != ScreenMode.Playing || point == null) return false;
            var task = FinalTarget(out var target, out _);
            return target == point && DoFinalTask(task, target);
        }

        private bool DoFinalTask(Task task, Transform target)
        {
            switch (task)
            {
                case Task.Night:
                    return ApplyNightOutcome(nightwatch.Use(target));
                case Task.Pottery:
                    bool applied=potteryTrade.Use(target,notes,out int potteryReward,out string potteryMessage);
                    if (applied && target == potteryTrade.kiln && villageRestoration != null && villageRestoration.RecruitPotter())
                        potteryMessage += " · Thợ gốm đã trở về.";
                    if (applied && villageCamera != null)
                    {
                        if (target == potteryTrade.clayBank) villageCamera.PlayHandMotion();
                        villageCamera.EquipShovel(potteryTrade.Saved.upgraded);
                    }
                    if (!string.IsNullOrEmpty(potteryMessage)) Notify(potteryMessage);
                    if (!applied) return false;
                    if (potteryTrade.Tracked && mysteryTrail != null && mysteryTrail.Tracked) mysteryTrail.ToggleTracking();
                    RewardCoins(potteryReward);
                    break;
                case Task.Mystery:
                    if(!mysteryTrail.Use(target,out var clue,out int reward)) return false;
                    RewardCoins(reward,false);
                    Notify(clue);
                    break;
                case Task.IslandRelic:
                    ExpeditionStage=1;
                    expedition.SetRelicVisible(false);
                    Notify("Đã lấy ấn cổ. Theo la bàn về cổng thành Issum.");
                    break;
                case Task.RoyalGate:
                    if(!expedition.OpenCastleGate()) return false;
                    ExpeditionStage=2;
                    Notify("Hoàn thành hành trình Issum · Hải đăng, ấn cổ và cổng thành.");
                    break;
                case Task.Guide:
                    State = Chapter.Cargo;
                    bool elderReturned = villageRestoration != null && villageRestoration.RecruitElder();
                    Notify(elderReturned ? "Trưởng làng đã trở về. Lấy 3 thùng ở kho cạnh chợ rồi giao xuống bến." :
                        "Trưởng làng: Lấy 3 thùng ở kho cạnh chợ rồi giao xuống bến.");
                    break;
                case Task.Cargo:
                    cargoMask |= 1 << Array.IndexOf(cargo, target);
                    target.gameObject.SetActive(false);
                    Collected++;
                    if (Collected == cargo.Length) State = Chapter.Delivery;
                    Notify(Collected == cargo.Length ? "Đã đủ 3/3 thùng. Mang hàng xuống bến." : $"Đã nhặt thùng hàng · {Collected}/3");
                    break;
                case Task.Dock:
                    if (!TalkToHarbor()) return false;
                    break;
                case Task.FishLesson:
                    rod = true;
                    trackingFish = true;
                    Notify("Ngư dân: Cầm cần này ra cầu câu. Chờ cá cắn rồi bấm F để kéo.");
                    break;
                case Task.Fish:
                    if (!TryCatchFish()) return false;
                    if (villageCamera != null) villageCamera.PlayHandMotion();
                    break;
                case Task.Sale:
                    if (fish < 2) { Notify("Người bán cá: Mang đủ 2 con cá đến đây."); return false; }
                    fish -= 2;
                    soldFish = true;
                    trackingFish = false;
                    experience += 10;
                    RewardCoins(20);
                    Notify("Đã bán 2 cá ở chợ · +20 xu · +10 kinh nghiệm");
                    break;
                case Task.Chest:
                    treasure = true;
                    treasureChest.SetActive(false);
                    Notify("Đã tìm thấy Bùa biển trong rương.");
                    break;
                case Task.Light:
                    if (!OperateBeacon()) return false;
                    break;
                default:
                    return false;
            }
            SaveFinal();
            return true;
        }

        private bool ApplyNightOutcome(IssumNightwatch.Outcome outcome)
        {
            if (!outcome.save) return false;
            if (outcome.coins < 0) notes.TrySpendCoins(-outcome.coins);
            else RewardCoins(outcome.coins);
            if (!string.IsNullOrEmpty(outcome.notice)) Notify(outcome.notice);
            SaveFinal();
            return true;
        }

        private bool TalkToHarbor()
        {
            switch (State)
            {
                case Chapter.Cargo:
                    Notify($"Quản cảng: Bạn có {Collected}/3 thùng. Gom đủ ở kho cạnh chợ rồi quay lại.");
                    return false;
                case Chapter.Delivery:
                    State = Chapter.Guard;
                    RewardCoins(Reward);
                    deliveredShipment.SetActive(true);
                    Notify("Đã giao 3/3 thùng · +50 xu. Quản cảng có việc ở hải đăng.");
                    return true;
                case Chapter.Guard:
                    State = Chapter.Beacon;
                    lanternFuel = true;
                    Notify("Quản cảng: Trong lô hàng có dầu. Chuẩn bị đèn để dẫn chuyến tàu về muộn.");
                    return true;
                default:
                    Notify(BeaconLit ? "Quản cảng: Cảm ơn bạn đã dẫn tàu về!" :
                        "Quản cảng: Mang dầu đến hải đăng. Ngư dân ở bến. Rương ở cạnh thuyền kéo lên bờ.");
                    return false;
            }
        }

        private bool TryCatchFish()
        {
            if (biteAt < 0f)
            {
                biteAt = Time.time + 3f + fish;
                Notify("Đã thả câu. Chờ cá cắn rồi bấm F.");
                return true;
            }
            if (Time.time < biteAt || Time.time > biteAt + 4f)
            {
                biteAt = -1f;
                Notify("Cá đã thoát. Bấm F để thả câu lại.");
                return false;
            }
            biteAt = -1f;
            fish++;
            Notify($"Đã câu được cá · {fish}/2");
            return true;
        }

        private bool IsDaylight => Mathf.Repeat(atmosphere.Minutes, 1440f) >= 360f &&
            Mathf.Repeat(atmosphere.Minutes, 1440f) < Sunset;

        private bool OperateBeacon()
        {
            if (BeaconLit) { Notify("Hải đăng đang sáng. Hãy nhìn về phía bến."); return false; }
            if (State != Chapter.Beacon)
            {
                Notify("Công tắc chưa hoạt động. Hãy nhận dầu của quản cảng sau khi giao hàng.");
                return false;
            }
            if (!prepared)
            {
                if (!lanternFuel) return false;
                prepared = true;
                lanternFuel = false;
                Notify(IsDaylight ? "Đã châm dầu. Bấm F để chờ đến hoàng hôn." : "Đã châm dầu. Bấm F để thắp đèn.");
            }
            else if (IsDaylight)
            {
                atmosphere.townClock.currentMinute = Mathf.Floor(atmosphere.Minutes / 1440f) * 1440f + Sunset;
                Notify("Đã đến hoàng hôn. Bấm F để thắp đèn.");
            }
            else
            {
                eveningAt = Time.time + ArrivalSeconds;
                SetBeacon(true);
                Notify("Đèn đã sáng. Nhìn về phía bến để thấy tàu trở về.");
            }
            return true;
        }

        private void SetBeacon(bool lit)
        {
            if (beaconLight != null) beaconLight.enabled = lit;
            if (lighthouseSweep != null) lighthouseSweep.gameObject.SetActive(lit);
        }

        private void MarkFinalDiscoveries()
        {
            for (int i = 0; i < discoveries.Length; i++)
            {
                int flag = 1 << i;
                if ((discoveryMask & flag) != 0 || !Near(discoveries[i], 2.5f)) continue;
                discoveryMask |= flag;
                Visited++;
                Notify("Đã khám phá " + discoveryNames[i]);
                SaveFinal();
            }
        }

        private FinalProgress ReadFinal()
        {
            if (!PlayerPrefs.HasKey(FinalProfile)) return null;
            try
            {
                var data = JsonUtility.FromJson<FinalProgress>(PlayerPrefs.GetString(FinalProfile));
                if (data != null && data.version == 1 && data.day >= 1 && data.coins >= 0 &&
                    data.cargo >= 0 && data.cargo < (1 << cargo.Length) && data.fish >= 0 && data.fish <= 2 &&
                    data.discovery >= 0 && data.discovery < (1 << discoveries.Length) &&
                    float.IsFinite(data.minute) && float.IsFinite(data.arrival) &&
                    (data.chapter == Chapter.Welcome || data.chapter == Chapter.Cargo ||
                     data.chapter == Chapter.Delivery || data.chapter == Chapter.Guard ||
                     data.chapter == Chapter.Beacon || data.chapter == Chapter.Complete)) return data;
            }
            catch (ArgumentException) { }
            return null;
        }

        private void SaveFinal()
        {
            if (!finalStarted) return;
            var room = IssumRoomEntrance.Active;
            Transform location = room != null ? room.islandReturn :
                CoastalSeafaring.Active != null && CoastalSeafaring.Active.IsBoarded ? notes.landingPoints[NearestDock()] : notes.player;
            float yaw = location == notes.player && villageCamera != null ?
                atmosphere.playerView.GetComponent<IssumFirstPersonView>().LookYaw : location.eulerAngles.y;
            var data = new FinalProgress
            {
                version = 1, day = dayNumber, chapter = State, cargo = cargoMask, discovery = discoveryMask,
                coins = notes.Coins, fish = fish, experience = experience, seaCatch = SeaCatch, expeditionStage=ExpeditionStage,
                mysteryState=mysteryTrail!=null?mysteryTrail.Saved:0,
                careers=careers!=null?careers.Saved:null,
                regionalJourney=GetComponent<IslandRegionalJourney>()?.progress,
                islandContracts=GetComponent<IslandExpeditionContracts>()?.Saved,
                pottery=potteryTrade!=null?potteryTrade.Saved:default,
                village=villageRestoration!=null?villageRestoration.Saved:default,
                night=nightwatch!=null?nightwatch.Saved:default,
                viewMode=villageCamera!=null?(int)villageCamera.Current:0,
                hasRod = rod, fishSold = soldFish, chestOpened = treasure, lampPrepared = prepared,
                lampLit = BeaconLit, arrival = ShipArrival, minute = atmosphere.Minutes,
                position = location.position, yaw = yaw,
                samples = notes.SurveyMask(), surveyFinished = notes.SurveyTurnedIn
            };
            PlayerPrefs.SetString(FinalProfile, JsonUtility.ToJson(data));
            pendingSave = data;
            PlayerPrefs.Save();
        }

        private void RestoreFinal(FinalProgress data)
        {
            careers?.Restore(data.careers);
            GetComponent<IslandRegionalJourney>()?.Restore(data.regionalJourney);
            GetComponent<IslandExpeditionContracts>()?.Restore(data.islandContracts);
            State = data.chapter;
            deliveredShipment.SetActive(SideJobsOpen);
            dayNumber = data.day;
            atmosphere.townClock.currentMinute = data.minute;
            SeaCatch = Mathf.Clamp(data.seaCatch,0,999);
            ExpeditionStage = Mathf.Clamp(data.expeditionStage,0,2);
            if(mysteryTrail!=null) mysteryTrail.Restore(data.mysteryState);
            if(potteryTrade!=null) potteryTrade.Restore(data.pottery);
            if (villageRestoration != null)
            {
                villageRestoration.Restore(data.village);
                if (State != Chapter.Welcome) villageRestoration.RecruitElder();
                if (potteryTrade != null && (potteryTrade.Saved.samplePaid || potteryTrade.Saved.baking > 0))
                    villageRestoration.RecruitPotter();
            }
            if (nightwatch != null) nightwatch.Restore(data.night);
            if(expedition!=null) expedition.SetRelicVisible(ExpeditionStage==0);
            cargoMask = data.cargo;
            discoveryMask = data.discovery;
            Collected = 0; Visited = 0;
            for (int i = 0; i < cargo.Length; i++)
            {
                bool picked = (cargoMask & (1 << i)) != 0;
                cargo[i].gameObject.SetActive(!picked);
                if (picked) Collected++;
            }
            for (int i = 0; i < discoveries.Length; i++)
                if ((discoveryMask & (1 << i)) != 0) Visited++;
            notes.AddCoins(data.coins - notes.Coins);
            notes.RestoreSurvey(data.samples, data.surveyFinished);
            fish = data.fish;
            experience = data.experience;
            rod = data.hasRod;
            soldFish = data.fishSold;
            treasure = data.chestOpened;
            treasureChest.SetActive(!treasure);
            prepared = data.lampPrepared;
            lanternFuel = State == Chapter.Beacon && !prepared;
            SetBeacon(data.lampLit);
            if (data.lampLit && State == Chapter.Beacon)
                eveningAt = Time.time + ArrivalSeconds * (1f - Mathf.Clamp01(data.arrival));
            if (State == Chapter.Complete && dayNumber == 1) ShowScreen(ScreenMode.Summary);

            var player = notes.player;
            if (float.IsFinite(data.position.sqrMagnitude) && float.IsFinite(data.yaw) && data.position.y >= 1f)
            {
                var controller = player.GetComponent<CharacterController>();
                controller.enabled = false;
                player.SetPositionAndRotation(data.position, Quaternion.Euler(0f, data.yaw, 0f));
                atmosphere.playerView.GetComponent<IssumFirstPersonView>().AlignYaw(data.yaw);
                controller.enabled = true;
                Physics.SyncTransforms();
            }
            if (villageCamera != null)
            {
                villageCamera.SetMode(data.viewMode);
                villageCamera.EquipShovel(potteryTrade != null && potteryTrade.Saved.upgraded);
            }
        }

        private void NextDay()
        {
            dayNumber = 2;
            float begin = nightwatch != null ? atmosphere.Minutes-360f : atmosphere.Minutes;
            atmosphere.townClock.currentMinute = Mathf.Floor(begin / 1440f) * 1440f + 1440f + 420f;
            ShowScreen(ScreenMode.Playing);
            SaveFinal();
        }

        private string FinalInstruction()
        {
            if (potteryTrade != null && potteryTrade.Tracked) return potteryTrade.Instruction(notes.Coins);
            if(mysteryTrail!=null && mysteryTrail.Tracked) return mysteryTrail.Instruction;
            if (trackingFish && SideJobsOpen && !soldFish)
                return !rod ? "Gặp ngư dân ở bến." : fish < 2 ? $"Câu cá ở cầu tàu · {fish}/2" : "Mang 2 con cá đến người bán cá ở chợ.";
            switch (State)
            {
                case Chapter.Welcome: return "Gặp trưởng làng cạnh bảng tuyển người.";
                case Chapter.Cargo: return $"Lấy thùng hàng ở kho cạnh chợ · {Collected}/3";
                case Chapter.Delivery: return "Mang hàng xuống bến · 3/3 thùng";
                case Chapter.Guard: return "Giao tại bến 3/3 · Gặp quản cảng để nhận dầu đèn.";
                case Chapter.Beacon:
                    return BeaconLit ? "Tàu đang tiến về bến." : !prepared ? "Mang dầu lên hải đăng và châm vào đèn." :
                        IsDaylight ? "Bấm F tại công tắc để chờ đến hoàng hôn." : "Bấm F tại công tắc để thắp đèn.";
                default:
                    if(expedition!=null) return ExpeditionStage==0 ? "La bàn đã mở. Sang Đảo Rừng tìm ấn cổ." :
                        ExpeditionStage==1 ? "Mang ấn cổ về cổng thành Issum." : "Hành trình Issum hoàn thành · 3/3.";
                    return "Tàu đã về bến. Bạn có thể tiếp tục khám phá Issum.";
            }
        }

        private string InventoryLine()
        {
            int carried = State == Chapter.Cargo || State == Chapter.Delivery ? Collected : 0;
            return $"Thùng hàng {carried} · Cá {fish} · Dầu đèn {(lanternFuel ? 1 : 0)}\n" +
                $"Cá biển {SeaCatch} · Cần câu {(rod ? 1 : 0)}\nBùa biển {(treasure ? 1 : 0)} · Mẫu khảo sát {notes.Samples}";
        }

        private GUIStyle finalHudText, finalHudMeta, finalHudTitle, finalHudKeys, finalHudReward;
        private readonly GUIContent finalObjectiveLabel = new GUIContent();
        private readonly GUIContent finalControlsLabel = new GUIContent();

        private void DrawFinal()
        {
            if (IslandLife.UI.IslandWorldMap.IsOpen || CoastalFieldNotes.BlocksGameplayInput) return;
            if (screenMode != ScreenMode.Playing)
            {
                DrawFinalMenu();
                return;
            }
            if (Event.current.type != EventType.Repaint) return;
            if (finalHudText == null)
            {
                finalHudText = new GUIStyle(text) { wordWrap = true, fontStyle = FontStyle.Bold };
                finalHudMeta = new GUIStyle(text) { clipping=TextClipping.Clip };
                finalHudTitle = new GUIStyle(finalHudMeta) { fontStyle = FontStyle.Bold };
                finalHudKeys = new GUIStyle(finalHudMeta) { richText = true, wordWrap = true };
                finalHudReward = new GUIStyle(finalHudTitle) { alignment = TextAnchor.MiddleCenter };
                finalHudText.normal.textColor = new Color(.97f,.96f,.90f);
                finalHudMeta.normal.textColor = new Color(.75f,.83f,.83f);
                finalHudTitle.normal.textColor = new Color(.97f,.78f,.42f);
                finalHudKeys.normal.textColor = new Color(.83f,.89f,.88f);
                finalHudReward.normal.textColor = new Color(1f,.84f,.47f);
            }
            float scale = Mathf.Clamp(Screen.height / 850f,.88f,1.28f);
            float width = Mathf.Min(344f*scale, Screen.width * .49f);
            float inner=width-32*scale;
            finalHudTitle.fontSize=Mathf.RoundToInt(14*scale);
            finalHudMeta.fontSize=Mathf.RoundToInt(13*scale);
            finalHudKeys.fontSize=Mathf.RoundToInt(14*scale);
            finalHudText.fontSize=Mathf.RoundToInt(17*scale);
            finalObjectiveLabel.text=LocalMissionText;
            finalControlsLabel.text=mysteryTrail!=null ?
                "<b>[J]</b> Sổ tay    <b>[M]</b> Vọng Triều    <b>[Esc]</b> Tạm dừng" :
                "<b>[J]</b> Túi đồ và công việc    <b>[Esc]</b> Tạm dừng";
            if (potteryTrade != null) finalControlsLabel.text += villageCamera != null ? "    <b>[V]</b> Đơn gốm" : "    <b>[G]</b> Đơn gốm";
            if (villageCamera != null) finalControlsLabel.text += "    <b>[G]</b> Góc nhìn";
            finalControlsLabel.text += HasLocalIslandMission ? "    <b>[U]</b> Làm việc    <b>[F7]</b> Hợp đồng    <b>[Chuột phải]</b> Đổi đảo" : "    <b>[Chuột phải]</b> Đổi đảo";
            float objectiveHeight=Mathf.Max(28*scale,finalHudText.CalcHeight(finalObjectiveLabel,inner));
            float progressAt=53*scale+objectiveHeight+9*scale;
            float keysHeight=Mathf.Max(22*scale,finalHudKeys.CalcHeight(finalControlsLabel,inner));
            var hud = new Rect(16,16,width,progressAt+19*scale+keysHeight);
            if (nightwatch != null)
            {
                hud.y=Screen.height-hud.height-16;
                DrawNightStatus(new Rect(hud.x,hud.y-51*scale,hud.width,43*scale),scale);
            }
            float left=hud.x+16*scale;
            Chrome.Panel(hud,14*scale,new Color(.052f,.094f,.125f,.83f));
            int minute = Mathf.FloorToInt(Mathf.Repeat(atmosphere.Minutes, 1440f));
            GUI.Label(new Rect(left,hud.y+6*scale,inner,21*scale),
                $"NGÀY {(nightwatch!=null?nightwatch.DayNumber:dayNumber)}  ·  {minute / 60:00}:{minute % 60:00}  ·  {atmosphere.Weather}  ·  {notes.Coins} xu", finalHudMeta);
            GUI.Label(new Rect(left,hud.y+30*scale,inner,21*scale),"◆  "+LocalMissionTitle,finalHudTitle);
            GUI.Label(new Rect(left,hud.y+53*scale,inner,objectiveHeight),finalObjectiveLabel,finalHudText);
            float progress=potteryTrade!=null && potteryTrade.Tracked ? potteryTrade.Progress :
                mysteryTrail!=null && mysteryTrail.Tracked ? mysteryTrail.Progress :
                trackingFish && SideJobsOpen && !soldFish ? Mathf.Clamp01(fish/2f) :
                State == Chapter.Welcome ? .06f : State == Chapter.Cargo ? .16f + Collected*.15f :
                State == Chapter.Delivery ? .63f : State == Chapter.Guard ? .78f :
                State == Chapter.Beacon ? .86f + ShipArrival*.14f :
                expedition!=null ? (ExpeditionStage+1)/3f : 1f;
            if(HasLocalIslandMission)progress=LocalContracts.LocalMissionProgress;
            if(HasTrackedCareerMission)progress=careers.ActiveJob==IslandResidentSocial.Job.Farm?careers.Step/3f:careers.ActiveJob==IslandResidentSocial.Job.Fishing?careers.Step/2f:0f;
            Fill(new Rect(left,hud.y+progressAt,inner,4*scale),new Color(.23f,.32f,.36f,.93f));
            Fill(new Rect(left,hud.y+progressAt,inner*progress,4*scale),new Color(.91f,.66f,.29f));
            GUI.Label(new Rect(left,hud.y+progressAt+11*scale,inner,keysHeight),finalControlsLabel,finalHudKeys);
            if (journal) DrawFinalJournal(width,nightwatch!=null?16:hud.yMax+8);
            if (ClaimsInput && !string.IsNullOrEmpty(prompt)) InteractionBanner();
            if (Time.unscaledTime < noticeUntil) Banner(Screen.height * .84f, notice);
            if (Time.unscaledTime < rewardUntil) DrawCoinReward(scale);
            Marker();
        }

        private void DrawNightStatus(Rect panel,float scale)
        {
            float health=nightwatch.Health, max=nightwatch.MaxHealth;
            GUI.DrawTexture(panel,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                new Color(.045f,.075f,.085f,.82f),0,7*scale);
            var track=new Rect(panel.x+12*scale,panel.y+29*scale,panel.width-24*scale,5*scale);
            Fill(track,new Color(.29f,.21f,.24f));
            track.width*=Mathf.Clamp01(health/max);
            Fill(track,new Color(.77f,.31f,.29f));
            GUI.Label(new Rect(panel.x+12*scale,panel.y+4*scale,panel.width-24*scale,24*scale),
                $"Máu {Mathf.CeilToInt(health)}/{max:0}    ·    {nightwatch.Status}",finalHudMeta);
            float hurt=nightwatch.Hurt;
            if(hurt<=0f)return;
            var edge=new Color(.58f,.025f,.066f,hurt*.26f);
            float depth=Mathf.Max(10,Screen.height*.027f);
            Fill(new Rect(0,0,Screen.width,depth),edge);
            Fill(new Rect(0,Screen.height-depth,Screen.width,depth),edge);
            Fill(new Rect(0,depth,depth,Screen.height-2*depth),edge);
            Fill(new Rect(Screen.width-depth,depth,depth,Screen.height-2*depth),edge);
        }

        private void DrawCoinReward(float scale)
        {
            float time = Mathf.Clamp01((rewardUntil-Time.unscaledTime)/1.55f);
            var previous = GUI.color;
            GUI.color = new Color(previous.r,previous.g,previous.b,previous.a*Mathf.Clamp01(time*3f));
            finalHudReward.fontSize = Mathf.RoundToInt((22+4*Mathf.Sin(time*Mathf.PI))*scale);
            GUI.Label(new Rect(Screen.width*.5f-80,Screen.height*.42f-26*(1-time),160,34*scale),
                $"✦  +{recentReward} xu",finalHudReward);
            GUI.color = previous;
        }

        private void DrawFinalJournal(float width,float y)
        {
            if (villageRestoration != null && residentsPage)
            {
                var residents = new Rect(16,y,width,180);
                Fill(residents,new Color(.055f,.086f,.115f,.96f));
                GUI.Label(new Rect(29,y+10,width-24,24),"CƯ DÂN   ·   TAB  Túi đồ",finalHudTitle);
                GUI.Label(new Rect(29,y+37,width-24,138),villageRestoration.Roster,text);
                return;
            }
            float inventoryHeight = potteryTrade != null ? 260 : 216;
            if (nightwatch != null) inventoryHeight+=23;
            Fill(new Rect(16, y, width, inventoryHeight), new Color(.055f, .086f, .115f, .94f));
            string sideJobs = !SideJobsOpen ? "Việc phụ mở sau khi giao hàng." :
                (soldFish ? "Đã bán cá · +20 xu" : $"{(villageCamera!=null?"K":"V")} Theo dõi việc câu cá / trở lại việc chính") +
                "\n" + (treasure ? "Đã tìm thấy rương" : "Tìm rương cạnh chiếc thuyền kéo lên bờ.");
            GUI.Label(new Rect(29, y+9, width - 24, inventoryHeight - 14),
                $"Túi đồ{(villageRestoration!=null?"    ·    TAB Cư dân":"")}\n{InventoryLine()}\n\nGiao tại bến: {(SideJobsOpen ? 3 : 0)}/3 thùng\n" +
                $"Đã khám phá: {Visited}/{discoveries.Length}\n{sideJobs}" +
                (potteryTrade != null ? "\n\n"+potteryTrade.Ledger : string.Empty) +
                (nightwatch != null ? $"\n{nightwatch.Badge} · {nightwatch.Nights} đêm" : string.Empty), text);
            string journalNotes = mysteryTrail != null ? mysteryTrail.Notes : string.Empty;
            if (potteryTrade != null && potteryTrade.Saved.watchNoteRead)
                journalNotes += (journalNotes.Length > 0 ? "\n\n" : string.Empty) +
                    "Nước dưới vạch nhạt: men bãi cát tới vỉa sét.\n" +
                    "Nước chạm vạch sẫm: đi cầu gỗ và các mặt đá phẳng.\n" +
                    "Đường qua chòi luôn khô; nhìn cọc rồi chọn lối.";
            if(journalNotes.Length > 0)
            {
                float notesHeight = Mathf.Max(36, finalHudText.CalcHeight(new GUIContent(journalNotes), width - 26) + 16);
                var notesPanel=new Rect(16,y+inventoryHeight+6,width,notesHeight);
                Fill(notesPanel,new Color(.055f,.086f,.115f,.94f));
                GUI.Label(new Rect(notesPanel.x+13,notesPanel.y+8,width-24,notesPanel.height-12),
                    journalNotes,finalHudText);
            }
        }

        private void DrawFinalMenu() { DrawLiquidMenu(); }

        private void OpenFinalSettings()
        {
            returnScreen = screenMode;
            ShowScreen(ScreenMode.Settings);
        }
    }
}




