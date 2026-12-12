using UnityEngine;

namespace IslandSurvival.Player
{
    // Dùng cùng camera và AudioListener cho ba chế độ để giữ nguyên hậu kỳ và HUD.
    [DisallowMultipleComponent, RequireComponent(typeof(IssumFirstPersonView))]
    [DefaultExecutionOrder(-90)]
    public sealed class IssumVillageCamera : MonoBehaviour
    {
        public enum Mode { FirstPerson, Shoulder, ThirdPerson }
        [SerializeField] private Transform hands;
        [SerializeField] private GameObject shovel;
        [SerializeField] private Bounds[] sceneryBounds = System.Array.Empty<Bounds>();
        private IssumFirstPersonView source;
        private UnityEngine.Camera view;
        private int originalMask;
        private float boom, swingUntil, impactUntil;
        private Vector3 previousEye;
        private CharacterController capsule;
        private float smoothEyeY, stridePhase, gaitBlend;
        private bool snap = true;
        private IslandFirstPersonArms riggedHands;
        private readonly RaycastHit[] hits = new RaycastHit[64];

        public Mode Current { get; private set; }
        public bool FollowMovement => Current == Mode.ThirdPerson;
        public string Label => Current == Mode.FirstPerson ? "Thứ nhất" : Current == Mode.Shoulder ? "Qua vai" : "Thứ ba";
        public float CameraDistance => boom;
        public float HandActionAmount=>Mathf.Sin(Mathf.Clamp01((swingUntil-Time.time)/.33f)*Mathf.PI);
        public bool BodyVisible { get; private set; }

        public void AttachHands(Transform model, GameObject heldShovel)
        {
            hands = model;
            shovel = heldShovel;
            riggedHands = model != null ? model.GetComponent<IslandFirstPersonArms>() : null;
        }

        public void SetSceneryBounds(Bounds[] worldBounds) => sceneryBounds = worldBounds;

        private void Awake()
        {
            source = GetComponent<IssumFirstPersonView>();
            view = GetComponent<UnityEngine.Camera>();
            capsule = source.player != null ? source.player.GetComponent<CharacterController>() : null;
            originalMask = view.cullingMask;
            riggedHands = hands != null ? hands.GetComponent<IslandFirstPersonArms>() : null;
        }

        public void NextMode() => SetMode(((int)Current + 1) % 3);

        public void SetMode(int mode)
        {
            Current = (Mode)Mathf.Clamp(mode,0,2);
            snap = true;
            if (source == null || source.player == null) return;
            if (!FollowMovement) source.player.transform.rotation = Quaternion.Euler(0,source.LookYaw,0);
            RefreshView(0f);
        }

        public void EquipShovel(bool equipped)
        {
            if (shovel != null) shovel.SetActive(equipped);
        }

        public void PlayHandMotion() => swingUntil = Time.time + .33f;
        public void ShakeOnImpact() => impactUntil = Time.time + .27f;
        public void Snap() => snap = true;

        private void LateUpdate() => RefreshView(Time.deltaTime);

