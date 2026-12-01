using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FloatingIslandDefense;
using IslandLife;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    public static class IslandLifeMarketNorthTools
    {
        private const string ScenePath = "Assets/Scenes/IslandLifeFinal.unity";
        private const string RootName = "Issum Market North";
        private const string AssetsRoot = "Assets/IslandLifeFinal/MarketNorth";
        private const string Coast = "Assets/Experiments/FloatingIslandDefense/IslandLifeCoast_20261114_162325_710/";
        private const string Discovery = "Assets/Experiments/FloatingIslandDefense/CoastalDiscovery_20261115_164933_361/";
        private static readonly string[] Models = {"House_4_AO.001_0","House_1_AO.003_0","House_4_AO.004_0","House_2_AO.001_0"};
        private static readonly Vector2[] Centers = {new Vector2(-23.5f,18.5f),new Vector2(-19.5f,18.5f),new Vector2(-15,18.5f),new Vector2(-11.5f,18.5f)};
        private static MeshCollider ground;
        private static Material stone, wood, loam;
        private static string generation;
        private static IssumInteriorDesign interiors;

        [MenuItem("Tools/Island Life/Market North/0 - Open and view cluster")]
        public static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Dừng Play và lưu thay đổi của bạn trước khi mở lại scene.");
            EditorSceneManager.OpenScene(ScenePath);
            Selection.activeGameObject=GameObject.Find(RootName);
            if(SceneView.lastActiveSceneView!=null)
                SceneView.lastActiveSceneView.LookAt(new Vector3(-17,6,18),Quaternion.Euler(55f,-45f,0f),15f);
        }

        [MenuItem("Tools/Island Life/Market North/1 - Build approved cluster")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Dừng Play trước khi dựng cụm.");
            if (SceneManager.sceneCount != 1 || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Lưu scene hiện tại trước khi dựng cụm.");
            if (SceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
            var scene = SceneManager.GetActiveScene();
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            string backup = Path.GetFullPath("Backups/GardenHamlet-" + stamp);
            Directory.CreateDirectory(backup);
            File.Copy(ScenePath, Path.Combine(backup,"IslandLifeFinal.unity"));
            File.Copy(ScenePath+".meta",Path.Combine(backup,"IslandLifeFinal.unity.meta"));
            var previous = Object.FindAnyObjectByType<MarketNorthLayout>();
            var view = Object.FindAnyObjectByType<IslandSurvival.Player.IssumFirstPersonView>();
            var interaction = view.player.GetComponent<IssumDoorInteraction>();
            ground = Object.FindObjectsByType<MeshCollider>().Single(c=>c.name=="Issum • Đảo chính");
            var groundFilter = ground.GetComponent<MeshFilter>();
            var groundRenderer = ground.GetComponent<MeshRenderer>();
            var originalMesh = previous != null ? previous.originalGroundMesh : groundFilter.sharedMesh;
            var originalMaterials = groundRenderer.sharedMaterials.Take(originalMesh.subMeshCount).ToArray();
            wood = AssetDatabase.LoadAssetAtPath<Material>(Discovery+"Timber.mat");
            stone = AssetDatabase.LoadAssetAtPath<Material>(Discovery+"Limestone.mat");
            loam = AssetDatabase.LoadAssetAtPath<Material>(Coast+"Field loam.mat");
            if (wood==null || stone==null || loam==null) throw new InvalidDataException("Thiếu vật liệu đã khảo sát.");
            EnsureFolder(AssetsRoot+"/Generated");
            generation = AssetsRoot+"/Generated/Pass-"+stamp;
            EnsureFolder(generation);
            interiors=new IssumInteriorDesign(generation);
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Dựng cụm nhà ven vườn");
            var root = new GameObject(RootName+".pending");
            Undo.RegisterCreatedObjectUndo(root,"Tạo cụm nhà");
            var layout = root.AddComponent<MarketNorthLayout>();
            if (previous != null)
            {
                layout.seed=previous.seed;
                layout.minimum=previous.minimum;
                layout.maximum=previous.maximum;
                layout.connectingWidth=previous.connectingWidth;
                layout.villageWidth=previous.villageWidth;
                layout.approach=(Vector2[])previous.approach.Clone(); layout.bushCount=previous.bushCount; layout.grassCount=previous.grassCount; layout.minimumPlantSpacing=previous.minimumPlantSpacing; layout.maximumPlantSlope=previous.maximumPlantSlope;
            }
            layout.originalGroundMesh=originalMesh;
            layout.generatedAssetFolder=generation;
            try
            {
                // Chỉ vẽ lại mặt nhìn thấy; collider mặt đất dùng nguyên tài sản nguồn.
                var painted=PaintRoad(originalMesh,layout);
                AssetDatabase.CreateAsset(painted,generation+"/GardenRoadGround.asset");
                var houses = new List<Transform>();
                var doors = new List<IssumDoor>();
                var exits = new List<Transform>();
                var starts = new List<Transform>();
                for(int i=0;i<Models.Length;i++) { string parentGeneration=generation; generation=parentGeneration+"/House-"+i; EnsureFolder(generation); House(layout,i,view.player.GetComponent<CharacterController>(),houses,doors,exits,starts); generation=parentGeneration; }
                layout.houses=houses.ToArray();
                layout.doors=doors.ToArray();
                layout.outside=exits.ToArray();
                layout.porchStarts=starts.ToArray();
                Gardens(layout);
                Vegetation(layout);
                Undo.RecordObject(groundFilter,"Đổi mặt đường");
                Undo.RecordObject(groundRenderer,"Gán vật liệu đường");
                groundFilter.sharedMesh=painted;
                groundRenderer.sharedMaterials=originalMaterials.Concat(new[]{loam}).ToArray();
                Undo.RecordObject(interaction,"Thêm cửa cụm mới");
                interaction.doors=interaction.doors.Where(d=>d!=null &&
                    (previous==null || !d.transform.IsChildOf(previous.transform))).Concat(layout.doors).ToArray();
                if(previous!=null) Undo.DestroyObjectImmediate(previous.gameObject);
                root.name=RootName;
                Physics.SyncTransforms();
                Validate(layout);
                EditorSceneManager.MarkSceneDirty(scene);
                AssetDatabase.SaveAssets();
                if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Không lưu được scene.");
                Undo.CollapseUndoOperations(undo);
                Directory.CreateDirectory("SketchfabReports/MarketNorth");
                string summary=$"Scene: {ScenePath}\nBackup: {backup}\nSeed: {layout.seed}\n"+
                    $"Houses: {layout.houses.Length}; gardens: {layout.gardens.Length}; trees: {layout.trees.Length}; bushes: {layout.bushes.Length}; grass clumps: {layout.grasses.Length}\n"+
                    $"Generated assets: {generation}\nSignature: {Signature(layout)}\n";
                File.WriteAllText("SketchfabReports/MarketNorth/InstallLast.txt",summary);
                Debug.Log(summary);
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        [MenuItem("Tools/Island Life/Market North/2 - Preview measured footprints")]
        public static void Preview() { SceneView.duringSceneGui-=DrawPlan; SceneView.duringSceneGui+=DrawPlan; if(SceneView.lastActiveSceneView!=null)SceneView.lastActiveSceneView.LookAt(new Vector3(-17,6,18),Quaternion.Euler(60,0,0),16); SceneView.RepaintAll(); }
        private static void DrawPlan(SceneView view) { Handles.color=Color.yellow; foreach(var p in Centers)Handles.DrawWireCube(new Vector3(p.x,6.05f,p.y),new Vector3(2.7f,.02f,3.2f)); Handles.color=Color.cyan;Handles.DrawWireCube(new Vector3(-18,6.06f,16),new Vector3(13,.02f,1.8f));Handles.DrawWireCube(new Vector3(-17.25f,6.06f,16),new Vector3(1.8f,.02f,8)); }
        // Lớp đường phố cũ không được ghi đè phần nối mới khi người dùng bấm dựng lại.
        [MenuItem("Tools/Island Life/Market Quarter/1 - Build approved cluster",true)]
        private static bool ProtectEarlierRoad() => SceneManager.GetActiveScene().path==ScenePath && Object.FindAnyObjectByType<MarketNorthLayout>()==null;
        private static void House(MarketNorthLayout layout,int index,CharacterController player,
            List<Transform> houses,List<IssumDoor> doors,List<Transform> exits,List<Transform> starts)
        {
            string name=Models[index];
            var original=Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include)
                .First(f=>f.sharedMesh!=null && f.sharedMesh.name==name &&
                    !f.transform.IsChildOf(layout.transform) && f.GetComponentInParent<GardenHamletLayout>()==null && f.GetComponentInParent<MarketQuarterLayout>()==null && f.transform.GetComponentInParent<MarketNorthLayout>()==null);
            var sourceDoor=Object.FindObjectsByType<IssumDoor>(FindObjectsInactive.Include)
                .First(d=>d.name==name && d.GetComponentInParent<GardenHamletLayout>()==null && d.GetComponentInParent<MarketQuarterLayout>()==null && d.GetComponentInParent<MarketNorthLayout>()==null);
            var flatten=Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.LookRotation(sourceDoor.outward)));
            var vertices=original.sharedMesh.vertices;
            var world=flatten*original.transform.localToWorldMatrix;
            Bounds bounds=new Bounds(world.MultiplyPoint3x4(vertices[0]),Vector3.zero);
            foreach(var v in vertices) bounds.Encapsulate(world.MultiplyPoint3x4(v));
            // Giữ trục vertex gốc để dữ liệu tách cửa đã kiểm chứng vẫn đúng.
            var alignment=Quaternion.Euler(0,index<4?180:0,0)*Quaternion.Inverse(Quaternion.LookRotation(sourceDoor.outward));
            var sourcePivot=Quaternion.LookRotation(sourceDoor.outward)*new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            var normalized=TransformMesh(original.sharedMesh,Matrix4x4.identity,name);
            AssetDatabase.CreateAsset(normalized,generation+"/"+name+"-Normalized.asset");
            normalized.name=name;
            EditorUtility.SetDirty(normalized);
            Vector2 center=Centers[index];
            float low=float.PositiveInfinity,high=float.NegativeInfinity;
            for(int x=-1;x<=1;x++) for(int z=-1;z<=1;z++)
            {
                float y=Ground(center+new Vector2(x*(bounds.size.x*.5f+.04f),z*(bounds.size.z*.5f+.04f))).y;
                low=Mathf.Min(low,y); high=Mathf.Max(high,y);
            }
            float top=high+.025f;
            var home=Node(layout.transform,"Nhà phố "+(char)('A'+index),new Vector3(center.x,top,center.y));
            var visual=Node(home,"Mô hình nhà");
            visual.SetPositionAndRotation(home.position+alignment*(original.transform.position-sourcePivot),
                alignment*original.transform.rotation);
            visual.localScale=original.transform.lossyScale;
            visual.gameObject.AddComponent<MeshFilter>().sharedMesh=normalized;
            visual.gameObject.AddComponent<MeshRenderer>().sharedMaterials=original.GetComponent<MeshRenderer>().sharedMaterials;
            var body=visual.gameObject.AddComponent<BoxCollider>();
            body.center=normalized.bounds.center;
            body.size=normalized.bounds.size;
            Box(home,"Đế đá",new Vector3(0,(low-.08f-top)*.5f,0),
                new Vector3(bounds.size.x+.08f,top-low+.08f,bounds.size.z+.08f),stone);
            // Bộ tách cửa hiện có dùng tọa độ thế giới, nên gốc tạm ở (0,0,0).
            var doorRoot=new GameObject("Cửa và vỏ nhà").transform;
            doorRoot.SetParent(home,true);
            var audit=new List<IssumDoorBuilder.Audit>();
            var built=IssumDoorBuilder.Build(visual.gameObject,doorRoot,generation,player,audit,true,
                new HashSet<string>{name},true);
            if(built.Length!=1) throw new InvalidDataException("Không tách được cửa "+name+": "+string.Join(",",audit.Select(a=>a.status)));
            var door=built[0];
            foreach(var blocker in door.originalBlockers) blocker.enabled=false;
            foreach(var collider in doorRoot.GetComponentsInChildren<MeshCollider>()) collider.enabled=true;
            var outside=Node(home,"Điểm đứng trước cửa");
            outside.position=door.threshold+door.outward*.28f;
            outside.rotation=Quaternion.LookRotation(-door.outward);
            outside.position=new Vector3(outside.position.x,door.threshold.y+.012f,outside.position.z);
            var start=Porch(home,door,top);
            var design=interiors;
            var room=design.House(home,door,21+index,false,true).room;
            room.position=new Vector3(510+index*12,18,165);
            var portal=door.gameObject.AddComponent<IssumRoomEntrance>();
            portal.door=door;
            portal.player=player;
            portal.room=room;
            portal.islandReturn=outside;
            portal.roomStyle="Nhà phố "+(char)('A'+index);
            portal.approachDistance=.24f;
            design.Connect(portal,room,.55f,.78f);
            houses.Add(home); doors.Add(door); exits.Add(outside); starts.Add(start);
            PrefabUtility.SaveAsPrefabAssetAndConnect(home.gameObject,generation+"/GardenHouse"+(char)('A'+index)+".prefab",
                InteractionMode.AutomatedAction);
        }

        private static Transform Porch(Transform home,IssumDoor door,float top)
        {
            Vector3 outer=door.threshold+door.outward*.38f;
            float endZ=door.outward.z<0?16.9f:15.1f;
            Vector3 foot=Ground(new Vector2(outer.x,endZ));
            var marker=Node(home,"Đầu lối lên cửa");
            marker.position=foot+Vector3.up*.012f;
            float y=door.threshold.y;
            BoxWorld(home,"Sàn hiên",new Vector3(door.threshold.x,y-.055f,(door.threshold.z+outer.z)*.5f),
                new Vector3(.65f,.11f,Mathf.Abs(outer.z-door.threshold.z)+.08f),wood);
            var a=new Vector3(outer.x,y,outer.z);
            var b=new Vector3(foot.x,foot.y+.015f,foot.z);
            Vector3 slope=a-b;
            float angle=Vector3.Angle(slope,Vector3.up);
            if(90f-angle>38f) throw new InvalidDataException("Dốc lên hiên quá lớn: "+home.name+" "+(90f-angle));
            var ramp=BoxWorld(home,"Dốc lên hiên",(a+b)*.5f-Vector3.up*.045f,new Vector3(.65f,.09f,slope.magnitude+.07f),wood);
            ramp.rotation=Quaternion.LookRotation(slope,Vector3.up);
            return marker;
        }

        private static void Gardens(MarketNorthLayout layout)
        {
            var list=new List<Transform>();
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Art/Props/FarmingPlot_Base.prefab");
            for(int i=0;i<4;i++)
            {
                var position=Ground(new Vector2(-23.5f+i*4f,21.3f));
                var bed=Node(layout.transform,"Luống vườn "+(i+1),position);
                var across=Ground(new Vector2(position.x+.1f,position.z))-Ground(new Vector2(position.x-.1f,position.z));
                var along=Ground(new Vector2(position.x,position.z+.1f))-Ground(new Vector2(position.x,position.z-.1f));
                bed.rotation=Quaternion.FromToRotation(Vector3.up,Vector3.Cross(along,across).normalized);
                var model=(GameObject)PrefabUtility.InstantiatePrefab(source);
                model.name="Mặt đất luống";
                model.transform.SetParent(bed,false);
                model.transform.localScale=new Vector3(.75f,.6f,.375f);
                var crop=model.GetComponent<IslandSurvival.Survival.CropPlot>();
                if(crop!=null) Object.DestroyImmediate(crop);
                foreach(var collider in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(collider);
                bed.position+=Vector3.up*.06f;
                // Mầm cây chỉ diễn tả vườn; hành vi trồng sẽ thuộc lượt gameplay.
                for(int j=0;j<5;j++) { var sprout=Plant("Assets/Art/Vegetation/Plants/Grass_Small.fbx",bed,"Rau non "+(j+1),new Vector2(position.x+(j-2)*.19f,position.z),.3f,0f,false); sprout.position+=bed.up*.15f; }
                list.Add(bed);
            }
            layout.gardens=list.ToArray();
        }

        private static void Vegetation(MarketNorthLayout layout)
        {
            var pink=Tint("Lá hồng","Assets/Art/Materials/M_Tree_Leaves.mat",new Color(1.5f,.9f,1.16f));
            var gold=Tint("Lá vàng","Assets/Art/Materials/M_Tree_Leaves.mat",new Color(1.6f,1.3f,.45f));
            var trees=new List<Transform>();
            var points=new List<Vector2>();
            for(int i=0;i<8;i++)points.Add(new Vector2(-26.1f+i*2.3f,22.8f));
            points[4]=new Vector2(-18.5f,23.0f); points.AddRange(new[]{new Vector2(-20.8f,15.0f),new Vector2(-18.5f,15.0f),new Vector2(-14,15.0f),new Vector2(-11,15.0f),new Vector2(-26.2f,17),new Vector2(-21.5f,18),new Vector2(-13,23.5f),new Vector2(-10,17.7f),new Vector2(-26,19),new Vector2(-9,22)});
            for(int i=0;i<18;i++)
            {
                string model=i>=16?"Palms/PalmTree_"+(i-15):"Trees/NormalTree_"+(i<12?(i%3==2?5:i%3+1):i%2+3);
                var tree=Plant("Assets/Art/Vegetation/"+model+".fbx",layout.transform,"Cây phố "+(i+1),points[i],i>=16?.4f:i<12?.48f:.4f,i*47%360,true);
                if(i>=12&&i<16)foreach(var r in tree.GetComponentsInChildren<Renderer>())
                    r.sharedMaterials=r.sharedMaterials.Select(m=>m!=null&&m.name=="M_Tree_Leaves"?(i<14?pink:gold):m).ToArray();
                trees.Add(tree);
            }
            var random=new System.Random(layout.seed);var occupied=new List<Vector2>();
            Vector2 Pick()
            {
                for(int n=0;n<4000;n++)
                {
                    var p=new Vector2(-26+(float)random.NextDouble()*17,15+(float)random.NextDouble()*9);
                    bool street=Mathf.Abs(p.y-16)<1.25f || (Mathf.Abs(p.x+17.25f)<1.25f);
                    bool house=Centers.Any(c=>Mathf.Abs(c.x-p.x)<1.6f&&Mathf.Abs(c.y-p.y)<1.7f);
                    if(street||house||occupied.Any(q=>Vector2.Distance(q,p)<layout.minimumPlantSpacing)||Vector2.Distance(p,new Vector2(-23.78f,1.48f))<2)continue;
                    var g=Ground(p); ground.Raycast(new Ray(new Vector3(p.x,30,p.y),Vector3.down),out var slopeHit,40); if(g.y<5.4f || Vector3.Angle(slopeHit.normal,Vector3.up)>layout.maximumPlantSlope)continue;occupied.Add(p);return p;
                }
                throw new InvalidDataException("Không đủ mặt bằng rải an toàn.");
            }
            var bushes=new List<Transform>();var grass=new List<Transform>();
            for(int i=0;i<layout.bushCount;i++)bushes.Add(Plant("Assets/Art/Vegetation/Bushes/"+(i%3==0?"Bush_Small_Flowers":"Bush_Small")+".fbx",layout.transform,"Bụi phố "+(i+1),Pick(),.3f+(float)random.NextDouble()*.1f,(float)random.NextDouble()*360,false));
            for(int i=0;i<layout.grassCount;i++)grass.Add(Plant("Assets/Art/Vegetation/Plants/Grass_Small.fbx",layout.transform,"Cỏ phố "+(i+1),Pick(),.25f+(float)random.NextDouble()*.1f,(float)random.NextDouble()*360,false));
            for(int i=0;i<8;i++)
            {
                var fence=((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Art/Buildings/Modular_Fence_Wood.prefab"))).transform;
                fence.SetParent(layout.transform,false);fence.name="Rào vườn "+(i+1);fence.localScale=Vector3.one*.45f;
                PlaceBottom(fence,new Vector2(-23.5f+(i/2)*4, i%2==0?22.0f:20.7f),GroundRotation(new Vector2(-23.5f+(i/2)*4, i%2==0?22.0f:20.7f)));
            }
            layout.trees=trees.ToArray();layout.bushes=bushes.ToArray();layout.grasses=grass.ToArray();
        }

        private static Material Tint(string name,string path,Color color)
        {
            var source=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(source==null)throw new FileNotFoundException("Thiếu vật liệu nguồn",path);
            var material=new Material(source){name=name};
            material.SetColor("_BaseColor",color);material.SetColor("_Color",color);
            if(path.EndsWith("M_Tree_Leaves.mat"))
            {
                // Giữ alpha và độ đậm nhạt của lá; tách màu xanh nguồn khỏi hai biến thể màu mới.
                string maskPath=generation+"/LeafBrightness.asset";
                var mask=AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
                if(mask==null)
                {
                    var texture=source.GetTexture("_BaseMap");
                    var old=RenderTexture.active;
                    var rt=RenderTexture.GetTemporary(texture.width,texture.height,0,RenderTextureFormat.ARGB32);
                    try
                    {
                        Graphics.Blit(texture,rt);RenderTexture.active=rt;
                        mask=new Texture2D(texture.width,texture.height,TextureFormat.RGBA32,true);
                        mask.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);mask.Apply();
                        var pixels=mask.GetPixels();
                        for(int i=0;i<pixels.Length;i++)
                        {float v=Mathf.Lerp(.65f,1f,pixels[i].g);pixels[i]=new Color(v,v,v,pixels[i].a);}
                        mask.SetPixels(pixels);mask.Apply();mask.name="Độ sáng và alpha lá";
                        AssetDatabase.CreateAsset(mask,maskPath);
                    }
                    finally {RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);}
                }
                material.SetTexture("_BaseMap",mask);material.SetTexture("_MainTex",mask);
            }
            AssetDatabase.CreateAsset(material,generation+"/"+name+".mat");
            return material;
        }
        private static Quaternion GroundRotation(Vector2 point)
        {
            Vector3 x=Ground(point+Vector2.right*.1f)-Ground(point-Vector2.right*.1f);
            Vector3 z=Ground(point+Vector2.up*.1f)-Ground(point-Vector2.up*.1f);
            return Quaternion.FromToRotation(Vector3.up,Vector3.Cross(z,x).normalized);
        }
        private static Bounds BoundsOf(Transform item)
        {
            var renderers=item.GetComponentsInChildren<Renderer>();
            var bounds=renderers[0].bounds;
            foreach(var renderer in renderers.Skip(1))bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
        private static void PlaceBottom(Transform item,Vector2 point,Quaternion rotation)
        {
            item.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var bounds=BoundsOf(item);
            item.SetPositionAndRotation(Ground(point)-rotation*new Vector3(bounds.center.x,bounds.min.y,bounds.center.z),rotation);
        }

        private static Transform Plant(string path,Transform parent,string name,Vector2 point,float scale,float yaw,bool collide)
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(source==null) throw new FileNotFoundException("Thiếu cây đã khảo sát",path);
            var plant=(GameObject)PrefabUtility.InstantiatePrefab(source);
            plant.name=name;
            plant.transform.SetParent(parent,true);
            plant.transform.SetPositionAndRotation(Ground(point),Quaternion.Euler(0,yaw,0));
            plant.transform.localScale=Vector3.one*scale;
            // Áp dụng vật liệu lên instance mới, không sửa importer hay vật liệu nguồn.
            if(path.Contains("/Grass_"))
            {
                var foliage=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Bush_Foliage.mat");
                foreach(var renderer in plant.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterials=renderer.sharedMaterials.Select(_=>foliage).ToArray();
            }
            else IslandSurvival.EditorTools.MaterialSetupHelper.ApplyStylizedMaterials(plant,path);
            var renderers=plant.GetComponentsInChildren<Renderer>();
            var bounds=renderers[0].bounds;
            foreach(var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            plant.transform.position+=Vector3.up*(Ground(point).y-bounds.min.y);
            if(collide)
            {
                var body=plant.AddComponent<CapsuleCollider>();
                body.radius=.11f/scale; body.height=Mathf.Min(bounds.size.y*.7f,1.6f)/scale;
                body.center=Vector3.up*(body.height*.5f);
            }
            return plant.transform;
        }

        private static Mesh PaintRoad(Mesh source,MarketNorthLayout layout)
        {
            var positions=new List<Vector3>();
            var normals=new List<Vector3>();
            var uv=new List<Vector2>();
            var indices=Enumerable.Range(0,source.subMeshCount+1).Select(_=>new List<int>()).ToArray();
            var original=source.vertices; var originalNormals=source.normals; var originalUV=source.uv;
            for(int mat=0;mat<source.subMeshCount;mat++)
            {
                int[] tris=source.GetTriangles(mat);
                for(int t=0;t<tris.Length;t+=3)
                {
                    int ia=tris[t],ib=tris[t+1],ic=tris[t+2];
                    Vector3 a=original[ia],b=original[ib],c=original[ic];
                    bool nearby=RoadDistance((a+b+c)/3f,layout,out _) < 1.8f;
                    float edge=Mathf.Max((a-b).magnitude,Mathf.Max((b-c).magnitude,(c-a).magnitude)); int n=nearby?Mathf.Clamp(Mathf.CeilToInt(edge/.16f),1,8):1;
                    for(int row=0;row<n;row++) for(int col=0;col<n-row;col++)
                    {
                        Add(new Vector2(row,col)/n,new Vector2(row+1,col)/n,new Vector2(row,col+1)/n);
                        if(row+col<n-1) Add(new Vector2(row+1,col)/n,new Vector2(row+1,col+1)/n,new Vector2(row,col+1)/n);
                    }
                    void Add(Vector2 p,Vector2 q,Vector2 r)
                    {
                        Vector3 A=a+(b-a)*p.x+(c-a)*p.y,B=a+(b-a)*q.x+(c-a)*q.y,C=a+(b-a)*r.x+(c-a)*r.y;
                        float distance=RoadDistance((A+B+C)/3f,layout,out float width);
                        int material=(distance<=width*.5f || (Mathf.Abs(((A+B+C)/3f).x+17.25f)<1.5f && Mathf.Abs(((A+B+C)/3f).z-16)<1.5f)) ? source.subMeshCount : mat;
                        foreach(var bary in new[]{p,q,r})
                        {
                            indices[material].Add(positions.Count);
                            positions.Add(a+(b-a)*bary.x+(c-a)*bary.y);
                            normals.Add((originalNormals[ia]+(originalNormals[ib]-originalNormals[ia])*bary.x+
                                (originalNormals[ic]-originalNormals[ia])*bary.y).normalized);
                            uv.Add(originalUV[ia]+(originalUV[ib]-originalUV[ia])*bary.x+(originalUV[ic]-originalUV[ia])*bary.y);
                        }
                    }
                }
            }
            var mesh=new Mesh { name="Coast_0 Garden paths",indexFormat=IndexFormat.UInt32 };
            mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetUVs(0,uv);
            mesh.subMeshCount=indices.Length;
            for(int i=0;i<indices.Length;i++)mesh.SetTriangles(indices[i],i);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float RoadDistance(Vector3 point,MarketNorthLayout layout,out float width)
        {
            Vector2 p=new Vector2(point.x,point.z);
            float best=float.PositiveInfinity;
            width=layout.connectingWidth;
            for(int i=1;i<layout.approach.Length;i++)
            {
                var a=layout.approach[i-1]; var b=layout.approach[i];
                float f=Mathf.Clamp01(Vector2.Dot(p-a,b-a)/(b-a).sqrMagnitude);
                float d=Vector2.Distance(p,Vector2.Lerp(a,b,f));
                if(d>=best)continue;
                best=d; width=i==layout.approach.Length-1?layout.villageWidth:layout.connectingWidth;
            }
            return best;
        }

        private static Mesh TransformMesh(Mesh original,Matrix4x4 matrix,string name)
        {
            var mesh=Object.Instantiate(original);
            mesh.name=name;
            mesh.vertices=original.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
            mesh.normals=original.normals.Select(n=>matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
            var tangents=original.tangents;
            if(tangents.Length==mesh.vertexCount)
                mesh.tangents=tangents.Select(t=>{var v=matrix.MultiplyVector(new Vector3(t.x,t.y,t.z)).normalized;
                    return new Vector4(v.x,v.y,v.z,t.w*Mathf.Sign(matrix.determinant));}).ToArray();
            if(matrix.determinant<0f)
            {
                var triangles=mesh.triangles;
                for(int i=0;i<triangles.Length;i+=3)(triangles[i+1],triangles[i+2])=(triangles[i+2],triangles[i+1]);
                mesh.triangles=triangles;
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        public static string Signature(MarketNorthLayout layout)
        {
            return string.Join("|",layout.houses.Concat(layout.gardens).Concat(layout.trees).Concat(layout.bushes).Concat(layout.grasses)
                .Select(t=>t.name+":"+t.position.ToString("F4")+":"+t.localScale.ToString("F4")+":"+t.rotation.eulerAngles.ToString("F3")));
        }

        private static void Validate(MarketNorthLayout layout)
        {
            if(layout.houses.Length!=4 || layout.doors.Length!=4 || layout.trees.Length!=18 ||
                layout.gardens.Length!=4 || layout.bushes.Length!=layout.bushCount || layout.grasses.Length!=layout.grassCount)
                throw new InvalidDataException("Sai số lượng cụm nhà, vườn hoặc cây.");
            foreach(var door in layout.doors)
                if(door.first==null || door.targetZone==null || door.GetComponent<IssumRoomEntrance>().entry==null)
                    throw new InvalidDataException("Cửa chưa nối đủ component.");
            foreach(var item in layout.houses.Concat(layout.gardens).Concat(layout.trees).Concat(layout.bushes).Concat(layout.grasses))
                if(item.position.x<layout.minimum.x || item.position.x>layout.maximum.x ||
                    item.position.z<layout.minimum.y || item.position.z>layout.maximum.y)
                    throw new InvalidDataException("Đối tượng ra ngoài ranh được duyệt: "+item.name);
        }

        private static Vector3 Ground(Vector2 point)
        {
            if(!ground.Raycast(new Ray(new Vector3(point.x,30,point.y),Vector3.down),out var hit,40))
                throw new InvalidDataException("Không có mặt đất tại "+point);
            if(hit.point.y<5.2f)throw new InvalidDataException("Điểm đặt ở dưới mực nước "+point);
            return hit.point;
        }

        private static Transform Node(Transform parent,string name,Vector3 local=default)
        {
            var item=new GameObject(name).transform;
            item.SetParent(parent,false); item.localPosition=local; return item;
        }
        private static Transform Box(Transform parent,string name,Vector3 local,Vector3 size,Material material)
        {
            var item=GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            item.name=name; item.SetParent(parent,false); item.localPosition=local; item.localScale=size;
            item.GetComponent<MeshRenderer>().sharedMaterial=material; return item;
        }
        private static Transform BoxWorld(Transform parent,string name,Vector3 world,Vector3 size,Material material)
        {
            var box=Box(parent,name,Vector3.zero,size,material); box.position=world; return box;
        }
        private static void EnsureFolder(string folder)
        {
            if(AssetDatabase.IsValidFolder(folder))return;
            EnsureFolder(Path.GetDirectoryName(folder).Replace('\\','/'));
            AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\','/'),Path.GetFileName(folder));
        }
    }
}
