using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IslandLife;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    public static class IslandReviewTools
    {
        private const string ScenePath="Assets/Scenes/IslandLifeFinal.unity";
        private const string Root="Issum • Hành trình ấn cổ";
        private const string Folder="Assets/IslandLifeFinal/IslandReview";
        private const string CoastalArt="Assets/Experiments/FloatingIslandDefense/CoastalDiscovery_20261115_164933_361/";

        public static void Build()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Cần mở Scene đã lưu và dừng Play.");
            if(scene.path!=ScenePath) scene=EditorSceneManager.OpenScene(ScenePath);
            if(GameObject.Find(Root)!=null) return;
            var day=Object.FindObjectsByType<FirstDay>().Single();
            var grounds=Object.FindObjectsByType<MeshCollider>();
            var forest=grounds.Single(c=>c.name=="Đảo Rừng");
            var nav=new NavMeshQueryFilter {agentTypeID=day.coastalAgents[0].agentTypeID,areaMask=1};
            var site=day.notes.sites.OrderBy(s=>(s.transform.position-forest.bounds.center).sqrMagnitude).First().transform;
            var trail=day.notes.landingPoints.OrderBy(p=>(p.position-site.position).sqrMagnitude).First();
            var gates=Object.FindObjectsByType<IssumRoomEntrance>()
                .Where(p=>p.door!=null&&p.door.second!=null&&p.door.name.StartsWith("Castle-gate",StringComparison.Ordinal))
                .OrderBy(p=>Vector3.Distance(p.islandReturn.position,day.guide.position)).ToArray();
            if(!FindNear(site.position,trail.position,forest,nav,1.7f,5.3f,out var artifact))
                throw new InvalidDataException("Không tìm thấy đất khô tới ấn cổ từ bến Đảo Rừng.");
            IssumRoomEntrance gate=null;
            Vector3 seal=default;
            foreach(var option in gates)
                if(FindNear(option.islandReturn.position,option.islandReturn.position,null,nav,1.8f,3.6f,out seal))
                {gate=option;break;}
            if(gate==null) throw new InvalidDataException("Không tìm được chỗ đặt ấn gần cổng thành.");
            var stamp=DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            var backup="Backups/IslandReview-"+stamp;
            Directory.CreateDirectory(backup);
            File.Copy(ScenePath,backup+"/IslandLifeFinal.unity");
            string generation=Folder+"/Pass-"+stamp;
            SketchfabIslandFiles.EnsureAssetFolder(generation);
            var root=new GameObject(Root).transform;
            try
            {
                var material=Load<Material>(CoastalArt+"Limestone.mat");
                var timber=Load<Material>(CoastalArt+"Timber.mat");
                var green=Load<Material>(CoastalArt+"Moss.mat");
                var gold=Load<Material>(CoastalArt+"Marigold.mat");
                var teal=Load<Material>(CoastalArt+"Teal.mat");
                var shrine=Node(root,"Miếu ấn cổ • Đảo Rừng",artifact);
                Vector3 aim=Vector3.ProjectOnPlane(trail.position-artifact,Vector3.up);
                if(aim.sqrMagnitude>.0001f) shrine.rotation=Quaternion.LookRotation(aim);
                Block(shrine,"Bệ đá cổ",new Vector3(0,.085f,-.25f),new Vector3(.58f,.17f,.53f),material);
                foreach (float side in new[]{-1f,1f})
                {
                    Block(shrine,"Trụ đá rêu",new Vector3(side*.65f,.385f,-.48f),new Vector3(.25f,.77f,.25f),green);
                    Block(shrine,"Đầu trụ bạc màu",new Vector3(side*.65f,.78f,-.48f),new Vector3(.32f,.085f,.32f),material);
                }
                Block(shrine,"Lanh tô đền cổ",new Vector3(0,.90f,-.48f),new Vector3(1.49f,.12f,.30f),material);
                var jewel=Block(shrine,"Ấn đồng Issum",new Vector3(0,.26f,-.24f),new Vector3(.19f,.17f,.13f),gold);
                jewel.localRotation=Quaternion.Euler(0,33,12);
                Block(shrine,"Dấu ngọc",new Vector3(0,.285f,-.166f),new Vector3(.10f,.07f,.02f),teal);
                var relicPoint=Node(shrine,"Vị trí lấy ấn",artifact);
                var gateGroup=Node(root,"Bệ khóa ấn • Cổng thành",seal);
                Block(gateGroup,"Bệ đặt ấn",new Vector3(0,.19f,0),new Vector3(.33f,.38f,.31f),material);
                Block(gateGroup,"Hốc đặt cổ vật",new Vector3(0,.40f,0),new Vector3(.22f,.035f,.20f),teal);
                var expedition=root.gameObject.AddComponent<CoastalExpedition>();
                expedition.day=day;
                expedition.relicPoint=relicPoint;
                expedition.gatePoint=gateGroup;
                expedition.displayedRelic=jewel.gameObject;
                expedition.castleGate=gate.door;
                day.expedition=expedition;
                day.atmosphere.shoreWaves=Load<AudioClip>("Assets/Audio/sfx_ocean_waves_loop.wav");
                day.atmosphere.forestLoop=Load<AudioClip>("Assets/Audio/sfx_jungle_wind_birds_loop.wav");

                bool lookout=FindNear(day.beacon.position,day.notes.landingPoints[0].position,null,nav,2f,5f,out var point);
                if(lookout)
                {
                    var rail=Node(root,"Trạm nhìn biển • Hải đăng",point);
                    var front=Vector3.ProjectOnPlane(day.notes.landingPoints[0].position-point,Vector3.up);
                    if(front.sqrMagnitude>.001f) rail.rotation=Quaternion.LookRotation(front);
                    foreach(float side in new[]{-1f,1f})
                    {
                        Block(rail,"Chân ghế",new Vector3(side*.31f,.085f,-.38f),new Vector3(.10f,.17f,.13f),material);
                        Block(rail,"Cọc quan sát",new Vector3(side*.55f,.20f,.37f),new Vector3(.08f,.40f,.08f),timber);
                    }
                    Block(rail,"Ghế nhìn biển",new Vector3(0,.19f,-.38f),new Vector3(.89f,.065f,.21f),timber);
                    Block(rail,"Tay tựa",new Vector3(0,.41f,.37f),new Vector3(1.18f,.069f,.08f),timber);
                }
                int shores=ColorShore(generation,grounds);
                int statics=0;
                var kingdom=GameObject.Find("Issum Kingdom");
                if(kingdom!=null)
                    foreach(var filter in kingdom.GetComponentsInChildren<MeshFilter>())
                    {
                        if(filter.name!="Vỏ nhà và cửa") continue;
                        Batch(filter.gameObject);
                        statics++;
                    }

                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Không lưu được Scene.");
                var report="SketchfabReports/IslandReturn";
                Directory.CreateDirectory(report);
                File.WriteAllLines(report+"/World.txt",new[]{
                    "Assets: "+generation,
                    $"Đảo Rừng: ấn cổ {artifact:F2}, có đường đi từ bến đến đền.",
                    $"Cổng '{gate.name}': bệ đặt ấn {seal:F2}.",
                    $"Trạm nhìn biển gần hải đăng: {lookout}; {point:F2}.",
                    $"Phân màu cát và đá rêu trên {shores} mesh đảo; batching trên {statics} vỏ nhà đứng yên.",
                    "Kiểm tra nền theo collider và NavMesh. Các trang trí không thêm vật cản vào đường đi."
                });
            }
            catch
            {
                EditorSceneManager.OpenScene(ScenePath);
                AssetDatabase.DeleteAsset(generation);
                throw;
            }
        }

        private static int ColorShore(string generation,MeshCollider[] grounds)
        {
            var swaps=new Dictionary<Material,Material>();
            int islands=0;
            foreach (string name in CoastalLand.Names)
            {
                var island=grounds.Single(c=>c.name==name);
                var display=island.GetComponent<MeshRenderer>();
                if(display==null)throw new InvalidDataException("Không tìm thấy renderer đảo "+name);
                var materials=display.sharedMaterials;
                if(materials.Length<6) continue;
                foreach(int slot in new[]{0,1,5})
                {
                    var source=materials[slot];
                    if(!swaps.TryGetValue(source,out var variant))
                    {
                        variant=new Material(source);
                        Color shade=slot==0 ? new Color(.44f,.36f,.25f) :
                            slot==1 ? new Color(.83f,.70f,.47f) : new Color(.42f,.45f,.39f);
                        variant.SetColor("_BaseColor",shade);
                        variant.SetColor("_Color",shade);
                        AssetDatabase.CreateAsset(variant,generation+$"/Coast-Tint-{swaps.Count+1}.mat");
                        swaps.Add(source,variant);
                    }
                    materials[slot]=variant;
                }
                display.sharedMaterials=materials;
                EditorUtility.SetDirty(display);
                islands++;
            }
            return islands;
        }

        private static bool FindNear(Vector3 center,Vector3 start,MeshCollider required,NavMeshQueryFilter nav,
            float min,float max,out Vector3 point)
        {
            point=default;
            if(!NavMesh.SamplePosition(start,out var origin,1.2f,nav))return false;
            var path=new NavMeshPath();
            for(float radius=min;radius<=max;radius+=.45f)
            for(int k=0;k<28;k++)
            {
                float t=k*Mathf.PI/14;
                Vector3 sample=center+new Vector3(Mathf.Cos(t)*radius,3.2f,Mathf.Sin(t)*radius);
                if(!Physics.Raycast(sample,Vector3.down,out var hit,6.6f,~0,QueryTriggerInteraction.Ignore) ||
                    (required!=null && hit.collider!=required) || hit.normal.y<.91f || hit.point.y<5.45f ||
                    Mathf.Abs(hit.point.y-center.y)>1.5f) continue;
                Vector3 foot=hit.point+Vector3.up*.027f;
                if(Physics.CheckBox(foot+Vector3.up*.27f,new Vector3(.43f,.22f,.41f),
                    Quaternion.identity,~0,QueryTriggerInteraction.Ignore))continue;
                if(!NavMesh.SamplePosition(foot,out var navPoint,.26f,nav) ||
                    !NavMesh.CalculatePath(origin.position,navPoint.position,nav,path) ||
                    path.status!=NavMeshPathStatus.PathComplete)continue;
                point=foot;
                return true;
            }
            return false;
        }

        private static void Batch(GameObject item)
        {
            var flags=GameObjectUtility.GetStaticEditorFlags(item)|StaticEditorFlags.BatchingStatic;
            GameObjectUtility.SetStaticEditorFlags(item,flags);
            PrefabUtility.RecordPrefabInstancePropertyModifications(item);
        }

        private static Transform Block(Transform parent,string name,Vector3 at,Vector3 scale,Material material)
        {
            var block=GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name=name;
            block.transform.SetParent(parent,false);
            block.transform.localPosition=at;
            block.transform.localScale=scale;
            block.GetComponent<MeshRenderer>().sharedMaterial=material;
            Object.DestroyImmediate(block.GetComponent<Collider>());
            Batch(block);
            return block.transform;
        }
        private static Transform Node(Transform parent,string name,Vector3 world)
        {
            var item=new GameObject(name).transform;
            item.SetParent(parent,false);
            item.position=world;
            return item;
        }
        private static T Load<T>(string path) where T:Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("Thiếu asset",path);
    }
}
