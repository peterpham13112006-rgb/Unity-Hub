using System;
using FloatingIslandDefense;
using IslandLife.UI;
using UnityEngine;

namespace IslandLife
{
    // An additive mission layer. Cargo belongs only to these contracts, never the survival inventory.
    [DisallowMultipleComponent, DefaultExecutionOrder(-80)]
    public sealed class IslandExpeditionContracts : MonoBehaviour
    {
        public enum ActionKind { Work, Collect, Deliver, TimedWork }
        [Serializable] public sealed class Step
        {
            public string label;
            public Transform point;
            public ActionKind kind;
            public float duration = 3;
            public int amount = 1;
            public float hazardPeriod = 12, safeWindow = 7, phaseOffset;
        }
        [Serializable] public sealed class Contract
        {
            public string id, title, brief;
            public int reward = 30;
            public float timeLimit;
            public Step[] steps = Array.Empty<Step>();
        }
        [Serializable] public sealed class Region
        {
            public int regionIndex;
            public string name;
            public Transform basePoint;
            public float radius = 55;
            public Contract[] contracts = Array.Empty<Contract>();
        }
        [Serializable] public sealed class ProgressData
        {
            public int version = 1;
            public int[] completedByRegion = Array.Empty<int>();
            public int activeRegion = -1, step, cargo;
            public float remaining;
            public SuspendedContract[] suspendedByRegion = Array.Empty<SuspendedContract>();
        }
        [Serializable] public sealed class SuspendedContract
        {
            public bool active;
            public int step, cargo;
            public float remaining;
        }

        public FirstDay day;
        public CoastalFieldNotes notes;
        public Region[] regions = Array.Empty<Region>();
        [Min(1)] public int cargoCapacity = 3;
        public KeyCode journalKey = KeyCode.F7, actionKey = KeyCode.U;
        ProgressData data = new ProgressData();
        bool journalOpen, channeling;
        float work, regionCheckAt, messageUntil;
        string message = "";
        int lastAnnouncedRegion = -1;
        bool routePending;
        Transform lastPresentedObjective;
        Vector3 lastPresentedPosition;
        GUIStyle text, heading;

