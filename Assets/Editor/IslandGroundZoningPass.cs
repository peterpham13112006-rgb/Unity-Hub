using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using FloatingIslandDefense;
using IslandLife;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class IslandGroundZoningPass
{
    public const string Report="SketchfabReports/GroundReadability",Art="Assets/IslandLifeFinal/GroundReadability";
    [Serializable]public sealed class Segment {public Vector3 a,b;public float radius,feather;public string source;}
    [Serializable]public sealed class Disc {public Vector3 point;public float radius,feather;public string source;}
    [Serializable]public sealed class Network{public Segment[] segments;public Disc[] yards;public Vector3 minimum,maximum;}
    [Serializable]public sealed class Atlas{public float minX,minZ,width,height;public int nx,nz;}
    static IslandGroundZoningPass(){EditorApplication.update+=Poll;}
    static void Poll(){string file=Report+"/Zoning.request";if(!File.Exists(file)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;string action;try{action=File.ReadAllText(file).Trim();File.Delete(file);}catch(IOException){return;}try{if(action=="Network")ExportNetwork();else if(action=="Apply")Apply();else if(action=="Overlay")CompleteOverlay();else if(action=="Coast")CompleteCoast();else if(action=="Cliff")CompleteCliff();else if(action=="Reference")CompleteReference();else if(action=="Atlas")AssetDatabase.ImportAsset(Art+"/GroundZones.png",ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);else throw new Exception(action);File.WriteAllText(Report+"/ZoningResult.txt",action+" OK "+DateTime.Now.ToString("O"));}catch(Exception e){File.WriteAllText(Report+"/ZoningFailure.txt",e.ToString());Debug.LogException(e);}}
    static void Need(bool value,string reason){if(!value)throw new Exception(reason);}
    static void Guard(){var s=SceneManager.GetActiveScene();Need(s.path=="Assets/Scenes/IslandLifeFinal.unity"&&!s.isDirty,"Need saved production scene");}
    static float Flat(Vector3 a,Vector3 b)=>Vector3.ProjectOnPlane(a-b,Vector3.up).magnitude;
    public static void ExportNetwork()
    {
        Guard();var day=Object.FindAnyObjectByType<FirstDay>();var settlement=Object.FindAnyObjectByType<IslandSettlementRevision>();var expansion=Object.FindAnyObjectByType<IslandArchipelagoExpansion>();Need(day!=null&&settlement!=null&&expansion!=null,"Missing production regions");var segments=new List<Segment>();var yards=new List<Disc>();
        void Add(Vector3 a,Vector3 b,float radius,string label){if(Flat(a,b)>.015f)segments.Add(new Segment{a=a,b=b,radius=radius,feather=.18f,source=label});}
        foreach(var d in settlement.districts){for(int i=1;i<d.street.Length;i++)if(Flat(d.street[i-1],d.street[i])<6.5f)Add(d.street[i-1],d.street[i],.56f,"settlement "+d.index);}
        foreach(var d in expansion.districts)Add(d.originalLanding,new Vector3(d.center.x,6.38f,d.center.z),.65f,"annex connector "+d.name);
        var net=segments.ToArray();
        foreach(var door in Object.FindObjectsByType<IssumDoor>())
        {
            var front=door.threshold+Vector3.ProjectOnPlane(door.outward,Vector3.up).normalized*.65f;Add(door.threshold,front,.34f,"door approach");
            yards.Add(new Disc{point=front,radius=.44f,feather=.18f,source="front yard"});
            // Only tie a porch to nearby authored streets, never a straight line through a building.
            Vector3 best=default;float distance=float.PositiveInfinity;
            foreach(var s in net){var delta=Vector3.ProjectOnPlane(s.b-s.a,Vector3.up);float t=Mathf.Clamp01(Vector3.Dot(Vector3.ProjectOnPlane(front-s.a,Vector3.up),delta)/Mathf.Max(.00001f,delta.sqrMagnitude));var q=Vector3.Lerp(s.a,s.b,t);float value=Flat(front,q);if(value<distance){distance=value;best=q;}}
            if(distance<2.6f&&NavMesh.SamplePosition(front,out var from,.3f,NavMesh.AllAreas)&&NavMesh.SamplePosition(best,out var to,.3f,NavMesh.AllAreas))
            {var path=new NavMeshPath();if(NavMesh.CalculatePath(from.position,to.position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete)for(int i=1;i<path.corners.Length;i++)Add(path.corners[i-1],path.corners[i],.34f,"yard link");}
        }
        if(day.potteryTrade!=null&&day.potteryTrade.clayBank!=null)yards.Add(new Disc{point=day.potteryTrade.clayBank.position,radius=.7f,feather=.2f,source="clay working ground"});
        var journey=Object.FindAnyObjectByType<IslandClayJourney>();if(journey!=null){foreach(var route in new[]{journey.coastRoute,journey.hillRoute})for(int i=1;i<route.Length;i++)Add(route[i-1],route[i],.24f,"two clay routes");}
        var floors=Object.FindObjectsByType<MeshCollider>().Where(IslandRegionContext.IsGroundSurface).ToArray();Need(floors.Length>=21,"Physical ground registry incomplete");var b=floors[0].bounds;foreach(var f in floors)b.Encapsulate(f.bounds);b.Expand(new Vector3(2,0,2));
        File.WriteAllText(Report+"/Network.json",JsonUtility.ToJson(new Network{segments=segments.ToArray(),yards=yards.ToArray(),minimum=b.min,maximum=b.max},true));
    }
    static void Folder(string p){if(AssetDatabase.IsValidFolder(p))return;string parent=Path.GetDirectoryName(p).Replace('\\','/');Folder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(p));}
    static void ConfigureTexture(string path,bool normal)
    {var t=AssetImporter.GetAtPath(path) as TextureImporter;Need(t!=null,"Texture not imported "+path);t.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;t.sRGBTexture=!normal;t.wrapMode=TextureWrapMode.Repeat;t.anisoLevel=4;t.maxTextureSize=1024;t.SaveAndReimport();}
    public static void CompleteOverlay()
    {
        Guard();var record=Object.FindAnyObjectByType<IslandGroundZoningRecord>();Need(record!=null,"Ground zoning must be installed first");
        string path=Art+"/Materials/BenDong-VillageSoil.mat";Need(!File.Exists(path),"Overlay correction already installed");
        var targets=Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).Where(r=>r.gameObject.scene==SceneManager.GetActiveScene() && r.sharedMaterials.Any(m=>m!=null && AssetDatabase.GetAssetPath(m)=="Assets/IslandLifeFinal/JapaneseIsland/Expansion-20261204_230342/VillageSoil.mat")).ToArray();Need(targets.Length==1,"Expected one specific Bến Đông ground overlay");
        string backup="Backups/GroundOverlay-"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");Directory.CreateDirectory(backup);File.Copy(SceneManager.GetActiveScene().path,backup+"/IslandLifeFinal.unity");File.Copy(SceneManager.GetActiveScene().path+".meta",backup+"/IslandLifeFinal.unity.meta");
        var r=targets[0];var old=r.sharedMaterials;var material=old.First(m=>m!=null&&m.shader.name=="IslandLife/Reference Ground PBR");var before=IslandGroundReadabilityQA.CaptureStructure();var oldBindings=record.bindings;
        try{
            var copy=new Material(material){name="Zoned • Bến Đông VillageSoil",shader=Shader.Find("IslandLife/Natural Island Ground")};
            string[] src={"_SoilTex","_SoilNormal","_RoughTex","_AOTex"},dst={"_BaseMap","_BumpMap","_RoughMap","_AOMap"};for(int i=0;i<4;i++)copy.SetTexture(dst[i],material.GetTexture(src[i]));
            var sample=record.bindings.SelectMany(b=>b.after).First(m=>m!=null&&m.HasProperty("_UseZones")&&m.GetFloat("_UseZones")>.5);
            foreach(string p in new[]{"_GrassMap","_GrassNormal","_ZoneTex"})copy.SetTexture(p,sample.GetTexture(p));
            copy.SetColor("_GrassColor",sample.GetColor("_GrassColor"));copy.SetColor("_BaseColor",sample.GetColor("_BaseColor"));copy.SetVector("_ZoneWorld",record.world);copy.SetFloat("_UseZones",1);copy.SetFloat("_UseColor",1);copy.SetFloat("_GroundMode",1);copy.SetFloat("_ZWrite",0);copy.SetFloat("_BumpScale",.48f);copy.renderQueue=material.renderQueue;copy.enableInstancing=true;AssetDatabase.CreateAsset(copy,path);
            var after=old.Select(m=>m==material?copy:m).ToArray();r.sharedMaterials=after;
            record.bindings=oldBindings.Concat(new[]{new IslandGroundZoningRecord.Binding{renderer=r,before=old,after=after}}).ToArray();
            Need(JsonUtility.ToJson(before)==JsonUtility.ToJson(IslandGroundReadabilityQA.CaptureStructure()),"Overlay geometry/protected references changed");
            EditorUtility.SetDirty(record);EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();Need(EditorSceneManager.SaveScene(SceneManager.GetActiveScene()),"Overlay save failed");
            File.WriteAllText(Report+"/OverlayCompletion.txt","PASS; one specific Bến Đông vertex-alpha overlay converted to copied zoned material; original mesh/alpha/queue preserved. Backup="+backup);
        }catch{r.sharedMaterials=old;record.bindings=oldBindings;File.Copy(backup+"/IslandLifeFinal.unity",SceneManager.GetActiveScene().path,true);EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");AssetDatabase.DeleteAsset(path);throw;}
    }
    public static void CompleteCoast()
    {
        Guard();var record=Object.FindAnyObjectByType<IslandGroundZoningRecord>();Need(record!=null,"Ground zoning missing");
        var original=AssetDatabase.LoadAssetAtPath<Material>("Assets/IslandLifeFinal/NaturalLandscape/Materials/Ground-3.mat");
        var copies=new HashSet<Material>();foreach(var b in record.bindings)for(int i=0;i<b.before.Length;i++)if(b.before[i]==original)copies.Add(b.after[i]);Need(copies.Count==1,"Expected one shared original coast-band copy");
        foreach(var m in copies){Need(m.HasProperty("_ShoreBand"),"Shore-aware shader not imported");string backup="Backups/GroundOverlay-Coast-"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");Directory.CreateDirectory(backup);string path=AssetDatabase.GetAssetPath(m);File.Copy(path,backup+"/CoastMaterial.mat");File.Copy(path+".meta",backup+"/CoastMaterial.mat.meta");
            m.SetTexture("_BaseMap",original.GetTexture("_BaseMap"));m.SetTexture("_BumpMap",original.GetTexture("_BumpMap"));m.SetTexture("_SandMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_WarmSand_Albedo.png"));m.SetTexture("_SandNormal",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/Textures/CoastalSandNormal.png"));m.SetFloat("_GroundMode",1);m.SetFloat("_UseZones",1);m.SetFloat("_ShoreBand",1);m.SetColor("_BaseColor",new Color(.86f,.75f,.59f,1));EditorUtility.SetDirty(m);File.WriteAllText(Report+"/CoastCompletion.txt","PASS; same shared coast-band copy reads atlas inland and retains sand at the waterline. Original submesh/physics untouched. Backup="+backup);
        }AssetDatabase.SaveAssets();
    }
    public static void CompleteCliff()
    {
        Guard();var record=Object.FindAnyObjectByType<IslandGroundZoningRecord>();Need(record!=null,"Ground zoning missing");string path=Art+"/Materials/CoastalCliff.mat";Need(!File.Exists(path),"Cliff material already installed");
        string original="Assets/IslandLifeFinal/IslandReview/Pass-20261121_180104_643/Coast-Tint-3.mat";
        string backup="Backups/GroundCliff-"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");Directory.CreateDirectory(backup);File.Copy("Assets/Scenes/IslandLifeFinal.unity",backup+"/IslandLifeFinal.unity");var structure=IslandGroundReadabilityQA.CaptureStructure();
        ConfigureTexture(Art+"/Textures/CoastalRockNormal.png",true);var sample=record.bindings.SelectMany(b=>b.after).First(m=>m!=null&&m.HasProperty("_UseZones")&&m.GetFloat("_UseZones")>.5&&m.GetFloat("_ShoreBand")<.5);
        var copy=new Material(sample){name="Zoned • textured cliffs with grassy tops"};copy.SetFloat("_CliffBand",1);copy.SetFloat("_ShoreBand",0);copy.SetFloat("_GroundMode",1);copy.SetFloat("_UseColor",0);copy.SetFloat("_ZWrite",1);copy.SetFloat("_UseZones",1);copy.SetTexture("_CliffMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_CliffRock_Albedo.png"));copy.SetTexture("_CliffNormal",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/Textures/CoastalRockNormal.png"));AssetDatabase.CreateAsset(copy,path);
        int count=0;foreach(var b in record.bindings){var now=b.renderer.sharedMaterials;for(int i=0;i<b.before.Length;i++)if(AssetDatabase.GetAssetPath(b.before[i])==original){now[i]=copy;b.after[i]=copy;count++;}b.renderer.sharedMaterials=now;}
        Need(count>0,"No original ground cliff bands");Need(JsonUtility.ToJson(structure)==JsonUtility.ToJson(IslandGroundReadabilityQA.CaptureStructure()),"Cliff material changed protected structure");EditorUtility.SetDirty(record);EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();Need(EditorSceneManager.SaveScene(SceneManager.GetActiveScene()),"Cliff save failed");File.WriteAllText(Report+"/CliffCompletion.txt","PASS "+DateTime.Now.ToString("O")+"; "+count+" physical ground slots; steep faces rock PBR, upward faces same coherent atlas. Original meshes/colliders/objects untouched. Backup="+backup);
    }
    public static void CompleteReference()
    {
        Guard();var record=Object.FindAnyObjectByType<IslandGroundZoningRecord>();Need(record!=null,"Ground zoning missing");var source=AssetDatabase.LoadAssetAtPath<Material>("Assets/IslandLifeFinal/NaturalLandscape/Materials/Ground-22.mat");Need(source!=null,"Original Vọng Triều ground material missing");
        var targets=Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).Where(r=>r.gameObject.scene==SceneManager.GetActiveScene()&&r.sharedMaterials.Contains(source)).ToArray();Need(targets.Length==1,"Expected one unreadable reference-ground skin");string path=Art+"/Materials/VongTrieu-ReferenceGround.mat";Need(!File.Exists(path),"Reference ground copy already installed");
        string backup="Backups/GroundReference-"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");Directory.CreateDirectory(backup);File.Copy("Assets/Scenes/IslandLifeFinal.unity",backup+"/IslandLifeFinal.unity");var structure=IslandGroundReadabilityQA.CaptureStructure();
        var sample=record.bindings.SelectMany(b=>b.after).First(m=>m!=null&&m.HasProperty("_UseZones")&&m.GetFloat("_UseZones")>.5&&m.GetFloat("_ShoreBand")<.5&&m.GetFloat("_CliffBand")<.5);var copy=new Material(source){name="Zoned • Vọng Triều reference skin"};
        foreach(string p in new[]{"_GrassMap","_GrassNormal","_ZoneTex"})copy.SetTexture(p,sample.GetTexture(p));copy.SetColor("_GrassColor",sample.GetColor("_GrassColor"));copy.SetColor("_BaseColor",sample.GetColor("_BaseColor"));copy.SetFloat("_UseZones",1);copy.SetVector("_ZoneWorld",record.world);copy.SetFloat("_BumpScale",.48f);AssetDatabase.CreateAsset(copy,path);
        var r=targets[0];var old=r.sharedMaterials;var after=old.Select(m=>m==source?copy:m).ToArray();r.sharedMaterials=after;record.bindings=record.bindings.Concat(new[]{new IslandGroundZoningRecord.Binding{renderer=r,before=old,after=after}}).ToArray();
        Need(JsonUtility.ToJson(structure)==JsonUtility.ToJson(IslandGroundReadabilityQA.CaptureStructure()),"Reference material changed protected structure");EditorUtility.SetDirty(record);EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();Need(EditorSceneManager.SaveScene(SceneManager.GetActiveScene()),"Reference save failed");File.WriteAllText(Report+"/ReferenceCompletion.txt","PASS; unreadable FBX reference skin now uses new material copy; model/importer/geometry/collider unchanged. Backup="+backup);
    }
    public static void Apply()
    {
        Guard();Need(Object.FindAnyObjectByType<IslandGroundZoningRecord>()==null,"Ground zoning already applied");Need(File.Exists(Report+"/Baseline.json"),"Reviewed Before images required");var inventory=JsonUtility.FromJson<IslandGroundReadabilityQA.Inventory>(File.ReadAllText(Report+"/Inventory.json"));var atlas=JsonUtility.FromJson<Atlas>(File.ReadAllText(Report+"/Atlas.json"));
        string controlPath=Art+"/GroundZones.png";AssetDatabase.ImportAsset(controlPath,ImportAssetOptions.ForceUpdate);var ti=AssetImporter.GetAtPath(controlPath) as TextureImporter;Need(ti!=null,"Generated control atlas missing");ti.sRGBTexture=false;ti.textureCompression=TextureImporterCompression.Uncompressed;ti.mipmapEnabled=false;ti.filterMode=FilterMode.Bilinear;ti.wrapMode=TextureWrapMode.Clamp;ti.maxTextureSize=4096;ti.SaveAndReimport();var control=AssetDatabase.LoadAssetAtPath<Texture2D>(controlPath);Need(control!=null,"Control atlas not imported");
        string grassPath=Art+"/Textures/leafy_grass_diff_1k.jpg",normalPath=Art+"/Textures/leafy_grass_nor_gl_1k.jpg";ConfigureTexture(grassPath,false);ConfigureTexture(normalPath,true);var grass=AssetDatabase.LoadAssetAtPath<Texture2D>(grassPath);var grassNormal=AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
        ConfigureTexture(Art+"/Textures/CoastalSandNormal.png",true);
        var scene=SceneManager.GetActiveScene();string backup="Backups/GroundZones-"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");File.Copy(scene.path+".meta",backup+"/IslandLifeFinal.unity.meta");string nav=IslandGapLandscapePass.NavFingerprint();var before=IslandGroundReadabilityQA.CaptureStructure();
        var originals=new Dictionary<Renderer,Material[]>();GameObject root=null;var created=new List<string>();
        try
        {
            Folder(Art+"/Materials");var copies=new Dictionary<Material,Material>();var world=new Vector4(atlas.minX,atlas.minZ,1/atlas.width,1/atlas.height);var bindings=new List<IslandGroundZoningRecord.Binding>();
            foreach(var item in inventory.renderers)
            {
                if(!GlobalObjectId.TryParse(item.rendererID,out var id))throw new Exception("Invalid ground renderer ID");var r=GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as MeshRenderer;Need(r!=null,"Ground renderer moved since survey "+item.rendererPath);var old=r.sharedMaterials;var after=old.ToArray();bool changed=false;
                for(int slot=0;slot<old.Length;slot++)
                {
                    var material=old[slot];if(material==null)continue;string shader=material.shader.name;
                    bool supported=shader=="IslandLife/Natural Island Ground"||shader=="IslandLife/Open World Ground"||AssetDatabase.GetAssetPath(material).EndsWith("/East-Meadow.mat",StringComparison.Ordinal);
                    if(!supported)continue;
                    if(!copies.TryGetValue(material,out var copy))
                    {
                        copy=new Material(material){name="Zoned • "+material.name};
                        if(shader!="IslandLife/Natural Island Ground"&&shader!="IslandLife/Open World Ground")
                        {copy.shader=Shader.Find("IslandLife/Natural Island Ground");var soil=AssetDatabase.LoadAssetAtPath<Material>("Assets/IslandLifeFinal/NaturalLandscape/Materials/Ground-16.mat");foreach(string property in new[]{"_BaseMap","_BumpMap","_RoughMap","_AOMap"})copy.SetTexture(property,soil.GetTexture(property));copy.SetFloat("_GroundMode",1);copy.SetFloat("_UseColor",0);copy.SetFloat("_ZWrite",1);}
                        copy.SetTexture("_ZoneTex",control);copy.SetVector("_ZoneWorld",world);copy.SetFloat("_UseZones",1);copy.SetTexture("_GrassMap",grass);copy.SetTexture("_GrassNormal",grassNormal);copy.SetColor("_GrassColor",new Color(.26f,.36f,.16f,1));copy.SetColor("_BaseColor",new Color(.86f,.75f,.59f,1));copy.SetFloat("_BumpScale",.48f);
                        // The first coast bands are shoreline, not a random inland dirt mask.
                        string original=AssetDatabase.GetAssetPath(material);if(original=="Assets/IslandLifeFinal/NaturalLandscape/Materials/Ground-3.mat"||original=="Assets/IslandLifeFinal/NaturalLandscape/Materials/Ground-8.mat")
                        {copy.SetFloat("_GroundMode",2);copy.SetFloat("_UseZones",0);copy.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Terrain/Terrain_WarmSand_Albedo.png"));copy.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/Textures/CoastalSandNormal.png"));copy.SetColor("_BaseColor",new Color(.8f,.76f,.62f,1));}
                        copy.enableInstancing=true;string path=Art+"/Materials/Ground-"+copies.Count+".mat";Need(!File.Exists(path),"Refuse overwrite "+path);AssetDatabase.CreateAsset(copy,path);created.Add(path);copies.Add(material,copy);
                    }
                    after[slot]=copy;changed=true;
                }
                if(changed){originals.Add(r,old);r.sharedMaterials=after;bindings.Add(new IslandGroundZoningRecord.Binding{renderer=r,before=old,after=after});}
            }
            root=new GameObject("Island Life • Phân vùng đường đất và sườn cỏ");var record=root.AddComponent<IslandGroundZoningRecord>();record.bindings=bindings.ToArray();record.control=control;record.world=world;record.backup=backup;record.navigationFingerprint=nav;
            var now=IslandGroundReadabilityQA.CaptureStructure();Need(JsonUtility.ToJson(before)==JsonUtility.ToJson(now),"Protected scene structure changed");Need(IslandGapLandscapePass.NavFingerprint()==nav,"Baked navigation changed");AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene),"Ground save failed");File.WriteAllText(Report+"/ZoningApply.txt","PASS "+DateTime.Now.ToString("O")+"\nBackup="+backup+"\nGroundRenderers="+bindings.Count+" MaterialCopies="+copies.Count+"\nOriginal ground geometry/colliders/roads/NPC/doors/quest/navigation preserved. No new ground mesh or collider.\n");
        }
        catch{foreach(var pair in originals)if(pair.Key!=null)pair.Key.sharedMaterials=pair.Value;if(root!=null)Object.DestroyImmediate(root);File.Copy(backup+"/IslandLifeFinal.unity",scene.path,true);EditorSceneManager.OpenScene(scene.path);foreach(string path in created)AssetDatabase.DeleteAsset(path);throw;}
    }
}
