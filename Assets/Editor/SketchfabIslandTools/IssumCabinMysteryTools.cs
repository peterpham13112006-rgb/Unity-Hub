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
    public static class IssumCabinMysteryTools
    {
        private const string ScenePath="Assets/Scenes/IslandLifeFinal.unity";
        private const string Group="Issum • Vọng Triều và Kho Sao";
        private const string Folder="Assets/IslandLifeFinal/CabinMystery";
        public const string Reports="SketchfabReports/CabinMystery";

        [MenuItem("Tools/Island Life/Kingdom/3 - View Vong Trieu cabin")]
        public static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(SceneManager.GetActiveScene().path!=ScenePath)
            {
                if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
                EditorSceneManager.OpenScene(ScenePath);
            }
            var cabin=GameObject.Find("Nhà Gỗ Vọng Triều");
            if(cabin==null)return;
            Selection.activeGameObject=cabin;
            var view=SceneView.lastActiveSceneView;
            if(view!=null)
            {
                var eye=cabin.transform.TransformPoint(new Vector3(5.5f,4.1f,-7f));
                var center=cabin.transform.position+Vector3.up*.8f;
                view.LookAt(center,Quaternion.LookRotation(center-eye),9f);
            }
        }

        public static void Build()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Dừng Play và lưu Scene trước khi dựng nhà.");
            if(scene.path!=ScenePath)scene=EditorSceneManager.OpenScene(ScenePath);
            if(GameObject.Find(Group)!=null)return;
            var day=Object.FindObjectsByType<FirstDay>().Single();
            var ground=CoastalLand.Names.Select(name=>Object.FindObjectsByType<MeshCollider>().Single(c=>c.name==name)).ToArray();
            var nav=new NavMeshQueryFilter{agentTypeID=day.coastalAgents[0].agentTypeID,areaMask=1};
            var planner=new Planner(day,ground,nav);
            var lot=planner.House();
            var sites=Enumerable.Range(1,4).Select(planner.Island).ToArray();
            string stamp=DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            string backup="Backups/CabinMystery-"+stamp;
            Directory.CreateDirectory(backup);
            File.Copy(ScenePath,backup+"/IslandLifeFinal.unity");
            File.Copy(ScenePath+".meta",backup+"/IslandLifeFinal.unity.meta");
            string assets=Folder+"/Pass-"+stamp;
            SketchfabIslandFiles.EnsureAssetFolder(assets);
            try
            {
                var root=new GameObject(Group).transform;
                var artist=new Artist(assets);
                foreach(var plot in new[]{lot}.Concat(sites))
                    foreach(var move in plot.moves)
                    {
                        move.tree.position=move.destination;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(move.tree);
                    }
                Physics.SyncTransforms();
                var cabin=Node(root,"Nhà Gỗ Vọng Triều",lot.center,lot.yaw);
                var entrance=artist.Cabin(cabin,lot);
                artist.Garden(cabin,ground[0]);
                ApplyShelter(cabin,day.atmosphere,ground[0]);
                var quest=root.gameObject.AddComponent<IssumMysteryTrail>();
                var source=root.gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.spatialBlend=0;
                quest.chime=Get<AudioClip>("Assets/Audio/sfx_pickup_chime.wav");
                quest.logbook=cabin.Find("Điểm đọc sổ tay");
                quest.sites=Enumerable.Range(0,3).Select(i=>artist.MakeSite(root,sites[i],i)).ToArray();
                artist.MakeVault(root,sites[3],quest);
                day.mysteryTrail=quest;
                var doors=day.notes.player.GetComponent<IssumDoorInteraction>();
                doors.doors=doors.doors.Concat(new[]{entrance}).ToArray();
                EditorUtility.SetDirty(doors);
                EditorUtility.SetDirty(day);
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new IOException("Không lưu được IslandLifeFinal.");
                Directory.CreateDirectory(Reports);
                File.WriteAllLines(Reports+"/Layout.txt",new[]{
                    "Assets: "+assets,
                    $"Nhà Gỗ Vọng Triều {lot.center:F2}; hướng {lot.yaw.eulerAngles.y:F0}°; đường NavMesh tới hiên {lot.path:F1} m.",
                    $"Bát đá, Đảo Rừng {sites[0].center:F2}; lối bến {sites[0].path:F1} m.",
                    $"Pa lăng, Đảo Mỏ {sites[1].center:F2}; lối bến {sites[1].path:F1} m.",
                    $"Đĩa trăng, Đảo Đồng Cỏ {sites[2].center:F2}; lối bến {sites[2].path:F1} m.",
                    $"Kho Sao, Đảo Bí Ẩn {sites[3].center:F2}; lối bến {sites[3].path:F1} m.",
                    "Nhà nguyên bản. Cầu dẫn, sàn và cửa có collider riêng. Cửa sổ có lỗ nhìn xuyên.",
                    $"Dời {lot.moves.Count+sites.Sum(s=>s.moves.Count)} cây của lớp rải cũ sang mép từng khu."
                });
            }
            catch
            {
                EditorSceneManager.OpenScene(ScenePath);
                AssetDatabase.DeleteAsset(assets);
                throw;
            }
        }

        public static void RepairShelter()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var cabin=GameObject.Find("Nhà Gỗ Vọng Triều").transform;
            var atmosphere=Object.FindObjectsByType<CoastalAtmosphere>().Single();
            var ground=Object.FindObjectsByType<MeshCollider>().Single(c=>c.name==CoastalLand.Names[0]);
            var result=ApplyShelter(cabin,atmosphere,ground);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException("Không lưu được sửa mái và vườn Vọng Triều.");
            Directory.CreateDirectory("SketchfabReports/CabinShelter");
            File.WriteAllLines("SketchfabReports/CabinShelter/Layout.txt",result);
        }

        private static List<string> ApplyShelter(Transform cabin,CoastalAtmosphere atmosphere,MeshCollider ground)
        {
            var report=new List<string>();
            var shelter=new CoastalAtmosphere.RainShelter{
                origin=cabin,halfWidth=2.79f,frontEave=new Vector2(-3.42f,1.62f),
                ridge=new Vector2(.28f,2.58f),rearEave=new Vector2(2.51f,1.66f)};
            var existing=atmosphere.rainShelters??Array.Empty<CoastalAtmosphere.RainShelter>();
            atmosphere.rainShelters=existing.Where(item=>item.origin!=cabin).Append(shelter).ToArray();
            EditorUtility.SetDirty(atmosphere);
            report.Add("Mái hai dốc 5,58 m, che phòng và hiên; tọa độ theo nhà.");

            var land=atmosphere.townClock.ground.Cast<Collider>().Append(ground).Where(c=>c!=null).Distinct().ToArray();
            var roofSpace=new Bounds(new Vector3(0,1.28f,-.455f),new Vector3(5.80f,3.1f,6.25f));
            var roomSpace=new Bounds(new Vector3(0,.85f,.02f),new Vector3(4.47f,1.68f,4.14f));
            var kingdom=GameObject.Find("Issum Kingdom")?.transform.Find("Tán cây và vườn/"+CoastalLand.Names[0]);
            var vegetation=new List<Transform>();
            var pink=cabin.Find("Cây hoa cạnh hiên");
            if(pink!=null)vegetation.Add(pink);
            if(kingdom!=null)
                vegetation.AddRange(kingdom.Cast<Transform>().Where(t=>t.name.StartsWith("NormalTree_") ||
                    t.name.StartsWith("PalmTree_") || t.name.StartsWith("Bush_")));
            var moved=new List<Vector3>();
            Physics.SyncTransforms();
            foreach(var plant in vegetation.OrderByDescending(t=>t==pink).ThenBy(t=>(t.position-cabin.position).sqrMagnitude))
            {
                if(FlatDistance(plant.position,cabin.position)>10f)continue;
                bool shrub=plant.name.StartsWith("Bush_");
                var clearance=shrub?roomSpace:roofSpace;
                Bounds plantBounds=PlantBounds(plant,cabin);
                if(!clearance.Intersects(plantBounds))continue;
                Vector3 old=plant.position;
                Vector3 local=cabin.InverseTransformPoint(old);
                Vector3 outside=new Vector3(local.x,0,local.z+.455f).normalized;
                if(outside.sqrMagnitude<.1f)outside=Vector3.right;
                Vector3 side=Vector3.Cross(Vector3.up,outside);
                bool placed=false;
                float gap=TryLand(land,old,out var from)?Mathf.Clamp(old.y-from.point.y,-.04f,.06f):0f;
                for(int step=1;step<=32&&!placed;step++)
                foreach(float offset in new[]{0f,.54f,-.54f,1.08f,-1.08f,1.62f,-1.62f,2.30f,-2.30f,3.10f,-3.10f,4.40f,-4.40f})
                {
                    Vector3 trial=local+outside*(step*.235f)+side*offset;
                    if(Mathf.Abs(trial.x)<1.22f&&trial.z<-.7f)continue;
                    if(!TryLand(land,cabin.TransformPoint(trial),out var hit) || hit.point.y<5.65f ||
                        hit.normal.y<.84f || Mathf.Abs(hit.point.y-cabin.position.y)>1.3f)continue;
                    Vector3 destination=hit.point+Vector3.up*gap;
                    var again=new Bounds(plantBounds.center + cabin.InverseTransformVector(destination-old),plantBounds.size);
                    if(clearance.Intersects(again) || moved.Any(p=>FlatDistance(p,destination)<(shrub?.54f:1.18f)))continue;
                    float trunkWidth=shrub?.25f:.37f;
                    if(Physics.OverlapCapsule(destination+Vector3.up*.5f,destination+Vector3.up*(shrub?.70f:2.1f),
                        trunkWidth,~0,QueryTriggerInteraction.Ignore).Any(c=>!land.Contains(c)&&!c.transform.IsChildOf(plant)))continue;
                    Vector3 half=again.extents;
                    if(!shrub && Physics.OverlapBox(cabin.TransformPoint(again.center),
                        half,cabin.rotation,~0,QueryTriggerInteraction.Ignore).Any(c=>!land.Contains(c) &&
                            !c.transform.IsChildOf(plant) && HouseCollider(c.transform)))continue;
                    plant.position=destination;
                    if(PrefabUtility.IsPartOfPrefabInstance(plant))PrefabUtility.RecordPrefabInstancePropertyModifications(plant);
                    moved.Add(destination);
                    report.Add($"{plant.name}: {cabin.InverseTransformPoint(old):F2} → {cabin.InverseTransformPoint(destination):F2}.");
                    Physics.SyncTransforms();
                    placed=true;
                    break;
                }
                if(!placed)throw new InvalidDataException("Không tìm được vị trí thoáng cho "+plant.name+" "+local.ToString("F2"));
            }
            report.Add("Cỏ, hoa, sỏi và đạo cụ mới: "+AddVerge(cabin,land)+".");
            return report;
        }

        private static bool HouseCollider(Transform item)
        {
            for(var t=item;t!=null;t=t.parent)
                if(t.name.StartsWith("House_",StringComparison.OrdinalIgnoreCase) ||
                    t.name.StartsWith("Nhà ",StringComparison.OrdinalIgnoreCase))return true;
            return false;
        }

        private static Bounds PlantBounds(Transform plant,Transform cabin)
        {
            var result=new Bounds(cabin.InverseTransformPoint(plant.position),Vector3.zero);
            foreach(var filter in plant.GetComponentsInChildren<MeshFilter>())
            {
                if(filter.sharedMesh==null)continue;
                var mesh=filter.sharedMesh.bounds;
                Matrix4x4 toLocal=cabin.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                foreach(float x in new[]{mesh.min.x,mesh.max.x})
                foreach(float y in new[]{mesh.min.y,mesh.max.y})
                foreach(float z in new[]{mesh.min.z,mesh.max.z})
                    result.Encapsulate(toLocal.MultiplyPoint3x4(new Vector3(x,y,z)));
            }
            return result;
        }

        private static bool TryLand(Collider[] ground,Vector3 point,out RaycastHit highest)
        {
            highest=default;
            var cast=new Ray(point+Vector3.up*3f,Vector3.down);
            foreach(var surface in ground)
                if(surface.Raycast(cast,out var hit,6f)&&(highest.collider==null||hit.point.y>highest.point.y))highest=hit;
            return highest.collider!=null;
        }

        private static int AddVerge(Transform cabin,Collider[] land)
        {
            const string groupName="Vườn và mép lối Vọng Triều";
            if(cabin.Find(groupName)!=null)return cabin.Find(groupName).childCount;
            var garden=Local(cabin,groupName);
            var random=new System.Random(1742);
            var grass=Get<GameObject>("Assets/Art/Vegetation/Plants/Grass_Small.fbx");
            var flowers=Get<GameObject>("Assets/Art/Vegetation/Plants/Flower_2_Clump.fbx");
            var pebble=Get<GameObject>("Assets/Art/Environment/Rocks/Rock_2.fbx");
            var crate=Get<GameObject>("Assets/Art/Props/WoodenCrate.obj");
            var barrel=Get<GameObject>("Assets/Art/Props/WoodenBarrel.obj");
            var grassMat=Get<Material>("Assets/Art/Materials/M_Bush_Foliage.mat");
            var flowersMat=Get<Material>("Assets/Art/Materials/M_Flowers.mat");
            var stoneMat=Get<Material>("Assets/Art/Materials/M_Rock_Stylized.mat");
            var woodMat=Get<Material>("Assets/Art/Materials/M_Wood_Weathered.mat");
            var used=new List<Vector3>();
            Place(crate,woodMat,new Vector3(-1.76f,0,-3.89f),.44f,"Thùng hàng");
            Place(barrel,woodMat,new Vector3(-2.21f,0,-3.95f),.42f,"Thùng gỗ");
            for(int i=0;i<100&&garden.childCount<44;i++)
            {
                float side=i%2==0?-1f:1f;
                float x=side*(1.14f+(float)random.NextDouble()*2f);
                float z=-3.45f-(float)random.NextDouble()*3.2f;
                bool rock=i%5==0;
                bool flower=i%4==2 && !rock;
                Place(rock?pebble:flower?flowers:grass,rock?stoneMat:flower?flowersMat:grassMat,
                    new Vector3(x,0,z),rock?.11f:flower?.19f:.21f,rock?"Sỏi mép đường":flower?"Hoa ven nhà":"Cỏ mép lối");
            }
            return garden.childCount;

            void Place(GameObject prefab,Material material,Vector3 local,float width,string label)
            {
                if(!TryLand(land,cabin.TransformPoint(local),out var hit) || hit.point.y<5.65f ||
                    hit.normal.y<.86f || Mathf.Abs(hit.point.y-cabin.position.y)>.74f ||
                    used.Any(p=>FlatDistance(p,hit.point)<.28f) ||
                    Physics.OverlapSphere(hit.point+Vector3.up*.24f,.17f,~0,QueryTriggerInteraction.Ignore)
                        .Any(c=>!land.Contains(c)))return;
                var prop=(GameObject)PrefabUtility.InstantiatePrefab(prefab,garden);
                var t=prop.transform;
                prop.name=label;
                t.SetPositionAndRotation(hit.point,Quaternion.Euler(0,(float)random.NextDouble()*360,0));
                var renderers=prop.GetComponentsInChildren<MeshRenderer>();
                var b=renderers[0].bounds;
                foreach(var renderer in renderers)b.Encapsulate(renderer.bounds);
                t.localScale*=width/Mathf.Max(b.size.x,b.size.z,.01f);
                t.position+=Vector3.up*(hit.point.y-renderers.Min(r=>r.bounds.min.y)-.008f);
                foreach(var renderer in renderers)
                {
                    if(prefab!=flowers)
                        renderer.sharedMaterials=renderer.sharedMaterials.Select(_=>material).ToArray();
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,StaticEditorFlags.BatchingStatic);
                }
                if(prefab==flowers)
                    IslandSurvival.EditorTools.MaterialSetupHelper.ApplyStylizedMaterials(prop,AssetDatabase.GetAssetPath(prefab));
                foreach(var collider in prop.GetComponentsInChildren<Collider>())collider.enabled=false;
                used.Add(hit.point);
            }
        }

        private sealed class Plot
        {
            public Vector3 center, entry;
            public Quaternion yaw;
            public float low,path;
            public readonly List<(Transform tree,Vector3 destination)> moves=new();
        }

        private sealed class Planner
        {
            private readonly FirstDay day;
            private readonly MeshCollider[] grounds;
            private readonly HashSet<Collider> land;
            private readonly MeshCollider[] walkable;
            private readonly NavMeshQueryFilter filter;
            private readonly Collider[] hits=new Collider[90];
            private readonly Vector3[] schedules;
            private readonly Vector3[] landmarks;
            private readonly Transform woodland;

            public Planner(FirstDay day,MeshCollider[] grounds,NavMeshQueryFilter filter)
            {
                this.day=day;
                this.grounds=grounds;
                this.filter=filter;
                walkable=grounds.Concat(day.atmosphere.townClock.ground).Where(c=>c!=null).Distinct().ToArray();
                land=new HashSet<Collider>(walkable);
                schedules=day.atmosphere.townClock.residents.SelectMany(r=>new[]{r.home,r.work,r.social})
                    .Where(t=>t!=null).Select(t=>t.position).ToArray();
                landmarks=day.notes.landingPoints.Concat(day.notes.sites.Select(s=>s.transform))
                    .Concat(new[]{day.guide,day.beacon,day.dockmaster,day.expedition.relicPoint,day.expedition.gatePoint})
                    .Where(t=>t!=null).Select(t=>t.position).ToArray();
                var kingdom=GameObject.Find("Issum Kingdom");
                woodland=kingdom!=null?kingdom.transform.Find("Tán cây và vườn"):null;
                Physics.SyncTransforms();
            }

            public Plot House()
            {
                // Ưu tiên bờ tây/khu gần chợ; lấy cao độ từ mesh thật và giữ đường đang dùng.
                var centers=new List<Vector2>{new(-34,10),new(-33,-10),new(-26,27),new(-7,26),new(-10,-23),new(43,10),new(39,-22)};
                for(int z=-30;z<=29;z+=7)for(int x=-35;x<=46;x+=7)centers.Add(new Vector2(x,z));
                Vector3 guide=day.guide.position;
                foreach(var region in centers)
                for(float distance=0;distance<=8;distance+=.85f)
                for(int i=0;i<(distance==0?1:22);i++)
                {
                    float angle=(i*16.36f+distance*15)*Mathf.Deg2Rad;
                    var point=new Vector3(region.x+Mathf.Cos(angle)*distance,0,region.y+Mathf.Sin(angle)*distance);
                    Vector3 front=Vector3.ProjectOnPlane(guide-point,Vector3.up).normalized;
                    foreach(float turn in new[]{-12f,28f,-55f,64f})
                    {
                        var rotation=Quaternion.LookRotation(-front)*Quaternion.Euler(0,turn,0);
                        if(!Ground(grounds[0],point,out _))continue;
                        float low=999, high=-999;
                        bool valid=true;
                        foreach(float z in new[]{-4.55f,-3.2f,-1.8f,0,1.8f,2.38f})
                        foreach(float x in new[]{-2.95f,-1.5f,0,1.5f,2.95f})
                        {
                            if(!TopGround(point+rotation*new Vector3(x,0,z),out var h)||h.point.y<5.74f||h.normal.y<.905f)
                            {valid=false;break;}
                            high=Mathf.Max(high,h.point.y);
                            low=Mathf.Min(low,h.point.y);
                        }
                        if(!valid||high-low>.51f)continue;
                        // Phần đất Issum nhập cũ và mesh bờ cùng tồn tại. Kiểm tra lớp cao nhất
                        // theo các dải hẹp để sàn không che một gờ đá xuyên qua lối giữa.
                        for(float z=-3.44f;z<=2.41f&&valid;z+=.32f)
                        for(float x=-2.54f;x<=2.55f;x+=.32f)
                        {
                            if(!TopGround(point+rotation*new Vector3(x,0,z),out var patch)||patch.normal.y<.86f)
                            {valid=false;break;}
                            high=Mathf.Max(high,patch.point.y);
                            low=Mathf.Min(low,patch.point.y);
                        }
                        if(!valid||high-low>.56f)continue;
                        Vector3 actual=new(point.x,high+.102f,point.z);
                        if(landmarks.Any(p=>FlatDistance(p,actual)<5.4f)||schedules.Any(p=>FlatDistance(p,actual)<4.4f))continue;
                        Vector3 frontFoot=actual+rotation*new Vector3(0,0,-4.48f);
                        if(!TopGround(frontFoot,out var foot)||actual.y-foot.point.y>.63f)continue;
                        var area=actual+rotation*new Vector3(0,0,-.85f);
                        var trees=new HashSet<Transform>();
                        if(!Empty(area,new Vector3(3.0f,1.25f,3.5f),rotation,trees)||trees.Count>8)continue;
                        if(!Path(guide,foot.point,out float length)) continue;
                        var plot=new Plot{center=actual,yaw=rotation,low=low,entry=foot.point,path=length};
                        if(SaveTreeMoves(plot,grounds[0],trees,4.6f,true))return plot;
                    }
                }
                throw new InvalidDataException("Không tìm được mặt bằng khô để đặt nhà Vọng Triều.");
            }

            private bool TopGround(Vector3 p,out RaycastHit highest)
            {
                highest=default;
                foreach(var surface in walkable)
                {
                    var b=surface.bounds;
                    if(p.x<b.min.x||p.x>b.max.x||p.z<b.min.z||p.z>b.max.z)continue;
                    if(Ground(surface,p,out var hit)&&(highest.collider==null||hit.point.y>highest.point.y))highest=hit;
                }
                return highest.collider!=null;
            }

            public Plot Island(int index)
            {
                var terrain=grounds[index];
                var shore=day.notes.landingPoints.OrderBy(p=>FlatDistance(p.position,terrain.bounds.center)).First();
                var inland=terrain.bounds.center;
                var site=day.notes.sites.OrderBy(s=>FlatDistance(s.transform.position,inland)).First().transform.position;
                int dry=0, clear=0, linked=0;
                for(float radius=3.3f;radius<=15f;radius+=.65f)
                for(int i=0;i<30;i++)
                {
                    float angle=(i*12+radius*13.3f)*Mathf.Deg2Rad;
                    Vector3 search=site+new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);
                    if(!Ground(terrain,search,out var center)||center.point.y<5.88f||center.normal.y<.91f)continue;
                    Vector3 look=Vector3.ProjectOnPlane(shore.position-center.point,Vector3.up);
                    var yaw=Quaternion.LookRotation(look.normalized);
                    float size=index==4?2.55f:1.78f;
                    if(landmarks.Any(p=>FlatDistance(p,center.point)<size+1.6f))continue;
                    if(schedules.Any(p=>FlatDistance(p,center.point)<size+.8f))continue;
                    float low=999,high=-999;
                    bool ok=true;
                    foreach(float x in new[]{-size,0,size})
                    foreach(float z in new[]{-size,0,size})
                    {
                        if(!Ground(terrain,search+yaw*new Vector3(x,0,z),out var edge)||edge.normal.y<.85f)
                        {ok=false;break;}
                        low=Mathf.Min(low,edge.point.y);
                        high=Mathf.Max(high,edge.point.y);
                    }
                    if(!ok||high-low>.68f)continue;
                    dry++;
                    var trees=new HashSet<Transform>();
                    if(!Empty(center.point,new Vector3(size,1.17f,size),yaw,trees)||trees.Count>6)continue;
                    clear++;
                    foreach(var side in new[]{Vector3.forward,Vector3.right,Vector3.left,Vector3.back})
                    foreach(float reach in new[]{1.05f,1.48f,2.05f})
                    {
                        Vector3 enter=center.point+yaw*side*(size+reach);
                        if(!Ground(terrain,enter,out var entrance)||entrance.normal.y<.81f||
                            Mathf.Abs(high+.03f-entrance.point.y)>(reach+.2f)*.60f||
                            !Empty(entrance.point,new Vector3(.38f,.28f,.38f),yaw)||
                            !Path(shore.position,entrance.point,out float length))continue;
                        linked++;
                        var plot=new Plot{center=new Vector3(center.point.x,high+.03f,center.point.z),yaw=yaw,low=low,entry=entrance.point,path=length};
                        if(SaveTreeMoves(plot,terrain,trees,size+1.1f,false))return plot;
                    }
                }
                throw new InvalidDataException($"Không tìm thấy khu ở {CoastalLand.Names[index]}; nền khô {dry}, đủ chỗ {clear}, nối bến {linked}.");
            }

            private bool Empty(Vector3 feet,Vector3 box,Quaternion yaw,HashSet<Transform> mayMove=null)
            {
                int count=Physics.OverlapBoxNonAlloc(feet+Vector3.up*(box.y-.16f),box,hits,yaw,~0,QueryTriggerInteraction.Ignore);
                if(count==hits.Length)return false;
                for(int i=0;i<count;i++)
                {
                    var c=hits[i];
                    if(c==null||land.Contains(c)||c is CharacterController)continue;
                    if(c.bounds.max.y<feet.y-.2f)continue;
                    if(mayMove!=null&&woodland!=null&&c.transform.IsChildOf(woodland)&&
                        (c.name.StartsWith("NormalTree_",StringComparison.Ordinal)||c.name.StartsWith("PalmTree_",StringComparison.Ordinal)))
                    {
                        mayMove.Add(c.transform);
                        continue;
                    }
                    return false;
                }
                return true;
            }

            private bool SaveTreeMoves(Plot plot,MeshCollider terrain,IEnumerable<Transform> trees,float radius,bool isHouse)
            {
                foreach(var tree in trees.OrderBy(t=>t.position.x).ThenBy(t=>t.position.z))
                {
                    bool found=false;
                    float offset=Ground(terrain,tree.position,out var from)?tree.position.y-from.point.y:0;
                    for(int i=0;i<130;i++)
                    {
                        float angle=i*137.508f*Mathf.Deg2Rad;
                        var p=plot.center+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(radius+i/16*.45f);
                        Vector3 local=Quaternion.Inverse(plot.yaw)*(p-plot.center);
                        if(isHouse&&Mathf.Abs(local.x)<3.35f&&local.z>-5.45f&&local.z<2.9f)continue;
                        if(!isHouse&&Mathf.Abs(local.x)<1.35f&&local.z>0)continue;
                        if(!isHouse && DistanceToSegment(p,plot.center,plot.entry)<1.37f &&
                            FlatDistance(p,plot.center)<FlatDistance(plot.entry,plot.center)+1.7f)continue;
                        if(!Ground(terrain,p,out var floor)||floor.point.y<5.56f||floor.normal.y<.84f||
                            landmarks.Any(a=>FlatDistance(a,p)<2.5f)||schedules.Any(a=>FlatDistance(a,p)<1.05f)||
                            plot.moves.Any(a=>FlatDistance(a.destination,p)<1.43f)||
                            !Empty(floor.point,new Vector3(.35f,.56f,.35f),Quaternion.identity))continue;
                        plot.moves.Add((tree,floor.point+Vector3.up*offset));
                        found=true;
                        break;
                    }
                    if(!found)return false;
                }
                return true;
            }

            private static float DistanceToSegment(Vector3 point,Vector3 first,Vector3 last)
            {
                Vector3 span=Vector3.ProjectOnPlane(last-first,Vector3.up);
                Vector3 relative=Vector3.ProjectOnPlane(point-first,Vector3.up);
                float t=Mathf.Clamp01(Vector3.Dot(relative,span)/Mathf.Max(.0001f,span.sqrMagnitude));
                return (relative-span*t).magnitude;
            }

            private bool Path(Vector3 a,Vector3 b,out float length)
            {
                length=0;
                if(!NavMesh.SamplePosition(a,out var start,1.2f,filter)||
                    !NavMesh.SamplePosition(b,out var end,.51f,filter))return false;
                var path=new NavMeshPath();
                if(!NavMesh.CalculatePath(start.position,end.position,filter,path)||path.status!=NavMeshPathStatus.PathComplete)return false;
                for(int i=1;i<path.corners.Length;i++)length+=Vector3.Distance(path.corners[i-1],path.corners[i]);
                return true;
            }
        }

        private sealed class Artist
        {
            private readonly string storage;
            private readonly Material oak, trim, honey, plank, slate, slateLight, stone, moss, bronze, ivory, teal, red, glow;
            private readonly Material pink;

            public Artist(string folder)
            {
                storage=folder;
                oak=Tint("Wall-oak",new Color(.33f,.205f,.117f));
                trim=Tint("Smoked-oak",new Color(.20f,.130f,.091f));
                honey=Tint("Honey-oak",new Color(.49f,.324f,.17f));
                plank=Tint("Plank",new Color(.72f,.59f,.43f));
                var texture=Get<Texture2D>("Assets/Art/Textures/Props/WoodPlanks_Stylized_Albedo.png");
                plank.SetTexture("_BaseMap",texture);
                slate=Tint("Blue-slate",new Color(.30f,.36f,.38f));
                slateLight=Tint("Slate-edge",new Color(.41f,.46f,.45f));
                stone=Tint("Sea-stone",new Color(.48f,.49f,.425f));
                moss=Tint("Moss",new Color(.31f,.42f,.285f));
                bronze=Tint("Amber",new Color(.81f,.55f,.22f));
                ivory=Tint("Ivory",new Color(.85f,.77f,.59f));
                teal=Tint("Teal-fabric",new Color(.23f,.44f,.45f));
                red=Tint("Cinnabar",new Color(.62f,.32f,.25f));
                glow=Tint("Star-glow",new Color(.28f,.77f,.72f),new Color(.18f,.65f,.63f));
                pink=Get<Material>("Assets/IslandLifeFinal/MarketNorth/Generated/Pass-20261120_170553_825/Lá hồng.mat");
            }

            public IssumDoor Cabin(Transform cabin,Plot lot)
            {
                var shell=Local(cabin,"Kiến trúc và hiên");
                float footing=Mathf.Max(.18f,cabin.position.y-lot.low+.08f);
                Box(shell,"Đế đá",new Vector3(0,-footing*.5f-.045f,-.56f),new Vector3(4.92f,footing,5.79f),stone,true);
                Box(shell,"Sàn nhà và hiên",new Vector3(0,-.063f,-.52f),new Vector3(5.2f,.126f,5.88f),plank,true);
                for(int i=0;i<16;i++)
                    Box(shell,"Ván hiên",new Vector3(-2.52f+i*.335f,.004f,-2.72f),new Vector3(.328f,.017f,1.40f),i%4==0?honey:plank);

                var front=Local(shell,"Mặt hiên",new Vector3(0,0,-2.05f));
                Wall(front,true,true,2.24f);
                Wall(Local(shell,"Tường sau",new Vector3(0,0,2.12f),180),false,true,2.24f);
                Wall(Local(shell,"Tường trái",new Vector3(-2.25f,0,.035f),90),false,true,2.08f);
                Wall(Local(shell,"Tường phải",new Vector3(2.25f,0,.035f),-90),false,true,2.08f);
                foreach(float x in new[]{-2.26f,2.26f})
                foreach(float z in new[]{-2.07f,2.11f})
                    Box(shell,"Cột góc",new Vector3(x,.81f,z),new Vector3(.18f,1.67f,.19f),trim,true);
                foreach(float x in new[]{-2.43f,-.89f,.89f,2.43f})
                {
                    Box(shell,"Cột hiên",new Vector3(x,.765f,-3.19f),new Vector3(.15f,1.53f,.16f),trim,true);
                    Box(shell,"Chân cột đá",new Vector3(x,.095f,-3.19f),new Vector3(.25f,.19f,.24f),stone);
                    Box(shell,"Bản vai cột",new Vector3(x,.765f,-3.19f)+Vector3.up*.52f,new Vector3(.29f,.098f,.21f),oak);
                }
                foreach(float x in new[]{-1.66f,1.66f})
                {
                    Box(shell,"Tay vịn hiên",new Vector3(x,.39f,-3.24f),new Vector3(1.34f,.075f,.09f),trim,true);
                    for (int i=0;i<7;i++)
                        Box(shell,"Nan hiên",new Vector3(x+(i-3)*.18f,.198f,-3.24f),new Vector3(.048f,.355f,.058f),oak);
                }

                var roof=Local(shell,"Mái ngói phiến xanh");
                Roof(roof,new Vector3(0,2.58f,.28f),new Vector3(0,1.62f,-3.42f),true);
                Roof(roof,new Vector3(0,2.58f,.28f),new Vector3(0,1.66f,2.51f),false);
                Box(roof,"Đòn nóc",new Vector3(0,2.615f,.28f),new Vector3(5.66f,.136f,.16f),trim);
                foreach(float side in new[]{-1f,1f})
                {
                    var panel=Local(roof,"Đầu hồi",new Vector3(side*2.26f,0,0),side*90);
                    for(int i=0;i<8;i++)
                    {
                        float t=(i+1)/9f;
                        Box(panel,"Ván thu đầu hồi",new Vector3(-.1f*t,1.65f+i*.107f,0),new Vector3(4.20f*(1-t),.113f,.072f),i%2==0?oak:trim);
                    }
                }
                foreach(float z in new[]{-1.82f,-.63f,.58f,1.82f})
                    Box(shell,"Xà trần",new Vector3(0,1.60f,z),new Vector3(4.46f,.084f,.113f),trim);
                CombineRoof(roof);

                var steps=Local(cabin,"Lối đá lên hiên");
                Vector3 foot=cabin.InverseTransformPoint(lot.entry);
                var top=new Vector3(0,.006f,-3.44f);
                var start=new Vector3(0,foot.y+.016f,foot.z);
                Box(steps,"Dốc dưới bậc",Vector3.Lerp(start,top,.5f)-Vector3.up*.04f,
                    new Vector3(1.19f,.086f,Vector3.Distance(top,start)+.115f),stone,true).rotation=
                    cabin.rotation*Quaternion.LookRotation(top-start);
                int count=Mathf.Clamp(Mathf.CeilToInt(-start.y/.075f),2,9);
                for(int i=0;i<count;i++)
                {
                    float t=(i+.5f)/count;
                    var tread=Vector3.Lerp(start,top,t)-Vector3.up*.031f;
                    Box(steps,"Bậc phiến đá",tread,new Vector3(1.27f,.062f,Mathf.Abs(top.z-start.z)/count*.95f),i%2==0?stone:moss);
                }

                var room=Local(cabin,"Nội thất thật");
                Rug(room,new Vector3(.12f,.013f,.09f),new Vector2(1.08f,2.01f),teal);
                Bench(room,new Vector3(1.44f,0,-.75f),90);
                var tea=Local(room,"Bàn trà cạnh cửa sổ",new Vector3(1.39f,0,.01f));
                Table(tea,.69f,.44f,.295f);
                Cup(tea,new Vector3(-.18f,.321f,-.12f),.055f,ivory);
                Cup(tea,new Vector3(.09f,.321f,-.08f),.048f,teal);
                Cup(tea,new Vector3(.15f,.322f,.12f),.053f,ivory);
                var desk=Local(room,"Bàn bản đồ",new Vector3(-1.34f,0,.59f));
                Table(desk,.94f,.56f,.42f);
                Box(desk,"Hải đồ giấy",new Vector3(.04f,.447f,.045f),new Vector3(.47f,.014f,.34f),ivory).localRotation=Quaternion.Euler(0,12,0);
                Box(desk,"Sổ tay người giữ đảo",new Vector3(.20f,.465f,-.12f),new Vector3(.199f,.035f,.141f),red).localRotation=Quaternion.Euler(0,-15,0);
                Cup(desk,new Vector3(-.28f,.456f,-.12f),.042f,blue:teal);
                Local(cabin,"Điểm đọc sổ tay",new Vector3(-.69f,.04f,.59f));
                var shelf=Local(room,"Tủ gốm và ngăn sổ",new Vector3(-1.51f,0,1.9f));
                Box(shelf,"Lưng tủ",new Vector3(0,.566f,.083f),new Vector3(1.14f,1.13f,.077f),trim,true);
                foreach(float y in new[]{.17f,.45f,.72f,.99f})
                    Box(shelf,"Tầng kệ",new Vector3(0,y,0),new Vector3(1.16f,.057f,.29f),honey);
                for(int i=0;i<6;i++)
                    Cup(shelf,new Vector3(-.42f+i%3*.19f,i<3?.48f:.753f,-.04f),.043f+i*.008f,i%2==0?teal:ivory);
                for(int i=0;i<6;i++)
                    Box(shelf,"Sách gáy da",new Vector3(-.47f+i*.11f,.26f,-.057f),new Vector3(.082f,.135f+i%3*.022f,.165f),i%2==0?red:teal);
                var bed=Local(room,"Góc nghỉ",new Vector3(1.36f,0,1.36f));
                Box(bed,"Khung giường gỗ",new Vector3(0,.127f,0),new Vector3(.91f,.24f,1.16f),trim,true);
                Box(bed,"Chăn màu biển",new Vector3(0,.268f,-.125f),new Vector3(.87f,.10f,.85f),teal);
                Box(bed,"Gối lanh",new Vector3(0,.289f,.28f),new Vector3(.58f,.114f,.30f),ivory);

                Lantern(shell,new Vector3(-.91f,1.26f,-3.19f),2.2f,.58f);
                Lantern(shell,new Vector3(.91f,1.26f,-3.19f),2.2f,.58f);
                Lantern(room,new Vector3(-.42f,1.40f,.60f),3.05f,1.42f);
                Lantern(room,new Vector3(1.39f,1.40f,-.47f),2.8f,1.22f);
                Sign(front,"VỌNG TRIỀU",new Vector3(0,1.53f,-.13f),.012f);
                for (int i=0;i<6;i++)
                {
                    float x=(i<3?-1:1)*(.84f+i%3*.47f);
                    PutPlant(cabin,new Vector3(x,.015f,-3.10f),i);
                }
                return MakeDoor(front);
            }

            private IssumDoor MakeDoor(Transform wall)
            {
                var frame=Local(wall,"Cửa nhà Vọng Triều",Vector3.zero,180);
                var hinge=Local(frame,"Bản lề",new Vector3(-.385f,0,0));
                var leaf=Local(hinge,"Cánh cửa");
                var block=Box(leaf,"Lõi cửa",new Vector3(.387f,.62f,0),new Vector3(.771f,1.24f,.082f),oak);
                var collision=leaf.gameObject.AddComponent<BoxCollider>();
                collision.center=block.localPosition;
                collision.size=block.localScale;
                for(int x=0;x<6;x++)
                    Box(leaf,"Ghép ván",new Vector3(.066f+x*.127f,.62f,.053f),new Vector3(.113f,1.21f,.028f),x%2==0?oak:plank);
                foreach(float side in new[]{-.076f,.079f})
                    Box(leaf,"Tay nắm cửa",new Vector3(.644f,.592f,side),new Vector3(.097f,.033f,.045f),bronze);
                var zone=frame.gameObject.AddComponent<BoxCollider>();
                zone.center=new Vector3(0,.62f,.056f);
                zone.size=new Vector3(.85f,1.28f,.11f);
                zone.isTrigger=true;
                var result=frame.gameObject.AddComponent<IssumDoor>();
                result.first=leaf;
                result.firstBlocker=collision;
                result.firstAngle=102;
                result.threshold=frame.position;
                result.outward=frame.forward;
                result.targetZone=zone;
                result.throughPassage=true;
                result.originalBlockers=Array.Empty<BoxCollider>();
                return result;
            }

            private void Wall(Transform wall,bool doorway,bool windows,float half)
            {
                float edge=doorway?.405f:.75f;
                if(!doorway) Boards(wall,-edge,edge,0,1.62f);
                else Boards(wall,-edge,edge,1.26f,1.62f);
                foreach(float sign in new[]{-1f,1f})
                {
                    float near=.82f, far=half-.228f;
                    if(windows)
                    {
                        Section(edge,near,0,1.62f);
                        Section(near,far,0,.49f);
                        Section(near,far,1.25f,1.62f);
                        Section(far,half,0,1.62f);
                        float center=(near+far)*.5f*sign;
                        float w=far-near+.06f;
                        foreach(float side in new[]{-1f,1f})
                        {
                            Box(wall,"Khung cửa sổ",new Vector3(center+side*w*.5f,.87f,0),new Vector3(.063f,.83f,.24f),trim);
                            Box(wall,"Nẹp ngang",new Vector3(center,.87f+side*.398f,0),new Vector3(w+.078f,.064f,.245f),honey);
                        }
                        for(int i=1;i<5;i++)
                            Box(wall,"Nan cửa đứng",new Vector3(center-w*.5f+i*w/5,.87f,-.008f),new Vector3(.035f,.74f,.040f),trim);
                        foreach(float height in new[]{.65f,1.07f})
                            Box(wall,"Nan cửa ngang",new Vector3(center,height,-.008f),new Vector3(w,.031f,.046f),trim);
                        var glass=Local(wall,"Va chạm sau cửa sổ",new Vector3(center,.87f,0));
                        glass.gameObject.AddComponent<BoxCollider>().size=new Vector3(w,.78f,.026f);
                    }
                    else Section(edge,half,0,1.62f);

                    void Section(float a,float b,float min,float max)
                    {
                        Boards(wall,Mathf.Min(a*sign,b*sign),Mathf.Max(a*sign,b*sign),min,max);
                    }
                }
                if(doorway)
                {
                    foreach(float side in new[]{-1f,1f})
                        Box(wall,"Khung cửa gỗ",new Vector3(side*.43f,.641f,0),new Vector3(.08f,1.282f,.24f),trim);
                    Box(wall,"Đà ngang cửa",new Vector3(0,1.307f,-.004f),new Vector3(.96f,.096f,.23f),trim);
                }
            }

            private void Boards(Transform wall,float minX,float maxX,float minY,float maxY)
            {
                if(maxX<=minX)return;
                var hidden=Local(wall,"Khối tường",new Vector3((minX+maxX)*.5f,(minY+maxY)*.5f,0));
                hidden.gameObject.AddComponent<BoxCollider>().size=new Vector3(maxX-minX,maxY-minY,.148f);
                // Bịt đường sáng giữa các tấm ván; vùng cửa sổ vẫn thực sự hở.
                Box(wall,"Lõi tấm gỗ",hidden.localPosition,new Vector3(maxX-minX,maxY-minY,.143f),trim);
                int count=Mathf.CeilToInt((maxY-minY)/.132f);
                float h=(maxY-minY)/count;
                for(int i=0;i<count;i++)
                    Box(wall,"Ván ngang",new Vector3((minX+maxX)*.5f,minY+(i+.5f)*h,0),
                        new Vector3(maxX-minX,h*.962f,.164f+(i%3)*.007f),i%4==0?plank:i%3==0?trim:oak);
            }

            private void Roof(Transform roof,Vector3 ridge,Vector3 edge,bool porch)
            {
                Vector3 slope=edge-ridge;
                var panel=Box(roof,"Mảng mái chịu lực",(ridge+edge)*.5f,new Vector3(5.58f,.101f,slope.magnitude+.025f),slate);
                panel.localRotation=Quaternion.LookRotation(slope);
                Vector3 normal=panel.localRotation*Vector3.up;
                int courses=porch?12:8;
                for(int i=0;i<courses;i++)
                {
                    float t=(i+.51f)/courses;
                    for(int segment=0;segment<11;segment++)
                    {
                        float x=(segment-5)*.502f;
                        var tile=Box(roof,"Phiến mái",Vector3.Lerp(ridge,edge,t)+normal*.059f+Vector3.right*x,
                            new Vector3(.491f,.044f,slope.magnitude/courses+.048f),((i*7+segment*5)%11)<3?slateLight:slate);
                        tile.localRotation=panel.localRotation;
                    }
                }
                Box(roof,"Viền gỗ dưới mái",edge+Vector3.down*.008f,new Vector3(5.76f,.134f,.137f),trim);
            }

            private void CombineRoof(Transform roof)
            {
                var parts=roof.GetComponentsInChildren<MeshFilter>();
                int id=0;
                // Chỉ gộp vật thể tĩnh thuộc mái. Giữ riêng cánh cửa và các cơ cấu nhiệm vụ.
                foreach(var group in parts.GroupBy(p=>p.GetComponent<MeshRenderer>().sharedMaterial))
                {
                    var mesh=new Mesh{name="Mái Vọng Triều "+id};
                    var matrices=group.Select(p=>new CombineInstance{mesh=p.sharedMesh,
                        transform=roof.worldToLocalMatrix*p.transform.localToWorldMatrix}).ToArray();
                    mesh.CombineMeshes(matrices,true,true);
                    AssetDatabase.CreateAsset(mesh,storage+$"/Roof-{id++}.asset");
                    var layer=Local(roof,"Mảng mái "+group.Key.name).gameObject;
                    layer.AddComponent<MeshFilter>().sharedMesh=mesh;
                    layer.AddComponent<MeshRenderer>().sharedMaterial=group.Key;
                    GameObjectUtility.SetStaticEditorFlags(layer,StaticEditorFlags.BatchingStatic);
                }
                foreach(var item in parts)Object.DestroyImmediate(item.gameObject);
            }

            public void Garden(Transform cabin,MeshCollider terrain)
            {
                foreach(var local in new[]{new Vector3(-3.33f,0,-.84f),new Vector3(3.37f,0,.83f),new Vector3(-3.53f,0,1.52f)})
                {
                    var world=cabin.TransformPoint(local);
                    if(!Ground(terrain,world,out var hit)||hit.point.y<5.72f||
                        hit.normal.y<.87f||Mathf.Abs(hit.point.y-cabin.position.y)>.72f)continue;
                    if(Physics.CheckSphere(hit.point+Vector3.up*.44f,.27f,~0,QueryTriggerInteraction.Ignore))continue;
                    const string tree="Assets/Art/Vegetation/Trees/NormalTree_3.fbx";
                    var planted=(GameObject)PrefabUtility.InstantiatePrefab(Get<GameObject>(tree),cabin);
                    planted.name="Cây hoa cạnh hiên";
                    planted.transform.SetPositionAndRotation(hit.point,Quaternion.Euler(0,23,0));
                    planted.transform.localScale=Vector3.one*.80f;
                    IslandSurvival.EditorTools.MaterialSetupHelper.ApplyStylizedMaterials(planted,tree);
                    var renderers=planted.GetComponentsInChildren<Renderer>();
                    if(renderers.Length==0){Object.DestroyImmediate(planted);continue;}
                    float bottom=renderers.Min(r=>r.bounds.min.y);
                    planted.transform.position+=Vector3.up*(hit.point.y-bottom-.018f);
                    foreach(var renderer in renderers)
                        renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>m!=null&&m.name=="M_Tree_Leaves"?pink:m).ToArray();
                    break;
                }
            }

            public IssumMysteryTrail.Site MakeSite(Transform parent,Plot plot,int index)
            {
                string[] names={"Đá Hát • Đảo Rừng","Kho Mỏ Mất Dấu • Đảo Mỏ","Đàn Trăng • Đảo Đồng Cỏ"};
                var site=Node(parent,names[index],plot.center,plot.yaw);
                Deck(site,plot,3.36f);
                var mechanism=Local(site,"Cơ cấu");
                var found=Local(site,"Dấu hiện ra",new Vector3(0,.57f,-.35f));
                if(index==0)
                {
                    for(int i=0;i<7;i++)
                    {
                        float a=(i*42+50)*Mathf.Deg2Rad;
                        var rock=Cylinder(site,"Đá vòng",new Vector3(Mathf.Cos(a)*1.29f,.27f,Mathf.Sin(a)*1.15f),
                            .31f,.54f+(i%3)*.115f,i%2==0?moss:stone);
                        rock.localRotation=Quaternion.Euler(i%2==0?5:-4,i*39,i%3*5);
                    }
                    Cylinder(site,"Chân bát đá",new Vector3(0,.25f,-.35f),.28f,.50f,stone);
                    Cylinder(mechanism,"Bát ngân",new Vector3(0,.55f,-.35f),.40f,.103f,bronze);
                    Cylinder(mechanism,"Lòng bát",new Vector3(0,.605f,-.35f),.322f,.018f,teal);
                }
                else if(index==1)
                {
                    for(int side=-1;side<=1;side+=2)
                        Box(site,"Trụ chống mỏ",new Vector3(side*.78f,.56f,-.63f),new Vector3(.21f,1.12f,.26f),trim);
                    Box(site,"Đà kho mỏ",new Vector3(0,1.13f,-.63f),new Vector3(1.89f,.16f,.29f),oak);
                    Box(site,"Nền kho",new Vector3(0,.225f,-.89f),new Vector3(1.48f,.45f,.83f),stone);
                    Box(mechanism,"Máng pa lăng",new Vector3(0,.56f,-.78f),new Vector3(1.19f,.162f,.46f),oak);
                    foreach(float side in new[]{-.67f,.67f})
                        Box(mechanism,"Dây kéo",new Vector3(side,.80f,-.76f),new Vector3(.033f,.42f,.033f),bronze);
                }
                else
                {
                    Cylinder(site,"Vòng nền trăng",new Vector3(0,.075f,-.18f),1.25f,.15f,moss);
                    foreach(float side in new[]{-1f,1f})
                        Cylinder(site,"Trụ lịch trăng",new Vector3(side*1.08f,.44f,-.26f),.21f,.88f,stone);
                    var disk=Cylinder(mechanism,"Đĩa xoay lịch trăng",new Vector3(0,.54f,-.24f),.65f,.075f,bronze);
                    disk.localRotation=Quaternion.Euler(86,0,0);
                    for(int i=0;i<6;i++)
                        Box(mechanism,"Vạch lịch",new Vector3((i-3)*.090f,.61f,-.19f),new Vector3(.033f,.06f,.04f),ivory);
                }
                Glyph(found,index,glow,.29f);
                var point=Local(site,"Điểm tương tác",new Vector3(0,.045f,.60f));
                var sign=Local(site,"Biển danh thắng",new Vector3(.87f,.46f,.86f),-15);
                Box(sign,"Mặt biển",new Vector3(0,0,-.015f),new Vector3(.74f,.156f,.047f),trim);
                Sign(sign,index==0?"ĐÁ HÁT":index==1?"KHO MỎ":"ĐÀN TRĂNG",new Vector3(0,0,.018f),.009f,180);
                return new IssumMysteryTrail.Site
                {
                    point=point,mechanism=mechanism,reveal=found.gameObject,
                    revealedOffset=index<2?new Vector3(0,index==0?.12f:.34f,index==0?-.06f:0):Vector3.zero,
                    revealedRotation=index==2?new Vector3(0,0,64):Vector3.zero
                };
            }

            public void MakeVault(Transform parent,Plot plot,IssumMysteryTrail quest)
            {
                var vault=Node(parent,"Kho Sao • Đảo Bí Ẩn",plot.center,plot.yaw);
                vault.localScale=Vector3.one*.78f;
                Deck(vault,plot,6.18f);
                var rear=new Vector3(0,0,-1.85f);
                for(int i=-2;i<=2;i++)
                {
                    float x=i*.91f;
                    var column=Box(vault,"Trụ đá phong hoá",rear+new Vector3(x,.73f+(2-Mathf.Abs(i))*.09f,-Mathf.Abs(i)*-.19f),
                        new Vector3(.31f,1.43f+(2-Mathf.Abs(i))*.18f,.44f),i%2==0?stone:moss);
                    column.localRotation=Quaternion.Euler(0,i*7,i*3);
                }
                Box(vault,"Lanh tô kho sao",new Vector3(0,1.60f,-1.83f),new Vector3(2.24f,.258f,.47f),stone);
                var star=Local(vault,"Dấu sao trên kho",new Vector3(0,1.61f,-1.56f));
                Glyph(star,2,bronze,.31f);

                quest.runeStands=new Transform[3];
                quest.runeLights=new GameObject[3];
                for(int i=0;i<3;i++)
                {
                    float x=(i-1)*1.51f;
                    var altar=Local(vault,"Trụ "+new[]{"Sóng","Núi","Sao"}[i],new Vector3(x,0,.47f));
                    Cylinder(altar,"Thân trụ",new Vector3(0,.29f,0),.28f,.55f,moss);
                    Box(altar,"Mặt xoay",new Vector3(0,.57f,0),new Vector3(.56f,.059f,.51f),stone);
                    var token=Local(altar,"Khắc dấu",new Vector3(0,.618f,.027f));
                    token.localRotation=Quaternion.Euler(57,0,0);
                    Glyph(token,i,i==0?teal:i==1?bronze:ivory,.27f);
                    var active=Local(altar,"Đốm sáng xác nhận",new Vector3(0,.390f,.272f));
                    Glyph(active,i,glow,.22f);
                    quest.runeLights[i]=active.gameObject;
                    quest.runeStands[i]=Local(vault,"Đứng xoay trụ "+(i+1),new Vector3(x,.036f,1.22f));
                }
                quest.vaultApproach=Local(vault,"Đầu sân kho sao",new Vector3(0,.04f,2.55f));
                var chest=Local(vault,"Rương hải đồ",new Vector3(0,.02f,-1.08f));
                Box(chest,"Thân rương",new Vector3(0,.19f,0),new Vector3(.99f,.36f,.56f),trim,true);
                Box(chest,"Khóa rương",new Vector3(0,.265f,.29f),new Vector3(.115f,.12f,.055f),bronze);
                quest.cacheLid=Local(chest,"Bản lề nắp",new Vector3(0,.372f,-.25f));
                Box(quest.cacheLid,"Nắp rương",new Vector3(0,.048f,.25f),new Vector3(1.03f,.125f,.60f),oak);
                foreach(float x in new[]{-.36f,.36f})
                    Box(quest.cacheLid,"Đai nắp",new Vector3(x,.109f,.25f),new Vector3(.061f,.021f,.57f),bronze);
                quest.cache=Local(vault,"Điểm mở rương",new Vector3(0,.033f,-.13f));
                var treasure=Local(chest,"Kho mở sáng",new Vector3(0,.383f,0));
                Box(treasure,"Hải đồ trong rương",new Vector3(0,.04f,0),new Vector3(.49f,.020f,.30f),ivory);
                var light=Local(treasure,"Ánh ngọc",new Vector3(0,.30f,0)).gameObject.AddComponent<Light>();
                light.type=LightType.Point;light.shadows=LightShadows.None;light.range=2.25f;light.intensity=1.18f;
                light.color=new Color(.45f,.91f,.82f);
                quest.vaultGlow=treasure.gameObject;
            }

            private void Deck(Transform stage,Plot plot,float size)
            {
                float h=Mathf.Max(.12f,plot.center.y-plot.low+.037f)/stage.lossyScale.y;
                Box(stage,"Sân lát đá",new Vector3(0,-h*.5f,0),new Vector3(size,h,size),stone,true);
                for(int i=0;i<7;i++)
                    Box(stage,"Khe lát đá",new Vector3((i-3)*size/7,.006f,0),new Vector3(.023f,.012f,size*.91f),moss);
                var a=stage.InverseTransformPoint(plot.entry);
                float scale=(size*.5f-.31f)/Mathf.Max(Mathf.Abs(a.x),Mathf.Abs(a.z));
                var b=new Vector3(a.x*scale,.014f,a.z*scale);
                Local(stage,"Đầu dốc từ bến",a+Vector3.up*.035f);
                Local(stage,"Đầu sàn",b+Vector3.up*.028f);
                if(Vector3.Distance(a,b)>.06f)
                {
                    var step=Box(stage,"Lối dẫn lên sân",(a+b)*.5f-Vector3.up*.035f,
                        new Vector3(.93f,.081f,Vector3.Distance(a,b)+.18f),stone,true);
                    step.localRotation=Quaternion.LookRotation(b-a);
                }
            }

            private void Glyph(Transform item,int code,Material material,float size)
            {
                if(code==0)
                    for(int i=0;i<3;i++)
                        Box(item,"Sóng",new Vector3((i-1)*size*.27f,0,0),new Vector3(size*.30f,size*.12f,.022f),material)
                            .localRotation=Quaternion.Euler(0,0,i==1?-30:28);
                else if(code==1)
                {
                    foreach(float side in new[]{-1f,1f})
                        Box(item,"Sườn núi",new Vector3(side*size*.20f,0,0),new Vector3(size*.56f,size*.10f,.025f),material)
                            .localRotation=Quaternion.Euler(0,0,side*-50);
                }
                else for(int i=0;i<4;i++)
                    Box(item,"Tia sao",Vector3.zero,new Vector3(size,size*.082f,.022f),material).localRotation=Quaternion.Euler(0,0,i*45);
            }

            private void Table(Transform table,float width,float depth,float h)
            {
                Box(table,"Mặt bàn gỗ",Vector3.up*h,new Vector3(width,.055f,depth),honey,true);
                foreach(float x in new[]{-.41f,.41f})
                foreach(float z in new[]{-.38f,.38f})
                    Box(table,"Chân bàn",new Vector3(x*width,h*.5f,z*depth),new Vector3(.065f,h,.062f),oak,true);
            }

            private void Rug(Transform parent,Vector3 pos,Vector2 size,Material cloth)
            {
                Box(parent,"Chiếu dệt",pos,new Vector3(size.x,.015f,size.y),cloth);
                foreach(float sign in new[]{-1f,1f})
                    Box(parent,"Viền chiếu",pos+new Vector3(sign*size.x*.42f,.010f,0),new Vector3(.028f,.009f,size.y*.92f),ivory);
            }

            private void Bench(Transform parent,Vector3 pos,float yaw)
            {
                var seat=Local(parent,"Băng ghế nệm",pos,yaw);
                Box(seat,"Bệ ghế",new Vector3(0,.12f,0),new Vector3(.98f,.236f,.45f),oak,true);
                Box(seat,"Nệm ghế",new Vector3(0,.26f,-.017f),new Vector3(.92f,.09f,.43f),teal);
                Box(seat,"Tựa ghế",new Vector3(0,.365f,.198f),new Vector3(.98f,.32f,.075f),trim,true);
                foreach(float x in new[]{-.27f,.09f,.35f})
                    Box(seat,"Gối tựa",new Vector3(x,.40f,.13f),new Vector3(.214f,.191f,.075f),x<0?ivory:red)
                        .localRotation=Quaternion.Euler(-13,0,x*29);
            }

            private void Cup(Transform parent,Vector3 pos,float scale,Material blue)
            {
                Cylinder(parent,"Gốm men",pos+Vector3.up*.026f,scale,.064f,blue);
                Cylinder(parent,"Viền miệng",pos+Vector3.up*.060f,scale*1.08f,.012f,ivory);
            }

            private void PutPlant(Transform parent,Vector3 pos,int index)
            {
                Cylinder(parent,"Chậu đất nung",pos+Vector3.up*.086f,.23f,.168f,index%2==0?trim:stone);
                var path="Assets/Art/Vegetation/" + (index%2==0?"Bushes/Bush_Small_Flowers.fbx":"Plants/Plant_1.fbx");
                var plant=(GameObject)PrefabUtility.InstantiatePrefab(Get<GameObject>(path),parent);
                plant.name="Lá và hoa hiên";
                plant.transform.localPosition=pos+Vector3.up*.14f;
                plant.transform.localScale=Vector3.one*(index%2==0?.28f:.35f);
                plant.transform.localRotation=Quaternion.Euler(0,index*51,0);
                IslandSurvival.EditorTools.MaterialSetupHelper.ApplyStylizedMaterials(plant,path);
                foreach(var c in plant.GetComponentsInChildren<Collider>())c.enabled=false;
            }

            private void Lantern(Transform parent,Vector3 point,float range,float intensity)
            {
                Box(parent,"Mái đèn",point+Vector3.up*.087f,new Vector3(.148f,.034f,.148f),trim);
                Box(parent,"Thân đèn giấy",point+Vector3.up*.012f,new Vector3(.111f,.124f,.103f),bronze);
                Box(parent,"Gông đèn",point+Vector3.down*.062f,new Vector3(.134f,.023f,.123f),oak);
                var light=Local(parent,"Ánh đèn vàng",point+Vector3.up*.012f).gameObject.AddComponent<Light>();
                light.type=LightType.Point;light.range=range;light.intensity=intensity;
                light.shadows=LightShadows.None;light.color=new Color(1,.79f,.56f);
            }

            private void Sign(Transform parent,string label,Vector3 pos,float size,float yaw=0)
            {
                var item=Local(parent,"Chữ "+label,pos,yaw);
                var text=item.gameObject.AddComponent<TextMesh>();
                text.text=label;text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;
                text.fontSize=50;text.characterSize=size;text.color=new Color(.94f,.83f,.59f);
            }

            private Material Tint(string name,Color value,Color? emission=null)
            {
                var material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name,enableInstancing=true};
                material.SetColor("_BaseColor",value);
                material.SetFloat("_Smoothness",.14f);
                if(emission.HasValue)
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor",emission.Value);
                }
                AssetDatabase.CreateAsset(material,storage+"/"+name+".mat");
                return material;
            }
        }

        private static Transform Box(Transform parent,string label,Vector3 at,Vector3 size,Material material,bool solid=false)
            => Shape(parent,label,at,size,material,PrimitiveType.Cube,solid);
        private static Transform Cylinder(Transform parent,string label,Vector3 at,float diameter,float height,Material material)
            => Shape(parent,label,at,new Vector3(diameter,height*.5f,diameter),material,PrimitiveType.Cylinder,false);

        private static Transform Shape(Transform parent,string label,Vector3 at,Vector3 size,Material material,PrimitiveType type,bool solid)
        {
            var item=GameObject.CreatePrimitive(type);
            item.name=label;
            item.transform.SetParent(parent,false);
            item.transform.localPosition=at;
            item.transform.localScale=size;
            item.GetComponent<Renderer>().sharedMaterial=material;
            if(!solid)Object.DestroyImmediate(item.GetComponent<Collider>());
            return item.transform;
        }
        private static Transform Local(Transform parent,string label,Vector3 at=default,float yaw=0)
        {
            var item=new GameObject(label).transform;
            item.SetParent(parent,false);
            item.localPosition=at;
            item.localRotation=Quaternion.Euler(0,yaw,0);
            return item;
        }
        private static Transform Node(Transform parent,string label,Vector3 world,Quaternion yaw)
        {
            var item=Local(parent,label);
            item.SetPositionAndRotation(world,yaw);
            return item;
        }

        private static bool Ground(MeshCollider terrain,Vector3 point,out RaycastHit hit) =>
            terrain.Raycast(new Ray(new Vector3(point.x,34,point.z),Vector3.down),out hit,48);
        private static float FlatDistance(Vector3 a,Vector3 b)=>Vector3.ProjectOnPlane(a-b,Vector3.up).magnitude;
        private static T Get<T>(string path) where T:Object =>
            AssetDatabase.LoadAssetAtPath<T>(path)??throw new FileNotFoundException("Thiếu tài nguyên",path);
    }
}