        public int CurrentRegion { get; private set; } = -1;
        public int ActiveRegion => data.activeRegion;
        public bool HasActiveContract => Active != null;
        public bool JournalOpen => journalOpen;
        public bool ShowsLocalMission => ValidRegion(CurrentRegion) && notes != null && notes.player != null &&
            (CurrentRegion > 0 || HasActiveContract || IslandRegionContext.IsAnnex(notes.player.position,0));
        public bool ShowsHUD => Playable && (ShowsLocalMission || HasActiveContract || journalOpen || Time.unscaledTime < messageUntil);
        public string LocalMissionTitle => ValidRegion(CurrentRegion) ? "NHIỆM VỤ " + IslandRegionContext.RegionName(CurrentRegion).ToUpperInvariant() : "KHÁM PHÁ QUẦN ĐẢO";
        public Transform LocalMissionObjective => ValidRegion(CurrentRegion) ? (HasActiveContract && ActiveRegion == CurrentRegion ? Objective : IsComplete(CurrentRegion) ? null : regions[CurrentRegion].basePoint) : null;
        public string LocalMissionText
        {
            get
            {
                if (!ValidRegion(CurrentRegion)) return "Đến một hòn đảo để xem công việc tại đó.";
                if (IsComplete(CurrentRegion)) return "Đã hoàn thành cả 3 hợp đồng trên đảo. Khám phá hoặc đến đảo khác để nhận công việc mới.";
                if (!HasActiveContract || ActiveRegion != CurrentRegion) return regions[CurrentRegion].contracts[CurrentContractIndex(CurrentRegion)].title + "\nĐến bảng hợp đồng của đảo · U nhận việc · F7 xem sổ";
                if (CurrentStep == null) return Active.title + "\nQuay về bảng hợp đồng · U nhận thưởng";
                return Active.title + (Active.timeLimit > 0 ? " · " + Mathf.CeilToInt(Remaining) + "s" : "") + "\nGiữ U: " + CurrentStep.label +
                    "\nVật tư " + Cargo + "/" + cargoCapacity + " · " + CurrentStepIndex + "/" + Active.steps.Length +
                    (CurrentStep.kind == ActionKind.TimedWork ? WorkWindowOpen ? " · Nhịp an toàn" : " · Chờ " + Mathf.CeilToInt(WindowWaitSeconds) + "s" : "") +
                    (IsWorking ? " · " + Mathf.RoundToInt(WorkFraction * 100) + "%" : "");
            }
        }
        public float LocalMissionProgress => !ValidRegion(CurrentRegion) ? 0 : IsComplete(CurrentRegion) ? 1 :
            (CurrentContractIndex(CurrentRegion) + (HasActiveContract ? (CurrentStepIndex + WorkFraction) / Mathf.Max(1, Active.steps.Length + 1) : 0)) / 3f;
        public int Cargo => data.cargo;
        public int CurrentStepIndex => data.step;
        public float Remaining => data.remaining;
        public float WorkFraction => CurrentStep == null ? 0 : Mathf.Clamp01(work / Mathf.Clamp(CurrentStep.duration, .1f, 20));
        public bool IsWorking => channeling;
        public int CompletedActions { get; private set; }
        public int CompletedContracts { get; private set; }
        public int Retries { get; private set; }
        public string LastMessage => message;
        public Contract Active => ValidRegion(data.activeRegion) && CurrentContractIndex(data.activeRegion) < regions[data.activeRegion].contracts.Length
            ? regions[data.activeRegion].contracts[CurrentContractIndex(data.activeRegion)] : null;
        public Step CurrentStep => Active != null && Active.steps != null && data.step >= 0 && data.step < Active.steps.Length ? Active.steps[data.step] : null;
        public Transform Objective => !HasActiveContract ? (ValidRegion(CurrentRegion) && !IsComplete(CurrentRegion) ? regions[CurrentRegion].basePoint : null)
            : CurrentStep != null ? CurrentStep.point : regions[data.activeRegion].basePoint;
        public bool WorkWindowOpen => CurrentStep == null || CurrentStep.kind != ActionKind.TimedWork ||
            Mathf.Repeat(Time.time + CurrentStep.phaseOffset, Mathf.Max(1, CurrentStep.hazardPeriod)) < Mathf.Clamp(CurrentStep.safeWindow, .2f, Mathf.Max(1, CurrentStep.hazardPeriod));
        public float WindowWaitSeconds
        {
            get
            {
                if (CurrentStep == null || CurrentStep.kind != ActionKind.TimedWork || WorkWindowOpen) return 0;
                float period = Mathf.Max(1, CurrentStep.hazardPeriod);
                return period - Mathf.Repeat(Time.time + CurrentStep.phaseOffset, period);
            }
        }
        bool Playable => day != null && notes != null && notes.player != null && day.CareerPlaying && Time.timeScale > 0 &&
            !CoastalFieldNotes.BlocksGameplayInput && !IslandPlayModes.MenuOpen && !IslandResidentSocial.BlocksGameplayInput && !IslandWorldMap.BlocksGameplayInput && IssumRoomEntrance.Active == null;

        bool ValidRegion(int i) => regions != null && i >= 0 && i < regions.Length && regions[i] != null && regions[i].basePoint != null && regions[i].contracts != null;
        public int CurrentContractIndex(int region) => data.completedByRegion != null && region >= 0 && region < data.completedByRegion.Length ? data.completedByRegion[region] : 0;
        public bool IsComplete(int region) => ValidRegion(region) && CurrentContractIndex(region) >= regions[region].contracts.Length;
        public ProgressData Saved => new ProgressData
        {
            version = 2, completedByRegion = (int[])data.completedByRegion.Clone(), activeRegion = data.activeRegion,
            step = data.step, cargo = data.cargo, remaining = data.remaining, suspendedByRegion = CopySlots(data.suspendedByRegion)
        };
        static SuspendedContract[] CopySlots(SuspendedContract[] slots)
        {
            if(slots==null)return Array.Empty<SuspendedContract>();var copy=new SuspendedContract[slots.Length];
            for(int i=0;i<slots.Length;i++)if(slots[i]!=null)copy[i]=new SuspendedContract{active=slots[i].active,step=slots[i].step,cargo=slots[i].cargo,remaining=slots[i].remaining};return copy;
        }

