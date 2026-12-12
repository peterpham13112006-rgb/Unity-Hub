using System.Collections.Generic;
using FloatingIslandDefense;
using UnityEngine;
using UnityEngine.AI;

namespace IslandLife.UI
{
    // Reads the existing navigation route. This display never selects a waypoint or moves a camera.
    [DefaultExecutionOrder(280), DisallowMultipleComponent]
    public sealed class IslandMissionDistanceHUD : MonoBehaviour
    {
        public FirstDay day;
        public IslandWorldMap worldMap;
        public bool Visible { get; private set; }
        public bool EdgeIndicator { get; private set; }
        public bool Occluded { get; private set; }
        public bool BoatLeg { get; private set; }
        public bool FollowingMission { get; private set; }
        public Vector3 WorldTarget { get; private set; }
        public float DistanceMetres { get; private set; }
        public float WalkingMetres { get; private set; }
        public string DistanceText { get; private set; } = "";
        public string DestinationLabel { get; private set; } = "";
        public string GuidanceText { get; private set; } = "";
        public Rect ScreenRect { get; private set; }
        public Vector2 ArrowDirection { get; private set; }

        static IslandMissionDistanceHUD active;
        readonly List<Vector3> leg = new List<Vector3>(64);
        readonly RaycastHit[] hits = new RaycastHit[32];
        float refreshAt;
        bool hasLocalLeg, arrived;
        GUIStyle distanceStyle;
        readonly GUIContent distanceContent = new GUIContent();
        const float TextOutline = 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() { active = null; }
        void OnEnable() { if (active == null) active = this; }
        void Start() { Resolve(); }
        void Resolve()
        {
            if (day == null) day = GetComponentInParent<FirstDay>();
            // The original interface creates its map in FirstDay.Update, after component Start calls.
            if (worldMap == null) worldMap = IslandWorldMap.Active;
        }
        public static bool ReplacesWorldMarker(FirstDay source)
        { return active != null && active.isActiveAndEnabled && active.day == source; }
        bool Allowed()
        {
            Resolve();
            return day != null && day.CareerPlaying && day.notes != null && day.notes.player != null &&
                day.atmosphere != null && day.atmosphere.playerView != null && worldMap != null &&
                Time.timeScale > 0 && Cursor.lockState == CursorLockMode.Locked && !FirstDay.StoryScreenActive &&
                !CoastalFieldNotes.BlocksGameplayInput && !IslandWorldMap.BlocksGameplayInput &&
                !IslandResidentSocial.BlocksGameplayInput && !IslandPlayModes.MenuOpen &&
                IssumRoomEntrance.Active == null && !day.notes.IsInsidePhysicalHome() &&
                (CoastalSeafaring.Active == null || !CoastalSeafaring.Active.IsBoarded);
        }
        void LateUpdate()
        {
            if (!Allowed() || !worldMap.HasWaypoint) { Hide(); return; }
            if (Time.unscaledTime >= refreshAt)
            { refreshAt = Time.unscaledTime + .15f; ReadRoute(); }
            UpdateScreenState();
        }
        // Explicit refresh is also used by the production-scene QA without synthesizing input.
        public void RefreshDisplay()
        {
            if (!Allowed() || !worldMap.HasWaypoint) { Hide(); return; }
            ReadRoute(); UpdateScreenState();
        }
        void ReadRoute()
        {
            worldMap.CopyCurrentWalkingLeg(leg, out var end, out var boat, out var atEnd);
            WorldTarget = end; BoatLeg = boat; arrived = atEnd; hasLocalLeg = leg.Count > 0 || arrived;
            var objective = day.Objective;
            FollowingMission = objective != null && (worldMap.Waypoint - objective.position).sqrMagnitude < .36f;
            WalkingMetres = 0;
            for (int i = 1; i < leg.Count; i++) WalkingMetres += Vector3.Distance(leg[i - 1], leg[i]);
            DestinationLabel = BoatLeg ? "Bến đổi đảo" : FollowingMission ? MissionLabel() : worldMap.SelectedName;
            DestinationLabel = Short(DestinationLabel, 39);
        }
        string MissionLabel()
        {
            if (day.HasTrackedCareerMission)
            {
                var career = day.careers;
                if (career.ActiveJob == IslandResidentSocial.Job.Farm && career.Step < 3) return "Luống cây cần chăm sóc";
                if (career.ActiveJob == IslandResidentSocial.Job.Delivery) return "Người nhận kiện hàng";
                if (career.ActiveJob == IslandResidentSocial.Job.Fishing && career.Step < 2) return "Điểm câu ven bờ";
                return "Trở về người giao việc";
            }
            var contracts = day.GetComponent<IslandExpeditionContracts>();
            if (day.HasLocalIslandMission && contracts != null)
                return contracts.HasActiveContract ? contracts.CurrentStep != null ? contracts.CurrentStep.label : "Trả hợp đồng và nhận thưởng" : "Bảng hợp đồng của đảo";
            return string.IsNullOrEmpty(day.LocalMissionTitle) ? "Mục tiêu nhiệm vụ" : day.LocalMissionTitle;
        }
        string NearHint()
        {
            if (BoatLeg) return "Chuột phải · Chọn đảo đích";
            if (!FollowingMission) return "Đã tới điểm đánh dấu";
            if (day.HasTrackedCareerMission)
            {
                var c = day.careers;
                if (c.ActiveJob == IslandResidentSocial.Job.Farm && c.Step < 3) return "H · Chăm ruộng";
                if (c.ActiveJob == IslandResidentSocial.Job.Fishing && c.Step < 2) return "H · Thả câu / kéo câu";
                return "T · Nói chuyện và giao việc";
            }
            var contracts = day.GetComponent<IslandExpeditionContracts>();
            if (day.HasLocalIslandMission && contracts != null)
                return contracts.HasActiveContract ? contracts.CurrentStep != null ? "Giữ U · Làm việc" : "U · Nhận thưởng" : "U · Nhận hợp đồng";
            return "F · Tương tác nhiệm vụ";
        }
        void UpdateScreenState()
        {
            Visible = hasLocalLeg && worldMap.HasWaypoint;
            if (!Visible) { Hide(); return; }
            var camera = day.atmosphere.playerView;
            DistanceMetres = Vector3.Distance(day.notes.player.position, WorldTarget);
            DistanceText = Mathf.RoundToInt(DistanceMetres) + " m";
            float scale = Mathf.Clamp(Screen.height / 850f, .78f, 1.25f);
            PrepareText(scale);
            distanceContent.text = DistanceText;
            var textSize = distanceStyle.CalcSize(distanceContent);
            float width = Mathf.Ceil(textSize.x) + TextOutline * 2, height = Mathf.Ceil(textSize.y) + TextOutline * 2;
            var safe = new Rect(24 * scale + width * .5f, 126 * scale + height * .5f,
                Mathf.Max(1, Screen.width - 48 * scale - width), Mathf.Max(1, Screen.height - 280 * scale - height));
            var aim = WorldTarget + Vector3.up * .48f;
            var projected = camera.WorldToViewportPoint(aim);
            var pixel = new Vector2(projected.x * Screen.width, (1 - projected.y) * Screen.height);
            Occluded = IsBlocked(camera, aim);
            EdgeIndicator = projected.z <= 0 || !safe.Contains(pixel) || Occluded;
            var direction = new Vector2(projected.x - .5f, .5f - projected.y);
            if (projected.z <= 0)
            {
                // A goal behind and above the eye must still point back, rather than up the screen.
                var bearing = Vector3.ProjectOnPlane(WorldTarget - camera.transform.position, Vector3.up);
                if (bearing.sqrMagnitude > .00001f)
                {
                    float turn = Mathf.DeltaAngle(camera.transform.eulerAngles.y, Quaternion.LookRotation(bearing).eulerAngles.y) * Mathf.Deg2Rad;
                    direction = new Vector2(Mathf.Sin(turn), -Mathf.Cos(turn));
                }
                else direction = Vector2.down;
            }
            if (direction.sqrMagnitude < .00001f) direction = Vector2.down;
            ArrowDirection = direction.normalized;
            Vector2 center;
            if (Occluded && projected.z > 0 && safe.Contains(pixel))
            {
                // A hidden goal is a compass cue, not a label pretending to be visible through its wall.
                center = new Vector2(Screen.width * .5f, safe.yMin);
                if (leg.Count > 1)
                {
                    var next = leg[leg.Count - 1];
                    foreach (var p in leg) if (Vector3.ProjectOnPlane(p - day.notes.player.position, Vector3.up).sqrMagnitude > .25f) { next = p; break; }
                    var flat = Vector3.ProjectOnPlane(next - day.notes.player.position, Vector3.up);
                    if (flat.sqrMagnitude > .00001f)
                    {
                        float turn = Mathf.DeltaAngle(camera.transform.eulerAngles.y, Quaternion.LookRotation(flat).eulerAngles.y) * Mathf.Deg2Rad;
                        ArrowDirection = new Vector2(Mathf.Sin(turn), -Mathf.Cos(turn));
                    }
                }
            }
            else if (EdgeIndicator)
            {
                var origin = safe.center;var half = safe.size * .5f;
                float sx = Mathf.Abs(ArrowDirection.x) > .0001f ? half.x / Mathf.Abs(ArrowDirection.x) : float.PositiveInfinity;
                float sy = Mathf.Abs(ArrowDirection.y) > .0001f ? half.y / Mathf.Abs(ArrowDirection.y) : float.PositiveInfinity;
                center = origin + ArrowDirection * Mathf.Min(sx, sy);
            }
            else center = pixel;
            ScreenRect = new Rect(center.x - width * .5f, center.y - height * .5f, width, height);
            // Keep the marker outside the established minimap/route rail and the quest HUD.
            var mini = IssumMinimap.Layout(Screen.width, Screen.height);
            var rightRail = new Rect(Screen.width - Mathf.Max(mini.width + 55 * scale, 285), 0,
                Mathf.Max(mini.width + 55 * scale, 285), mini.yMax + 185 * scale);
            var leftQuest = new Rect(0, Screen.height - 320 * scale, 390 * scale, 320 * scale);
            var text = ScreenRect;
            if (text.Overlaps(rightRail)) text.y = Mathf.Min(Screen.height - text.height - 24 * scale, rightRail.yMax + 8 * scale);
            if (text.Overlaps(leftQuest)) text.y = Mathf.Max(118 * scale, leftQuest.yMin - text.height - 8 * scale);
            // Field-note and dock prompts also use this area without setting FirstDay.ClaimsInput.
            float bannerWidth = Mathf.Min(300, Screen.width * .85f);
            var interaction = new Rect((Screen.width - bannerWidth) * .5f, Screen.height * .5f + 28, bannerWidth, 38);
            var reserved = new Rect(interaction.x - 12 * scale, interaction.y - 12 * scale,
                interaction.width + 24 * scale, interaction.height + 24 * scale);
            if (text.Overlaps(reserved)) text.y = Mathf.Max(118 * scale, reserved.yMin - text.height - 12 * scale);
            // At small viewports a label can touch both the route rail and the prompt.
            // Recheck after moving it so prompt clearance cannot put it back over the rail.
            if (text.Overlaps(rightRail)) text.y = Mathf.Max(rightRail.yMax, reserved.yMax) + 8 * scale;
            if (text.Overlaps(leftQuest))
            {
                text.x = leftQuest.xMax + 8 * scale;
                text.y = Mathf.Max(text.y, Mathf.Max(rightRail.yMax, reserved.yMax) + 8 * scale);
            }
            text.x = Mathf.Clamp(text.x, TextOutline, Mathf.Max(TextOutline, Screen.width - text.width - TextOutline));
            text.y = Mathf.Clamp(text.y, TextOutline, Mathf.Max(TextOutline, Screen.height - text.height - TextOutline));
            ScreenRect = text;
            GuidanceText = DistanceMetres < .90f || arrived ? NearHint() : projected.z <= 0 ? "Đích ở phía sau · Xoay góc nhìn" : BoatLeg ? "Đến bến trước khi qua biển" :
                Occluded ? "Đích sau vật cản · Theo lối đi" : EdgeIndicator ? "Xoay góc nhìn · Theo dấu đường" : "Theo mũi tên trên mặt đất";
        }
        bool IsBlocked(Camera camera, Vector3 target)
        {
            var shift = target - camera.transform.position;float length = shift.magnitude;
            if (length < .03f) return false;
            int count = Physics.RaycastNonAlloc(camera.transform.position, shift / length, hits, length, ~(1 << 2), QueryTriggerInteraction.Ignore);
            var objective = FollowingMission && !BoatLeg ? day.Objective : null;
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.distance > length - .10f || h.collider is CharacterController ||
                    h.transform.IsChildOf(day.notes.player) || h.collider.GetComponentInParent<NavMeshAgent>() != null ||
                    objective != null && (h.transform == objective || h.transform.IsChildOf(objective))) continue;
                return true;
            }
            return false;
        }
        static string Short(string value, int count)
        { if (string.IsNullOrEmpty(value)) return "Điểm đến đã chọn";return value.Length <= count ? value : value.Substring(0, count - 1) + "…"; }
        void Hide() { Visible = EdgeIndicator = Occluded = false;hasLocalLeg = false;refreshAt = 0; }
        void OnDisable() { Hide();if (active == this) active = null; }
        void OnDestroy() { if (active == this) active = null; }
        void PrepareText(float scale)
        {
            if (distanceStyle == null)
            {
                // Explicit font/zero padding also permit exact text measurement outside OnGUI.
                distanceStyle = new GUIStyle
                {
                    font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                    fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                    clipping = TextClipping.Overflow, wordWrap = false, richText = false,
                    padding = new RectOffset(), margin = new RectOffset()
                };
            }
            distanceStyle.fontSize = Mathf.RoundToInt(22 * scale);
        }
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Visible || !Allowed()) return;
            PrepareText(Mathf.Clamp(Screen.height / 850f, .78f, 1.25f));
            var text = new Rect(ScreenRect.x + TextOutline, ScreenRect.y + TextOutline,
                ScreenRect.width - TextOutline * 2, ScreenRect.height - TextOutline * 2);
            // Only the metres are drawn. The thin outline keeps them legible over sky, sea and foliage.
            distanceStyle.normal.textColor = new Color(.025f, .04f, .045f, .95f);
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                    if (x != 0 || y != 0)
                        GUI.Label(new Rect(text.x + x * TextOutline, text.y + y * TextOutline, text.width, text.height), DistanceText, distanceStyle);
            distanceStyle.normal.textColor = FollowingMission ? new Color(1, .86f, .53f) : new Color(.63f, .90f, 1);
            GUI.Label(text, DistanceText, distanceStyle);
        }
    }
}
