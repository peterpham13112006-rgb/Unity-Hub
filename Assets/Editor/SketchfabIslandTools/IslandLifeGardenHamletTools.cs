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
    public static class IslandLifeGardenHamletTools
    {
        private const string ScenePath = "Assets/Scenes/IslandLifeFinal.unity";
        private const string RootName = "Issum Garden Hamlet";
        private const string AssetsRoot = "Assets/IslandLifeFinal/GardenHamlet";
        private const string Coast = "Assets/Experiments/FloatingIslandDefense/IslandLifeCoast_20261114_162325_710/";
        private const string Discovery = "Assets/Experiments/FloatingIslandDefense/CoastalDiscovery_20261115_164933_361/";
        private static readonly string[] Models = { "House_4_AO.001_0", "House_4_AO.003_0", "House_4_AO.004_0" };
        private static readonly Vector2[] Centers = {
            new Vector2(39.9f,-15.2f), new Vector2(43f,-15.5f), new Vector2(46.2f,-15.1f)
        };
        private static MeshCollider ground;
        private static Material stone, wood, loam;
        private static string generation;
        private static IssumInteriorDesign interiors;

        [MenuItem("Tools/Island Life/Garden Hamlet/0 - Open and view cluster")]
        public static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Dừng Play và lưu thay đổi của bạn trước khi mở lại scene.");
            EditorSceneManager.OpenScene(ScenePath);
            Selection.activeGameObject=GameObject.Find(RootName);
            if(SceneView.lastActiveSceneView!=null)
                SceneView.lastActiveSceneView.LookAt(new Vector3(43f,8f,-12.8f),Quaternion.Euler(55f,-45f,0f),15f);
        }

        [MenuItem("Tools/Island Life/Garden Hamlet/1 - Build approved cluster")]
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
            var previous = Object.FindAnyObjectByType<GardenHamletLayout>();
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
            var layout = root.AddComponent<GardenHamletLayout>();
            if (previous != null)
            {
                layout.seed=previous.seed;
                layout.minimum=previous.minimum;
                layout.maximum=previous.maximum;
                layout.connectingWidth=previous.connectingWidth;
                layout.villageWidth=previous.villageWidth;
                layout.approach=(Vector2[])previous.approach.Clone();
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
                for(int i=0;i<Models.Length;i++)
                    House(layout,i,view.player.GetComponent<CharacterController>(),houses,doors,exits,starts);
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
                Directory.CreateDirectory("SketchfabReports/GardenHamlet");
                string summary=$"Scene: {ScenePath}\nBackup: {backup}\nSeed: {layout.seed}\n"+
                    $"Houses: {layout.houses.Length}; gardens: {layout.gardens.Length}; trees: {layout.trees.Length}; bushes: {layout.bushes.Length}; grass clumps: {layout.grasses.Length}\n"+
                    $"Generated assets: {generation}\nSignature: {Signature(layout)}\n";
                File.WriteAllText("SketchfabReports/GardenHamlet/InstallLast.txt",summary);
                Debug.Log(summary);
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        private static void House(GardenHamletLayout layout,int index,CharacterController player,
            List<Transform> houses,List<IssumDoor> doors,List<Transform> exits,List<Transform> starts)
        {
            string name=Models[index];
            var original=Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include)
                .First(f=>f.sharedMesh!=null && f.sharedMesh.name==name &&
                    !f.transform.IsChildOf(layout.transform) && f.transform.GetComponentInParent<GardenHamletLayout>()==null);
            var sourceDoor=Object.FindObjectsByType<IssumDoor>(FindObjectsInactive.Include)
                .First(d=>d.name==name && d.GetComponentInParent<GardenHamletLayout>()==null);
            var flatten=Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.LookRotation(sourceDoor.outward)));
            var vertices=original.sharedMesh.vertices;
            var world=flatten*original.transform.localToWorldMatrix;
            Bounds bounds=new Bounds(world.MultiplyPoint3x4(vertices[0]),Vector3.zero);
            foreach(var v in vertices) bounds.Encapsulate(world.MultiplyPoint3x4(v));
            // Giữ trục vertex gốc để dữ liệu tách cửa đã kiểm chứng vẫn đúng.
            var alignment=Quaternion.Inverse(Quaternion.LookRotation(sourceDoor.outward));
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
            var home=Node(layout.transform,"Nhà vườn "+(char)('A'+index),new Vector3(center.x,top,center.y));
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
            room.position=new Vector3(310+index*12,18,165);
            var portal=door.gameObject.AddComponent<IssumRoomEntrance>();
            portal.door=door;
            portal.player=player;
            portal.room=room;
            portal.islandReturn=outside;
            portal.roomStyle="Nhà vườn "+(char)('A'+index);
            portal.approachDistance=.24f;
            design.Connect(portal,room,.55f,.78f);
            houses.Add(home); doors.Add(door); exits.Add(outside); starts.Add(start);
            PrefabUtility.SaveAsPrefabAssetAndConnect(home.gameObject,generation+"/GardenHouse"+(char)('A'+index)+".prefab",
                InteractionMode.AutomatedAction);
        }

        private static Transform Porch(Transform home,IssumDoor door,float top)
        {
            Vector3 outer=door.threshold+door.outward*.38f;
            float endZ=-13.5f;
            if(outer.z>endZ-.06f) throw new InvalidDataException("Hiên lấn lối đi: "+home.name);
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

        private static void Gardens(GardenHamletLayout layout)
        {
            var list=new List<Transform>();
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Art/Props/FarmingPlot_Base.prefab");
            for(int i=0;i<3;i++)
            {
                var position=Ground(new Vector2(42.1f+i*1.15f,-9.25f));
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
                for(int j=0;j<5;j++)
                    Plant("Assets/Art/Vegetation/Plants/Grass_Small.fbx",bed,"Rau non "+(j+1),
                        new Vector2(position.x+(j-2)*.19f,position.z),.22f,0f,false);
                list.Add(bed);
            }
            layout.gardens=list.ToArray();
        }

        private static void Vegetation(GardenHamletLayout layout)
        {
            var random=new System.Random(layout.seed);
            var trees=new List<Transform> {
                Plant("Assets/Art/Vegetation/Trees/NormalTree_1.fbx",layout.transform,"Cây tán rộng",
                    new Vector2(40.2f,-17.1f),.4f,18f,true),
                Plant("Assets/Art/Vegetation/Palms/PalmTree_1.fbx",layout.transform,"Cọ ven vườn",
                    new Vector2(47.2f,-16.9f),.4f,41f,true)
            };
            Vector2[] centers={new Vector2(38.7f,-17.2f),new Vector2(42.2f,-17.3f),new Vector2(45.2f,-17.4f),new Vector2(47.4f,-15.9f)};
            layout.bushes=centers.Select((c,i)=>Plant("Assets/Art/Vegetation/Bushes/Bush_Small.fbx",
                layout.transform,"Bụi vườn "+(i+1),c,.25f+(float)random.NextDouble()*.1f,(float)random.NextDouble()*360f,false)).ToArray();
            var grass=new List<Transform>();
            for(int i=0;i<8;i++)
            {
                var p=new Vector2(39.2f+i*1.05f,-11.25f+(float)random.NextDouble()*.18f);
                grass.Add(Plant("Assets/Art/Vegetation/Plants/Grass_Small.fbx",layout.transform,
                    "Cỏ mép lối "+(i+1),p,.2f+(float)random.NextDouble()*.1f,(float)random.NextDouble()*360f,false));
            }
            layout.trees=trees.ToArray(); layout.grasses=grass.ToArray();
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

        private static Mesh PaintRoad(Mesh source,GardenHamletLayout layout)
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
                    int n=nearby?8:1;
                    for(int row=0;row<n;row++) for(int col=0;col<n-row;col++)
                    {
                        Add(new Vector2(row,col)/n,new Vector2(row+1,col)/n,new Vector2(row,col+1)/n);
                        if(row+col<n-1) Add(new Vector2(row+1,col)/n,new Vector2(row+1,col+1)/n,new Vector2(row,col+1)/n);
                    }
                    void Add(Vector2 p,Vector2 q,Vector2 r)
                    {
                        Vector3 A=a+(b-a)*p.x+(c-a)*p.y,B=a+(b-a)*q.x+(c-a)*q.y,C=a+(b-a)*r.x+(c-a)*r.y;
                        float distance=RoadDistance((A+B+C)/3f,layout,out float width);
                        int material=distance<=width*.5f ? source.subMeshCount : mat;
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

        private static float RoadDistance(Vector3 point,GardenHamletLayout layout,out float width)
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

        public static string Signature(GardenHamletLayout layout)
        {
            return string.Join("|",layout.houses.Concat(layout.gardens).Concat(layout.trees).Concat(layout.bushes).Concat(layout.grasses)
                .Select(t=>t.name+":"+t.position.ToString("F4")+":"+t.localScale.ToString("F4")+":"+t.rotation.eulerAngles.ToString("F3")));
        }

        private static void Validate(GardenHamletLayout layout)
        {
            if(layout.houses.Length!=3 || layout.doors.Length!=3 || layout.trees.Length!=2 ||
                layout.gardens.Length!=3 || layout.bushes.Length!=4 || layout.grasses.Length!=8)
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
