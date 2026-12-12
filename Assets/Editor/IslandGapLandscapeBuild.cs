using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Unity.AI.Navigation;
using IslandLife;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

public static partial class IslandGapLandscapePass
{
    public const string Art="Assets/IslandLifeFinal/GapLandscape";
    static readonly int[] PatchTargets={30,50,54,50,50,66},TreeTargets={8,8,6,6,8,10};
    static readonly string[] Biomes={"Vườn bóng mát Issum","Tầng cây thấp rừng","Đá sỏi và bụi vùng mỏ","Vườn hoa đồng cỏ","Đá rêu và cây thành cổ","Vườn trúc và hoa Bến Đông"};
    static readonly List<string> generated=new();
    static readonly List<IslandGapLandscapeRecord.Anchor> anchors=new();
    static readonly List<CapsuleCollider> trunks=new();
    static readonly List<NavMeshObstacle> carvers=new();
    static readonly List<Bounds> newCrowns=new();
    static readonly Dictionary<string,List<Part>> models=new();
    static readonly Dictionary<(int,Vector2Int,Material),Batch> batches=new();
    static readonly List<Vector3> newTrunkPoints=new();
    static System.Random random;
    static float Random(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
    sealed class Part { public Mesh mesh;public string name; }
    sealed class Batch { public Geometry near=new(),far=new();public int count; }
    sealed class Geometry
    {
        readonly List<Vector3> vertices=new(),normals=new();readonly List<Vector2> uv=new();readonly List<Color> colors=new();readonly List<int> triangles=new();
        public int Count=>vertices.Count;
        public void Model(Mesh model,Vector3 point,Quaternion rotation,Vector3 scale,Color color)
        {
            int start=vertices.Count;var v=model.vertices;var n=model.normals;var u=model.uv;
            for(int i=0;i<v.Length;i++){vertices.Add(point+rotation*Vector3.Scale(v[i],scale));var normal=n.Length==v.Length?n[i]:Vector3.up;normal=new Vector3(normal.x/Mathf.Max(.001f,scale.x),normal.y/Mathf.Max(.001f,scale.y),normal.z/Mathf.Max(.001f,scale.z));normals.Add(rotation*normal.normalized);uv.Add(u.Length==v.Length?u[i]:Vector2.zero);colors.Add(color);}
            foreach(int t in model.triangles)triangles.Add(start+t);
        }
        public Mesh Save(string path)
        {
            if(File.Exists(path)||AssetDatabase.LoadMainAssetAtPath(path)!=null)throw new IOException("Refusing to overwrite an existing scenery cache asset: "+path);
            var mesh=new Mesh{name=Path.GetFileNameWithoutExtension(path),indexFormat=IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();mesh.RecalculateTangents();AssetDatabase.CreateAsset(mesh,path);generated.Add(path);return mesh;
        }
    }
    static T Need<T>(string path)where T:Object=>AssetDatabase.LoadAssetAtPath<T>(path)??throw new InvalidOperationException("Missing reused source "+path);
    static void Folder(string path)
    {if(AssetDatabase.IsValidFolder(path))return;string parent=Path.GetDirectoryName(path).Replace('\\','/');Folder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(path));}
    static string Id(Object o)=>o.GetEntityId().ToString();
    static Dictionary<Object,string> Snapshot()
    {
        var state=new Dictionary<Object,string>();foreach(var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach(var t in root.GetComponentsInChildren<Transform>(true))state.Add(t.gameObject,EditorJsonUtility.ToJson(t.gameObject));
            foreach(var c in root.GetComponentsInChildren<Component>(true))if(c!=null&&!(c is Renderer&&c.GetComponent<TextMesh>()!=null))state.Add(c,EditorJsonUtility.ToJson(c));
        }
        return state;
    }
    static void AssertSnapshot(Dictionary<Object,string> before)
    {foreach(var row in before)if(row.Key==null||EditorJsonUtility.ToJson(row.Key)!=row.Value)throw new InvalidOperationException("Existing serialized scene state changed "+(row.Key!=null?row.Key.name+"/"+row.Key.GetType().Name:"destroyed"));}
    public static string NavFingerprint()
    {
        var paths=Object.FindObjectsByType<NavMeshSurface>().Where(s=>s.navMeshData!=null).Select(s=>AssetDatabase.GetAssetPath(s.navMeshData)).Where(p=>!string.IsNullOrEmpty(p)).Distinct().OrderBy(p=>p);
        using(var hash=SHA256.Create())return string.Join("\n",paths.Select(p=>p+"|"+BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(p))).Replace("-","")));
    }
    static Bounds BoundsOf(Transform root)
    {var renderers=root.GetComponentsInChildren<Renderer>();if(renderers.Length==0)return new Bounds(root.position,Vector3.zero);var b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);return b;}
    static List<Part> Model(string path)
    {
        if(models.TryGetValue(path,out var result))return result;var source=Need<GameObject>(path);result=new();var all=new List<CombineInstance>();
        foreach(var f in source.GetComponentsInChildren<MeshFilter>())
        {if(f.sharedMesh==null)continue;for(int s=0;s<f.sharedMesh.subMeshCount;s++)all.Add(new CombineInstance{mesh=f.sharedMesh,subMeshIndex=s,transform=IslandGapPlantUpright.CorrectedSourceMatrix(path,source.transform,f.transform)});}
        var combined=new Mesh{indexFormat=IndexFormat.UInt32};combined.CombineMeshes(all.ToArray(),true,true);var bounds=combined.bounds;Object.DestroyImmediate(combined);
        if(bounds.size.y<.001f)throw new InvalidOperationException("Empty normalized plant "+path);
        foreach(var f in source.GetComponentsInChildren<MeshFilter>())
        {
            var renderer=f.GetComponent<MeshRenderer>();if(f.sharedMesh==null||renderer==null)continue;
            for(int s=0;s<f.sharedMesh.subMeshCount;s++)
            {
                var mesh=new Mesh{indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(new[]{new CombineInstance{mesh=f.sharedMesh,subMeshIndex=s,transform=IslandGapPlantUpright.CorrectedSourceMatrix(path,source.transform,f.transform)}},true,true);
                var v=mesh.vertices;for(int i=0;i<v.Length;i++)v[i]=(v[i]-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z))/bounds.size.y;mesh.vertices=v;mesh.RecalculateBounds();
                result.Add(new Part{mesh=mesh,name=s<renderer.sharedMaterials.Length&&renderer.sharedMaterials[s]!=null?renderer.sharedMaterials[s].name:renderer.name});
            }
        }
        models[path]=result;return result;
    }
    static bool Free(Vector3 at,int region,float radius,out Vector3 point,out Vector3 normal,out bool annex)
    {
        point=normal=Vector3.zero;annex=false;
        if(!Surface(at,out point,out normal,out int actual,out annex,out _)||actual!=region||normal.y<.86f||IsRoad(point,radius))return false;
        foreach(var t in targets)if(Mathf.Abs(point.y-t.y)<2&&Vector3.ProjectOnPlane(point-t,Vector3.up).sqrMagnitude<(1.45f+radius)*(1.45f+radius))return false;
        if(Clearance(point)<radius+.12f)return false;
        foreach(var p in newTrunkPoints)if(Vector3.ProjectOnPlane(point-p,Vector3.up).sqrMagnitude<(radius+.16f)*(radius+.16f))return false;
        return true;
    }
    static Material Reuse(string name)=>Need<Material>(name);
    static void AddLow(Transform parent,int region,Vector3 position,string source,string kind,float height,Material material,Color tint,bool flower=false)
    {
        var parts=Model(source);float extent=parts.Max(p=>{var b=p.mesh.bounds;float x=Mathf.Max(Mathf.Abs(b.min.x),Mathf.Abs(b.max.x)),z=Mathf.Max(Mathf.Abs(b.min.z),Mathf.Abs(b.max.z));return Mathf.Sqrt(x*x+z*z);})*height+height*.52f;
        if(!Free(position,region,extent,out var point,out var normal,out bool annex))return;
        var keyCell=new Vector2Int(Mathf.FloorToInt(point.x/8),Mathf.FloorToInt(point.z/8));var rotation=Quaternion.FromToRotation(Vector3.up,normal)*Quaternion.Euler(0,Random(0,360),0);var scale=Vector3.one*height;
        foreach(var part in parts)
        {
            var mat=material;
            if(flower)
            {string n=part.name.ToLowerInvariant();if(n.Contains("green")||n.Contains("leaf")||n.Contains("stem")||n.Contains("grass")||n.Contains("foliage")||n.Contains("bush")&&!n.Contains("flower"))mat=Reuse("Assets/Art/Materials/M_Bush_Foliage.mat");}
            var key=(region,keyCell,mat);if(!batches.TryGetValue(key,out var batch))batches[key]=batch=new();batch.near.Model(part.mesh,point-Vector3.up*.003f,rotation,scale,tint);
            if(batch.count++%3==0)batch.far.Model(part.mesh,point-Vector3.up*.003f,rotation,scale,tint);
        }
        anchors.Add(new IslandGapLandscapeRecord.Anchor{point=point,normal=normal,region=region,annex=annex,kind=kind,radius=extent,height=height});
    }
    static bool Tree(Transform parent,Cell cell,int ordinal)
    {
        int region=cell.region;bool pine=region==1||region==2||region==4&&ordinal%2==0;bool bamboo=region==5&&ordinal%3==0;
        string source=bamboo?"Assets/IslandLifeFinal/JapaneseIsland/Prefabs/BambooClump.prefab":pine?"Assets/IslandLifeFinal/PineRefresh/Prefabs/Spruce-"+(ordinal%3)+".prefab":"Assets/Art/Vegetation/Trees/NormalTree_"+(ordinal%5+1)+".fbx";
        if(!Free(cell.point,region,.9f,out var point,out var normal,out bool annex)||Clearance(point)<1.3f||newTrunkPoints.Any(p=>Vector3.ProjectOnPlane(p-point,Vector3.up).sqrMagnitude<3.1f*3.1f))return false;
        var wrapper=new GameObject(bamboo?"Khóm trúc • vườn Nhật":"Cây bóng mát • "+Biomes[region]).transform;wrapper.SetParent(parent,false);var model=(GameObject)PrefabUtility.InstantiatePrefab(Need<GameObject>(source),wrapper);
        try
        {
            if(source.Contains("NormalTree_"))model.transform.localRotation=Quaternion.identity;
            foreach(var c in model.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(c);foreach(var c in model.GetComponentsInChildren<NavMeshObstacle>(true))Object.DestroyImmediate(c);
            float height=bamboo?Random(1.35f,1.95f):pine?Random(1.65f,2.6f):Random(1.45f,2.2f);var b=BoundsOf(model.transform);model.transform.localScale*=height/Mathf.Max(.001f,b.size.y);
            if(source.Contains("NormalTree_"))model.transform.position-=model.transform.TransformPoint(ArchipelagoTreeOrientation.TrunkBaseLocal(model));else{b=BoundsOf(model.transform);model.transform.position-=new Vector3(b.center.x,b.min.y,b.center.z);}
            wrapper.SetPositionAndRotation(point,Quaternion.Euler(0,Random(0,360),0));
            if(source.Contains("NormalTree_"))foreach(var r in model.GetComponentsInChildren<MeshRenderer>())
            {var mats=r.sharedMaterials;for(int i=0;i<mats.Length;i++){string label=(r.name+" "+(mats[i]!=null?mats[i].name:"")).ToLowerInvariant();bool bark=mats.Length>1?i==0:label.Contains("bark")||label.Contains("trunk");mats[i]=Reuse(bark?"Assets/Art/Materials/M_Tree_Bark.mat":region==5&&ordinal%3==1?"Assets/IslandLifeFinal/MarketNorth/Generated/Pass-20261120_170553_825/Lá hồng.mat":"Assets/IslandLifeFinal/OpenWorld/MutedLeaves.mat");}r.sharedMaterials=mats;}
            b=BoundsOf(wrapper);float radius=Mathf.Max(b.extents.x,b.extents.z);
            if(radius>1.45f||IsRoad(point,radius)||featureBounds.Any(old=>old.Intersects(b))||newCrowns.Any(old=>old.Intersects(b))){Object.DestroyImmediate(wrapper.gameObject);return false;}
            var collider=wrapper.gameObject.AddComponent<CapsuleCollider>();collider.radius=Mathf.Clamp(height*.027f,.045f,.075f);collider.height=Mathf.Clamp(height*.43f,.50f,.85f);collider.center=Vector3.up*(collider.height*.5f);
            var obstacle=wrapper.gameObject.AddComponent<NavMeshObstacle>();obstacle.shape=NavMeshObstacleShape.Capsule;obstacle.center=collider.center;obstacle.radius=collider.radius+.012f;obstacle.height=collider.height;obstacle.carving=true;obstacle.carveOnlyStationary=true;obstacle.carvingMoveThreshold=.1f;obstacle.carvingTimeToStationary=.1f;
            if(model.GetComponentInChildren<LODGroup>(true)==null){var lod=wrapper.gameObject.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.012f,model.GetComponentsInChildren<Renderer>())});lod.RecalculateBounds();}
            foreach(var r in model.GetComponentsInChildren<Renderer>()){r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;}
            trunks.Add(collider);carvers.Add(obstacle);newTrunkPoints.Add(point);newCrowns.Add(b);anchors.Add(new IslandGapLandscapeRecord.Anchor{point=point,normal=normal,region=region,annex=annex,kind=bamboo?"bamboo":"tree",radius=collider.radius,height=height});return true;
        }
        catch{if(wrapper!=null)Object.DestroyImmediate(wrapper.gameObject);throw;}
    }
    static Transform Node(Transform parent,string name){var t=new GameObject(name).transform;t.SetParent(parent,false);return t;}
    static void Patch(Transform parent,Cluster cluster,int serial,IslandGapLandscapeRecord.Area area)
    {
        string grassA="Assets/IslandLifeFinal/SurvivalVisual/Models/SurvivalGrass.fbx",grassB="Assets/IslandLifeFinal/ReferenceGround/Models/EastMeadowGrass.fbx",rock="Assets/IslandLifeFinal/ReferenceGround/Models/WaystoneCluster.fbx",bush="Assets/Art/Vegetation/Bushes/Bush_Small.fbx";
        var meadow=Reuse("Assets/IslandLifeFinal/NaturalLandscape/Materials/Meadow.mat");var gravel=Reuse("Assets/IslandLifeFinal/NaturalLandscape/Materials/Gravel.mat");var foliage=Reuse("Assets/Art/Materials/M_Bush_Foliage.mat");var petals=Reuse("Assets/IslandLifeFinal/ReferenceGround/Materials/Flowers-Ivory.mat");
        int before=anchors.Count;int region=cluster.region;bool garden=(region==0||region==3||region==5)&&serial%5==0;int count=region==2?16:22;
        for(int i=0;i<count;i++)
        {
            Vector3 position;
            if(garden&&i<12){float x=(i%4-1.5f)*.30f,z=(i/4-1)*.34f;position=cluster.point+Quaternion.Euler(0,region*19+serial*11,0)*new Vector3(x,0,z);}
            else{float angle=Random(0,Mathf.PI*2),radius=Mathf.Sqrt(Random(0,1))*Mathf.Min(cluster.radius,1.55f);position=cluster.point+new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);}
            float choice=Random(0,1);
            if(region==2&&choice<.43f||region==4&&choice<.26f||region==5&&choice<.16f)
                AddLow(parent,region,position,rock,"stones",Random(.025f,region==2?.105f:.065f),gravel,Color.white);
            else if(choice>(region==2?.90f:.84f))
                AddLow(parent,region,position,bush,"bushes",Random(.085f,.17f),foliage,Color.white);
            else if((region==0||region==3||region==5)&&choice<.35f||garden&&i<12)
                AddLow(parent,region,position,"Assets/Art/Vegetation/Plants/Flower_"+(serial%5+1)+"_Clump.fbx","flowers",Random(.055f,.11f),petals,Color.white,true);
            else
                AddLow(parent,region,position,i%3==0?grassA:grassB,"grass",Random(.065f,region==2?.115f:.17f),meadow,Color.Lerp(new Color(.76f,.84f,.65f),new Color(1.02f,.98f,.76f),Random(0,1)));
        }
        if(anchors.Count>before)area.patches++;
    }
    static void BatchObjects(Transform[] regions,IslandGapLandscapeRecord record)
    {
        Folder(Art+"/Meshes");int i=0;
        foreach(var row in batches)
        {
            if(i%40==0)File.WriteAllText(Report+"/Building.txt","Saving spatial LOD batch "+i+"/"+batches.Count);
            var parent=Node(regions[row.Key.Item1],"Cụm cảnh quan LOD • "+row.Key.Item2+" • "+row.Key.Item3.name);var renderers=new List<Renderer>();
            foreach(var geo in new[]{row.Value.near,row.Value.far})
            {
                if(geo.Count==0)continue;var node=Node(parent,renderers.Count==0?"Gần":"Xa");var mesh=geo.Save(Art+"/Meshes/Gap-"+i+"-"+renderers.Count+".asset");node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=node.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=row.Key.Item3;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;renderer.lightProbeUsage=LightProbeUsage.Off;node.gameObject.isStatic=true;renderers.Add(renderer);
            }
            var lod=parent.gameObject.AddComponent<LODGroup>();lod.SetLODs(renderers.Count==2?new[]{new LOD(.10f,new[]{renderers[0]}),new LOD(.012f,new[]{renderers[1]})}:new[]{new LOD(.012f,renderers.ToArray())});lod.RecalculateBounds();i++;
        }
        record.batches=i;
    }
    static bool Covered(Cell c,IEnumerable<IslandGapLandscapeRecord.Anchor> details)
    {return details.Any(a=>a.region==c.region&&Mathf.Abs(a.point.y-c.point.y)<.65f&&Vector3.ProjectOnPlane(a.point-c.point,Vector3.up).sqrMagnitude<(Mathf.Min(.35f,a.radius)+.70f)*(Mathf.Min(.35f,a.radius)+.70f));}
    static void Build()
    {
        Guard();if(GameObject.Find(RootName)!=null)throw new InvalidOperationException("Additive gap landscape already exists; no duplicate build");
        if(!File.Exists(Report+"/Audit.json"))throw new InvalidOperationException("Read-only live gap audit required first");var survey=JsonUtility.FromJson<Survey>(File.ReadAllText(Report+"/Audit.json"));
        if(survey==null||survey.scene!="Assets/Scenes/IslandLifeFinal.unity"||survey.cells.Count<1000||survey.clusters.Select(c=>c.region).Distinct().Count()!=6)throw new InvalidOperationException("Reviewed six-region survey required");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();string backup="Backups/GapLandscape-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");
        var before=Snapshot();string navBefore=NavFingerprint();int colliders=Object.FindObjectsByType<Collider>().Length,doors=Object.FindObjectsByType<IssumDoor>().Length,residents=Object.FindObjectsByType<IssumResident>().Length,workers=Object.FindObjectsByType<IslandDistrictWorker>().Length;
        generated.Clear();anchors.Clear();trunks.Clear();carvers.Clear();newCrowns.Clear();newTrunkPoints.Clear();batches.Clear();random=new System.Random(8122617);Setup();Transform root=null;
        try
        {
            Folder(Art);Folder(Art+"/Meshes");
            for(int r=0;r<6;r++)Photo(survey,r,"Before-Annex-"+r,true);Photo(survey,5,"Before-Old-Japan",false);
            root=Node(null,RootName);var record=root.gameObject.AddComponent<IslandGapLandscapeRecord>();record.backup=Path.GetFullPath(backup);record.navigationFingerprint=navBefore;record.originalColliderCount=colliders;record.originalDoorCount=doors;record.originalResidents=residents;record.originalWorkers=workers;
            record.areas=Enumerable.Range(0,6).Select(r=>new IslandGapLandscapeRecord.Area{name=Biomes[r],region=r}).ToArray();var regionRoots=Enumerable.Range(0,6).Select(r=>Node(root,Names[r]+" • "+Biomes[r])).ToArray();
            for(int r=0;r<6;r++)
            {
                File.WriteAllText(Report+"/Building.txt","Building verified garden clusters and sparse trees in "+Names[r]);
                int trees=0;foreach(var cell in survey.cells.Where(c=>c.region==r&&c.clearance>=1.3f).OrderByDescending(c=>c.annex?1:2).ThenByDescending(c=>c.clearance).ThenBy(c=>Mathf.PerlinNoise(c.point.x*.13f+r,c.point.z*.13f)).ToArray())
                {if(trees>=TreeTargets[r])break;if(Tree(regionRoots[r],cell,trees))trees++;}record.areas[r].trees=trees;
                var selected=survey.clusters.Where(c=>c.region==r).OrderByDescending(c=>!c.annex).ThenByDescending(c=>c.cells).ThenBy(c=>Mathf.PerlinNoise(c.point.x*.19f+r,c.point.z*.19f)).Take(PatchTargets[r]).ToList();
                if(survey.cells.Any(c=>c.region==r&&!c.annex)&&!selected.Any(c=>!c.annex))
                {var old=survey.cells.Where(c=>c.region==r&&!c.annex).OrderByDescending(c=>c.clearance).First();if(selected.Count>=PatchTargets[r])selected.RemoveAt(selected.Count-1);selected.Insert(0,new Cluster{point=old.point,region=r,annex=false,cells=1,radius=.65f});}
                int n=0;foreach(var cluster in selected)Patch(regionRoots[r],cluster,n++,record.areas[r]);
            }
            BatchObjects(regionRoots,record);record.anchors=anchors.ToArray();record.treeColliders=trunks.ToArray();record.treeCarvers=carvers.ToArray();record.treeBounds=newCrowns.ToArray();record.originalSurveyPoints=survey.cells.Select(c=>c.point).ToArray();record.originalSurveyRegions=survey.cells.Select(c=>c.region).ToArray();record.originalSurveyAnnex=survey.cells.Select(c=>c.annex).ToArray();
            var rows=new List<string>{"Backup="+Path.GetFullPath(backup),"Only new parent/assets added; no old object, material, terrain, baked NavMesh, house, door, quest/NPC reference changed.","Coverage counts use actual placed anchor centers near original 1.5m survey cells, never large combined mesh AABBs."};
            foreach(var area in record.areas)
            {
                var local=anchors.Where(a=>a.region==area.region).ToArray();area.grass=local.Count(a=>a.kind=="grass");area.flowers=local.Count(a=>a.kind=="flowers");area.bushes=local.Count(a=>a.kind=="bushes");area.stones=local.Count(a=>a.kind=="stones");var cells=survey.cells.Where(c=>c.region==area.region).ToArray();area.surveyCells=cells.Length;area.coveredCells=cells.Count(c=>Covered(c,local));area.originalSurveyCells=cells.Count(c=>!c.annex);area.originalCoveredCells=cells.Count(c=>!c.annex&&Covered(c,local));
                rows.Add("REGION "+area.region+" "+area.name+": patches="+area.patches+", trees="+area.trees+", grass="+area.grass+", flowers="+area.flowers+", bushes="+area.bushes+", stones="+area.stones+", original clear cells near actual anchors="+area.originalCoveredCells+"/"+area.originalSurveyCells+", total clear cells near actual anchors="+area.coveredCells+"/"+area.surveyCells);
                if(area.patches<10||area.grass+area.flowers+area.bushes+area.stones<100)throw new InvalidOperationException("Insufficient safe additions region "+area.region);
            }
            if(trunks.Count>46||carvers.Count!=trunks.Count||root.GetComponentsInChildren<Collider>().Length!=trunks.Count)throw new InvalidOperationException("Unexpected additional scenery collision");
            AssertSnapshot(before);if(NavFingerprint()!=navBefore)throw new InvalidOperationException("Original baked navigation asset changed");
            if(Object.FindObjectsByType<IssumDoor>().Length!=doors||Object.FindObjectsByType<IssumResident>().Length!=residents||Object.FindObjectsByType<IslandDistrictWorker>().Length!=workers)throw new InvalidOperationException("Existing population/door count changed");
            rows.Add("TOTAL patches="+record.areas.Sum(a=>a.patches)+" trees="+trunks.Count+" anchors="+anchors.Count+" spatial/material LOD batches="+record.batches+" new tree colliders/stationary carvers="+carvers.Count+" new cached mesh assets="+generated.Count);rows.Add("PASS original serialized object state and baked navigation fingerprint unchanged. Only new tree trunks have physical colliders and stationary runtime NavMesh carving.");
            for(int r=0;r<6;r++)Photo(survey,r,"After-Annex-"+r,true);Photo(survey,5,"After-Old-Japan",false);
            File.WriteAllText(Report+"/Building.txt","Saving guarded main scene");EditorUtility.SetDirty(record);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene))throw new IOException("Cannot save gap scenery scene");File.WriteAllLines(Report+"/Build.txt",rows);File.Delete(Report+"/Building.txt");
        }
        catch
        {
            if(root!=null)Object.DestroyImmediate(root.gameObject);foreach(var path in generated.AsEnumerable().Reverse())AssetDatabase.DeleteAsset(path);File.Copy(backup+"/IslandLifeFinal.unity",scene.path,true);EditorSceneManager.OpenScene(scene.path);if(File.Exists(Report+"/Building.txt"))File.Delete(Report+"/Building.txt");throw;
        }
        finally{foreach(var model in models.Values.SelectMany(m=>m))if(model.mesh!=null)Object.DestroyImmediate(model.mesh);models.Clear();batches.Clear();}
    }
    static void Photo(Survey survey,int region,string name,bool annex)
    {
        var options=survey.clusters.Where(c=>c.region==region&&c.annex==annex).OrderByDescending(c=>c.cells).ToArray();if(options.Length==0)return;
        var target=options[0].point+Vector3.up*.45f;var eye=target+new Vector3(-6.5f,5.2f,-7.5f);var g=new GameObject("QA transient gap landscape photo"){hideFlags=HideFlags.HideAndDontSave};var camera=g.AddComponent<Camera>();camera.enabled=false;camera.nearClipPlane=.015f;camera.farClipPlane=180;camera.fieldOfView=55;camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));var rt=RenderTexture.GetTemporary(1280,800,24);var prior=RenderTexture.active;Texture2D image=null;
        try{camera.targetTexture=rt;RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=rt});RenderTexture.active=rt;image=new Texture2D(1280,800,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,800),0,0);image.Apply();File.WriteAllBytes(Report+"/"+name+".png",image.EncodeToPNG());}
        finally{if(image!=null)Object.DestroyImmediate(image);RenderTexture.active=prior;camera.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(g);}
    }
}
