using UnityEngine;

namespace FloatingIslandDefense
{
    public sealed class IssumRoomEntrance : MonoBehaviour
    {
        public IssumDoor door;
        public CharacterController player;
        public Transform entry, exit, islandReturn, room;
        public Renderer[] exitCover;
        public string roomStyle;
        public float approachDistance;
        public static IssumRoomEntrance Active { get; private set; }
        public int visits, returns;

        private static float cooldown;
        private GameObject exitSign;
        private IslandSurvival.Player.PlayerController locomotion;
        internal GameObject ExitDecoration => exitSign;
        public Transform InteriorDoor => exit != null && exit.parent != null ? exit.parent : room;
        public bool Upgraded => approachDistance > 0f;
        public bool ExitInReach
        {
            get
            {
                if (!SharesActiveRoom || exit == null) return false;
                Vector3 at = exit.InverseTransformPoint(Feet);
                return Mathf.Abs(at.x) <= Mathf.Max(.43f, ExitHalfWidth + .20f) &&
                    at.z >= -.27f && at.z <= 1.12f && Mathf.Abs(at.y) < .42f;
            }
        }

        private bool SharesActiveRoom => Active != null && Active.room == room && Active.player == player;
        private Vector3 Feet => player.transform.TransformPoint(player.center) - Vector3.up * (player.height * .5f);

        internal bool AimsAtExit(Ray ray, out float distance)
        {
            distance = 0;
            if (!SharesActiveRoom || exit == null) return false;
            // Đo tới mặt trước khung, trước cả collider chặn ở phía sau cửa.
            var face = new Plane(exit.forward,exit.position+exit.forward*.075f);
            if (!face.Raycast(ray,out distance) || distance > 4.35f ||
                Vector3.Dot(ray.direction,exit.forward)>-.16f) return false;
            Vector3 local = exit.InverseTransformPoint(ray.GetPoint(distance));
            float width = door.targetZone != null ? door.targetZone.size.x*.5f : .27f;
            float height = door.targetZone != null ? door.targetZone.size.y : .78f;
            if (Mathf.Abs(local.x) > width+.11f || local.y<-.10f || local.y>height+.12f)
                return false;
            return !Physics.Raycast(ray,Mathf.Max(0,distance-.07f),~0,QueryTriggerInteraction.Ignore);
        }

        private void Awake()
        {
            if (!enabled) return;
            if (player != null) locomotion = player.GetComponent<IslandSurvival.Player.PlayerController>();
            if (GetComponent<IssumRoomPreview>() == null && door != null && room != null)
                gameObject.AddComponent<IssumRoomPreview>().entrance = this;
        }

        private void Update()
        {
            if (player == null || door == null || Time.time < cooldown ||
                !Application.isFocused || Cursor.lockState != CursorLockMode.Locked) return;

            Quaternion basis = locomotion != null ? locomotion.MovementBasis : player.transform.rotation;
            Vector3 movement = basis * new Vector3(Input.GetAxisRaw("Horizontal"),0f,Input.GetAxisRaw("Vertical"));
            Traverse(movement);
        }

        public void Traverse(Vector3 movement)
        {
            if (player == null || door == null) return;
            Vector3 feet = Feet;
            if (Active != null)
            {
                if (!SharesActiveRoom || exit == null) return;
                Vector3 atExit = exit.InverseTransformPoint(feet);
                if (atExit.z <= .28f && Mathf.Abs(atExit.x) <= ExitHalfWidth+.11f && ExitInReach &&
                    Vector3.Dot(movement, -exit.forward) > .12f)
                    LeaveRoom();
                return;
            }

            if (!door.IsOpen || door.IsMoving) return;
            Vector3 local = door.transform.InverseTransformPoint(feet);
            float radius = player.radius;
            // Allow for the controller skin and the depth of the decorative facade in front of the threshold.
            float reach = Upgraded ? approachDistance + .075f : .3f;
            float halfWidth = Mathf.Max(.065f, door.targetZone.size.x * .5f - radius * .72f);
            if (local.z <= reach && local.z >= -.13f && Mathf.Abs(local.x) < halfWidth &&
                Mathf.Abs(feet.y - islandReturn.position.y) < .27f && Vector3.Dot(movement, -door.outward) > .15f)
                EnterRoom();
        }

        private float ExitHalfWidth => Mathf.Max(.12f, door.targetZone.size.x * .5f - player.radius * .6f);

        public bool TryExitFromDoor() => ExitInReach && LeaveRoom();
        internal bool TryExitFromDoor(Ray aim) => (ExitInReach || AimsAtExit(aim,out _)) && LeaveRoom();

