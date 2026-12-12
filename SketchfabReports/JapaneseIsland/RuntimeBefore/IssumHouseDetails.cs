using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FloatingIslandDefense
{
    // Phòng ở ngoài bản đồ dùng cùng hình ảnh ven đảo, chụp một lần khi người chơi bước vào.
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
        public bool HasWindowView => view != null && view.IsCreated() && pane != null && pane.sharedMaterial == glass;
        public int AddressStyle { get; private set; }

        public static void Visit(IssumRoomEntrance portal)
        {
            var details = portal.room.GetComponent<IssumHouseDetails>();
            if (details != null) return;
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
            if (pane == null || HasWindowView || IssumRoomEntrance.Active != entrance) return;
            CaptureWindow();
            enabled = false;
        }

        private void CaptureWindow()
        {
            var shader=Resources.Load<Shader>("IssumDoorwayInterior");
            if (shader == null) return;
            var outside = entrance.door.outward;
            outside.y=0;
            outside.Normalize();
            var side = Vector3.Cross(Vector3.up,outside) * Mathf.Sign(pane.transform.localPosition.x);
            var eye = entrance.door.threshold + outside*.67f + side*.34f + Vector3.up*.57f;
            var camera = new GameObject("Góc nhìn ngoài cửa sổ").AddComponent<Camera>();
            camera.enabled = false;
            camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation((outside + side*.46f).normalized));
            camera.nearClipPlane = .045f;
            camera.farClipPlane = 205;
            camera.fieldOfView = 56;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR=false;
            camera.allowMSAA=false;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.requiresDepthOption = CameraOverrideOption.On;
            view = new RenderTexture(384,256,24,RenderTextureFormat.ARGB32){name="Phong cảnh nhìn qua cửa sổ"};
            try
            {
                var request = new RenderPipeline.StandardRequest { destination=view };
                if (!RenderPipeline.SupportsRenderRequest(camera,request)) return;
                RenderPipeline.SubmitRenderRequest(camera,request);
                glass=new Material(shader);
                glass.SetTexture("_RoomTex",view);
                pane.sharedMaterial=glass;
            }
            finally { Destroy(camera.gameObject); }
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
            if (view != null) { view.Release(); Destroy(view); }
            if (glass != null) Destroy(glass);
            if (accent != null) Destroy(accent);
        }
    }
}
