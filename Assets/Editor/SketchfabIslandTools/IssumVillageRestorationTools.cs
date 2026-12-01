using System;
using System.IO;
using System.Linq;
using IslandLife;
using IslandSurvival.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    public static class IssumVillageRestorationTools
    {
        private const string ScenePath="Assets/Scenes/IslandLifeFinal.unity";
        private const string Folder="Assets/IslandLifeFinal/VillageRestoration";
        private const string Reports="SketchfabReports/VillageRestoration";

        public static void Build()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Dừng Play và lưu Scene trước khi đặt đèn và camera.");
            if(scene.path!=ScenePath)scene=EditorSceneManager.OpenScene(ScenePath);
            var day=Object.FindObjectsByType<FirstDay>().Single();
            if(day.villageRestoration!=null)return;
            if(day.potteryTrade==null)throw new InvalidDataException("Thiếu trạm gốm đã kiểm tra.");
            var eye=day.atmosphere.playerView.GetComponent<IssumFirstPersonView>();
            if(eye==null || eye.player==null)throw new InvalidDataException("Thiếu camera người chơi.");
            var elderHouse=Object.FindObjectsByType<IssumRoomEntrance>()
                .Where(e=>e.door!=null && e.door.second==null && e.islandReturn!=null)
                .OrderBy(e=>Vector3.Distance(e.islandReturn.position,day.guide.position)).FirstOrDefault();
            if(elderHouse==null||Vector3.Distance(elderHouse.islandReturn.position,day.guide.position)>18f)
                throw new InvalidDataException("Không thấy nhà gần bảng tuyển để đặt đèn trưởng làng.");
            var generation=Folder+"/Pass-"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            SketchfabIslandFiles.EnsureAssetFolder(generation);
            try
            {
                var root=new GameObject("Issum • Tái lập làng");
                var state=root.AddComponent<IssumVillageRestoration>();
                state.atmosphere=day.atmosphere;
                day.villageRestoration=state;
                EditorUtility.SetDirty(day);
                var timber=Get<Material>("Assets/Art/Materials/M_Wood_Weathered.mat");
                var stone=Get<Material>("Assets/Art/Materials/M_Rock_Stylized.mat");
                var amber=Material(generation,"Kính đèn mật ong",new Color(.94f,.56f,.21f),new Color(1.45f,.57f,.16f));
                var sleeve=Material(generation,"Tay áo vải chàm",new Color(.25f,.42f,.35f));
                var glove=Material(generation,"Găng da nâu",new Color(.43f,.25f,.15f));
                state.elderLanterns=Node(root.transform,"Ánh đèn nhà trưởng làng").gameObject;
                state.potterLanterns=Node(root.transform,"Ánh đèn xóm thợ gốm").gameObject;
                var door=elderHouse.door;
                Vector3 side=Vector3.Cross(Vector3.up,door.outward);
                foreach(float f in new[]{-1f,1f})
                {
                    var mark=door.threshold+door.outward*.12f+side*(door.targetZone.size.x*.64f+.12f)*f+Vector3.up*.52f;
                    Lantern(state.elderLanterns.transform,mark,Quaternion.LookRotation(door.outward),timber,amber,.95f);
                }
                var kiln=day.potteryTrade.kiln.parent;
                Lantern(state.potterLanterns.transform,kiln.TransformPoint(new Vector3(-.42f,.59f,.18f)),kiln.rotation,timber,amber,1.3f);
                var bench=day.potteryTrade.toolBench.parent;
                Lantern(state.potterLanterns.transform,bench.TransformPoint(new Vector3(.39f,.58f,.06f)),bench.rotation,timber,amber,.85f);
                state.elderLanterns.SetActive(false);
                state.potterLanterns.SetActive(false);

                var mode=eye.gameObject.AddComponent<IssumVillageCamera>();
                var obstacles=Object.FindObjectsByType<MeshRenderer>().Where(renderer =>
                    renderer.transform.IsChildOf(day.potteryTrade.transform) ||
                    renderer.name.Contains("giếng",StringComparison.OrdinalIgnoreCase) ||
                    renderer.name.Contains("Mặt ghế",StringComparison.OrdinalIgnoreCase))
                    .Where(renderer=>renderer.GetComponent<TextMesh>()==null && renderer.bounds.size.y>.025f)
                    .Select(renderer=>{
                        var bounds=renderer.bounds;
                        bounds.Expand(.16f);
                        return bounds;
                    }).ToArray();
                mode.SetSceneryBounds(obstacles);
                var hands=Node(eye.transform,"Tay và công cụ góc nhìn thứ nhất");
                MakeHand(hands,-1,sleeve,glove);
                MakeHand(hands,1,sleeve,glove);
                var shovel=Node(hands,"Xẻng nhỏ");
                shovel.localPosition=new Vector3(.125f,-.108f,.232f);
                shovel.localRotation=Quaternion.Euler(22f,-18f,16f);
                Part(shovel,"Cán gỗ",new Vector3(0,0,.025f),new Vector3(.025f,.023f,.158f),timber,PrimitiveType.Cube);
                Part(shovel,"Lưỡi kim loại",new Vector3(0,-.002f,.119f),new Vector3(.059f,.013f,.066f),stone,PrimitiveType.Cube);
                shovel.gameObject.SetActive(false);
                mode.AttachHands(hands,shovel.gameObject);
                EditorUtility.SetDirty(mode);

                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new IOException("Không lưu được Scene tái lập.");
                Directory.CreateDirectory(Reports);
                File.WriteAllLines(Reports+"/Layout.txt",new[]{
                    "Assets: "+generation,
                    "Camera hiện có, ba góc nhìn, một AudioListener. Đèn bật theo giờ và người đã về.",
                    $"Camera tránh {obstacles.Length} mảng đạo cụ trang trí có hình học, không thêm va chạm cho người chơi.",
                    $"Nhà trưởng làng: {door.name} tại {door.threshold:F2}; hai đèn ngoài cửa.",
                    $"Xóm thợ gốm: đèn lò ở {kiln.position:F2}, đèn bàn xẻng ở {bench.position:F2}."
                });
            }
            catch
            {
                EditorSceneManager.OpenScene(ScenePath);
                AssetDatabase.DeleteAsset(generation);
                throw;
            }
        }

        private static void MakeHand(Transform parent,int side,Material sleeve,Material glove)
        {
            var hand=Node(parent,side<0?"Tay trái":"Tay phải");
            hand.localPosition=new Vector3(side*.126f,-.125f,.229f);
            hand.localRotation=Quaternion.Euler(14f,side*12f,side*6f);
            Part(hand,"Cẳng tay áo chàm",new Vector3(0,-.021f,-.034f),new Vector3(.038f,.046f,.11f),sleeve,PrimitiveType.Cube);
            Part(hand,"Bàn tay",Vector3.zero,new Vector3(.037f,.028f,.045f),glove,PrimitiveType.Sphere);
            Part(hand,"Ngón cái",new Vector3(-side*.013f,.006f,.009f),new Vector3(.015f,.023f,.035f),glove,PrimitiveType.Sphere);
        }

        private static void Lantern(Transform parent,Vector3 point,Quaternion rotation,Material wood,Material amber,float range)
        {
            var item=Node(parent,"Đèn lồng");
            item.SetPositionAndRotation(point,rotation);
            Part(item,"Đỉnh đèn",Vector3.up*.064f,new Vector3(.115f,.035f,.10f),wood,PrimitiveType.Cube);
            Part(item,"Kính đèn",Vector3.zero,new Vector3(.075f,.093f,.075f),amber,PrimitiveType.Cube);
            Part(item,"Đáy đèn",Vector3.down*.056f,new Vector3(.103f,.027f,.089f),wood,PrimitiveType.Cube);
            var light=item.gameObject.AddComponent<Light>();
            light.type=LightType.Point;
            light.color=new Color(1f,.63f,.31f);
            light.intensity=.76f;
            light.range=range;
            light.shadows=LightShadows.None;
        }

        private static Material Material(string folder,string name,Color tint,Color? emission=null)
        {
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};
            m.SetColor("_BaseColor",tint);
            if(emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor",emission.Value);
            }
            AssetDatabase.CreateAsset(m,folder+"/"+name+".mat");
            return m;
        }

        private static Transform Part(Transform parent,string name,Vector3 local,Vector3 size,Material material,PrimitiveType type)
        {
            var item=GameObject.CreatePrimitive(type);
            item.name=name;
            var t=item.transform;
            t.SetParent(parent,false);
            t.localPosition=local;
            t.localScale=size;
            var renderer=item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(item.GetComponent<Collider>());
            return t;
        }

        private static Transform Node(Transform parent,string name)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            return t;
        }
        private static T Get<T>(string path) where T:Object =>
            AssetDatabase.LoadAssetAtPath<T>(path)??throw new FileNotFoundException("Thiếu tài nguyên",path);
    }
}
