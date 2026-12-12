using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FloatingIslandDefense
{
    // Address-specific furnishings and a live, perspective-correct view out of the room.
    public sealed class IssumHouseDetails : MonoBehaviour
    {
        private static readonly Color[] Palette =
        {
            new(.63f,.28f,.18f), new(.16f,.41f,.41f), new(.34f,.41f,.22f),
            new(.58f,.43f,.23f), new(.33f,.28f,.48f), new(.30f,.42f,.57f)
        };
        private IssumRoomEntrance entrance;
        private MeshRenderer pane;
        private Material glass, accent;
        private RenderTexture view;
        private Camera playerView, windowCamera;
        private float nextCapture;
        public int CaptureCount { get; private set; }
        public string LastCaptureState { get; private set; }
        public bool HasWindowView => view != null && view.IsCreated() && pane != null && pane.sharedMaterial == glass;
        public int AddressStyle { get; private set; }

        public static void Visit(IssumRoomEntrance portal)
        {
            var details = portal.room.GetComponent<IssumHouseDetails>();
            if (details != null)
            {
                details.entrance = portal;
                details.enabled = true;
                return;
            }
            details = portal.room.gameObject.AddComponent<IssumHouseDetails>();
            details.entrance = portal;
            details.MakeRoom();
        }

        private void MakeRoom()
        {
            Transform room = transform;
            Transform wall = room.Find("Plaster side wall");
            if (wall == null) return;
            int address = Address(entrance);
            AddressStyle = address;
            Color color = Palette[address % Palette.Length];
            var wallRenderer = wall.GetComponent<MeshRenderer>();
            var material = wallRenderer.sharedMaterial;
            accent = new Material(material) { name = "Vải nhuộm theo địa chỉ" };
            accent.SetColor("_BaseColor",color);
            var cube = wall.GetComponent<MeshFilter>().sharedMesh;

            float depth = wall.localScale.z;
            float height = wall.localScale.y;
            float x = wall.localPosition.x;
            float sign = Mathf.Sign(x);
            float z = .78f + address % 3 * .14f;
            const float y = .59f, width = .46f, openingHeight = .35f;
            float lowZ = z - width*.5f, highZ = z + width*.5f;
            float lowY = y - openingHeight*.5f, highY = y + openingHeight*.5f;
            wallRenderer.enabled = false;
            Add("Mảng tường trước cửa sổ",new Vector3(x,height*.5f,lowZ*.5f),new Vector3(.10f,height,lowZ),material,cube);
            Add("Mảng tường sau cửa sổ",new Vector3(x,height*.5f,(depth+highZ)*.5f),new Vector3(.10f,height,depth-highZ),material,cube);
            Add("Tường dưới bậu",new Vector3(x,lowY*.5f,z),new Vector3(.10f,lowY,width),material,cube);
            Add("Tường trên khung",new Vector3(x,(height+highY)*.5f,z),new Vector3(.10f,height-highY,width),material,cube);

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Cửa sổ nhìn ra đảo";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(room,false);
            quad.transform.localPosition = new Vector3(x-sign*.043f,y,z);
            quad.transform.localRotation = Quaternion.Euler(0,sign*90f,0);
            quad.transform.localScale = new Vector3(width,openingHeight,1);
            pane = quad.GetComponent<MeshRenderer>();
            pane.sharedMaterial = material;
            var wood = room.Find("Ground floor").GetComponent<MeshRenderer>().sharedMaterial;
            foreach (int side in new[] {-1,1})
            {
                Add("Khung dọc",new Vector3(x-sign*.068f,y,z+side*width*.5f),new Vector3(.07f,.40f,.036f),wood,cube);
                Add("Khung ngang",new Vector3(x-sign*.068f,y+side*openingHeight*.5f,z),new Vector3(.07f,.036f,.49f),wood,cube);
            }
            Add("Song cửa",new Vector3(x-sign*.069f,y,z),new Vector3(.045f,.36f,.023f),wood,cube);
            Add("Bậu cửa",new Vector3(x-sign*.10f,lowY-.015f,z),new Vector3(.17f,.04f,.53f),wood,cube);
            Add("Rèm cửa",new Vector3(x-sign*.092f,.768f,z+((address&1)==0?-1:1)*.171f),
                new Vector3(.039f,.25f+(address%4)*.019f,.116f),accent,cube);
            foreach(var name in new[]{"Woven carpet","Woven tapestry","Dyed bedspread"})
            {
                var item = room.Find(name);
                if (item != null) item.GetComponent<MeshRenderer>().sharedMaterial = accent;
            }

            // Một dãy đồ nghề riêng ở đầu tường, cách hẳn dải di chuyển và chân cầu thang.
            float otherX = -x + sign * .16f;
            float shelfZ = 1.02f + (address%5)*.08f;
            Add("Kệ đồ nghề",new Vector3(otherX,.74f,shelfZ),new Vector3(.20f,.045f,.43f),wood,cube);
            for (int i=0;i<3+address%3;i++)
            {
                float tall=.052f + ((address>>(i*2))&7)*.012f;
                var item = Add("Vật dụng của chủ nhà "+(i+1),new Vector3(otherX,.767f+tall*.5f,shelfZ-.15f+i*.067f),
                    new Vector3(.058f,tall,.038f+i%3*.008f),i%2==0?accent:wood,cube);
                item.localRotation = Quaternion.Euler(0,((address>>(i*3))%41)-20,0);
            }
        }

        private void LateUpdate()
        {
            if (pane == null || entrance == null || !entrance.enabled || IssumRoomEntrance.Active != entrance) { LastCaptureState = "Inactive window or entrance"; return; }
            if (playerView == null && entrance.player != null)
                playerView = entrance.player.GetComponent<IssumDoorInteraction>()?.view;
            if (playerView == null) { LastCaptureState = "Missing player camera"; return; }
            if (Time.unscaledTime < nextCapture) return;
            if (!GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(playerView), pane.bounds)) { LastCaptureState = "Window outside player frustum"; return; }
            nextCapture = Time.unscaledTime + .067f;
            CaptureWindow();
        }

        private void CaptureWindow()
        {
            var shader=Resources.Load<Shader>("IssumDoorwayInterior");
            if (shader == null) { LastCaptureState = "Missing doorway shader"; return; }
            if (windowCamera == null)
            {
                windowCamera = new GameObject("Góc nhìn ngoài cửa sổ").AddComponent<Camera>();
                windowCamera.transform.SetParent(transform, false);
                windowCamera.enabled = false;
                windowCamera.clearFlags = CameraClearFlags.Skybox;
                windowCamera.allowHDR = false;
                windowCamera.allowMSAA = false;
                windowCamera.useOcclusionCulling = false;
                var data = windowCamera.GetUniversalAdditionalCameraData();
                data.renderShadows = false;
                data.renderPostProcessing = false;
                data.requiresColorOption = CameraOverrideOption.Off;
                data.requiresDepthOption = CameraOverrideOption.Off;
            }
            if (view == null)
                view = new RenderTexture(384, 288, 24, RenderTextureFormat.ARGB32) { name = "Phong cảnh nhìn qua cửa sổ" };
            if (glass == null)
            {
                glass = new Material(shader);
                glass.SetTexture("_RoomTex", view);
            }
            var interior = entrance.InteriorDoor;
            if (interior == null || entrance.door == null || entrance.door.targetZone == null) return;
            Quaternion map = entrance.door.transform.rotation * Quaternion.Euler(0, 180, 0) * Quaternion.Inverse(interior.rotation);
            var window = pane.transform;
            Vector3 at = interior.InverseTransformPoint(window.position);
            Vector3 outward = map * window.forward;
            // Old interiors live away from the island. Anchor their side window just
            // outside the original house facade, and map eye movement through that plane.
            Vector3 center = entrance.door.threshold - entrance.door.outward * Mathf.Clamp(at.z * .45f, .3f, 1.1f)
                + outward * (entrance.door.targetZone.size.x * .5f + .16f) + Vector3.up * at.y;
            Vector3 eye = center + map * (playerView.transform.position - window.position);
            Vector3 bottomLeft = center + map * (window.TransformPoint(new Vector3(-.5f, -.5f, 0)) - window.position);
            Vector3 bottomRight = center + map * (window.TransformPoint(new Vector3(.5f, -.5f, 0)) - window.position);
            Vector3 topLeft = center + map * (window.TransformPoint(new Vector3(-.5f, .5f, 0)) - window.position);
            if (!IssumPortalProjection.Configure(windowCamera, eye, bottomLeft, bottomRight, topLeft, 240f)) { LastCaptureState = "Window eye behind projection plane: " + Vector3.Dot(bottomLeft-eye,Vector3.Cross(bottomRight-bottomLeft,topLeft-bottomLeft).normalized).ToString("F4"); return; }
            windowCamera.cullingMask = playerView.cullingMask;
            windowCamera.targetTexture = view;
            bool paneWasEnabled = pane.enabled;
            try
            {
                pane.enabled = false;
                var request = new RenderPipeline.StandardRequest { destination = view };
                if (!RenderPipeline.SupportsRenderRequest(windowCamera, request)) { LastCaptureState = "Render request unavailable"; return; }
                RenderPipeline.SubmitRenderRequest(windowCamera, request);
                pane.sharedMaterial = glass;
                CaptureCount++;
                LastCaptureState = "Captured";
            }
            finally { pane.enabled = paneWasEnabled; }
        }

        private Transform Add(string label, Vector3 at, Vector3 scale, Material material, Mesh mesh)
        {
            var part = new GameObject(label).transform;
            part.SetParent(transform,false);
            part.localPosition = at;
            part.localScale = scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        private static int Address(IssumRoomEntrance entrance)
        {
            unchecked
            {
                int hash = 1637;
                foreach(char c in entrance.room.name) hash=hash*31+c;
                hash=hash*31+Mathf.RoundToInt(entrance.door.threshold.x*100);
                hash=hash*31+Mathf.RoundToInt(entrance.door.threshold.z*100);
                return hash & int.MaxValue;
            }
        }

        private void OnDestroy()
        {
            if (windowCamera != null) Destroy(windowCamera.gameObject);
            if (view != null) { view.Release(); Destroy(view); }
            if (glass != null) Destroy(glass);
            if (accent != null) Destroy(accent);
        }
    }
}