        private void RefreshView(float elapsed)
        {
            if (source == null || source.player == null || view == null) return;
            var actor = source.player;
            Vector3 eye = source.EyeWorldPosition;
            bool teleported = (eye - previousEye).sqrMagnitude > 1.4f * 1.4f;
            previousEye = eye;
            if(Current==Mode.FirstPerson&&!snap&&!teleported&&capsule!=null&&capsule.isGrounded&&!actor.IsSwimming&&Mathf.Abs(smoothEyeY-eye.y)<.12f)
                smoothEyeY=Mathf.Lerp(smoothEyeY,eye.y,1-Mathf.Exp(-elapsed*18));
            else smoothEyeY=eye.y;
            if(Current==Mode.FirstPerson)eye.y=smoothEyeY;
            bool walking=Current==Mode.FirstPerson&&actor.IsMoving&&!actor.IsSwimming&&capsule!=null&&capsule.isGrounded;
            gaitBlend=Mathf.MoveTowards(gaitBlend,walking?1:0,elapsed*6);
            if(walking)stridePhase+=actor.CurrentPlanarSpeed*elapsed/.35f*Mathf.PI*2;
            if(Current==Mode.FirstPerson)eye+=Quaternion.Euler(0,source.LookYaw,0)*new Vector3(Mathf.Sin(stridePhase)*.0012f,Mathf.Cos(stridePhase*2)*(actor.IsRunning?.0028f:.0015f),0)*gaitBlend;
            float pitch = source.LookPitch;
            float yaw = source.LookYaw;
            Vector3 offset = Vector3.zero;
            if (Current != Mode.FirstPerson)
            {
                bool shoulder = Current == Mode.Shoulder;
                pitch = Mathf.Clamp(pitch+(shoulder?4f:16f), -72f, 78f);
                offset = Quaternion.Euler(pitch,yaw,0) * Vector3.back * (shoulder?.83f:1.56f);
                offset += Quaternion.Euler(0,yaw,0) * Vector3.right * (shoulder?.26f:0f) + Vector3.up*(shoulder?.025f:.10f);
            }
            Vector3 aim = offset.normalized;
            float permitted = offset.magnitude;
            if (permitted > 0f)
            {
                var ray = new Ray(eye,aim);
                int count = Physics.SphereCastNonAlloc(eye,.085f,aim,hits,permitted+.04f,~0,QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var hit = hits[i];
                    if (hit.collider == null || hit.transform.IsChildOf(actor.transform)) continue;
                    permitted = Mathf.Min(permitted, Mathf.Max(0f,hit.distance-.035f));
                }
                foreach (var bounds in sceneryBounds)
                {
                    if (bounds.SqrDistance(eye) > permitted*permitted) continue;
                    if (bounds.Contains(eye))
                    {
                        permitted = 0f;
                        break;
                    }
                    if (bounds.IntersectRay(ray,out float distance))
                        permitted = Mathf.Min(permitted,Mathf.Max(0f,distance-.025f));
                }
            }
            // Thu ngắn ngay khi có vật chắn. Nới từ từ để camera không giật khi ra khỏi góc hẹp.
            boom = snap || teleported ? permitted : Mathf.Min(permitted,Mathf.MoveTowards(boom,permitted,2.8f*elapsed));
            snap = false;
            float impact=Mathf.Clamp01((impactUntil-Time.time)/.27f);
            float shake=impact*Mathf.Sin(Time.time*58f)*1.25f;
            Vector3 cameraPosition=eye+aim*boom;
            if(Current!=Mode.FirstPerson)
            {
                // Keep the near plane above steep ground, even when the boom starts in a slope.
                var origin=new Vector3(cameraPosition.x,eye.y+.15f,cameraPosition.z);
                int count=Physics.RaycastNonAlloc(origin,Vector3.down,hits,Mathf.Max(.4f,eye.y-cameraPosition.y+.35f),~0,QueryTriggerInteraction.Ignore);
                float floor=float.NegativeInfinity;
                for(int i=0;i<count;i++)
                {
                    var h=hits[i];
                    if(h.collider==null||h.transform.IsChildOf(actor.transform)||h.normal.y<.65f||h.point.y>eye.y-.08f)continue;
                    floor=Mathf.Max(floor,h.point.y);
                }
                if(!float.IsNegativeInfinity(floor))cameraPosition.y=Mathf.Max(cameraPosition.y,Mathf.Min(eye.y,floor+Mathf.Max(.065f,view.nearClipPlane+.035f)));
            }
            transform.SetPositionAndRotation(cameraPosition,Quaternion.Euler(pitch+shake,yaw,shake*.35f));
            BodyVisible = Current != Mode.FirstPerson && boom >= .27f;
            int bit = 1 << source.hiddenPlayerLayer;
            int mask = BodyVisible ? originalMask | bit : originalMask & ~bit;
            if (view.cullingMask != mask) view.cullingMask = mask;
            if (hands == null) return;
            bool showHands = Current == Mode.FirstPerson;
            if (hands.gameObject.activeSelf != showHands) hands.gameObject.SetActive(showHands);
            if (!showHands) return;
            float moving = actor.IsMoving ? 1f : 0f;
            float bob = Mathf.Sin(Time.time*(actor.IsRunning?12f:7f))*moving;
            float hand = Mathf.Clamp01((swingUntil-Time.time)/.33f);
            float lift = Mathf.Sin(hand*Mathf.PI);
            hands.localPosition = riggedHands != null
                ? new Vector3(bob*.003f,bob*.004f+lift*.008f,lift*.007f)
                : new Vector3(bob*.003f,bob*.004f-lift*.033f,lift*.026f);
            hands.localRotation = Quaternion.Euler(lift*(riggedHands != null ? -8f : 22f),0,bob*(riggedHands!=null?.40f:1.6f));
        }

        private void OnDisable()
        {
            if (view != null) view.cullingMask = originalMask;
            if (hands != null) hands.gameObject.SetActive(false);
        }
    }
}
