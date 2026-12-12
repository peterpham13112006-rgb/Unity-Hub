using System.Collections.Generic;
using FloatingIslandDefense;
using UnityEngine;

namespace IslandLife
{
    [DefaultExecutionOrder(-20)]
    public sealed class CoastalFieldNotes : MonoBehaviour
    {
        public Transform player;
        public CoastalResource[] sites;
        public Transform[] landingPoints;
        public string[] destinations;
        public Transform surveyBoard;

        public const int SurveyReward = 25;
        private const float GatherRange = .92f;
        private const float DockRange = 1.2f;
        private readonly HashSet<CoastalResource> surveySites = new HashSet<CoastalResource>();
        private readonly HashSet<CoastalResource> collected = new HashSet<CoastalResource>();

        private CoastalResource target;
        private IssumDoorInteraction doorInteraction;
        private FirstDay firstDay;
        private int nearbyDock = -1;
        private bool choosing, atSurveyBoard;
        private string notice;
        private float until;
        private GUIStyle promptStyle;
        private static CoastalFieldNotes pickerOwner;
        private static int pickerBlockedFrame = -1;
        private float pickerOldScale, nextPickerAt;
        private CursorLockMode pickerOldCursor;
        private bool pickerOldVisible, travelNotice;
        private Vector2 pickerScroll;
        private GUIStyle pickerHeading, pickerText;
        private struct NativeRoom { public Transform frame; public Bounds bounds; }
        private readonly List<NativeRoom> nativeRooms = new List<NativeRoom>();
        private bool nativeRoomsCached;
        public bool IsIslandPickerOpen => choosing;
        public static bool BlocksGameplayInput => pickerOwner != null && pickerOwner.choosing || Time.frameCount <= pickerBlockedFrame;
        public int LastTravelDestination { get; private set; } = -1;
        public event System.Action<int> Arrived;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPickerStatics() { pickerOwner = null; pickerBlockedFrame = -1; }
        public int Samples { get; private set; }
        public int SurveySamples => collected.Count;
        public int SurveyGoal => surveySites.Count;
        public int Coins { get; private set; }
        internal void AddCoins(int amount) => Coins += amount;
        internal bool TrySpendCoins(int amount)
        {
            if (amount <= 0 || Coins < amount) return false;
            Coins -= amount;
            return true;
        }
        internal int SurveyMask()
        {
            int mask = 0;
            for (int i = 0; i < sites.Length; i++)
                if (collected.Contains(sites[i])) mask |= 1 << i;
            return mask;
        }

        internal void RestoreSurvey(int mask, bool turnedIn)
        {
            for (int i = 0; i < sites.Length; i++)
            {
                var site = sites[i];
                if (site == null || (mask & (1 << i)) == 0 || !collected.Add(site)) continue;
                Samples += site.Gather();
            }
            SurveyTurnedIn = turnedIn;
        }
        public bool SurveyTurnedIn { get; private set; }
        public bool ClaimsInteraction => choosing || BlocksGameplayInput || (firstDay != null && firstDay.ClaimsInput) ||
            nearbyDock >= 0 || (atSurveyBoard && !SurveyTurnedIn) || target != null;
        private bool SurveyReady => SurveyGoal > 0 && SurveySamples == SurveyGoal && !SurveyTurnedIn;
        private bool CanTurnIn => SurveyReady && (surveyBoard != null ? atSurveyBoard : nearbyDock == 0);

        private void Awake()
        {
            if (sites != null)
                foreach (var site in sites)
                    if (site != null) surveySites.Add(site);
            if (player != null) doorInteraction = player.GetComponent<IssumDoorInteraction>();
            firstDay = GetComponent<FirstDay>();
        }

