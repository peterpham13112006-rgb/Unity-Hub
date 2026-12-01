using UnityEngine;

namespace FloatingIslandDefense
{
    [DefaultExecutionOrder(-80), DisallowMultipleComponent]
    public sealed class IssumDoorInteraction : MonoBehaviour
    {
        public Camera view;
        public CharacterController capsule;
        public float range = 1.05f;
        public IssumDoor Focused { get; private set; }
        private IssumRoomEntrance pendingExit;
        private int usedFrame=-1;
        public bool ConsumedThisFrame => usedFrame==Time.frameCount;
        public string Prompt => pendingExit != null ? "Ra ngoài" : Focused == null ? string.Empty : Focused.IsOpen ? "Đóng cửa" : "Mở cửa";
        private GUIStyle promptStyle;
        private GUIStyle roomHint;
        private IslandSurvival.Player.IssumFirstPersonView playerView;
        public IssumDoor[] doors;

        private const float RetainDistance = .14f;
        private void Awake()
        {
            if (view != null) playerView = view.GetComponent<IslandSurvival.Player.IssumFirstPersonView>();
        }

        private void Update()
        {
            pendingExit=null;
            if (view == null || capsule == null || Time.timeScale <= 0f)
            {
                Focused = null;
                return;
            }

            if (IssumRoomEntrance.Active != null)
            {
                Focused = null;
                var aim = playerView != null && playerView.VillageCamera != null ?
                    new Ray(playerView.EyeWorldPosition,playerView.AimRotation*Vector3.forward) :
                    new Ray(view.transform.position,view.transform.forward);
                pendingExit = ResolveInteriorExit(aim);
                if (Application.isFocused && Input.GetKeyDown(KeyCode.F)) TryUseInteriorExit(aim);
                return;
            }
            if (!Application.isFocused || Cursor.lockState != CursorLockMode.Locked)
            {
                Focused=null;
                return;
            }
            // Giữ điểm ngắm cửa ổn định khi camera và cánh cửa chuyển động.
            Vector3 feet = capsule.transform.TransformPoint(capsule.center) - Vector3.up * (capsule.height * .5f);
            Focused = ResolveDoor(new Ray(feet + Vector3.up * (capsule.height * .65f), capsule.transform.forward), Focused);
            if (Focused != null && Input.GetKeyDown(KeyCode.F))
            {
                usedFrame=Time.frameCount;
                Focused.TryToggle(capsule);
            }
        }

        public IssumRoomEntrance ResolveInteriorExit(Ray aim)
        {
            var inside=IssumRoomEntrance.Active;
            if (inside==null || inside.player!=capsule) return null;
            IssumRoomEntrance best=null;
            float nearest=float.PositiveInfinity;
            bool shared=inside.door.second!=null;
            if (inside.AimsAtExit(aim,out float distance)){best=inside;nearest=distance;}
            if (shared && doors!=null)
                foreach (var exterior in doors)
                {
                    if(exterior==null || exterior==inside.door || exterior.second==null)continue;
                    var portal=exterior.GetComponent<IssumRoomEntrance>();
                    if(portal==null||portal.room!=inside.room||!portal.AimsAtExit(aim,out distance)||distance>=nearest)continue;
                    nearest=distance;
                    best=portal;
                }
            return best ?? (inside.ExitInReach ? inside : null);
        }

        public bool TryUseInteriorExit(Ray aim)
        {
            var portal=ResolveInteriorExit(aim);
            if(portal==null||!portal.TryExitFromDoor(aim))return false;
            usedFrame=Time.frameCount;
            pendingExit=null;
            return true;
        }

        public IssumDoor FindDoor(Ray ray) => ResolveDoor(ray, null);

        public IssumDoor ResolveDoor(Ray ray, IssumDoor current)
        {
            if (doors == null || IssumRoomEntrance.Active != null) return null;
            if (TryTarget(ray.origin, current, true, out _)) return current;

            IssumDoor best = null;
            float score = float.PositiveInfinity;
            foreach (var door in doors)
            {
                if (!TryTarget(ray.origin, door, false, out float candidate) || candidate >= score) continue;
                best = door;
                score = candidate;
            }
            return best;
        }

        private bool TryTarget(Vector3 origin, IssumDoor door, bool retained, out float score)
        {
            score = float.PositiveInfinity;
            if (door == null || !door.isActiveAndEnabled || door.targetZone == null) return false;

            var zone = door.targetZone;
            Vector3 local = zone.transform.InverseTransformPoint(origin) - zone.center;
            float tolerance = retained ? RetainDistance : 0f;
            if ((!door.throughPassage && local.z < -.16f - tolerance) ||
                Mathf.Abs(local.y) > zone.size.y * .5f + .32f + tolerance)
                return false;

            float halfWidth = zone.size.x * .5f;
            if (Mathf.Abs(local.x) > halfWidth + .41f + tolerance) return false;

            float horizontal = new Vector2(local.x, local.z).magnitude;
            if (horizontal > range + tolerance) return false;
            score = horizontal;
            return true;
        }
        private void OnGUI()
        {
            if (Time.timeScale <= 0f || Event.current.type != EventType.Repaint) return;
            if (pendingExit==null && Focused==null)
            {
                if(IssumRoomEntrance.Active!=null && IssumRoomEntrance.Active.player==capsule)
                {
                    roomHint ??= new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=14};
                    roomHint.normal.textColor=new Color(.98f,.95f,.83f);
                    float width=Mathf.Min(420,Screen.width-16);
                    var hint=new Rect((Screen.width-width)*.5f,Screen.height-70,width,31);
                    GUI.DrawTexture(hint,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                        new Color(.035f,.07f,.09f,.85f),0,7);
                    GUI.Label(hint,"Lối ra · Nhìn cửa có biển rồi bấm F",roomHint);
                }
                return;
            }
            if (promptStyle == null)
            {
                promptStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                promptStyle.normal.textColor = new Color(.075f, .09f, .12f);
            }
            float scale = Mathf.Clamp(Screen.height / 900f, .74f, 1.48f);
            float center = Screen.width * .5f;
            var panel = new Rect(center - 73f * scale, Screen.height * .5f + 28f * scale, 146f * scale, 42f * scale);
            var key = new Rect(panel.x + 8f * scale, panel.y + 7f * scale, 29f * scale, 28f * scale);
            var label = new Rect(key.xMax + 3f * scale, panel.y, 96f * scale, panel.height);
            GUI.DrawTexture(new Rect(panel.x, panel.y + 2f * scale, panel.width, panel.height), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0f, new Color(.04f, .055f, .08f, .28f), 0f, 9f * scale);
            GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, .97f), 0f, 9f * scale);
            GUI.DrawTexture(key, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, new Color(.87f, .9f, .94f), 0f, 5f * scale);
            promptStyle.fontSize = Mathf.RoundToInt(17f * scale);
            GUI.Label(key, "F", promptStyle);
            GUI.Label(label, Prompt, promptStyle);
        }
    }
}


