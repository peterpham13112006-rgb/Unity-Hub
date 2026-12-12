using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Unity.Collections;
using IslandLife;
using Object=UnityEngine.Object;

// Reuses existing irregular rock models only for the 57 reviewed, exact-name coastal sphere visuals.
// The original SphereColliders, GameObjects, transforms and aged materials remain in place.
[InitializeOnLoad] public static class IslandCoastalRockRefinement
{
    public const string Report="SketchfabReports/CoastalRockRefinement",Art="Assets/IslandLifeFinal/CoastalRockRefinement";
    const string ScenePath="Assets/Scenes/IslandLifeFinal.unity",CoastRoot="Island Life • Coastal Archipelago";
    // The broader scenery inventory also contains two named mining-arch pillars; those stay intact.
    static readonly int[] Reviewed={2,15,26,6,8,0};
    static IslandCoastalRockRefinement(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        string file=Report+"/Action.request";
        if(!File.Exists(file)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        string action=File.ReadAllText(file).Trim();File.Delete(file);Directory.CreateDirectory(Report);
        try{if(action=="Inspect")Inspect();else if(action=="Repair")Repair();else throw new ArgumentException(action);File.WriteAllText(Report+"/Result.txt",action+" OK "+DateTime.Now.ToString("O"));}
        catch(Exception e){File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}
    }
    static void Need(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    static Scene GuardScene()
    {
        var scene=SceneManager.GetActiveScene();
        Need(scene.path==ScenePath&&!scene.isDirty&&!EditorApplication.isPlayingOrWillChangePlaymode,"Need saved original main scene in Edit Mode");return scene;
    }
    static bool InScope(MeshFilter f)=>f!=null&&f.sharedMesh!=null&&f.gameObject.scene.path==ScenePath&&f.name=="Đá ven biển"&&
        f.transform.root.name==CoastRoot&&f.gameObject.activeInHierarchy&&f.GetComponent<MeshRenderer>()!=null&&f.GetComponent<MeshRenderer>().enabled;
    static string Source(MeshFilter f)=>AssetDatabase.GetAssetPath(f.sharedMesh).Replace('\\','/');
    static bool Original(MeshFilter f)=>f.sharedMesh.name=="Sphere"&&Source(f).Contains("unity default resources");
    static MeshFilter[] Rocks()=>Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(InScope).OrderBy(f=>f.transform.position.x).ThenBy(f=>f.transform.position.z).ToArray();
    static string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
    static string Textures(Material m)
    {
        if(m==null)return "NULL";return m.name+" shader="+(m.shader!=null?m.shader.name:"NULL")+" "+
            string.Join(" ",new[]{"_BaseMap","_DetailMap","_BumpMap","_MaskMap"}.Where(m.HasProperty).Select(p=>p+"="+(m.GetTexture(p)!=null)));
    }
    static void Inspect()
    {
        GuardScene();var rocks=Rocks();var rows=new List<string>{"READ ONLY coastal rock source audit "+DateTime.Now.ToString("O"),
            "In-scope enabled/active original coastal rock GameObjects="+rocks.Length+" originalSphere="+rocks.Count(Original)+" refined="+rocks.Count(f=>Source(f).StartsWith(Art+"/Meshes/",StringComparison.Ordinal)),
            "The aged shader may use _DetailMap as its albedo. _BaseMap=False alone is not a missing-texture defect."};
        foreach(var region in rocks.GroupBy(f=>IslandRegionContext.RegionFor(f.GetComponent<MeshRenderer>().bounds.center)))rows.Add("REGION "+region.Key+"="+region.Count());
        foreach(var f in rocks)rows.Add(PathOf(f.transform)+" | source="+Source(f)+" mesh="+f.sharedMesh.name+" vertices="+f.sharedMesh.vertexCount+" world="+f.GetComponent<MeshRenderer>().bounds+" materials="+string.Join(";",f.GetComponent<MeshRenderer>().sharedMaterials.Select(Textures)));
        File.WriteAllLines(Report+"/Inventory.txt",rows);
    }
    static Dictionary<string,string> Fingerprint()
    {
        var result=new Dictionary<string,string>();
        foreach(var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach(var t in root.GetComponentsInChildren<Transform>(true))result.Add("GO"+t.gameObject.GetEntityId(),EditorJsonUtility.ToJson(t.gameObject));
            foreach(var c in root.GetComponentsInChildren<Component>(true))if(c!=null&&!(c is Renderer)&&!(c is MeshFilter))
                result.Add("C"+c.GetEntityId(),EditorJsonUtility.ToJson(c));
        }
        return result;
    }
    static void CheckFingerprint(Dictionary<string,string> before)
    {
        var after=Fingerprint();Need(before.Count==after.Count,"Original non-rendering object/component count changed");
        foreach(var item in before)Need(after.TryGetValue(item.Key,out var value)&&item.Value==value,"Original gameplay/physics/transform data changed: "+item.Key);
    }
    static void Folder(string path)
    {
        if(AssetDatabase.IsValidFolder(path))return;string parent=Path.GetDirectoryName(path).Replace('\\','/');Folder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
    }
    static Mesh ReusedRock(int variant,Bounds desired,List<string> created)
    {
        string asset=Art+"/Meshes/CoastalRock-"+variant+"-InsideSphere.asset";
        float containedRadius=Mathf.Min(desired.extents.x,desired.extents.y,desired.extents.z)*.99f;
        var existing=AssetDatabase.LoadAssetAtPath<Mesh>(asset);if(existing!=null){Need(Vector3.Distance(existing.bounds.center,desired.center)<.0001f&&Vector3.Distance(existing.bounds.size,desired.size)<.0001f,"Cached rock culling bounds differ from reviewed sphere");Need(existing.vertices.All(p=>(p-desired.center).magnitude<=containedRadius+.00001f),"Cached rock geometry leaves the original sphere envelope");return existing;}
        string sourcePath="Assets/Art/Environment/Rocks/Rock_"+variant+".fbx";var source=AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);Need(source!=null,"Missing reused rock "+sourcePath);
        var positions=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();
        foreach(var filter in source.GetComponentsInChildren<MeshFilter>(true))
        {
            var mesh=filter.sharedMesh;Need(mesh!=null,"Reused rock mesh missing");
            // The Editor snapshot API can inspect imported meshes without changing their Read/Write flag.
            using var snapshot=MeshUtility.AcquireReadOnlyMeshData(mesh);var data=snapshot[0];
            using var v=new NativeArray<Vector3>(data.vertexCount,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
            using var n=new NativeArray<Vector3>(data.vertexCount,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
            data.GetVertices(v);Need(data.HasVertexAttribute(VertexAttribute.Normal),"Rock source normals missing");data.GetNormals(n);
            bool hasUV=data.HasVertexAttribute(VertexAttribute.TexCoord0);
            using var u=new NativeArray<Vector2>(hasUV?data.vertexCount:0,Allocator.Temp,NativeArrayOptions.UninitializedMemory);if(hasUV)data.GetUVs(0,u);
            int start=positions.Count;var matrix=filter.transform.localToWorldMatrix;var normalMatrix=matrix.inverse.transpose;
            for(int k=0;k<v.Length;k++)
            {
                var p=matrix.MultiplyPoint3x4(v[k]);var normal=normalMatrix.MultiplyVector(n[k]).normalized;positions.Add(p);normals.Add(normal);
                if(hasUV)uv.Add(u[k]);else uv.Add(Mathf.Abs(normal.y)>.6f?new Vector2(p.x,p.z):Mathf.Abs(normal.x)>.6f?new Vector2(p.z,p.y):new Vector2(p.x,p.y));
            }
            for(int sub=0;sub<data.subMeshCount;sub++)
            {
                var descriptor=data.GetSubMesh(sub);Need(descriptor.topology==MeshTopology.Triangles,"Reused rock submesh is not triangles");
                using var triangles=new NativeArray<int>(descriptor.indexCount,Allocator.Temp,NativeArrayOptions.UninitializedMemory);data.GetIndices(triangles,sub,true);
                for(int k=0;k<triangles.Length;k++)indices.Add(start+triangles[k]);
            }
        }
        Need(positions.Count>20&&indices.Count>60,"Reused rock has no useful geometry");
        var bounds=new Bounds(positions[0],Vector3.zero);foreach(var p in positions)bounds.Encapsulate(p);
        Need(bounds.size.x>.0001f&&bounds.size.y>.0001f&&bounds.size.z>.0001f,"Reused rock is flat/empty");
        var scale=new Vector3(desired.size.x/bounds.size.x,desired.size.y/bounds.size.y,desired.size.z/bounds.size.z);
        var normalScale=new Vector3(1/scale.x,1/scale.y,1/scale.z);
        for(int k=0;k<positions.Count;k++){positions[k]=desired.center+Vector3.Scale(positions[k]-bounds.center,scale);normals[k]=Vector3.Scale(normals[k],normalScale).normalized;}
        // The original rendering AABB alone is not a safe collider envelope: a corner can sit outside
        // the native SphereCollider. Confine the irregular surface to 99% of the reviewed local sphere.
        for(int k=0;k<positions.Count;k++)
        {var offset=positions[k]-desired.center;if(offset.magnitude>containedRadius)positions[k]=desired.center+offset.normalized*containedRadius;}
        var output=new Mesh{name="Coastal rock • reused irregular form "+variant};if(positions.Count>65535)output.indexFormat=IndexFormat.UInt32;
        output.SetVertices(positions);output.SetNormals(normals);output.SetUVs(0,uv);output.SetTriangles(indices,0);output.RecalculateNormals();output.RecalculateTangents();
        // Retain the old conservative culling/LOD envelope; actual irregular geometry may be smaller.
        output.bounds=desired;Need(output.vertices.All(p=>(p-desired.center).magnitude<=containedRadius+.00001f),"Contained rock geometry leaves original sphere");
        AssetDatabase.CreateAsset(output,asset);created.Add(asset);return output;
    }
    static float ValidateNativeCollider(MeshFilter filter)
    {
        var collider=filter.GetComponent<SphereCollider>();Need(collider!=null&&collider.enabled,"Original coastal SphereCollider missing/disabled");
        var lossy=collider.transform.lossyScale;float radius=collider.radius*Mathf.Max(Mathf.Abs(lossy.x),Mathf.Abs(lossy.y),Mathf.Abs(lossy.z));
        Need(radius>.00001f,"Empty native coastal collider");var center=collider.transform.TransformPoint(collider.center);float maximum=0;
        foreach(var vertex in filter.sharedMesh.vertices){float ratio=Vector3.Distance(filter.transform.TransformPoint(vertex),center)/radius;Need(ratio<=1.00001f,"New visual leaves native SphereCollider at "+PathOf(filter.transform)+" ratio="+ratio);maximum=Mathf.Max(maximum,ratio);}
        return maximum;
    }
    static void Repair()
    {
        var scene=GuardScene();Need(File.Exists("SketchfabReports/SceneryInventory/Inventory.txt"),"Reviewed read-only scenery inventory required");var all=Rocks();var original=all.Where(Original).ToArray();
        if(original.Length==0&&all.Length==57&&all.All(f=>Source(f).StartsWith(Art+"/Meshes/",StringComparison.Ordinal))){Inspect();File.WriteAllText(Report+"/Repair.txt","Already refined;57 reviewed exact-name coastal rock visuals retained; two mining-arch pillars untouched.");return;}
        Need(original.Length==57&&all.Length==57,"Exact-name coastal sphere count changed from the reviewed57; inspect before repair");
        for(int region=0;region<6;region++)Need(original.Count(f=>IslandRegionContext.RegionFor(f.GetComponent<MeshRenderer>().bounds.center)==region)==Reviewed[region],"Coastal rock regional selection changed "+region);
        foreach(var f in original)
        {
            Need(f.GetComponent<SphereCollider>()!=null,"Expected original SphereCollider on coastal rock");
            Need(f.GetComponent<MeshRenderer>().sharedMaterials.All(m=>m!=null&&m.shader!=null&&m.shader.isSupported&&
                new[]{"_DetailMap","_BaseMap","_MainTex"}.Any(p=>m.HasProperty(p)&&m.GetTexture(p)!=null)),"Rock material missing its existing albedo/detail texture");
        }
        string backup="Backups/CoastalRockRefinement-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");
        var created=new List<string>();var lines=new List<string>{"Backup="+Path.GetFullPath(backup),"Scope:57 exact active original 'Đá ven biển' sphere MeshFilters only. The two 'Trụ đá tự nhiên' mining-arch pillars in the broader inventory are excluded. ReusedRock_1..5; no downloads, imported-source edits, paid tools or additional colliders.","Transforms, original conservative culling bounds and aged-material arrays retained. Actual irregular silhouettes can be smaller: vertices are confined to99% local sphere and individually checked against the native world SphereCollider. Existing _DetailMap albedo is valid, even where _BaseMap is empty."};
        try
        {
            var photo=original.Where(f=>IslandRegionContext.RegionFor(f.GetComponent<MeshRenderer>().bounds.center)==1).OrderBy(f=>Mathf.Abs(f.transform.position.x+75)+Mathf.Abs(f.transform.position.z-65)).First();
            Photo(photo.GetComponent<MeshRenderer>().bounds,"Forest-rock-before");var before=Fingerprint();Folder(Art+"/Meshes");float maximumColliderRatio=0;
            for(int i=0;i<original.Length;i++)
            {
                var filter=original[i];var renderer=filter.GetComponent<MeshRenderer>();var bounds=renderer.bounds;var materials=renderer.sharedMaterials.ToArray();int variant=i%5+1;
                filter.sharedMesh=ReusedRock(variant,filter.sharedMesh.bounds,created);EditorUtility.SetDirty(filter);
                float colliderRatio=ValidateNativeCollider(filter);maximumColliderRatio=Mathf.Max(maximumColliderRatio,colliderRatio);
                if(PrefabUtility.IsPartOfPrefabInstance(filter))PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                Need(renderer.sharedMaterials.SequenceEqual(materials),"Rock renderer material references changed");
                Need(Vector3.Distance(renderer.bounds.center,bounds.center)<.0002f&&Vector3.Distance(renderer.bounds.size,bounds.size)<.0003f,"Coastal conservative culling world bounds changed");
                lines.Add("ROCK region="+IslandRegionContext.RegionFor(bounds.center)+" variant="+variant+" vertices="+filter.sharedMesh.vertexCount+" nativeColliderMaxVertexRadiusRatio="+colliderRatio.ToString("F5")+" "+PathOf(filter.transform));
            }
            Photo(photo.GetComponent<MeshRenderer>().bounds,"Forest-rock-after");CheckFingerprint(before);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene),"Unable to save refined coast");
            lines.Add("TOTAL57 exact-name coastal sphere visuals ->5 cached irregular rock meshes;57 SphereColliders unchanged; two mining-arch pillars untouched; original renderer materials and conservative culling envelopes unchanged; actual vertices inside native colliders. Maximum vertex/worldCollider radius ratio="+maximumColliderRatio.ToString("F5"));
            lines.Add("PASS every original GameObject/non-rendering component ID/serialized field unchanged, including transforms/active flags/colliders/LODGroups/NPC/jobs/quests/doors/navigation.");
            File.WriteAllLines(Report+"/Repair.txt",lines);Inspect();
        }
        catch{EditorSceneManager.OpenScene(scene.path);foreach(var path in created.AsEnumerable().Reverse())AssetDatabase.DeleteAsset(path);throw;}
    }
    static void Photo(Bounds bounds,string name)
    {
        var target=bounds.center;float radius=Mathf.Max(.32f,bounds.extents.magnitude);
        var eye=target+new Vector3(-1.35f,.95f,-1.75f).normalized*radius*3.3f;
        var node=new GameObject("QA transient coastal rock camera"){hideFlags=HideFlags.HideAndDontSave};var camera=node.AddComponent<Camera>();camera.enabled=false;camera.nearClipPlane=.01f;camera.farClipPlane=110;camera.fieldOfView=43;camera.allowHDR=false;camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
        var render=RenderTexture.GetTemporary(1280,800,24);var prior=RenderTexture.active;Texture2D pixels=null;
        try{camera.targetTexture=render;RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=render});RenderTexture.active=render;pixels=new Texture2D(1280,800,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,1280,800),0,0);pixels.Apply();File.WriteAllBytes(Report+"/"+name+".png",pixels.EncodeToPNG());}
        finally{if(pixels!=null)Object.DestroyImmediate(pixels);RenderTexture.active=prior;camera.targetTexture=null;RenderTexture.ReleaseTemporary(render);Object.DestroyImmediate(node);}
    }
}