        private void Update()
        {
            target = null;
            nearbyDock = -1;
            atSurveyBoard = false;
            if (choosing)
            {
                if (!PickerContextAllowed()) { CloseIslandPicker(); return; }
                if (!Application.isFocused) return;
                if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.F))
                { CloseIslandPicker(); return; }
                int count = IslandChoiceCount;
                for (int i = 0; i < Mathf.Min(9, count); i++)
                    if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) { SelectIsland(i); return; }
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
                return;
            }
            if (Application.isFocused && Cursor.lockState == CursorLockMode.Locked && Input.GetMouseButtonDown(1) && Time.unscaledTime >= nextPickerAt)
            {
                // RMB is travel in this gameplay scene. Building mode keeps its own cancel action.
                if (IslandSurvival.Building.BuildingSystem.Instance == null || !IslandSurvival.Building.BuildingSystem.Instance.IsBuildingMode)
                { if (OpenIslandPicker()) return; }
            }
            if (player == null || IssumRoomEntrance.Active != null || !Application.isFocused ||
                Cursor.lockState != CursorLockMode.Locked ||
                (doorInteraction != null && (doorInteraction.Focused != null || doorInteraction.ConsumedThisFrame)) ||
                (firstDay != null && firstDay.ClaimsInput))
            {
                return;
            }

            atSurveyBoard = InRange(surveyBoard, DockRange);
            for (int i = 0; i < landingPoints.Length; i++)
                if (InRange(landingPoints[i], DockRange)) { nearbyDock = i; break; }

            if (CanTurnIn && !choosing)
            {
                if (Input.GetKeyDown(KeyCode.F)) TryTurnInSurvey();
                return;
            }
            if (nearbyDock >= 0)
            {
                if (Input.GetKeyDown(KeyCode.F))
                {
                    OpenIslandPicker();
                }
                return;
            }

            if (atSurveyBoard && !SurveyTurnedIn)
            {
                if (Input.GetKeyDown(KeyCode.F))
                    Notify("Thu mẫu trên bốn đảo rồi mang báo cáo về bến Issum");
                return;
            }

            float best = GatherRange * GatherRange;
            foreach (var site in sites)
            {
                if (site == null || !site.Available) continue;
                float distance = (site.transform.position - player.position).sqrMagnitude;
                if (distance >= best) continue;
                target = site;
                best = distance;
            }
            if (target != null && Input.GetKeyDown(KeyCode.F) && GatherSample(target) > 0) target = null;
        }

        public int GatherSample(CoastalResource site)
        {
            if (site == null || site.sampleYield <= 0 || !surveySites.Contains(site) || !InRange(site.transform, GatherRange) ||
                collected.Contains(site)) return 0;
            int quantity = site.Gather();
            if (quantity <= 0) return 0;
            collected.Add(site);
            Samples += quantity;
            Notify("+ " + quantity + " " + site.resourceName + "  •  " + SurveySamples + "/" + SurveyGoal + " điểm khảo sát");
            return quantity;
        }

        public bool TryTurnInSurvey()
        {
            Transform deliveryPoint = surveyBoard != null ? surveyBoard :
                landingPoints != null && landingPoints.Length > 0 ? landingPoints[0] : null;
            if (!SurveyReady || !InRange(deliveryPoint, DockRange)) return false;
            SurveyTurnedIn = true;
            Coins += SurveyReward;
            Notify("Đã nộp báo cáo khảo sát  •  +" + SurveyReward + " xu");
            return true;
        }

        private bool InRange(Transform point, float range) =>
            player != null && point != null && IssumRoomEntrance.Active == null &&
            (player.position - point.position).sqrMagnitude <= range * range;

        private int IslandChoiceCount => landingPoints == null || destinations == null ? 0 : Mathf.Min(landingPoints.Length, destinations.Length);
        private bool PickerContextAllowed()
        {
            if (player == null || IslandChoiceCount < 1 || IsInsidePhysicalHome() || FirstDay.StoryScreenActive ||
                UI.IslandWorldMap.BlocksGameplayInput || IslandResidentSocial.BlocksGameplayInput || IslandPlayModes.MenuOpen) return false;
            var capsule = player.GetComponent<CharacterController>();
            if (capsule == null || !capsule.enabled) return false;
            if (firstDay != null && firstDay.finalRoute && !firstDay.CareerPlaying) return false;
            if (IslandSurvival.Building.BuildingSystem.Instance != null && IslandSurvival.Building.BuildingSystem.Instance.IsBuildingMode) return false;
            if (CoastalSeafaring.Active != null && CoastalSeafaring.Active.IsBoarded) return false;
            if (IslandResidentSocial.Active != null && (IslandResidentSocial.Active.FarmActionActive || IslandResidentSocial.Active.FishingLineOut)) return false;
            var night = firstDay != null ? firstDay.GetComponent<IssumNightwatch>() : null;
            if (night != null && night.Health <= 0) return false;
            if (IslandSurvival.Survival.SurvivalStats.Instance != null && IslandSurvival.Survival.SurvivalStats.Instance.Health <= 0) return false;
            return true;
        }
        public bool IsInsidePhysicalHome()
        {
            if (player == null) return false;
            if (IssumRoomEntrance.Active != null || JapaneseIslandRevision.InsideHome(player.position)) return true;
            var night = firstDay != null ? firstDay.GetComponent<IssumNightwatch>() : null;
            if (night != null && night.home != null)
            {
                var p = night.home.InverseTransformPoint(player.position);
                if (Mathf.Abs(p.x) < 2.62f && p.z > -3.45f && p.z < 2.25f && p.y > -.19f && p.y < 2.7f) return true;
            }
            if (!nativeRoomsCached)
            {
                nativeRoomsCached = true;
                var settlement = FindAnyObjectByType<IslandSettlementRevision>();
                if (settlement != null) foreach (var district in settlement.districts)
                {
                    foreach (var home in district.homes) CacheRoom(home);
                    CacheRoom(district.landmark);
                }
            }
            foreach (var room in nativeRooms)
                if (room.frame != null && (player.position - room.frame.position).sqrMagnitude < 36 && room.bounds.Contains(room.frame.InverseTransformPoint(player.position))) return true;
            return false;
        }
        private void CacheRoom(Transform home)
        {
            if (home == null) return;
            var floor = home.Find("Structure collision • clear entrance/COL_0")?.GetComponent<BoxCollider>();
            if (floor == null) return;
            var min = new Vector3(float.MaxValue,float.MaxValue,float.MaxValue);
            var max = new Vector3(float.MinValue,float.MinValue,float.MinValue);
            for (int k=0;k<8;k++)
            {
                var p=home.InverseTransformPoint(floor.transform.TransformPoint(floor.center+Vector3.Scale(floor.size*.5f,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1))));
                min=Vector3.Min(min,p);max=Vector3.Max(max,p);
            }
            float floorTop=max.y,ceiling=floorTop+.6f;
            foreach(var box in home.GetComponentsInChildren<BoxCollider>())
                if(box!=floor&&!box.isTrigger&&box.name.StartsWith("COL_",System.StringComparison.Ordinal)&&(box.size.x<.13f||box.size.z<.13f)&&box.size.y>.4f)
                    ceiling=Mathf.Max(ceiling,home.InverseTransformPoint(box.transform.TransformPoint(box.center+Vector3.up*box.size.y*.5f)).y);
            min.x+=.035f;max.x-=.035f;min.z+=.035f;max.z-=.035f;min.y=floorTop-.07f;max.y=ceiling;
            var bounds=new Bounds();bounds.SetMinMax(min,max);nativeRooms.Add(new NativeRoom{frame=home,bounds=bounds});
        }
        public bool OpenIslandPicker()
        {
            if (choosing) return true;
            if (Time.timeScale <= 0 || !PickerContextAllowed() || pickerOwner != null && pickerOwner != this && pickerOwner.choosing) return false;
            pickerOldScale = Time.timeScale; pickerOldCursor = Cursor.lockState; pickerOldVisible = Cursor.visible;
            choosing = true; pickerOwner = this; pickerBlockedFrame = Time.frameCount; pickerScroll = Vector2.zero;
            Time.timeScale = 0; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            return true;
        }
        public void CloseIslandPicker()
        {
            if (!choosing) return;
            choosing = false; if (pickerOwner == this) pickerOwner = null;
            pickerBlockedFrame = Time.frameCount; nextPickerAt = Time.unscaledTime + .2f;
            Time.timeScale = pickerOldScale; Cursor.lockState = pickerOldCursor; Cursor.visible = pickerOldVisible;
        }
        public bool SelectIsland(int index)
        {
            if (!choosing || !PickerContextAllowed()) return false;
            return Travel(index);
        }
        private void OnDisable() { CloseIslandPicker(); }

        public bool Travel(int index)
        {
            if (player == null || landingPoints == null || destinations == null || index < 0 ||
                index >= landingPoints.Length || index >= destinations.Length || IssumRoomEntrance.Active != null) return false;
            var capsule = player.GetComponent<CharacterController>();
            var landing = landingPoints[index];
            if (capsule == null || landing == null) return false;
            bool fromPicker = choosing;
            if (fromPicker) CloseIslandPicker();
            if (IslandSurvival.Fishing.FishingSystem.Instance != null && IslandSurvival.Fishing.FishingSystem.Instance.IsFishing)
                IslandSurvival.Fishing.FishingSystem.Instance.CancelFishing();
            capsule.enabled = false;
            player.SetPositionAndRotation(landing.position, landing.rotation);
            var view = player.GetComponentInChildren<IslandSurvival.Player.IssumFirstPersonView>();
            if (view == null && firstDay != null && firstDay.atmosphere != null && firstDay.atmosphere.playerView != null)
                view = firstDay.atmosphere.playerView.GetComponent<IslandSurvival.Player.IssumFirstPersonView>();
            view?.AlignYaw(landing.eulerAngles.y);
            capsule.enabled = true;
            player.GetComponent<IslandSurvival.Player.PlayerController>()?.ResetMovement();
            Physics.SyncTransforms();
            LastTravelDestination = index;
            firstDay?.RefreshIslandMission();
            Arrived?.Invoke(index);
            if (fromPicker && firstDay != null && firstDay.finalRoute) firstDay.SaveCareerProgress();
            Notify("Đã cập bến " + destinations[index]);
            travelNotice = true;
            return true;
        }

        private void Notify(string text)
        {
            notice = text;
            travelNotice = false;
            until = Time.unscaledTime + 3.5f;
        }

        private void OnGUI()
        {
            if(FirstDay.StoryScreenActive)return;
            if (choosing) { DrawIslandPicker(); return; }
            if (Event.current.type != EventType.Repaint) return;
            if (SurveyGoal > 0 && firstDay == null)
            {
                string objective = SurveyTurnedIn ? "Đã nộp báo cáo" : SurveySamples == SurveyGoal
                    ? "Về bến Issum để nộp (+" + SurveyReward + " xu)" : "Thu mẫu tại " + SurveySamples + "/" + SurveyGoal + " điểm";
                GUI.Box(new Rect(18, 18, 239, 60), "Khảo sát quần đảo  •  " + Coins + " xu\n" + objective);
            }
            if (CanTurnIn) Prompt("Nộp báo cáo khảo sát");
            else if (nearbyDock >= 0) Prompt("Chọn bến đến");
            else if (atSurveyBoard && !SurveyTurnedIn) Prompt("Đọc bảng khảo sát");
            else if (target != null) Prompt("Thu mẫu " + target.resourceName);

            if (Time.unscaledTime < until && (firstDay == null || travelNotice))
                GUI.Box(new Rect(Screen.width * .5f - 170, Screen.height * .80f, 340, 32), notice);
        }

        private void DrawIslandPicker()
        {
            if (pickerHeading == null)
            {
                pickerHeading = new GUIStyle(GUI.skin.label) { fontSize = 23, fontStyle = FontStyle.Bold };
                pickerHeading.normal.textColor = new Color(.98f,.94f,.82f);
                pickerText = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
                pickerText.normal.textColor = new Color(.88f,.93f,.94f);
            }
            int oldDepth = GUI.depth; GUI.depth = -950;
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.015f,.035f,.05f,.43f),0,0);
            float width=Mathf.Min(540,Screen.width-32),height=Mathf.Min(Screen.height-32,156+IslandChoiceCount*48);
            var panel=new Rect((Screen.width-width)*.5f,(Screen.height-height)*.5f,width,height);
            var chrome=UI.IslandLiquidChrome.For(firstDay!=null&&firstDay.atmosphere!=null?firstDay.atmosphere.playerView:Camera.main);
            chrome.Panel(panel,23,new Color(.08f,.16f,.19f,.82f));
            GUI.Label(new Rect(panel.x+22,panel.y+16,width-86,34),"DI CHUYỂN GIỮA CÁC ĐẢO",pickerHeading);
            if(chrome.Button(new Rect(panel.xMax-58,panel.y+15,38,34),"×",20)){CloseIslandPicker();GUI.depth=oldDepth;return;}
            GUI.Label(new Rect(panel.x+22,panel.y+56,width-44,42),"Chọn đảo để cập bến. Tiến độ nhiệm vụ được giữ lại.\nChuột phải / Esc: đóng · Phím 1–6 hoặc bấm chọn đảo.",pickerText);
            var viewport=new Rect(panel.x+20,panel.y+108,width-40,height-128);
            pickerScroll=GUI.BeginScrollView(viewport,pickerScroll,new Rect(0,0,viewport.width-20,IslandChoiceCount*48),false,false);
            int current=IslandRegionContext.Resolve(this);
            for(int i=0;i<IslandChoiceCount;i++)
            {
                if(landingPoints[i]==null)continue;
                string label=(i+1)+"  "+(string.IsNullOrEmpty(destinations[i])?"Đảo "+(i+1):destinations[i]);
                if(i==current)label+="  · Đang ở đây / về bến";
                if(chrome.Button(new Rect(0,i*48,viewport.width-22,41),label,16)){GUI.EndScrollView();SelectIsland(i);GUI.depth=oldDepth;return;}
            }
            GUI.EndScrollView(); GUI.depth=oldDepth;
        }

        private void Prompt(string message)
        {
            if (promptStyle == null)
            {
                promptStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                promptStyle.normal.textColor = new Color(.08f, .10f, .13f);
            }
            var panel = new Rect(Screen.width * .5f - 127, Screen.height * .5f + 28, 254, 38);
            var key = new Rect(panel.x + 6, panel.y + 6, 26, 26);
            GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, .95f), 0f, 8f);
            GUI.DrawTexture(key, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(.87f, .89f, .93f), 0f, 5f);
            GUI.Label(key, "F", promptStyle);
            GUI.Label(new Rect(key.xMax + 2, panel.y, panel.width - key.width - 8, panel.height), message, promptStyle);
        }
    }
}