        void Awake() { Restore(null); }
        public void Restore(ProgressData value)
        {
            data = new ProgressData { version=2, completedByRegion = new int[regions == null ? 0 : regions.Length], suspendedByRegion = new SuspendedContract[regions == null ? 0 : regions.Length] };
            if (value != null)
            {
                for (int i = 0; i < data.completedByRegion.Length; i++)
                    if (ValidRegion(i) && value.completedByRegion != null && i < value.completedByRegion.Length)
                        data.completedByRegion[i] = Mathf.Clamp(value.completedByRegion[i], 0, regions[i].contracts.Length);
                if(value.suspendedByRegion!=null)for(int i=0;i<Mathf.Min(value.suspendedByRegion.Length,data.suspendedByRegion.Length);i++)
                {
                    var slot=value.suspendedByRegion[i];if(slot==null||!slot.active||!ValidRegion(i)||IsComplete(i))continue;var contract=regions[i].contracts[CurrentContractIndex(i)];
                    data.suspendedByRegion[i]=new SuspendedContract{active=true,step=Mathf.Clamp(slot.step,0,contract.steps.Length),cargo=Mathf.Clamp(slot.cargo,0,cargoCapacity),remaining=contract.timeLimit>0&&float.IsFinite(slot.remaining)?Mathf.Clamp(slot.remaining,0,contract.timeLimit):0};
                    if(contract.timeLimit>0&&data.suspendedByRegion[i].remaining<=0)data.suspendedByRegion[i]=null;
                }
                if (ValidRegion(value.activeRegion) && !IsComplete(value.activeRegion))
                {
                    data.activeRegion = value.activeRegion;
                    data.step = Mathf.Clamp(value.step, 0, Active.steps == null ? 0 : Active.steps.Length);
                    data.cargo = Mathf.Clamp(value.cargo, 0, Mathf.Max(1, cargoCapacity));
                    data.remaining = Active.timeLimit > 0 && float.IsFinite(value.remaining) ? Mathf.Clamp(value.remaining, 0, Active.timeLimit) : 0;
                    if (Active.timeLimit > 0 && data.remaining <= 0) ResetActive();
                    data.suspendedByRegion[value.activeRegion]=null;
                }
            }
            channeling = journalOpen = false; work = 0; regionCheckAt = 0; CurrentRegion = lastAnnouncedRegion = -1;
            message = ""; messageUntil = 0;
            routePending=true;lastPresentedObjective=null;
        }
        public void RefreshRegion()
        {
            int next=IslandRegionContext.Resolve(notes);if(next==CurrentRegion){UpdateLocalRoute();return;}
            bool changed=false;
            if(HasActiveContract&&ActiveRegion!=next)
            {
                data.suspendedByRegion[ActiveRegion]=new SuspendedContract{active=true,step=data.step,cargo=data.cargo,remaining=data.remaining};ResetActive();changed=true;
            }
            CurrentRegion=next;channeling=false;work=0;
            if(ValidRegion(next)&&!HasActiveContract&&!IsComplete(next))
            {
                var slot=data.suspendedByRegion[next];if(slot!=null&&slot.active){data.activeRegion=next;data.step=slot.step;data.cargo=slot.cargo;data.remaining=slot.remaining;data.suspendedByRegion[next]=null;changed=true;}
            }
            if(ValidRegion(next)&&next!=lastAnnouncedRegion){lastAnnouncedRegion=next;Say("Đã đến "+IslandRegionContext.RegionName(next)+" · "+(HasActiveContract?"Tiếp tục hợp đồng đang làm":IsComplete(next)?"Đã hoàn thành công việc trên đảo":"Nhiệm vụ riêng của đảo đã hiển thị · U nhận tại bảng"));}
            routePending=true;UpdateLocalRoute();
            if(changed&&day!=null&&day.CareerPlaying)Save();
        }
        void UpdateLocalRoute()
        {
            if(day==null||!day.CareerPlaying)return;var objective=day.Objective;
            if(objective!=lastPresentedObjective)routePending=true;
            var map=UI.IslandWorldMap.Active;
            // Follow a moving quest giver only while this route is still the automatic pin.
            if(objective!=null&&objective==lastPresentedObjective&&map!=null&&map.HasWaypoint&&
                (map.Waypoint-lastPresentedPosition).sqrMagnitude<.0004f&&
                (objective.position-lastPresentedPosition).sqrMagnitude>.0625f)routePending=true;
            if(!routePending||!Playable||UI.IslandWorldMap.Active==null)return;
            if(objective!=null)UI.IslandWorldMap.Active.SetWaypoint(objective.position,day.LocalMissionTitle);else UI.IslandWorldMap.Active.ClearWaypoint();
            lastPresentedObjective=objective;if(objective!=null)lastPresentedPosition=objective.position;routePending=false;
        }

