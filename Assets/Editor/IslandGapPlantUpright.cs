using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using IslandLife;
using Object=UnityEngine.Object;

// A targeted replacement for the new flower/bush render batches. Existing cached meshes remain intact.
[InitializeOnLoad] public static class IslandGapPlantUpright
{
    const string Report="SketchfabReports/GapLandscape",Version="root-rotation-only-v1";
    const string Ivory="Assets/IslandLifeFinal/ReferenceGround/Materials/Flowers-Ivory.mat",Foliage="Assets/Art/Materials/M_Bush_Foliage.mat";
    const string Bush="Assets/Art/Vegetation/Bushes/Bush_Small.fbx";
    static string Flower(int i)=>"Assets/Art/Vegetation/Plants/Flower_"+i+"_Clump.fbx";
    static readonly string[] Sources=Enumerable.Range(1,5).Select(Flower).Concat(new[]{Bush}).ToArray();
    static IslandGapPlantUpright(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        string request=Report+"/PlantUpright.request";
        if(!File.Exists(request)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        string action;
        try{action=File.ReadAllText(request).Trim();File.Delete(request);}
        catch(IOException){return;} // A request writer may still hold its handle; retry on the next editor update.
        try{if(action=="Preview")Preview();else if(action=="Apply")Apply();else if(action=="Rollback")Rollback();else throw new Exception("Unknown plant repair action "+action);File.WriteAllText(Report+"/PlantUprightResult.txt",action+" OK "+DateTime.Now);}
        catch(Exception e){File.WriteAllText(Report+"/PlantUprightFailure.txt",e.ToString());Debug.LogException(e);}
    }
    static void Guard()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode||scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty)throw new Exception("Need clean saved main scene in Edit Mode");
    }
    // Only these six incorrectly authored Y-up sources lose their embedded root rotation.
    // In particular SurvivalGrass/EastMeadowGrass keep their required imported Z-up conversion.
    public static Matrix4x4 CorrectedSourceMatrix(string path,Transform root,Transform filter)
    {
        if(!Sources.Contains(path))return filter.localToWorldMatrix;
        return Matrix4x4.TRS(root.localPosition,Quaternion.identity,root.localScale)*root.worldToLocalMatrix*filter.localToWorldMatrix;
    }
    sealed class Part { public Mesh mesh;public string materialName; }
    sealed class Geometry
    {
        readonly List<Vector3> v=new(),n=new();readonly List<Vector2> uv=new();readonly List<Color> colors=new();readonly List<int> t=new();
        public void Add(Mesh source,Vector3 point,Quaternion rotation,float height,Matrix4x4 inverse)
        {
            int start=v.Count;var sv=source.vertices;var sn=source.normals;var su=source.uv;
            for(int i=0;i<sv.Length;i++){v.Add(inverse.MultiplyPoint3x4(point+rotation*(sv[i]*height)));n.Add(inverse.MultiplyVector(rotation*(sn.Length==sv.Length?sn[i]:Vector3.up)).normalized);uv.Add(su.Length==sv.Length?su[i]:Vector2.zero);colors.Add(Color.white);}
            foreach(int id in source.triangles)t.Add(start+id);
        }
        public Mesh Mesh(string name)
        {
            if(v.Count==0)throw new Exception("Replacement geometry is empty: "+name);
            var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(t,0);mesh.RecalculateBounds();mesh.RecalculateTangents();return mesh;
        }
    }
    sealed class Batch
    {
        public string key;public LODGroup group;public MeshFilter near,far;public Mesh oldNear,oldFar,newNear,newFar;
        public Geometry nearGeo=new(),farGeo=new();public int count;
    }
    sealed class Plan:IDisposable
    {
        public IslandGapLandscapeRecord record;public List<Batch> batches=new();public Dictionary<string,List<Part>> sources=new();public List<string> proof=new();public string stamp;public int flowers,bushes;public float maxRadiusRatio;
        public void Dispose(){foreach(var part in sources.Values.SelectMany(p=>p))if(part.mesh!=null)Object.DestroyImmediate(part.mesh);foreach(var b in batches){if(b.newNear!=null&&!AssetDatabase.Contains(b.newNear))Object.DestroyImmediate(b.newNear);if(b.newFar!=null&&!AssetDatabase.Contains(b.newFar))Object.DestroyImmediate(b.newFar);}}
    }
    static List<Part> Parts(string path,bool corrected)
    {
        var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(root==null)throw new Exception("Missing source "+path);
        var result=new List<Part>();var all=new List<CombineInstance>();
        Matrix4x4 Matrix(MeshFilter f)=>corrected?CorrectedSourceMatrix(path,root.transform,f.transform):f.transform.localToWorldMatrix;
        foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))if(f.sharedMesh!=null)for(int s=0;s<f.sharedMesh.subMeshCount;s++)all.Add(new CombineInstance{mesh=f.sharedMesh,subMeshIndex=s,transform=Matrix(f)});
        var merged=new Mesh{indexFormat=IndexFormat.UInt32};merged.CombineMeshes(all.ToArray(),true,true);var bounds=merged.bounds;Object.DestroyImmediate(merged);
        if(bounds.size.y<.0001f)throw new Exception("Invalid source height "+path);
        foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var renderer=f.GetComponent<MeshRenderer>();if(f.sharedMesh==null||renderer==null)continue;
            for(int s=0;s<f.sharedMesh.subMeshCount;s++)
            {
                var mesh=new Mesh{indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(new[]{new CombineInstance{mesh=f.sharedMesh,subMeshIndex=s,transform=Matrix(f)}},true,true);
                var vertices=mesh.vertices;for(int i=0;i<vertices.Length;i++)vertices[i]=(vertices[i]-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z))/bounds.size.y;mesh.vertices=vertices;mesh.RecalculateBounds();
                result.Add(new Part{mesh=mesh,materialName=s<renderer.sharedMaterials.Length&&renderer.sharedMaterials[s]!=null?renderer.sharedMaterials[s].name:renderer.name});
            }
        }
        return result;
    }
    static Material MaterialFor(Part part,bool flower)
    {
        string n=part.materialName.ToLowerInvariant();bool green=n.Contains("green")||n.Contains("leaf")||n.Contains("stem")||n.Contains("grass")||n.Contains("foliage")||n.Contains("bush")&&!n.Contains("flower");
        string path=flower&&!green?Ivory:Foliage;return AssetDatabase.LoadAssetAtPath<Material>(path)??throw new Exception("Missing material "+path);
    }
    static string Key(int region,Vector2Int cell,Material material)=>region+"|"+cell.x+"|"+cell.y+"|"+AssetDatabase.GetAssetPath(material);
    static uint Stable(int index,Vector3 p)
    {
        unchecked{uint h=2166136261;h=(h^(uint)index)*16777619;h=(h^(uint)Mathf.RoundToInt(p.x*1000))*16777619;h=(h^(uint)Mathf.RoundToInt(p.y*1000))*16777619;return(h^(uint)Mathf.RoundToInt(p.z*1000))*16777619;}
    }
    static string Hash(string path){using(var h=SHA256.Create())using(var stream=File.OpenRead(path))return BitConverter.ToString(h.ComputeHash(stream)).Replace("-","");}
    static string TextHash(string text){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text))).Replace("-","");}
    static Plan Generate()
    {
        Guard();var plan=new Plan();
        try
        {
            plan.record=Object.FindAnyObjectByType<IslandGapLandscapeRecord>();if(plan.record==null||plan.record.anchors.Length<4000||plan.record.areas.Length!=6)throw new Exception("Expected audited additive landscape record");
            if(plan.record.navigationFingerprint!=IslandGapLandscapePass.NavFingerprint())throw new Exception("Baked navigation differs from audited record");
            var byKey=new Dictionary<string,Batch>();
            for(int region=0;region<6;region++)
            {
                var regionRoot=plan.record.transform.GetChild(region);
                foreach(var group in regionRoot.GetComponentsInChildren<LODGroup>(true))
                {
                    var filters=group.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.sharedMesh!=null&&AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith(IslandGapLandscapePass.Art+"/Meshes/",StringComparison.Ordinal)).ToArray();if(filters.Length==0)continue;
                    var renderer=filters[0].GetComponent<MeshRenderer>();string materialPath=renderer!=null?AssetDatabase.GetAssetPath(renderer.sharedMaterial):"";if(materialPath!=Ivory&&materialPath!=Foliage)continue;
                    if(filters.Length!=2||filters.Any(f=>f.GetComponent<MeshRenderer>().sharedMaterial!=renderer.sharedMaterial))throw new Exception("Unexpected target LOD structure "+group.name);
                    var cell=Regex.Match(group.name,@"\((-?\d+),\s*(-?\d+)\)");if(!cell.Success)throw new Exception("Cannot read existing spatial cell "+group.name);
                    var near=filters.Single(f=>f.name=="Gần");var far=filters.Single(f=>f.name=="Xa");
                    var batch=new Batch{key=Key(region,new Vector2Int(int.Parse(cell.Groups[1].Value),int.Parse(cell.Groups[2].Value)),renderer.sharedMaterial),group=group,near=near,far=far,oldNear=near.sharedMesh,oldFar=far.sharedMesh};
                    byKey.Add(batch.key,batch);plan.batches.Add(batch);
                }
            }
            if(plan.batches.Count==0)throw new Exception("No affected batches found");
            foreach(string source in Sources)plan.sources[source]=Parts(source,true);
            plan.proof.Add("anchorIndex,kind,region,source,height,auditedRadius,maxHorizontalRadius,radiusRatio,normalY");
            for(int index=0;index<plan.record.anchors.Length;index++)
            {
                var anchor=plan.record.anchors[index];bool flower=anchor.kind=="flowers";if(!flower&&anchor.kind!="bushes")continue;
                uint stable=Stable(index,anchor.point);string source=flower?Flower((int)(stable%5)+1):Bush;var parts=plan.sources[source];
                var rotation=Quaternion.FromToRotation(Vector3.up,anchor.normal)*Quaternion.Euler(0,(stable>>8)%36000*.01f,0);float radius=0;
                foreach(var part in parts)foreach(var v in part.mesh.vertices){var d=rotation*(v*anchor.height);radius=Mathf.Max(radius,new Vector2(d.x,d.z).magnitude);}
                if(radius>anchor.radius+.00001f)throw new Exception("Corrected source exceeds original audited footprint at anchor "+index+": "+radius+" > "+anchor.radius);
                float ratio=radius/anchor.radius;plan.maxRadiusRatio=Mathf.Max(plan.maxRadiusRatio,ratio);plan.proof.Add(index+","+anchor.kind+","+anchor.region+","+source+","+anchor.height.ToString("R")+","+anchor.radius.ToString("R")+","+radius.ToString("R")+","+ratio.ToString("R")+","+anchor.normal.y.ToString("R"));
                var cell=new Vector2Int(Mathf.FloorToInt(anchor.point.x/8),Mathf.FloorToInt(anchor.point.z/8));
                foreach(var part in parts)
                {
                    string key=Key(anchor.region,cell,MaterialFor(part,flower));if(!byKey.TryGetValue(key,out var batch))throw new Exception("Corrected part has no existing material/cell batch: "+key);
                    batch.nearGeo.Add(part.mesh,anchor.point-Vector3.up*.003f,rotation,anchor.height,batch.near.transform.worldToLocalMatrix);
                    if(batch.count++%3==0)batch.farGeo.Add(part.mesh,anchor.point-Vector3.up*.003f,rotation,anchor.height,batch.far.transform.worldToLocalMatrix);
                }
                if(flower)plan.flowers++;else plan.bushes++;
            }
            foreach(var batch in plan.batches){batch.newNear=batch.nearGeo.Mesh("Upright-"+batch.oldNear.name);batch.newFar=batch.farGeo.Mesh("Upright-"+batch.oldFar.name);}
            var stamp=new List<string>{Version,Hash(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path),EditorJsonUtility.ToJson(plan.record),IslandGapLandscapePass.NavFingerprint()};
            foreach(string source in Sources)stamp.Add(source+"|"+Hash(source)+"|"+Hash(source+".meta"));
            foreach(var b in plan.batches.OrderBy(b=>b.key)){stamp.Add(b.key+"|"+Hash(AssetDatabase.GetAssetPath(b.oldNear))+"|"+Hash(AssetDatabase.GetAssetPath(b.oldFar)));}
            plan.stamp=TextHash(string.Join("\n",stamp));return plan;
        }
        catch{plan.Dispose();throw;}
    }
    static void RenderComparison(string path,List<Part> after)
    {
        var before=Parts(path,false);var preview=new PreviewRenderUtility();var root=new GameObject("Transient plant orientation comparison"){hideFlags=HideFlags.HideAndDontSave};
        try
        {
            for(int side=0;side<2;side++)foreach(var part in side==0?before:after)
            {
                var node=new GameObject(side==0?"Before":"Corrected");node.transform.SetParent(root.transform,false);node.transform.localPosition=new Vector3(side==0?-.78f:.78f,0,0);node.transform.localScale=Vector3.one*.85f;
                node.AddComponent<MeshFilter>().sharedMesh=part.mesh;node.AddComponent<MeshRenderer>().sharedMaterial=MaterialFor(part,path!=Bush);
            }
            preview.AddSingleGO(root);preview.camera.clearFlags=CameraClearFlags.SolidColor;preview.camera.backgroundColor=new Color(.11f,.15f,.18f);preview.camera.fieldOfView=38;preview.camera.nearClipPlane=.01f;preview.camera.farClipPlane=20;
            preview.camera.transform.SetPositionAndRotation(new Vector3(0,1.55f,-4.7f),Quaternion.LookRotation(new Vector3(0,.40f,0)-new Vector3(0,1.55f,-4.7f)));
            preview.lights[0].intensity=1.5f;preview.lights[0].transform.rotation=Quaternion.Euler(40,30,0);preview.lights[1].intensity=.8f;
            preview.BeginStaticPreview(new Rect(0,0,1100,600));preview.Render(true);var image=preview.EndStaticPreview();try{File.WriteAllBytes(Report+"/PlantUpright-"+Path.GetFileNameWithoutExtension(path)+".png",image.EncodeToPNG());}finally{Object.DestroyImmediate(image);}
        }
        finally{preview.Cleanup();if(root!=null)Object.DestroyImmediate(root);foreach(var part in before)Object.DestroyImmediate(part.mesh);}
    }
    public static void Preview()
    {
        Guard();Directory.CreateDirectory(Report);using(var plan=Generate())
        {
            foreach(string source in Sources)RenderComparison(source,plan.sources[source]);
            Guard();File.WriteAllLines(Report+"/PlantUprightBounds.csv",plan.proof);
            File.WriteAllLines(Report+"/PlantUprightPreview.txt",new[]{"READ ONLY orientation preview: before LEFT, corrected RIGHT; exact source geometry/materials used by replacement batches.","Stamp="+plan.stamp,"Flowers="+plan.flowers+" Bushes="+plan.bushes+" Existing affected LOD groups="+plan.batches.Count+" Replacement mesh assets="+plan.batches.Count*2,"All corrected anchor geometry fits original audited radius. Maximum radius/original radius="+plan.maxRadiusRatio.ToString("R"),"Only six explicitly allowlisted root rotations removed; custom grass/rocks/trees are excluded.","Existing main-scene objects and assets were not modified. Apply is a separate explicit action."});
            File.WriteAllText(Report+"/PlantUprightPreview.stamp",plan.stamp);
        }
    }
    static Dictionary<Object,string> Snapshot(HashSet<Object> excluded)
    {
        var result=new Dictionary<Object,string>();foreach(var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {foreach(var t in root.GetComponentsInChildren<Transform>(true))result.Add(t.gameObject,EditorJsonUtility.ToJson(t.gameObject));foreach(var c in root.GetComponentsInChildren<Component>(true))if(c!=null&&!excluded.Contains(c)&&!(c is Renderer&&c.GetComponent<TextMesh>()!=null))result.Add(c,EditorJsonUtility.ToJson(c));}return result;
    }
    static void AssertSnapshot(Dictionary<Object,string> snapshot)
    {foreach(var item in snapshot)if(item.Key==null||EditorJsonUtility.ToJson(item.Key)!=item.Value)throw new Exception("Protected serialized scene object changed: "+(item.Key!=null?item.Key.name+"/"+item.Key.GetType().Name:"destroyed"));}
    static void Folder(string path)
    {if(AssetDatabase.IsValidFolder(path))return;var parent=Path.GetDirectoryName(path).Replace('\\','/');Folder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(path));}
    public static void Apply()
    {
        Guard();using(var plan=Generate())
        {
            string stampFile=Report+"/PlantUprightPreview.stamp";if(!File.Exists(stampFile)||File.ReadAllText(stampFile).Trim()!=plan.stamp)throw new Exception("Matching reviewed preview required before Apply; scene/source/old mesh state changed");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();string serial=DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"),backup="Backups/GapPlantUpright-"+serial,folder=IslandGapLandscapePass.Art+"/PlantUpright-"+serial;
            Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");File.Copy(scene.path+".meta",backup+"/IslandLifeFinal.unity.meta");
            var excluded=new HashSet<Object>(plan.batches.SelectMany(b=>new Object[]{b.near,b.far,b.group}));var snapshot=Snapshot(excluded);string navBefore=IslandGapLandscapePass.NavFingerprint();var oldLod=plan.batches.ToDictionary(b=>b.group,b=>EditorJsonUtility.ToJson(b.group));var created=new List<string>();
            try
            {
                foreach(string oldPath in plan.batches.SelectMany(b=>new[]{AssetDatabase.GetAssetPath(b.oldNear),AssetDatabase.GetAssetPath(b.oldFar)}).Distinct()){string copy=backup+"/OldMeshes/"+Path.GetFileName(oldPath);Directory.CreateDirectory(Path.GetDirectoryName(copy));File.Copy(oldPath,copy);File.Copy(oldPath+".meta",copy+".meta");}
                Folder(folder);int index=0;
                foreach(var batch in plan.batches)
                {
                    string near=folder+"/Upright-"+index+"-0.asset",far=folder+"/Upright-"+index+"-1.asset";AssetDatabase.CreateAsset(batch.newNear,near);created.Add(near);AssetDatabase.CreateAsset(batch.newFar,far);created.Add(far);
                    batch.near.sharedMesh=batch.newNear;batch.far.sharedMesh=batch.newFar;batch.group.RecalculateBounds();EditorUtility.SetDirty(batch.near);EditorUtility.SetDirty(batch.far);EditorUtility.SetDirty(batch.group);index++;
                }
                AssertSnapshot(snapshot);if(IslandGapLandscapePass.NavFingerprint()!=navBefore)throw new Exception("Baked navigation asset changed");
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene))throw new IOException("Failed saving corrected plant scene");
                var lines=new List<string>{"Stamp="+plan.stamp,"Backup="+Path.GetFullPath(backup),"NewFolder="+folder,"SceneAfterHash="+Hash(scene.path),"PASS all protected scene components byte-equivalent in EditorJsonUtility; only affected MeshFilter refs/LOD bounds changed.","PASS original anchor record, trees/colliders/carvers, grass/rocks, materials, homes/NPC/quest objects, baked navigation unchanged.","Flowers="+plan.flowers+" Bushes="+plan.bushes+" ReplacedGroups="+plan.batches.Count+" NewMeshAssets="+created.Count+" MaxRadiusRatio="+plan.maxRadiusRatio.ToString("R")};
                File.WriteAllLines(Report+"/PlantUprightApply.txt",lines);File.WriteAllLines(backup+"/Apply.txt",lines);File.Delete(stampFile);
            }
            catch
            {
                foreach(var b in plan.batches){b.near.sharedMesh=b.oldNear;b.far.sharedMesh=b.oldFar;EditorJsonUtility.FromJsonOverwrite(oldLod[b.group],b.group);}
                foreach(string path in created.AsEnumerable().Reverse())AssetDatabase.DeleteAsset(path);if(AssetDatabase.IsValidFolder(folder))AssetDatabase.DeleteAsset(folder);File.Copy(backup+"/IslandLifeFinal.unity",scene.path,true);EditorSceneManager.OpenScene(scene.path);throw;
            }
        }
    }
    public static void Rollback()
    {
        Guard();string report=Report+"/PlantUprightApply.txt";if(!File.Exists(report))throw new Exception("No recorded plant repair to roll back");var lines=File.ReadAllLines(report);
        string Value(string key)=>lines.Single(s=>s.StartsWith(key+"=",StringComparison.Ordinal)).Substring(key.Length+1);
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(Hash(scene.path)!=Value("SceneAfterHash"))throw new Exception("Scene has changed since repair; refusing automatic rollback");string backup=Value("Backup"),folder=Value("NewFolder");
        if(!folder.StartsWith(IslandGapLandscapePass.Art+"/PlantUpright-",StringComparison.Ordinal)||!File.Exists(backup+"/IslandLifeFinal.unity"))throw new Exception("Invalid rollback record");
        File.Copy(backup+"/IslandLifeFinal.unity",scene.path,true);EditorSceneManager.OpenScene(scene.path);if(AssetDatabase.IsValidFolder(folder))AssetDatabase.DeleteAsset(folder);File.WriteAllText(Report+"/PlantUprightRollback.txt","Restored exact pre-repair scene; old cache assets were never overwritten. "+DateTime.Now);
    }
}
