using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IslandLife;
using IslandSurvival.Player;
using FloatingIslandDefense.Residents;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    public static class IssumPotteryTradeTools
    {
        private const string ScenePath="Assets/Scenes/IslandLifeFinal.unity";
        private const string Folder="Assets/IslandLifeFinal/PotteryTrade";
        private const string Reports="SketchfabReports/PotteryTrade";
        private const string Group="Issum • Đơn hàng gốm";
        private sealed class Station
        {
            public Transform root, stand;
        }

        public static void Build()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Lưu Scene và dừng Play trước khi đặt trạm gốm.");
            if(scene.path!=ScenePath)scene=EditorSceneManager.OpenScene(ScenePath);
            var day=Object.FindObjectsByType<FirstDay>().Single();
            if(day.potteryTrade!=null || GameObject.Find(Group)!=null)return;
            var root=new GameObject(Group).transform;
            var trade=root.gameObject.AddComponent<IssumPotteryTrade>();
            var common=day.atmosphere.townClock.ground.Append(Object.FindObjectsByType<MeshCollider>()
                .Single(c=>c.name=="Issum • Đảo chính")).Where(c=>c!=null).Distinct().Cast<Collider>().ToArray();
            var agent=day.coastalAgents[0];
            var filter=new NavMeshQueryFilter{agentTypeID=agent.agentTypeID,areaMask=agent.areaMask};
            var avoid=day.notes.landingPoints.Concat(day.notes.sites.Select(s=>s.transform)).Concat(day.cargo)
                .Concat(new[]{day.guide,day.dockmaster,day.beacon,day.fishingTeacher,day.fishingSpot,day.fishMerchant,
                    day.treasureChest.transform,day.notes.surveyBoard,day.mysteryTrail.logbook})
                .Where(t=>t!=null).Select(t=>t.position).ToArray();
            var entrance=day.notes.player.GetComponent<IssumDoorInteraction>().doors.Where(d=>d!=null).Select(d=>d.threshold).ToArray();
            // Có giếng, ghế và hàng trang trí dùng renderer nhưng không có collider.
            var scenery=Object.FindObjectsByType<MeshRenderer>().Where(r=>r.enabled &&
                r.bounds.size.y>.10f && r.bounds.size.x<12f && r.bounds.size.z<12f &&
                r.GetComponentInParent<IssumResident>()==null && !r.transform.IsChildOf(day.notes.player))
                .Select(r=>r.bounds).ToArray();
            var used=new List<Vector3>();
            var footprints=new List<Bounds>();
            var start=day.notes.player.position;
            var potteryCenter=new Vector3(-17f,6.04f,-18f);
            var report=new List<string>();
            string generation=Folder+"/Pass-"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            try
            {
                SketchfabIslandFiles.EnsureAssetFolder(generation);
                var wood=Get<Material>("Assets/Art/Materials/M_Wood_Weathered.mat");
                var clay=Get<Material>("Assets/Art/Materials/M_Clay_Pot.mat");
                var stone=Get<Material>("Assets/Art/Materials/M_Rock_Stylized.mat");
                var glow=new Material(Get<Material>("Assets/Art/Materials/M_Clay_Pot.mat")){name="Than hồng lò gốm"};
                glow.EnableKeyword("_EMISSION");
                glow.SetColor("_EmissionColor",new Color(1.6f,.43f,.115f));
                AssetDatabase.CreateAsset(glow,generation+"/Coals.mat");
                var dustMat=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")){name="Bụi đất sét"};
                dustMat.SetColor("_BaseColor",new Color(.67f,.40f,.24f,1f));
                AssetDatabase.CreateAsset(dustMat,generation+"/ClayDust.mat");

                var board=Place("Bảng Đơn Gốm",start,start,2.7f,6.25f);
                trade.board=board.stand;
                Board(board.root,wood,"ĐƠN GỐM","XÓM THỢ GỐM");
                var kiln=Place("Lò Gốm",potteryCenter,board.stand.position,.35f,5.4f);
                trade.kiln=kiln.stand;
                var clayBank=Place("Đất sét",kiln.root.position,board.stand.position,2.2f,4.2f);
                trade.clayBank=clayBank.stand;
                var tool=Place("Bàn Xẻng",kiln.root.position,kiln.stand.position,2.2f,5.5f);
                trade.toolBench=tool.stand;
                var harbor=Place("Kho Gốm ở bến",day.dockmaster.position,kiln.stand.position,2.5f,8.5f);
                trade.harbor=harbor.stand;
                var market=Place("Sạp Gốm ở chợ",day.fishMerchant.position,kiln.stand.position,2.5f,7.25f);
                trade.market=market.stand;

                MakeKiln(kiln.root,trade,clay,stone,wood,glow);
                MakeClay(clayBank.root,trade,clay,stone,dustMat);
                MakeStation(tool.root,wood,clay,"XẺNG NHỎ","22 XU");
                Box(tool.root,"Cán xẻng",new Vector3(.02f,.43f,0),new Vector3(.48f,.035f,.039f),wood,PrimitiveType.Cube)
                    .localRotation=Quaternion.Euler(0,15,0);
                Box(tool.root,"Lưỡi xẻng",new Vector3(.275f,.396f,-.07f),new Vector3(.14f,.035f,.12f),stone,PrimitiveType.Cube);
                MakeStation(harbor.root,wood,clay,"KHO GỐM","BẾN ISSUM");
                MakeStation(market.root,wood,clay,"SẠP GỐM","CHỢ ISSUM");

                trade.effects=root.gameObject.AddComponent<AudioSource>();
                trade.effects.playOnAwake=false;
                trade.effects.spatialBlend=0f;
                trade.gatherSound=Get<AudioClip>("Assets/Audio/sfx_mine_rock.wav");
                trade.kilnSound=Get<AudioClip>("Assets/Audio/sfx_chop_wood.wav");
                trade.upgradeSound=Get<AudioClip>("Assets/Audio/sfx_pickup_chime.wav");
                day.potteryTrade=trade;
                EditorUtility.SetDirty(day);

                report.Insert(0,"Assets: "+generation);
                var route=new[]{start,trade.board.position,trade.clayBank.position,trade.kiln.position};
                float beforePay=Enumerable.Range(1,route.Length-1).Sum(i=>Path(route[i-1],route[i]));
                float speed=day.notes.player.GetComponent<PlayerController>().walkSpeed;
                report.Add($"Tới thưởng mẻ đầu: {beforePay:F1} m NavMesh; tốc độ đi bộ {speed:F2} m/s; nung 3 s.");
                report.Add($"Lò → bến: {Path(trade.kiln.position,trade.harbor.position):F1} m; lò → chợ: {Path(trade.kiln.position,trade.market.position):F1} m.");
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new IOException("Không lưu được trạm gốm.");
                Directory.CreateDirectory(Reports);
                File.WriteAllLines(Reports+"/Layout.txt",report);
            }
            catch
            {
                EditorSceneManager.OpenScene(ScenePath);
                AssetDatabase.DeleteAsset(generation);
                throw;
            }

            Station Place(string label,Vector3 anchor,Vector3 from,float min,float max)
            {
                for(float distance=min;distance<=max;distance+=.38f)
                for(int i=0;i<35;i++)
                {
                    float angle=(i*137.508f+distance*43f)*Mathf.Deg2Rad;
                    var sample=anchor+new Vector3(Mathf.Sin(angle)*distance,0,Mathf.Cos(angle)*distance);
                    if(!Floor(sample,out Vector3 stand)||avoid.Any(p=>Horizontal(p,stand)<1.95f)||
                        entrance.Any(p=>Horizontal(p,stand)<1.45f)||used.Any(p=>Horizontal(p,stand)<1.60f))continue;
                    Vector3 facing=Vector3.ProjectOnPlane(from-stand,Vector3.up).normalized;
                    if(facing.sqrMagnitude<.1f)facing=Vector3.forward;
                    Vector3 baseTry=stand-facing*.53f;
                    if(!Floor(baseTry,out var floor) || Mathf.Abs(floor.y-stand.y)>.10f)continue;
                    var landmark=new Bounds(floor+Vector3.up*.46f,new Vector3(1.27f,.87f,1.12f));
                    if(scenery.Any(b=>b.Intersects(landmark)) || footprints.Any(b=>b.Intersects(landmark)))continue;
                    if(Physics.OverlapBox(floor+Vector3.up*.36f,new Vector3(.56f,.31f,.37f),Quaternion.LookRotation(facing),~0,QueryTriggerInteraction.Ignore)
                        .Any(c=>!common.Contains(c)))continue;
                    float length=Path(from,stand);
                    if(!float.IsFinite(length)||length>95f)continue;
                    var node=Node(root,label);
                    node.SetPositionAndRotation(floor,Quaternion.LookRotation(facing));
                    var target=Node(node,"Điểm tương tác");
                    target.position=stand;
                    used.Add(stand);
                    footprints.Add(landmark);
                    report.Add($"{label}: {target.position:F2} · {length:F1} m tới từ trạm trước.");
                    return new Station{root=node,stand=target};
                }
                throw new InvalidDataException("Không tìm được lối vào trạm "+label+" quanh "+anchor.ToString("F2"));
            }

            bool Floor(Vector3 p,out Vector3 spot)
            {
                spot=default;
                if(!NavMesh.SamplePosition(p,out var nav,.56f,filter)||Horizontal(p,nav.position)>.20f)return false;
                p=nav.position;
                var ray=new Ray(p+Vector3.up*.45f,Vector3.down);
                RaycastHit highest=default;
                foreach(var ground in common)
                    if(ground.Raycast(ray,out var hit,.94f)&&(highest.collider==null||hit.point.y>highest.point.y))highest=hit;
                if(highest.collider==null||highest.normal.y<.88f||Mathf.Abs(p.y-highest.point.y)>.17f||highest.point.y<5.55f)return false;
                spot=highest.point;
                return !Physics.OverlapCapsule(spot+Vector3.up*.13f,spot+Vector3.up*.40f,.12f,~0,QueryTriggerInteraction.Ignore)
                    .Any(c=>!common.Contains(c));
            }

            float Path(Vector3 a,Vector3 b)
            {
                var path=new NavMeshPath();
                if(!NavMesh.SamplePosition(a,out var startNav,1.15f,filter)||!NavMesh.SamplePosition(b,out var endNav,.65f,filter)||
                    !NavMesh.CalculatePath(startNav.position,endNav.position,filter,path)||path.status!=NavMeshPathStatus.PathComplete)
                    return float.PositiveInfinity;
                float length=0f;
                for(int i=1;i<path.corners.Length;i++)length+=Vector3.Distance(path.corners[i-1],path.corners[i]);
                return length;
            }
        }

        private static void MakeKiln(Transform root,IssumPotteryTrade trade,Material clay,Material stone,Material wood,Material glow)
        {
            Box(root,"Bệ lò",new Vector3(0,.08f,0),new Vector3(1.12f,.16f,.70f),stone,PrimitiveType.Cube);
            Box(root,"Thân lò",new Vector3(0,.23f,-.03f),new Vector3(.89f,.18f,.59f),clay,PrimitiveType.Cylinder);
            Box(root,"Vành mái",new Vector3(0,.43f,-.03f),new Vector3(.76f,.073f,.53f),stone,PrimitiveType.Cylinder);
            foreach(float side in new[]{-.29f,.29f})
                Box(root,"Trụ cửa lò",new Vector3(side,.27f,.25f),new Vector3(.16f,.29f,.12f),stone,PrimitiveType.Cube);
            Box(root,"Miệng lò tối",new Vector3(0,.26f,.278f),new Vector3(.44f,.22f,.038f),wood,PrimitiveType.Cube);
            var heat=Node(root,"Than trong lò");
            Box(heat,"Đốm than",new Vector3(0,.225f,.307f),new Vector3(.39f,.10f,.024f),glow,PrimitiveType.Cube);
            var lamp=Node(heat,"Ánh lửa").gameObject.AddComponent<Light>();
            lamp.transform.localPosition=new Vector3(0,.27f,.40f);
            lamp.color=new Color(1f,.48f,.20f);
            lamp.intensity=.8f;
            lamp.range=1.9f;
            trade.kilnGlow=heat.gameObject;
            heat.gameObject.SetActive(false);
            var raw=Node(root,"Hũ chưa nung");
            var baked=Node(root,"Hũ đã nung");
            Prop(raw,"ClayPot.obj",stone,new Vector3(-.36f,.16f,-.19f),.16f);
            Prop(baked,"ClayPot.obj",clay,new Vector3(.38f,.17f,-.20f),.19f);
            Prop(baked,"ClayPot.obj",clay,new Vector3(.48f,.17f,.08f),.13f);
            raw.gameObject.SetActive(false);
            baked.gameObject.SetActive(false);
            trade.unfiredPots=raw.gameObject;
            trade.readyPots=baked.gameObject;
            Label(root,"LÒ GỐM",new Vector3(0,.63f,.34f),.0087f);
        }

        private static void MakeClay(Transform root,IssumPotteryTrade trade,Material clay,Material stone,Material particle)
        {
            Box(root,"Vỉa đất sét",new Vector3(0,.040f,0),new Vector3(.72f,.045f,.55f),clay,PrimitiveType.Cylinder);
            for(int i=0;i<6;i++)
            {
                float angle=i*2.4f;
                Box(root,"Mảnh đất sét",new Vector3(Mathf.Cos(angle)*.22f,.067f,Mathf.Sin(angle)*.19f),
                    new Vector3(.14f,.077f,.10f),i==2?stone:clay,PrimitiveType.Sphere);
            }
            Label(root,"ĐẤT SÉT",new Vector3(0,.32f,.22f),.0085f);
            var dust=Node(root,"Bụi xúc đất");
            dust.localPosition=new Vector3(0,.11f,.17f);
            dust.localRotation=Quaternion.Euler(-90,0,0);
            var system=dust.gameObject.AddComponent<ParticleSystem>();
            var main=system.main;
            main.playOnAwake=false;
            main.startLifetime=.48f;
            main.startSize=new ParticleSystem.MinMaxCurve(.022f,.051f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(.16f,.44f);
            main.gravityModifier=.18f;
            main.maxParticles=18;
            var emission=system.emission; emission.enabled=false;
            var shape=system.shape; shape.shapeType=ParticleSystemShapeType.Cone; shape.angle=35f; shape.radius=.09f;
            dust.GetComponent<ParticleSystemRenderer>().sharedMaterial=particle;
            trade.clayDust=system;
        }

        private static void MakeStation(Transform root,Material wood,Material clay,string title,string small)
        {
            Prop(root,"CraftingWorkbench.obj",wood,Vector3.zero,.84f);
            Prop(root,"ClayPot.obj",clay,new Vector3(-.22f,.40f,.03f),.21f);
            Prop(root,"ClayPot.obj",clay,new Vector3(.24f,.40f,-.14f),.16f);
            Board(root,wood,title,small,.48f);
        }

        private static void Board(Transform root,Material wood,string title,string small,float lift=0f)
        {
            foreach(float x in new[]{-.31f,.31f})
                Box(root,"Cọc bảng",new Vector3(x,.32f,-.13f),new Vector3(.07f,.64f+lift*2,.073f),wood,PrimitiveType.Cube);
            Box(root,"Bảng gỗ",new Vector3(0,.49f+lift,0),new Vector3(.82f,.27f,.055f),wood,PrimitiveType.Cube);
            Label(root,title,new Vector3(0,.535f+lift,.034f),.0091f);
            Label(root,small,new Vector3(0,.448f+lift,.034f),.0071f);
        }

        private static void Label(Transform root,string value,Vector3 point,float size)
        {
            var t=Node(root,value);
            t.localPosition=point;
            t.localRotation=Quaternion.Euler(0,180,0);
            var text=t.gameObject.AddComponent<TextMesh>();
            text.text=value;
            text.fontSize=64;
            text.characterSize=size;
            text.anchor=TextAnchor.MiddleCenter;
            text.alignment=TextAlignment.Center;
            text.color=new Color(.99f,.84f,.57f);
        }

        private static void Prop(Transform root,string name,Material material,Vector3 at,float width)
        {
            var prefab=Get<GameObject>("Assets/Art/Props/"+name);
            var prop=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root);
            var t=prop.transform;
            t.localPosition=at;
            t.localRotation=Quaternion.identity;
            var renderers=prop.GetComponentsInChildren<MeshRenderer>();
            var bounds=renderers[0].bounds;
            foreach(var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            t.localScale*=width/Mathf.Max(bounds.size.x,bounds.size.z);
            t.position+=Vector3.up*(t.position.y-renderers.Min(r=>r.bounds.min.y));
            foreach(var renderer in renderers)
                renderer.sharedMaterials=renderer.sharedMaterials.Select(_=>material).ToArray();
            foreach(var collider in prop.GetComponentsInChildren<Collider>())collider.enabled=false;
        }

        private static Transform Box(Transform root,string name,Vector3 at,Vector3 scale,Material material,PrimitiveType type)
        {
            var item=GameObject.CreatePrimitive(type);
            item.name=name;
            var t=item.transform;
            t.SetParent(root,false);
            t.localPosition=at;
            t.localScale=scale;
            item.GetComponent<MeshRenderer>().sharedMaterial=material;
            Object.DestroyImmediate(item.GetComponent<Collider>());
            return t;
        }
        private static Transform Node(Transform parent,string name)
        {
            var item=new GameObject(name).transform;
            item.SetParent(parent,false);
            return item;
        }
        private static float Horizontal(Vector3 a,Vector3 b)=>Vector3.ProjectOnPlane(a-b,Vector3.up).magnitude;
        private static T Get<T>(string path) where T:Object =>
            AssetDatabase.LoadAssetAtPath<T>(path)??throw new FileNotFoundException("Thiếu tài nguyên",path);
    }
}
