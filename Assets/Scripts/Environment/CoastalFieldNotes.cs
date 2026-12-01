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
        public bool ClaimsInteraction => (firstDay != null && firstDay.ClaimsInput) ||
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
            if (player == null || IssumRoomEntrance.Active != null || !Application.isFocused ||
                Cursor.lockState != CursorLockMode.Locked ||
                (doorInteraction != null && (doorInteraction.Focused != null || doorInteraction.ConsumedThisFrame)) ||
                (firstDay != null && firstDay.ClaimsInput))
            {
                choosing = false;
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
                    choosing = !choosing;
                }
                if (choosing)
                    for (int i = 0; i < destinations.Length; i++)
                        if (i != nearbyDock && Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)))
                        {
                            Travel(i);
                            choosing = false;
                            break;
                        }
                return;
            }

            choosing = false;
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

        public bool Travel(int index)
        {
            if (player == null || landingPoints == null || destinations == null || index < 0 ||
                index >= landingPoints.Length || index >= destinations.Length || IssumRoomEntrance.Active != null) return false;
            var capsule = player.GetComponent<CharacterController>();
            var landing = landingPoints[index];
            if (capsule == null || landing == null) return false;
            capsule.enabled = false;
            player.SetPositionAndRotation(landing.position, landing.rotation);
            player.GetComponentInChildren<IslandSurvival.Player.IssumFirstPersonView>()?.AlignYaw(landing.eulerAngles.y);
            capsule.enabled = true;
            Physics.SyncTransforms();
            Notify("Đã cập bến " + destinations[index]);
            return true;
        }

        private void Notify(string text)
        {
            notice = text;
            until = Time.unscaledTime + 3.5f;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (SurveyGoal > 0 && firstDay == null)
            {
                string objective = SurveyTurnedIn ? "Đã nộp báo cáo" : SurveySamples == SurveyGoal
                    ? "Về bến Issum để nộp (+" + SurveyReward + " xu)" : "Thu mẫu tại " + SurveySamples + "/" + SurveyGoal + " điểm";
                GUI.Box(new Rect(18, 18, 239, 60), "Khảo sát quần đảo  •  " + Coins + " xu\n" + objective);
            }
            if (nearbyDock >= 0 && choosing)
            {
                GUI.Box(new Rect(Screen.width * .5f - 135, Screen.height * .5f + 24, 270, 124), "Chọn bến đến  •  F đóng");
                for (int i = 0, row = 0; i < destinations.Length; i++)
                    if (i != nearbyDock)
                        GUI.Label(new Rect(Screen.width * .5f - 113, Screen.height * .5f + 50 + row++ * 19, 235, 22), (i + 1) + "   " + destinations[i]);
            }
            else if (CanTurnIn) Prompt("Nộp báo cáo khảo sát");
            else if (nearbyDock >= 0) Prompt("Chọn bến đến");
            else if (atSurveyBoard && !SurveyTurnedIn) Prompt("Đọc bảng khảo sát");
            else if (target != null) Prompt("Thu mẫu " + target.resourceName);

            if (Time.unscaledTime < until && firstDay == null)
                GUI.Box(new Rect(Screen.width * .5f - 170, Screen.height * .80f, 340, 32), notice);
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