        public bool EnterRoom()
        {
            if (Active != null || player == null || room == null || entry == null || !door.IsOpen || door.IsMoving) return false;
            room.gameObject.SetActive(true);
            Active = this;
            Move(entry, false);
            if (player.gameObject.scene.name == "IslandLifeFinal")
            {
                DecorateExit();
                if (door.second == null) IssumHouseDetails.Visit(this);
            }
            visits++;
            return true;
        }

        public bool ReturnToIsland() => Active == this && LeaveRoom();

        private bool LeaveRoom()
        {
            var from = Active;
            if (from == null || from.room != room || from.player != player || islandReturn==null) return false;
            if (door.IsMoving) door.Advance(1f);
            if (!door.IsOpen && door.TryToggle(null)) door.Advance(1f);
            Move(islandReturn, true);
            Active = null;
            room.gameObject.SetActive(false);
            from.returns++;
            return true;
        }

        private void DecorateExit()
        {
            if (exitSign != null || exit == null || exitCover == null || exitCover.Length == 0 ||
                exitCover[0] == null) return;
            var finish = exitCover[0].sharedMaterial;
            float width = Mathf.Clamp(door.targetZone.size.x, .40f,1.35f);
            float height = Mathf.Clamp(door.targetZone.size.y, .58f,1.55f);
            exitSign = new GameObject("Lối ra • tay nắm và biển");
            exitSign.transform.SetParent(exit,false);
            AddPiece("Bản cửa gỗ",new Vector3(0,height*.48f,-.034f),new Vector3(width*.83f,height*.89f,.035f),
                new Color(.34f,.18f,.09f));
            AddPiece("Thanh ngang cửa",new Vector3(0,height*.29f,-.009f),new Vector3(width*.77f,.056f,.020f),
                new Color(.19f,.10f,.065f));
            AddPiece("Đĩa khóa",new Vector3(width*.27f,height*.49f,.014f),new Vector3(.043f,.078f,.027f),
                new Color(.59f,.37f,.16f));
            AddPiece("Tay nắm đồng",new Vector3(width*.25f,height*.49f,.037f),new Vector3(.080f,.026f,.040f),
                new Color(.83f,.55f,.23f));
            AddPiece("Biển lối ra",new Vector3(0,height*.79f,.024f),new Vector3(width*.38f,.078f,.027f),
                new Color(.11f,.34f,.31f));
            var caption=new GameObject("Chữ LỐI RA");
            caption.transform.SetParent(exitSign.transform,false);
            caption.transform.localPosition=new Vector3(0,height*.79f,.042f);
            caption.transform.localRotation=Quaternion.Euler(0,180,0);
            var text=caption.AddComponent<TextMesh>();
            text.text="LỐI RA";
            text.anchor=TextAnchor.MiddleCenter;
            text.alignment=TextAlignment.Center;
            text.fontSize=56;
            text.characterSize=.0065f;
            text.color=new Color(.98f,.91f,.67f);

            void AddPiece(string name,Vector3 at,Vector3 size,Color tint)
            {
                var piece=GameObject.CreatePrimitive(PrimitiveType.Cube);
                piece.name=name;
                piece.transform.SetParent(exitSign.transform,false);
                piece.transform.localPosition=at;
                piece.transform.localScale=size;
                var collision=piece.GetComponent<Collider>();
                collision.enabled=false;
                Destroy(collision);
                var renderer=piece.GetComponent<Renderer>();
                renderer.sharedMaterial=finish;
                var values=new MaterialPropertyBlock();
                values.SetColor("_BaseColor",tint);
                values.SetColor("_Color",tint);
                renderer.SetPropertyBlock(values);
            }
        }

        private void Move(Transform marker, bool leaving)
        {
            Quaternion rotation = locomotion != null ? locomotion.MovementBasis : player.transform.rotation;
            if (Upgraded)
            {
                Vector3 direction = leaving ? door.outward : entry.forward;
                float turn = Vector3.SignedAngle(leaving ? -exit.forward : -door.outward, direction, Vector3.up);
                rotation = Quaternion.AngleAxis(turn, Vector3.up) * rotation;
            }
            player.enabled = false;
            player.transform.SetPositionAndRotation(marker.position, rotation);
            var view = player.GetComponentInChildren<IslandSurvival.Player.IssumFirstPersonView>();
            if (view != null && Upgraded) view.AlignYaw(rotation.eulerAngles.y);
            var controller = player.GetComponent<IslandSurvival.Player.PlayerController>();
            if (controller != null) controller.ResetMovement();
            player.enabled = true;
            Physics.SyncTransforms();
            cooldown = Time.time + .35f;
        }
    }
}



