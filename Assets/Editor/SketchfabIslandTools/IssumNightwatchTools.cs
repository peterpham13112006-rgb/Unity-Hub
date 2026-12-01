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
    public static class IssumNightwatchTools
    {
        private const string ScenePath="Assets/Scenes/IslandLifeFinal.unity";
        private const string Reports="SketchfabReports/Nightwatch";
        private const string Folder="Assets/IslandLifeFinal/Nightwatch";

        public static void Build()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Dừng Play và lưu Scene trước khi tạo đêm.");
            if(scene.path!=ScenePath)scene=EditorSceneManager.OpenScene(ScenePath);
            var first=Object.FindObjectsByType<FirstDay>().Single();
            if(first.nightwatch!=null)return;
            var home=GameObject.Find("Nhà Gỗ Vọng Triều")?.transform;
            if(home==null||first.villageRestoration==null||first.potteryTrade==null)throw new InvalidDataException("Thiếu Vọng Triều hoặc làng.");
            var root=new GameObject("Issum • Đêm và nơi trú").transform;
            var night=root.gameObject.AddComponent<IssumNightwatch>();
            night.day=first;
            night.home=home;
            var bed=Node(root,"Ngủ tại Vọng Triều",home.TransformPoint(new Vector3(.77f,.027f,1.37f)));
            night.bed=bed;
            night.wakePoint=Node(root,"Tỉnh bên giường Vọng Triều",home.TransformPoint(new Vector3(.37f,.033f,1.05f)));
            night.wakePoint.rotation=Quaternion.LookRotation(-home.forward);
            var gen=Folder+"/Pass-"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            SketchfabIslandFiles.EnsureAssetFolder(gen);
            try
            {
                var report=new List<string>{"Assets: "+gen,"Tốc độ đồng hồ 3 phút game mỗi giây. Báo 16:00, tối 19:00, sói 20:30."};
                var timber=Get<Material>("Assets/Art/Materials/M_Wood_Weathered.mat");
                var stone=Get<Material>("Assets/Art/Materials/M_Rock_Stylized.mat");
                var glass=MakeMat(gen,"Đèn thủy tinh hổ phách",new Color(1f,.61f,.23f),1.65f);
                var warning=MakeMat(gen,"Mắt thú hổ phách",new Color(1f,.45f,.08f),2.9f);
                var moonMat=MakeMat(gen,"Trăng xanh bạc",new Color(.71f,.79f,1f),1.45f);
                var fur=MakeMat(gen,"Lông sói xanh xám",new Color(.32f,.36f,.43f),0f);
                var muzzle=MakeMat(gen,"Lông mõm",new Color(.57f,.60f,.64f),0f);
                var dark=MakeMat(gen,"Mũi và bàn chân",new Color(.16f,.18f,.23f),0f);
                var spark=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")){name="Đom đóm"};
                spark.SetColor("_BaseColor",new Color(.92f,1f,.56f,.79f));
                spark.SetTexture("_BaseMap",SoftDot(gen));
                spark.SetFloat("_Surface",1f);
                spark.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                spark.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                spark.SetFloat("_ZWrite",0f);
                spark.SetOverrideTag("RenderType","Transparent");
                spark.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                spark.renderQueue=(int)UnityEngine.Rendering.RenderQueue.Transparent;
                AssetDatabase.CreateAsset(spark,gen+"/Firefly.mat");
                night.audioSource=root.gameObject.AddComponent<AudioSource>();
                night.audioSource.playOnAwake=false;
                night.audioSource.spatialBlend=0f;
                night.bell=Sound(gen,"evening-bell",1.6f,(t,n)=>Bell(t,285f));
                night.dawnBell=Sound(gen,"dawn-bell",1.70f,(t,n)=>Bell(t,415f)+.42f*Bell(t-.28f,522f));
                night.growl=Sound(gen,"wolf-growl",.52f,(t,n)=>(Math.Sin(t*2*Math.PI*78f+1.3*Math.Sin(48*t))*.73f+n*.27f)*
                    Math.Sin(Math.PI*Math.Min(1,t/.52))*Math.Exp(-3.6*t)*.68);

                var ground=first.atmosphere.townClock.ground.Where(c=>c!=null).Cast<Collider>().ToArray();
                var agent=first.coastalAgents[0];
                var query=new NavMeshQueryFilter{agentTypeID=agent.agentTypeID,areaMask=agent.areaMask};
                if(!NavMesh.SamplePosition(first.potteryTrade.kiln.position,out var target,.8f,query))
                    throw new InvalidDataException("Không có NavMesh tại xóm gốm.");
                Vector3[] busy=first.notes.landingPoints.Concat(first.cargo).Concat(new[]{first.guide, first.dockmaster, first.fishMerchant,
                    first.potteryTrade.board,first.potteryTrade.clayBank,first.potteryTrade.kiln,first.potteryTrade.toolBench,bed})
                    .Where(t=>t!=null).Select(t=>t.position).ToArray();
                var targets=new[]{new Vector3(-23,6,-11),new Vector3(-12,6,-17),new Vector3(-18,6,0),new Vector3(-29,6,-5)};
                var lamps=new List<IssumNightwatch.Lantern>();
                foreach(var targetPoint in targets)
                {
                    var site=FindSpot(targetPoint,3.5f,busy.Concat(lamps.Select(l=>l.point.position)).ToArray(),1.35f);
                    lamps.Add(BuildLantern(root,site,timber,stone,glass));
                    report.Add($"Đèn thắp tay {lamps.Count}: {site:F2}.");
                }
                night.lanterns=lamps.ToArray();
                var forest=new List<Transform>();
                var edgeEyes=new List<GameObject>();
                var borders=new[]{new Vector3(-36,7,-21),new Vector3(-37,7,12),new Vector3(-4,8,26),
                    new Vector3(27,8,-26),new Vector3(44,8,6)};
                var samples=NavMesh.CalculateTriangulation().vertices;
                foreach(var border in borders)
                {
                    Vector3 closest=samples.Where(p=>p.y>5.45f&&p.y<14f)
                        .OrderBy(p=>Vector3.Distance(p,border)).First();
                    var site=FindSpot(closest,5.4f,busy.Concat(forest.Select(x=>x.position)).ToArray(),1.5f);
                    if(!NavMesh.SamplePosition(site,out var spawn,.45f,query))throw new InvalidDataException("Không tìm được điểm sói.");
                    forest.Add(Node(root,"Rìa rừng "+(forest.Count+1),spawn.position));
                    Vector3 look=Vector3.ProjectOnPlane(home.position-site,Vector3.up);
                    var eyes=Node(root,"Mắt thú ở rìa rừng",site+Vector3.up*.33f);
                    eyes.rotation=Quaternion.LookRotation(look);
                    Eyes(eyes,warning,.075f);
                    eyes.gameObject.SetActive(false);
                    edgeEyes.Add(eyes.gameObject);
                    report.Add($"Rìa rừng {forest.Count}: {spawn.position:F2}.");
                }
                night.forestEdges=forest.ToArray();
                night.eyes=edgeEyes.ToArray();
                MakeWolf(root,night,agent,fur,muzzle,dark,warning);
                var moon=Part(root,"Trăng xa",new Vector3(68,51,106),new Vector3(4.75f,4.75f,4.75f),moonMat,PrimitiveType.Sphere);
                night.moon=moon.gameObject;
                moon.gameObject.SetActive(false);
                var insects=Node(root,"Đom đóm ven cây",Vector3.zero);
                foreach(var lamp in lamps.Take(3))Fireflies(insects,lamp.point.position+Vector3.up*.45f,spark);
                night.fireflies=insects.gameObject;
                night.fireflies.SetActive(false);

                first.nightwatch=night;
                first.atmosphere.nightwatchMood=true;
                first.atmosphere.townClock.minutesPerSecond=IssumNightwatch.MinutesPerSecond;
                EditorUtility.SetDirty(first);
                EditorUtility.SetDirty(first.atmosphere);
                EditorUtility.SetDirty(first.atmosphere.townClock);
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new IOException("Không lưu được Scene đêm.");
                Directory.CreateDirectory(Reports);
                File.WriteAllLines(Reports+"/Layout.txt",report);

                Vector3 FindSpot(Vector3 around,float reach,Vector3[] avoid,float clearance)
                {
                    var path=new NavMeshPath();
                    for(float r=.4f;r<reach;r+=.38f)
                    for(int i=0;i<28;i++)
                    {
                        float angle=(i*137.508f+r*37f)*Mathf.Deg2Rad;
                        var from=around+new Vector3(Mathf.Cos(angle)*r,0,Mathf.Sin(angle)*r);
                        if(!NavMesh.SamplePosition(from,out var node,1.45f,query)||Vector3.ProjectOnPlane(node.position-from,Vector3.up).magnitude>.32f)continue;
                        if(avoid.Any(p=>Vector3.Distance(p,node.position)<clearance))continue;
                        var ray=new Ray(node.position+Vector3.up*.42f,Vector3.down);
                        RaycastHit highest=default;
                        foreach(var land in ground)
                            if(land.Raycast(ray,out var hit,.95f)&&(highest.collider==null||hit.point.y>highest.point.y))highest=hit;
                        if(highest.collider==null||highest.normal.y<.86f||Mathf.Abs(highest.point.y-node.position.y)>.14f)continue;
                        if(Physics.OverlapSphere(highest.point+Vector3.up*.34f,.20f,~0,QueryTriggerInteraction.Ignore).Any(c=>!ground.Contains(c)))continue;
                        if(!NavMesh.CalculatePath(node.position,target.position,query,path)||path.status!=NavMeshPathStatus.PathComplete)continue;
                        return highest.point;
                    }
                    throw new InvalidDataException("Không tìm được mặt bằng trước "+around.ToString("F2"));
                }
            }
            catch
            {
                EditorSceneManager.OpenScene(ScenePath);
                AssetDatabase.DeleteAsset(gen);
                throw;
            }
        }

        private static IssumNightwatch.Lantern BuildLantern(Transform root,Vector3 site,Material wood,Material stone,Material glass)
        {
            var stand=Node(root,"Đèn lồng đường làng",site);
            Part(stand,"Đế đá",Vector3.up*.063f,new Vector3(.255f,.126f,.255f),stone,PrimitiveType.Cube);
            Part(stand,"Cọc đèn",Vector3.up*.39f,new Vector3(.078f,.65f,.078f),wood,PrimitiveType.Cube);
            Part(stand,"Nắp đèn",Vector3.up*.80f,new Vector3(.173f,.06f,.17f),wood,PrimitiveType.Cube);
            Part(stand,"Đáy đèn",Vector3.up*.655f,new Vector3(.157f,.036f,.153f),stone,PrimitiveType.Cube);
            foreach(float x in new[]{-.067f,.067f})
            foreach(float z in new[]{-.066f,.066f})
                Part(stand,"Nan đèn",new Vector3(x,.724f,z),new Vector3(.018f,.12f,.018f),wood,PrimitiveType.Cube);
            var glow=Node(stand,"Ánh đèn",site);
            Part(glow,"Kính sáng",Vector3.up*.720f,new Vector3(.111f,.090f,.110f),glass,PrimitiveType.Cube);
            var light=glow.gameObject.AddComponent<Light>();
            light.transform.position=site+Vector3.up*.69f;
            glow.transform.GetChild(0).localPosition=Vector3.up*.03f;
            light.type=LightType.Point;
            light.color=new Color(1f,.66f,.31f);
            light.range=3.5f;
            light.intensity=1.55f;
            glow.gameObject.SetActive(false);
            return new IssumNightwatch.Lantern{point=stand,glow=glow.gameObject,radius=3f};
        }

        private static void MakeWolf(Transform root,IssumNightwatch night,NavMeshAgent template,Material fur,Material light,Material dark,Material eye)
        {
            var wolf=Node(root,"Sói rừng Issum",night.forestEdges[0].position);
            var body=Part(wolf,"Thân",new Vector3(0,.245f,-.035f),new Vector3(.205f,.244f,.505f),fur,PrimitiveType.Capsule);
            body.localRotation=Quaternion.Euler(90,0,0);
            body.localScale=new Vector3(.207f,.248f,.135f);
            Part(wolf,"Ngực",new Vector3(0,.254f,.135f),new Vector3(.218f,.237f,.213f),light,PrimitiveType.Sphere);
            var head=Node(wolf,"Đầu",wolf.position);
            head.localPosition=new Vector3(0,.36f,.213f);
            Part(head,"Đầu sói",Vector3.zero,new Vector3(.177f,.154f,.174f),fur,PrimitiveType.Sphere);
            Part(head,"Mõm",new Vector3(0,-.025f,.092f),new Vector3(.127f,.094f,.147f),light,PrimitiveType.Sphere);
            Part(head,"Mũi",new Vector3(0,-.009f,.162f),new Vector3(.071f,.050f,.037f),dark,PrimitiveType.Sphere);
            foreach(float side in new[]{-1f,1f})
                Part(head,"Tai nhọn",new Vector3(.064f*side,.094f,-.031f),new Vector3(.062f,.109f,.058f),fur,PrimitiveType.Sphere)
                    .localRotation=Quaternion.Euler(-7,0,-23f*side);
            var pair=Node(head,"Mắt",head.position);
            pair.localPosition=new Vector3(0,.012f,.077f);
            Eyes(pair,eye,.043f);
            Part(wolf,"Đuôi",new Vector3(0,.247f,-.332f),new Vector3(.082f,.165f,.081f),fur,PrimitiveType.Capsule)
                .localRotation=Quaternion.Euler(62f,0,0);
            var feet=new List<Transform>();
            foreach(float side in new[]{-1f,1f})
            foreach(float row in new[]{-.167f,.122f})
            {
                var leg=Node(wolf,"Khớp chân",wolf.position);
                leg.localPosition=new Vector3(.077f*side,.183f,row);
                Part(leg,"Chân",new Vector3(0,-.063f,0),new Vector3(.076f,.067f,.075f),fur,PrimitiveType.Capsule);
                Part(leg,"Bàn chân",new Vector3(0,-.137f,.012f),new Vector3(.080f,.074f,.095f),dark,PrimitiveType.Sphere);
                feet.Add(leg);
            }
            wolf.gameObject.SetActive(false);
            var nav=wolf.gameObject.AddComponent<NavMeshAgent>();
            nav.agentTypeID=template.agentTypeID;
            nav.areaMask=template.areaMask;
            nav.radius=.14f;
            nav.height=.38f;
            nav.speed=1.16f;
            nav.acceleration=5.8f;
            nav.angularSpeed=420f;
            nav.stoppingDistance=.28f;
            nav.obstacleAvoidanceType=ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            nav.updatePosition=false;
            night.wolf=nav;
            night.paws=feet.ToArray();
        }

        private static void Eyes(Transform root,Material mat,float spread)
        {
            foreach(float side in new[]{-1f,1f})
                Part(root,"Mắt hổ phách",new Vector3(spread*side,0,.01f),new Vector3(.026f,.019f,.015f),mat,PrimitiveType.Sphere);
        }

        private static void Fireflies(Transform root,Vector3 at,Material mat)
        {
            var item=Node(root,"Đốm đom đóm",at);
            var particles=item.gameObject.AddComponent<ParticleSystem>();
            var main=particles.main;
            main.startSize=new ParticleSystem.MinMaxCurve(.010f,.021f);
            main.startColor=new Color(.83f,1f,.56f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(.024f,.10f);
            main.startLifetime=new ParticleSystem.MinMaxCurve(1.65f,3.2f);
            main.maxParticles=30;
            var emission=particles.emission; emission.rateOverTime=4.5f;
            var shape=particles.shape; shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=1.2f;
            var noise=particles.noise;noise.enabled=true;noise.strength=.12f;noise.frequency=.38f;
            var fade=particles.colorOverLifetime;
            fade.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0f),new GradientColorKey(Color.white,1f)},
                new[]{new GradientAlphaKey(0f,0f),new GradientAlphaKey(.93f,.22f),
                    new GradientAlphaKey(.76f,.67f),new GradientAlphaKey(0f,1f)});
            fade.color=gradient;
            item.GetComponent<ParticleSystemRenderer>().sharedMaterial=mat;
        }

        private static Texture2D SoftDot(string folder)
        {
            const int side=32;
            var image=new Texture2D(side,side,TextureFormat.RGBA32,false);
            for(int y=0;y<side;y++)
            for(int x=0;x<side;x++)
            {
                var point=new Vector2((x+.5f)/(side*.5f)-1,(y+.5f)/(side*.5f)-1);
                float alpha=Mathf.Pow(Mathf.Clamp01(1f-point.magnitude),2.15f);
                image.SetPixel(x,y,new Color(1,1,1,alpha));
            }
            image.Apply();
            string path=folder+"/FireflyDot.png";
            File.WriteAllBytes(path,image.EncodeToPNG());
            Object.DestroyImmediate(image);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.mipmapEnabled=false;
            importer.wrapMode=TextureWrapMode.Clamp;
            importer.alphaIsTransparency=true;
            importer.SaveAndReimport();
            return Get<Texture2D>(path);
        }

        private static double Bell(double t,float pitch)
        {
            if(t<0)return 0;
            double w=t*2*Math.PI*pitch;
            return (.62*Math.Sin(w)*Math.Exp(-2.5*t)+.26*Math.Sin(w*2.04)*Math.Exp(-4.6*t)+
                .12*Math.Sin(w*3.04)*Math.Exp(-6.9*t))*Math.Min(1,t/.012)*.70;
        }
        private static AudioClip Sound(string folder,string name,float duration,Func<double,double,double> sample)
        {
            const int rate=24000;
            int frames=Mathf.RoundToInt(rate*duration);
            var path=folder+"/"+name+".wav";
            var random=new System.Random(593);
            using(var stream=File.Create(path))
            using(var writer=new BinaryWriter(stream))
            {
                writer.Write(new[]{(byte)'R',(byte)'I',(byte)'F',(byte)'F'});writer.Write(36+frames*2);
                writer.Write(new[]{(byte)'W',(byte)'A',(byte)'V',(byte)'E',(byte)'f',(byte)'m',(byte)'t',(byte)' '});
                writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);
                writer.Write((short)2);writer.Write((short)16);
                writer.Write(new[]{(byte)'d',(byte)'a',(byte)'t',(byte)'a'});writer.Write(frames*2);
                for(int i=0;i<frames;i++)
                {
                    double t=i/(double)rate;
                    double fade=Math.Min(1,(frames-i)/480.0);
                    writer.Write((short)(Math.Clamp(sample(t,random.NextDouble()*2-1)*fade,-1,1)*short.MaxValue));
                }
            }
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            return Get<AudioClip>(path);
        }

        private static Material MakeMat(string folder,string name,Color color,float glow)
        {
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};
            m.SetColor("_BaseColor",color);
            if(glow>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*glow);}
            AssetDatabase.CreateAsset(m,folder+"/"+name+".mat");
            return m;
        }
        private static Transform Part(Transform parent,string name,Vector3 local,Vector3 size,Material mat,PrimitiveType type)
        {
            var item=GameObject.CreatePrimitive(type);
            item.name=name;
            var t=item.transform;t.SetParent(parent,false);t.localPosition=local;t.localScale=size;
            item.GetComponent<MeshRenderer>().sharedMaterial=mat;
            Object.DestroyImmediate(item.GetComponent<Collider>());
            return t;
        }
        private static Transform Node(Transform parent,string label,Vector3 position)
        {
            var t=new GameObject(label).transform;t.SetParent(parent,false);t.position=position;return t;
        }
        private static T Get<T>(string path) where T:Object =>
            AssetDatabase.LoadAssetAtPath<T>(path)??throw new FileNotFoundException("Thiếu asset",path);
    }
}