        bool Near(Transform point)
        {
            if (point == null || notes == null || notes.player == null || IssumRoomEntrance.Active != null ||
                (notes.player.position - point.position).sqrMagnitude > 1.3f * 1.3f) return false;
            Vector3 from = notes.player.position + Vector3.up * .26f, to = point.position + Vector3.up * .26f;
            if (!Physics.Linecast(from, to, out var hit, ~(1 << 2), QueryTriggerInteraction.Ignore)) return true;
            return hit.transform == point || hit.transform.IsChildOf(point) || hit.transform.IsChildOf(notes.player) ||
                hit.distance + .035f >= Vector3.Distance(from, to);
        }
        void Say(string value) { message = value; messageUntil = Time.unscaledTime + 6; }
        void Save() { if (day != null) day.StoreRegionalJourney(); }
        public void RouteToObjective()
        {
            var goal = Objective;
            if (goal != null && IslandWorldMap.Active != null) IslandWorldMap.Active.SetWaypoint(goal.position,
                HasActiveContract ? Active.title + " · " + (CurrentStep == null ? "Trả việc" : CurrentStep.label) : regions[CurrentRegion].name + " · Nhận việc");
            if(day!=null)lastPresentedObjective=day.Objective;lastPresentedPosition=goal!=null?goal.position:Vector3.zero;routePending=false;
        }
        public bool Accept(int region)
        {
            RefreshRegion();
            if (!Playable || !ValidRegion(region) || HasActiveContract || IsComplete(region) || !Near(regions[region].basePoint)) return false;
            data.activeRegion = region; data.step = data.cargo = 0; data.remaining = Mathf.Max(0, Active.timeLimit);
            channeling = false; work = 0;
            Say(Active.title + ": " + Active.brief + (Active.timeLimit > 0 ? " · Giới hạn " + Active.timeLimit.ToString("0") + " giây." : ""));
            RouteToObjective(); Save(); return true;
        }
        public bool Interact()
        {
            RefreshRegion();
            if (!Playable) return false;
            if (!HasActiveContract)
            {
                int nearest = -1; float distance = float.PositiveInfinity;
                for (int i = 0; i < regions.Length; i++) if (ValidRegion(i) && !IsComplete(i) && Near(regions[i].basePoint))
                { float d = (regions[i].basePoint.position - notes.player.position).sqrMagnitude; if (d < distance) { distance = d; nearest = i; } }
                return nearest >= 0 && Accept(nearest);
            }
            if (!Near(Objective)) { Say("Theo dấu vàng đến điểm làm việc. F7 xem hợp đồng đang nhận."); return false; }
            if (CurrentStep == null) return ClaimReward();
            if (!WorkWindowOpen) { Say("Đang có nguy hiểm tại trạm. Chờ nhịp an toàn rồi giữ U; tiến độ đã hoàn thành vẫn được giữ."); return false; }
            if (CurrentStep.kind == ActionKind.Collect && data.cargo + Mathf.Clamp(CurrentStep.amount, 1, Mathf.Max(1, cargoCapacity)) > Mathf.Max(1, cargoCapacity))
            { Say("Đầy hành trang công trình. Giao vật tư đang mang trước; sức chứa " + cargoCapacity + "."); return false; }
            if (CurrentStep.kind == ActionKind.Deliver && data.cargo < Mathf.Clamp(CurrentStep.amount, 1, Mathf.Max(1, cargoCapacity)))
            { Say("Chưa đủ kiện vật tư cho lần giao này."); return false; }
            channeling = true; work = 0; return true;
        }
        public bool TickWork(float seconds)
        {
            if (!channeling || !Playable || CurrentStep == null || !float.IsFinite(seconds) || seconds < 0) return false;
            if (!Near(CurrentStep.point) || !WorkWindowOpen) { channeling = false; work = 0; return false; }
            work += seconds;
            if (work < Mathf.Clamp(CurrentStep.duration, .1f, 20)) return false;
            var finished = CurrentStep;
            if (finished.kind == ActionKind.Collect) data.cargo += Mathf.Clamp(finished.amount, 1, Mathf.Max(1, cargoCapacity));
            if (finished.kind == ActionKind.Deliver) data.cargo -= Mathf.Clamp(finished.amount, 1, Mathf.Max(1, cargoCapacity));
            data.step++; channeling = false; work = 0; CompletedActions++;
            Say(finished.label + " · Hoàn tất. " + (CurrentStep == null ? "Quay về căn cứ để nhận thưởng." : "Tiếp theo: " + CurrentStep.label));
            RouteToObjective(); Save(); return true;
        }
        bool ClaimReward()
        {
            if (!HasActiveContract || CurrentStep != null || !Near(regions[data.activeRegion].basePoint)) return false;
            int region = data.activeRegion, reward = Mathf.Max(0, Active.reward); string title = Active.title;
            data.completedByRegion[region]++; ResetActive(); CompletedContracts++;
            notes.AddCoins(reward); Save();
            Say(title + " hoàn thành · +" + reward + " xu. " + (IsComplete(region) ? "Đã mở xong chuỗi công trình trên đảo." : "Có hợp đồng mới tại căn cứ."));
            return true;
        }
        void ResetActive() { data.activeRegion = -1; data.step = data.cargo = 0; data.remaining = 0; channeling = false; work = 0; }
        public void CancelActive()
        {
            if (!HasActiveContract) return;
            ResetActive(); Save(); Say("Đã trả hợp đồng và vật tư mượn. Có thể nhận lại ở căn cứ, không mất xu hoặc đồ sinh tồn.");
        }
        public void TickDeadline(float seconds)
        {
            RefreshRegion();
            if (!HasActiveContract || Active.timeLimit <= 0 || !Playable || !float.IsFinite(seconds) || seconds < 0) return;
            data.remaining = Mathf.Max(0, data.remaining - seconds);
            if (data.remaining > 0) return;
            Retries++; ResetActive(); Save(); Say("Hết thời gian của hợp đồng. Về căn cứ nhận lại; công trình đã hoàn thành trước đó và đồ sinh tồn không bị mất.");
        }
        void Update()
        {
            if(Time.unscaledTime>=regionCheckAt){regionCheckAt=Time.unscaledTime+.25f;RefreshRegion();}
            if (!Playable) { if (channeling) { channeling = false; work = 0; } return; }
            TickDeadline(Time.deltaTime);
            if (Input.GetKeyDown(journalKey)) journalOpen = !journalOpen;
            if (journalOpen && HasActiveContract && Input.GetKeyDown(KeyCode.Delete)) CancelActive();
            if (Input.GetKeyDown(actionKey)) Interact();
            if (Input.GetKey(actionKey)) TickWork(Time.deltaTime);
            else if (channeling) { channeling = false; work = 0; }
        }

