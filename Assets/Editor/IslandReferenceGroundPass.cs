using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class IslandReferenceGroundPass
{
    public const string Report="SketchfabReports/ReferenceGround";
    public const string Art="Assets/IslandLifeFinal/ReferenceGround";
    public const string Root="Island Life • Mặt đất tham chiếu • Vọng Triều";
    static IslandReferenceGroundPass(){EditorApplication.update+=Requested;}
    static void Requested(){
        if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(Report+"/Action.request"))return;
        string action;try{action=File.ReadAllText(Report+"/Action.request").Trim();File.Delete(Report+"/Action.request");}catch(IOException){return;}
        try{if(action=="Survey")Survey();else if(action=="Before")ReferenceGroundCheck.Run(false);else if(action=="Build")Build();else if(action=="After")ReferenceGroundCheck.Run(true);else if(action=="Materials")RefreshMaterials();else if(action=="EastSurvey")EastSurvey();}
        catch(Exception ex){File.WriteAllText(Report+"/Failure.txt",ex.ToString());Debug.LogException(ex);}
    }
    [Serializable]public class Sample{public Vector3 p;public bool valid;}
    [Serializable]public class Data{public int nx=69,nz=69;public Vector3 origin=new Vector3(-23,0,-23);public float step=.25f;public Sample[] samples;public Vector3 cabin;public List<string> objects=new();}
    static MeshCollider[] Floors()=>Object.FindObjectsByType<MeshCollider>().Where(c=>c.sharedMesh!=null&&(c.sharedMesh.name.StartsWith("Coastline ")||c.sharedMesh.name.StartsWith("mff_island_")||c.name=="Issum • Đảo chính"||c.name=="Plane")).ToArray();
    static bool Ground(MeshCollider[] floors,Vector3 at,out Vector3 p){p=default;float top=-100;
        foreach(var c in floors)if(c.Raycast(new Ray(new Vector3(at.x,70,at.z),Vector3.down),out var hit,100)&&hit.normal.y>.65f&&hit.point.y>5.2f&&hit.point.y<18&&hit.point.y>top){top=hit.point.y;p=hit.point;}
        return top>-99;
    }
    public static void Survey(){
        if(SceneManager.GetActiveScene().name!="IslandLifeFinal")throw new Exception("Cần scene IslandLifeFinal đang mở.");
        Directory.CreateDirectory(Report);var floors=Floors();Physics.SyncTransforms();var d=new Data();d.samples=new Sample[d.nx*d.nz];
        d.cabin=GameObject.Find("Nhà Gỗ Vọng Triều").transform.position;
        for(int z=0;z<d.nz;z++)for(int x=0;x<d.nx;x++){var at=d.origin+new Vector3(x*d.step,0,z*d.step);bool ok=Ground(floors,at,out var p);d.samples[z*d.nx+x]=new Sample{p=ok?p:at,valid=ok};}
        foreach(var r in Object.FindObjectsByType<Renderer>()){var b=r.bounds;if(b.max.x< -24||b.min.x> -4||b.max.z< -24||b.min.z> -4||b.min.y>18)continue;d.objects.Add(r.name+" | "+b.center+" | "+b.size+" | "+string.Join(",",r.sharedMaterials.Where(m=>m!=null).Select(AssetDatabase.GetAssetPath)));}
        File.WriteAllText(Report+"/SurfaceSurvey.json",JsonUtility.ToJson(d));
        File.WriteAllLines(Report+"/Survey.txt",new[]{"SceneDirty="+SceneManager.GetActiveScene().isDirty,"Floors="+floors.Length,"Cabin="+d.cabin,"Valid="+d.samples.Count(s=>s.valid)}.Concat(d.objects));
    }
    static void EastSurvey(){
        var d=new Data{nx=73,nz=65,origin=new Vector3(48,0,-25),step=.5f};d.samples=new Sample[d.nx*d.nz];var floors=Floors();Physics.SyncTransforms();
        for(int z=0;z<d.nz;z++)for(int x=0;x<d.nx;x++){var at=d.origin+new Vector3(x*.5f,0,z*.5f);var p=new Vector3(at.x,2.5f,at.z);float max=-100;foreach(var floor in floors)if(floor.Raycast(new Ray(new Vector3(at.x,70,at.z),Vector3.down),out var hit,100)&&hit.point.y>max){p=hit.point;max=p.y;}d.samples[z*d.nx+x]=new Sample{p=p,valid=p.y>5.3f};}
        foreach(var r in Object.FindObjectsByType<Renderer>()){var b=r.bounds;if(b.max.x<48||b.min.x>84||b.max.z< -25||b.min.z>7||b.min.y>20)continue;d.objects.Add(r.name+" | "+b.center+" | "+b.size);}
        File.WriteAllText(Report+"/EastSurvey.json",JsonUtility.ToJson(d));File.WriteAllLines(Report+"/EastObjects.txt",d.objects);
    }
    public static void LoadAndSurveyEast(){
        EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");EastSurvey();
    }
    static readonly Vector2[][] Routes={new[]{new Vector2(-10,-6.4f),new Vector2(-13,-6.5f),new Vector2(-16.6f,-7.1f),new Vector2(-18.2f,-10.3f),new Vector2(-16.73f,-10.66f)},new[]{new Vector2(-18.2f,-10.3f),new Vector2(-18.4f,-14),new Vector2(-16.2f,-17.8f),new Vector2(-12.8f,-17.03f)}};
    public static float RouteDistance(Vector3 p){float best=999;var at=new Vector2(p.x,p.z);foreach(var route in Routes)for(int i=1;i<route.Length;i++){var a=route[i-1];var delta=route[i]-a;float t=Mathf.Clamp01(Vector2.Dot(at-a,delta)/delta.sqrMagnitude);best=Mathf.Min(best,Vector2.Distance(at,a+delta*t));}return best;}
    static Material Mat(string name,Color tint){string path=Art+"/Materials/"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}m.SetColor("_BaseColor",tint);m.SetFloat("_Smoothness",.13f);m.enableInstancing=true;return m;}
    static Bounds BoundsOf(GameObject go){var rs=go.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}
    static void RefreshMaterials(){
        var material=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/ReferenceGround.mat");var report=new List<string>();
        foreach(var item in new[]{("_SoilTex",Art+"/Textures/forest_ground_04_Diffuse_1k.jpg"),("_SoilNormal",Art+"/Textures/forest_ground_04_nor_gl_1k.jpg"),("_RoughTex",Art+"/Textures/forest_ground_04_Rough_1k.jpg"),("_AOTex",Art+"/Textures/forest_ground_04_AO_1k.jpg"),("_GrassTex","Assets/Art/Textures/Terrain/Terrain_TropicalGrass_Albedo.png"),("_GrassNormal","Assets/Art/Textures/Terrain/Terrain_TropicalGrass_Normal.png")}){
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(item.Item2);if(texture==null)throw new Exception("Không tải được texture "+item.Item2);material.SetTexture(item.Item1,texture);report.Add(item.Item1+"="+texture.name);
        }
        material.SetColor("_GrassTint",new Color(.48f,.62f,.36f,1));
        EditorUtility.SetDirty(material);AssetDatabase.SaveAssets();File.WriteAllLines(Report+"/TextureBindings.txt",report);
        // URP tự thêm metadata mặc định khi xem đèn cũ. Chỉ bỏ đúng năm component không có ở mốc trước lượt.
        var autoLights=new HashSet<ulong>{707558378UL,878176830UL,949632265UL,1613638029UL,1782409778UL};
        foreach(var light in Object.FindObjectsByType<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>(FindObjectsInactive.Include))
            if(autoLights.Contains(GlobalObjectId.GetGlobalObjectIdSlow(light.gameObject).targetObjectId))Object.DestroyImmediate(light);
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());ReferenceGroundCheck.Run(true);
    }
    public static void Build(){
        var scene=SceneManager.GetActiveScene();var partial=GameObject.Find(Root);if(partial!=null&&!File.Exists(Report+"/Build.txt")){Object.DestroyImmediate(partial);EditorSceneManager.SaveScene(scene);}
        if(scene.name!="IslandLifeFinal"||scene.isDirty)throw new Exception("Cần IslandLifeFinal đã lưu, không ghi đè thay đổi chưa lưu.");
        if(GameObject.Find(Root)!=null)throw new Exception("Khu tham chiếu đã tồn tại, không tạo trùng.");
        string backup="Backups/ReferenceGround-before-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");File.Copy(scene.path+".meta",backup+"/IslandLifeFinal.unity.meta");if(!File.Exists(Report+"/BackupPath.txt"))File.WriteAllText(Report+"/BackupPath.txt",Path.GetFullPath(backup));
        Directory.CreateDirectory(Art+"/Materials");Directory.CreateDirectory(Art+"/Meshes");Directory.CreateDirectory(Art+"/Prefabs");AssetDatabase.Refresh();
        foreach(string map in new[]{"Diffuse","nor_gl","Rough","AO"}){var importer=(TextureImporter)AssetImporter.GetAtPath(Art+"/Textures/forest_ground_04_"+map+"_1k.jpg");importer.sRGBTexture=map=="Diffuse";importer.textureType=map=="nor_gl"?TextureImporterType.NormalMap:TextureImporterType.Default;importer.wrapMode=TextureWrapMode.Repeat;importer.maxTextureSize=1024;importer.anisoLevel=4;importer.SaveAndReimport();}
        var shader=Shader.Find("IslandLife/Reference Ground PBR");if(shader==null||ShaderUtil.ShaderHasError(shader))throw new Exception("Shader mặt đất chưa hợp lệ.");
        var soil=new Material(shader);AssetDatabase.CreateAsset(soil,Art+"/Materials/ReferenceGround.mat");
        foreach(var pair in new[]{("_SoilTex","Diffuse"),("_SoilNormal","nor_gl"),("_RoughTex","Rough"),("_AOTex","AO")})soil.SetTexture(pair.Item1,AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/Textures/forest_ground_04_"+pair.Item2+"_1k.jpg"));
        soil.SetTexture("_GrassTex",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_TropicalGrass_Albedo.png"));soil.SetTexture("_GrassNormal",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_TropicalGrass_Normal.png"));soil.SetFloat("_Tiling",1.7f);
        var root=new GameObject(Root).transform;var model=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/VongTrieuReferenceSurface.fbx");var surface=(GameObject)PrefabUtility.InstantiatePrefab(model,root);surface.name="Lớp đất và cỏ • giữ nguyên collider gốc";
        var b=BoundsOf(surface);if(Vector2.Distance(new Vector2(b.center.x,b.center.z),new Vector2(-14.5f,-14.5f))>.3f||b.min.y<5)throw new Exception("Sai tọa độ FBX mặt đất: "+b);
        foreach(var r in surface.GetComponentsInChildren<Renderer>()){r.sharedMaterial=soil;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;}
        var floors=Floors();Physics.SyncTransforms();var rng=new System.Random(281126);var bins=new Dictionary<Material,List<CombineInstance>>();
        var grassMats=new[]{Mat("Grass-Olive",new Color(.34f,.43f,.12f)),Mat("Grass-Sunlit",new Color(.47f,.52f,.18f)),Mat("Grass-Deep",new Color(.25f,.36f,.10f))};foreach(var m in grassMats){m.SetFloat("_Cull",0);m.doubleSidedGI=true;}
        var stone=Mat("Stone-Moss",new Color(.59f,.59f,.45f));stone.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_CliffRock_Albedo.png"));stone.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_CliffRock_Normal.png"));stone.EnableKeyword("_NORMALMAP");stone.SetFloat("_BumpScale",.6f);
        var petals=Mat("Flowers-Ivory",new Color(.95f,.90f,.65f));petals.SetFloat("_Cull",0);
        var doors=Object.FindObjectsByType<FloatingIslandDefense.IssumDoor>().Select(d=>d.threshold).ToArray();
        bool Free(Vector3 p){if(doors.Any(d=>Vector2.Distance(new Vector2(d.x,d.z),new Vector2(p.x,p.z))<.55f))return false;return Physics.OverlapCapsule(p+Vector3.up*.08f,p+Vector3.up*.23f,.09f,~0,QueryTriggerInteraction.Ignore).All(c=>floors.Contains(c));}
        void Add(string path,Vector3 p,float height,Material material){
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(source==null)throw new Exception("Thiếu asset "+path);var go=(GameObject)PrefabUtility.InstantiatePrefab(source);go.transform.rotation=Quaternion.Euler(0,(float)rng.NextDouble()*360,0);var box=BoundsOf(go);float scale=height/Mathf.Max(.001f,box.size.y);go.transform.localScale*=scale;box=BoundsOf(go);go.transform.position+=p-new Vector3(box.center.x,box.min.y,box.center.z);
            foreach(var filter in go.GetComponentsInChildren<MeshFilter>()){var mesh=filter.sharedMesh;if(mesh==null)continue;for(int sub=0;sub<mesh.subMeshCount;sub++){var use=path.Contains("Flower")&&sub>0?petals:material;if(!bins.ContainsKey(use))bins[use]=new List<CombineInstance>();bins[use].Add(new CombineInstance{mesh=mesh,subMeshIndex=sub,transform=filter.transform.localToWorldMatrix});}}
            Object.DestroyImmediate(go);
        }
        int grass=0,stones=0,flowers=0;for(int i=0;i<2500;i++){
            var at=new Vector3(-22+(float)rng.NextDouble()*15,0,-22+(float)rng.NextDouble()*15);if(!Ground(floors,at,out var p)||!Free(p))continue;float distance=RouteDistance(p);if(distance<.64f)continue;
            Add("Assets/Art/Vegetation/Plants/Grass_Large_Extruded.fbx",p-Vector3.up*.008f,.075f+(float)rng.NextDouble()*.095f,grassMats[rng.Next(grassMats.Length)]);grass++;
            if(grass>=750)break;
        }
        for(int i=0;i<600&&stones<60;i++){
            var at=new Vector3(-22+(float)rng.NextDouble()*15,0,-22+(float)rng.NextDouble()*15);if(!Ground(floors,at,out var p)||!Free(p))continue;float d=RouteDistance(p);if(d<.30f||d>.80f)continue;
            Add(Art+"/Models/WaystoneCluster.fbx",p,.025f+(float)rng.NextDouble()*.015f,stone);stones++;
        }
        for(int i=0;i<600&&flowers<60;i++){
            var at=new Vector3(-22+(float)rng.NextDouble()*15,0,-22+(float)rng.NextDouble()*15);if(!Ground(floors,at,out var p)||!Free(p)||RouteDistance(p)<.85f)continue;Add("Assets/Art/Vegetation/Plants/Flower_1_Clump.fbx",p,.08f+(float)rng.NextDouble()*.04f,grassMats[0]);flowers++;
        }
        int batches=0;foreach(var bin in bins){var mesh=new Mesh{name="ReferenceGroundBatch-"+batches,indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(bin.Value.ToArray(),true,true);mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Art+"/Meshes/Details-"+batches+".asset");var go=new GameObject("Cụm chi tiết • "+bin.Key.name);go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=bin.Key;renderer.shadowCastingMode=bin.Key==stone?ShadowCastingMode.On:ShadowCastingMode.Off;go.isStatic=true;batches++;}
        PrefabUtility.SaveAsPrefabAsset(root.gameObject,Art+"/Prefabs/VongTrieuReferenceGround.prefab");AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        File.WriteAllLines(Report+"/Build.txt",new[]{"Bounds="+b,"Grass="+grass,"StoneClusters="+stones,"Flowers="+flowers,"Batches="+batches,"Seed=281126","NewColliders=0; NavMesh unchanged; nhà và nhân vật không đổi."});RefreshMaterials();
    }
}
