using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IslandLife;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static FloatingIslandDefense.EditorTools.CoastalLand;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal sealed class CoastalScenery
    {
        internal sealed class SceneDecor
        {
            public Transform[] landings;
            public CoastalResource[] resources;
            public Collider[] navigationObstacles;
            public BoxCollider[] piers;
            public Vector3 farm;
        }

        private readonly string folder;
        private readonly Material wood, rail, cloth, bark, leaf, pale, soil, crop, stone, iron;
        private readonly List<Collider> blockers = new List<Collider>();
        private readonly List<BoxCollider> piers = new List<BoxCollider>();
        private readonly List<Transform> crowns = new List<Transform>();
        private readonly System.Random random = new System.Random(3528);

        internal CoastalScenery(string folder)
        {
            this.folder=folder;
            wood=Mat("Salt oak",new Color(.48f,.31f,.17f));
            rail=Mat("Dark oak",new Color(.28f,.17f,.099f));
            cloth=Mat("Rust linen",new Color(.68f,.33f,.24f));
            bark=Mat("Forest bark",new Color(.31f,.24f,.16f));
            leaf=Mat("Forest crown",new Color(.28f,.44f,.22f));
            pale=Mat("Gull ivory",new Color(.90f,.91f,.81f));
            soil=Mat("Field loam",new Color(.40f,.28f,.18f));
            crop=Mat("Harvest",new Color(.63f,.61f,.28f));
            stone=Mat("Limestone",new Color(.48f,.51f,.47f));
            iron=Mat("Iron ore",new Color(.60f,.34f,.19f));
        }

        private Material Mat(string name,Color tint)=>Surface(folder+"/"+name+".mat",tint);

        internal SceneDecor Build(Transform world,Island[] islands,Transform originalWater,Camera view,Light sun,
            Residents.IssumResidentSimulation clock, MeshFilter windmill)
        {
            var environment=Node(world,"Coastal atmosphere");
            var sea=GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name="Animated ocean";
            sea.transform.SetParent(environment,false);
            sea.transform.localPosition=Vector3.up*SeaLevel;
            sea.transform.localScale=new Vector3(44,1,44);
            Object.DestroyImmediate(sea.GetComponent<Collider>());
            var material=new Material(Shader.Find("IslandSurvival/StylizedTropicalWater"));
            material.SetColor("_ShallowColor",new Color(.24f,.68f,.62f,.70f));
            material.SetColor("_DeepColor",new Color(.058f,.31f,.43f,1));
            material.SetFloat("_WaveHeight",0f);
            material.SetFloat("_WaveNormalScale",.48f);
            material.SetFloat("_FoamDistance",.41f);
            material.SetFloat("_DepthDistance",3.2f);
            material.SetTexture("_FoamTex",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Environment/WaterFoamCellular.png"));
            material.SetTexture("_WaveNormalMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Environment/WaterNormalWaves.png"));
            AssetDatabase.CreateAsset(material,folder+"/CoastalWater.mat");
            sea.GetComponent<MeshRenderer>().sharedMaterial=material;
            var sky=new Material(Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_AtmosphereThickness",1.1f);
            sky.SetFloat("_SunSize",.035f);
            sky.SetColor("_SkyTint",new Color(.61f,.76f,.87f));
            sky.SetColor("_GroundColor",new Color(.56f,.66f,.66f));
            AssetDatabase.CreateAsset(sky,folder+"/CoastalSky.mat");
            view.clearFlags=CameraClearFlags.Skybox;
            view.farClipPlane=Mathf.Max(260,view.farClipPlane);
            view.GetUniversalAdditionalCameraData().requiresDepthOption=CameraOverrideOption.On;
            RenderSettings.skybox=sky;
            RenderSettings.sun=sun;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.69f,.83f,.87f);
            RenderSettings.ambientEquatorColor=new Color(.53f,.63f,.60f);
            RenderSettings.ambientGroundColor=new Color(.39f,.39f,.35f);
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=new Color(.61f,.75f,.80f);
            RenderSettings.fogDensity=.008f;

            var atmosphere=environment.gameObject.AddComponent<CoastalAtmosphere>();
            atmosphere.sun=sun;
            atmosphere.playerView=view;
            atmosphere.townClock=clock;
            atmosphere.sea=material;
            atmosphere.sky=sky;
            atmosphere.rain=Rain(environment);
            atmosphere.millRotor=MillRotor(windmill);
            var clip=Resources.Load<AudioClip>("Audio/sfx_jungle_wind_birds_loop");
            if(clip!=null)
            {
                var audio=environment.gameObject.AddComponent<AudioSource>();
                audio.clip=clip; audio.loop=true; audio.playOnAwake=true; audio.spatialBlend=0f; audio.volume=.18f;
                atmosphere.ambient=audio;
            }
            atmosphere.birds=Enumerable.Range(0,6).Select(i=>Bird(environment,new Vector3(-40+i*15,14+i%3,4+i*4))).ToArray();
            var docks=new Transform[islands.Length];
            var resources=new CoastalResource[islands.Length-1];
            for(int i=0;i<islands.Length;i++)
            {
                docks[i]=Harbor(islands[i],i);
                Scatter(islands[i],i);
                if(i!=0) resources[i-1]=Site(islands[i],i);
            }
            var farm=Farm(islands[0]);
            atmosphere.woodlandCrowns=crowns.ToArray();
            return new SceneDecor{landings=docks,resources=resources,navigationObstacles=blockers.ToArray(), piers=piers.ToArray(),farm=farm};
        }

        private Transform Harbor(Island island,int index)
        {
            Vector3 direction=index==0?Vector3.left:Vector3.right;
            var dock=Node(island.root,"Bến • "+Names[index],island.landing);
            dock.localRotation=Quaternion.LookRotation(direction);
            var start=Node(dock,"Điểm cập bến",new Vector3(0,.036f,-.52f));
            start.localRotation=Quaternion.Euler(0,180,0);
            start.position=Ground(island,start.position)+Vector3.up*.05f;
            Vector3 pierHead=Ground(island,dock.position+direction*3.0f);
            Vector3 end=pierHead+direction*(index==0?13f:8f);
            var foot=Ground(island,pierHead-direction*.42f);
            float pierY=foot.y+.027f;
            var body=Node(island.root,"Cầu tàu",new Vector3(foot.x,pierY,foot.z));
            body.rotation=dock.rotation;
            float length=Vector3.Distance(new Vector3(end.x,foot.y,end.z),foot);
            BoxCollider support=Shape(body,"Sàn bến gỗ",PrimitiveType.Cube,new Vector3(0,-.075f,length*.5f),
                new Vector3(1.48f,.15f,length),wood,true).GetComponent<BoxCollider>();
            piers.Add(support);
            for(int i=0;i<Mathf.FloorToInt(length/.27f);i++)
            {
                float z=.15f+i*.27f;
                Shape(body,"Ván cầu tàu",PrimitiveType.Cube,new Vector3(0,.011f,z),new Vector3(1.51f,.025f,.254f),i%3==1?rail:wood);
                if(i%7!=0) continue;
                foreach(int s in new[]{-1,1})
                    Shape(body,"Cọc neo",PrimitiveType.Cylinder,new Vector3(.70f*s,-.25f,z),new Vector3(.125f,1.06f,.125f),rail);
            }
            var post=Shape(dock,"Trụ chỉ bến",PrimitiveType.Cube,new Vector3(.70f,.4f,-.67f),new Vector3(.10f,.8f,.10f),wood);
            Shape(post,"Cờ bến",PrimitiveType.Cube,new Vector3(2.2f,.37f,0),new Vector3(4.4f,.39f,.19f),cloth);
            return start;
        }

        private Vector3 Farm(Island island)
        {
            float cx=island.site.x, cz=island.site.z;
            for(int row=0;row<5;row++)
                for(int col=0;col<9;col++)
                {
                    var p=Ground(island,new Vector3(cx-2.4f+col*.53f,0,cz-1.7f+row*.51f));
                    Shape(island.root,"Luống đất",PrimitiveType.Cube,p+Vector3.up*.03f,new Vector3(.50f,.075f,.38f),soil);
                    var plant=Shape(island.root,"Mầm lúa",PrimitiveType.Sphere,p+Vector3.up*.144f,new Vector3(.13f,.23f,.135f),crop);
                    if(col%3==0&&row%2==0) crowns.Add(plant);
                }
            return Ground(island,new Vector3(cx-2.8f,0,cz-2.4f)) + Vector3.up*.05f;
        }

        private void Scatter(Island island,int kind)
        {
            int count=new[]{160,200,65,63,112}[kind];
            for(int i=0;i<count;i++)
            {
                float x=(float)(random.NextDouble()-.5)*island.bounds.size.x*.85f;
                float z=(float)(random.NextDouble()-.5)*island.bounds.size.z*.85f;
                var p=Ground(island,island.center+new Vector3(x,0,z));
                Vector3 landing=new Vector3(island.landing.x,p.y,island.landing.z), site=new Vector3(island.site.x,p.y,island.site.z);
                if(p.y<SeaLevel+1.1f || (landing-p).sqrMagnitude<21 || (site-p).sqrMagnitude<16) continue;
                if(kind==0 && ((Mathf.Abs(x)<30&&Mathf.Abs(z)<24)||Mathf.Abs(z)<7 || Mathf.Abs(p.z-island.landing.z)<3.8f)) continue;
                if(kind==2 || i%7==0)
                {
                    var rock=Shape(island.root,"Đá ven biển",PrimitiveType.Sphere,p+Vector3.up*.12f,
                        new Vector3(.35f+i%4*.16f,.34f+i%3*.15f,.54f),stone,true);
                    blockers.Add(rock.GetComponent<Collider>());
                    continue;
                }
                float height=.82f + (float)random.NextDouble()*1.4f;
                var trunk=Shape(island.root,"Thân cây",PrimitiveType.Cylinder,p+Vector3.up*(height*.5f),new Vector3(.18f,height*.5f,.18f),bark,true);
                blockers.Add(trunk.GetComponent<Collider>());
                var crown=Node(island.root,"Tán cây",p+Vector3.up*height);
                Shape(crown,"Tán chính",PrimitiveType.Sphere,new Vector3(0,.28f,0),new Vector3(height*.67f,height*.75f,height*.59f),leaf);
                Shape(crown,"Tán phụ",PrimitiveType.Sphere,new Vector3(height*.26f,0,0),new Vector3(height*.45f,height*.48f,height*.51f),leaf);
                if(crowns.Count<75) crowns.Add(crown);
            }
        }

        private CoastalResource Site(Island island,int kind)
        {
            var node=Node(island.root,Uses[kind],island.site);
            var resource=node.gameObject.AddComponent<CoastalResource>();
            resource.resourceName=Uses[kind];
            resource.sampleYield=kind==4?1:3;
            resource.visual=Node(node,"Mẫu có thể thu");
            var mat= kind==2?iron:kind==4?stone:crop;
            for(int i=0;i<(kind==4?1:4);i++)
            {
                Vector3 position=new Vector3((i-1)*.2f,.17f,.01f+i*.096f);
                var size=kind==4?new Vector3(.72f,.33f,.53f):new Vector3(.21f,.29f+i*.052f,.20f);
                Shape(resource.visual,Uses[kind],kind==2||kind==4?PrimitiveType.Cube:PrimitiveType.Capsule,position,size,mat);
            }
            if(kind==4)
                for(int i=-1;i<=1;i++)
                {
                    var column=Shape(island.root,"Cột đá đổ nát",PrimitiveType.Cube,island.site+new Vector3(i*.83f,.39f,1.4f),new Vector3(.35f,.79f,.32f),stone,true);
                    blockers.Add(column.GetComponent<Collider>());
                }
            if(kind==2)
            {
                var arch=Node(island.root,"Miệng vỉa quặng",Ground(island,island.site+new Vector3(1.2f,0,2.2f)));
                foreach(int side in new[]{-1,1})
                    Shape(arch,"Trụ đá tự nhiên",PrimitiveType.Sphere,new Vector3(side*.66f,.57f,0),new Vector3(.77f,1.53f,.68f),stone,true);
                Shape(arch,"Mái đá",PrimitiveType.Sphere,new Vector3(0,1.19f,0),new Vector3(1.53f,.39f,.71f),stone,true);
                blockers.AddRange(arch.GetComponentsInChildren<Collider>());
            }
            return resource;
        }

        private Transform Bird(Transform parent,Vector3 position)
        {
            var bird=Node(parent,"Chim biển",position);
            Shape(bird,"Thân",PrimitiveType.Sphere,Vector3.zero,new Vector3(.105f,.072f,.22f),pale);
            foreach(int i in new[]{-1,1})
                Shape(bird,"Cánh",PrimitiveType.Cube,new Vector3(i*.13f,.006f,0),new Vector3(.26f,.028f,.085f),pale)
                   .localRotation=Quaternion.Euler(0,-i*18,i*11);
            return bird;
        }

        private ParticleSystem Rain(Transform parent)
        {
            var rain=Node(parent,"Mưa ven biển").gameObject.AddComponent<ParticleSystem>();
            var main=rain.main;
            main.startLifetime=.65f; main.startSpeed=9f; main.startSize=.029f;main.maxParticles=180;
            main.startColor=new Color(.68f,.80f,.91f,.43f);
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            var shape=rain.shape;shape.shapeType=ParticleSystemShapeType.Box;
            shape.scale=new Vector3(10f,8f,.15f);
            rain.transform.rotation=Quaternion.Euler(78,0,0);
            var emission=rain.emission; emission.rateOverTime=0f;
            var renderer=rain.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode=ParticleSystemRenderMode.Stretch;
            renderer.lengthScale=3.3f;
            var mat=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            mat.SetColor("_BaseColor",new Color(.70f,.86f,1,.48f));
            AssetDatabase.CreateAsset(mat,folder+"/CoastalRain.mat");
            renderer.sharedMaterial=mat;
            return rain;
        }

        [Serializable] private sealed class MillParts { public int[] rotor; }

        private Transform MillRotor(MeshFilter mill)
        {
            var original=mill.sharedMesh;
            var indices=original.GetTriangles(0);
            string maskPath=SketchfabIslandFiles.FullPath(SketchfabIslandFiles.ToolFolder+"/CoastalMillRotor.json");
            var mask=JsonUtility.FromJson<MillParts>(File.ReadAllText(maskPath));
            var points=original.vertices;
            if(points.Length!=2279 || mask.rotor.Length==0 || mask.rotor.Max()>=indices.Length/3)
                throw new InvalidOperationException("The windmill triangle layout has changed.");
            var selected=new HashSet<int>(mask.rotor);
            var fixedTris=new List<int>();var moving=new List<int>();
            Bounds bounds=new Bounds(points[indices[mask.rotor[0]*3]], Vector3.zero);
            for(int i=0;i<indices.Length;i+=3)
            {
                bool spins=selected.Contains(i/3);
                var list=spins?moving:fixedTris;
                list.AddRange(new[]{indices[i],indices[i+1],indices[i+2]});
                if(spins) for(int j=0;j<3;j++) bounds.Encapsulate(points[indices[i+j]]);
            }
            var still=Object.Instantiate(original);
            still.name="Issum Mill • Stationary";
            still.SetTriangles(fixedTris,0);
            AssetDatabase.CreateAsset(still,folder+"/MillFixed.asset");
            mill.sharedMesh=still;
            var originalRenderer=mill.GetComponent<MeshRenderer>();
            var coll=mill.gameObject.AddComponent<MeshCollider>();coll.sharedMesh=still;
            blockers.Add(coll);
            var node=Node(mill.transform,"Cối xay gió • Trục quay",bounds.center);
            // The imported gLTF mirrors X; the rotor's plane is defined in the source mesh.
            node.localRotation=Quaternion.LookRotation(new Vector3(-.49f,-.87f,0),Vector3.forward);
            var rotor=Object.Instantiate(original);
            rotor.name="Issum Mill • Rotor";
            Quaternion inverse=Quaternion.Inverse(node.localRotation);
            rotor.vertices=points.Select(v=>inverse*(v-bounds.center)).ToArray();
            rotor.normals=original.normals.Select(v=>inverse*v).ToArray();
            rotor.tangents=original.tangents.Select(t=>{ var v=inverse*new Vector3(t.x,t.y,t.z);return new Vector4(v.x,v.y,v.z,t.w); }).ToArray();
            rotor.SetTriangles(moving,0);
            AssetDatabase.CreateAsset(rotor,folder+"/MillRotor.asset");
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=rotor;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterials=originalRenderer.sharedMaterials;
            return node;
        }

        internal void UpdateMinimap(IssumMinimap map, Island[] islands, CoastalFieldNotes notes)
        {
            // Keep the detailed island render and markers. Composite its unchanged alignment into the wider chart.
            var old=map.island;
            var oldCenter=map.mapCenter;
            float oldWidth=map.mapWidth;
            const int size=768;
            const float width=245f;
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,false);
            var colors=new Color32[size*size];
            for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                {
                    var normalized=new Vector2((x+.5f)/size-.5f,(y+.5f)/size-.5f);
                    float radius=normalized.magnitude;
                    if(radius>.5f) continue;
                    var color=new Color(.12f,.31f,.40f);
                    Vector2 p=normalized*width;
                    for(int i=0;i<islands.Length;i++)
                    {
                        var delta=p-new Vector2(islands[i].center.x,islands[i].center.z);
                        var extents=islands[i].bounds.extents;
                        float distance=new Vector2(delta.x/(extents.x*.845f),delta.y/(extents.z*.845f)).magnitude;
                        if(distance<=1) color=distance>.9f?new Color(.70f,.62f,.43f):new Color(.36f,.51f,.33f);
                    }
                    Vector2 original=(p-oldCenter)/oldWidth+Vector2.one*.5f;
                    if((original-Vector2.one*.5f).sqrMagnitude<.21f)
                    {
                        var pixel=old.GetPixelBilinear(original.x,original.y);
                        if(pixel.a>.8f && pixel.g>pixel.b*.78f && (pixel.r>.17f || pixel.g>.30f)) color=pixel;
                    }
                    if(radius>.483f) color=new Color(.69f,.75f,.70f);
                    colors[y*size+x]=color;
                }
            texture.SetPixels32(colors);
            texture.Apply();
            AssetDatabase.CreateAsset(texture,folder+"/CoastalMinimap.asset");
            map.island=texture;
            map.mapCenter=Vector2.zero;
            map.mapWidth=width;
            map.points=map.points.Concat(notes.landingPoints.Select(p=>new IssumMinimap.Point{kind="Gate",world=p.position})).ToArray();
        }
    }
}