        void Styles()
        {
            if (text != null) return;
            text = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 13 };
            heading = new GUIStyle(text) { fontStyle = FontStyle.Bold, fontSize = 15 };
            text.normal.textColor = new Color(.93f, .95f, .89f); heading.normal.textColor = new Color(1, .82f, .45f);
        }
        void OnGUI()
        {
            if (!Playable || Cursor.lockState != CursorLockMode.Locked) return;
            Styles(); float scale = Mathf.Clamp(Screen.height / 850f, .75f, 1.25f);
            var chrome = IslandLiquidChrome.For(day.atmosphere.playerView);
            if (journalOpen)
            {
                float width = Mathf.Min(480, Screen.width - 36), height = Mathf.Min(480, Screen.height - 155);
                var panel = new Rect(18, 115, width, height); chrome.Panel(panel, 18, new Color(.045f, .095f, .105f, .86f));
                GUI.Label(new Rect(panel.x + 15, panel.y + 12, width - 30, 30), "HỢP ĐỒNG CÔNG TRÌNH · F7 đóng", heading);
                float y = panel.y + 48;
                for (int i = 0; i < regions.Length; i++) if (ValidRegion(i))
                {
                    int n = CurrentContractIndex(i); var contract = n < regions[i].contracts.Length ? regions[i].contracts[n] : null;
                    GUI.Label(new Rect(panel.x + 15, y, width - 30, 42), regions[i].name + " · " + n + "/" + regions[i].contracts.Length +
                        "\n" + (contract == null ? "Đã hoàn thành toàn bộ công trình" : (data.activeRegion == i ? "Đang làm: " : "Tiếp theo: ") + contract.title), text);
                    y += 47;
                }
                GUI.Label(new Rect(panel.x + 15, y + 6, width - 30, 85), "U tại căn cứ: nhận / trả hợp đồng. Giữ U tại trạm để làm việc. Del: trả hợp đồng đang nhận.\nTúi vật tư riêng: " + data.cargo + "/" + Mathf.Max(1, cargoCapacity) + ". Mỗi lần nhận một hợp đồng. Tab xem đường; thời gian vẫn chạy khi mở sổ.", text);
            }
            if (HasActiveContract && !journalOpen && !ShowsLocalMission)
            {
                float width = Mathf.Min(400, Screen.width * .45f); var panel = new Rect((Screen.width - width) * .5f, 58, width, 89);
                chrome.Panel(panel, 14, new Color(.065f, .10f, .105f, .80f));
                GUI.Label(new Rect(panel.x + 12, panel.y + 7, width - 24, 25), Active.title + (Active.timeLimit > 0 ? " · " + Mathf.CeilToInt(data.remaining) + "s" : ""), heading);
                string line = CurrentStep == null ? "[U] Quay về căn cứ nhận thưởng" : "Giữ [U] " + CurrentStep.label;
                if (CurrentStep != null && CurrentStep.kind == ActionKind.TimedWork) line += WorkWindowOpen ? " · Nhịp an toàn" : " · Chờ " + Mathf.CeilToInt(WindowWaitSeconds) + "s";
                GUI.Label(new Rect(panel.x + 12, panel.y + 34, width - 24, 46), line + "\nVật tư " + data.cargo + "/" + Mathf.Max(1, cargoCapacity) + " · Công đoạn " + data.step + "/" + Active.steps.Length + (channeling ? " · " + Mathf.RoundToInt(WorkFraction * 100) + "%" : ""), text);
            }
            if (Time.unscaledTime < messageUntil && !journalOpen)
            {
                float width = Mathf.Min(560, Screen.width * .65f); float y = HasActiveContract ? 155 : 60;
                var panel = new Rect((Screen.width - width) * .5f, y, width, 62); chrome.Panel(panel, 12, new Color(.06f, .11f, .10f, .82f));
                GUI.Label(new Rect(panel.x + 12, panel.y + 7, width - 24, 50), message, text);
            }
        }
    }
}
