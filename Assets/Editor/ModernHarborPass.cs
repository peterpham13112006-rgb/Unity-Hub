using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using IslandLife;
using FloatingIslandDefense.Residents;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class ModernHarborPass
{
    public const string Report="SketchfabReports/ModernHarbor",Art="Assets/IslandLifeFinal/ModernHarbor";
    static readonly string[] Models={"ModernLaunch","ModernWorkboat","ModernFerry"};
    static readonly string[] ProtectedFiles={"Assets/Scripts/Environment/HarborLife.cs","Assets/Scripts/Environment/CoastalSeafaring.cs","Assets/Scripts/Environment/IslandSkyAtmosphere.cs","Assets/Scripts/Environment/CoastalAtmosphere.cs","ProjectSettings/EditorBuildSettings.asset"};
    [Serializable] public sealed class BoatInfo{public int index,rendererCount,colliderCount;public string id,name;public Vector3 position,scale,boundsMin,boundsMax;public Quaternion rotation;}
    [Serializable] public sealed class Inventory{public string sceneHash,navigationFingerprint,arrivalId;public Vector3 shippingLane;public BoatInfo[] boats;public string[] protectedFiles;public int residents;}
    static ModernHarborPass(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        string file=Report+"/Action.request";if(!File.Exists(file)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        string action;try{action=File.ReadAllText(file).Trim();File.Delete(file);}catch(IOException){return;}
        try{if(action=="Inspect")Inspect();else if(action=="Install")Install();else throw new Exception("Unknown modern harbor action "+action);File.WriteAllText(Report+"/Result.txt",action+" OK "+DateTime.Now.ToString("O"));}
        catch(Exception e){Directory.CreateDirectory(Report);File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}
    }
    static void Need(bool test,string reason){if(!test)throw new Exception(reason);}
    static void Guard(){var s=SceneManager.GetActiveScene();Need(!EditorApplication.isPlayingOrWillChangePlaymode&&!s.isDirty&&s.path=="Assets/Scenes/IslandLifeFinal.unity","Need saved production scene in Edit Mode");}
    static string Hash(string path){using(var sha=SHA256.Create())using(var stream=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");}
    static string Id(Object o)=>o==null?"null":GlobalObjectId.GetGlobalObjectIdSlow(o).ToString();
    static Dictionary<string,string> FileHashes()=>ProtectedFiles.ToDictionary(p=>p,Hash);
    static void FilesUnchanged(Dictionary<string,string> values){foreach(var pair in values)Need(Hash(pair.Key)==pair.Value,"Protected source/settings changed "+pair.Key);}
    static Bounds LocalBounds(Transform root)
    {
        bool first=true;var b=new Bounds();foreach(var r in root.GetComponentsInChildren<Renderer>(true))
        {var bounds=r.localBounds;for(int i=0;i<8;i++){var p=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));p=root.InverseTransformPoint(r.transform.TransformPoint(p));if(first){b=new Bounds(p,Vector3.zero);first=false;}else b.Encapsulate(p);}}return b;
    }
    public static void Inspect()
    {
        Guard();Directory.CreateDirectory(Report);var h=Object.FindAnyObjectByType<HarborLife>();Need(h!=null&&h.boats.Length==3&&h.boats.All(b=>b!=null),"Expected actual three-vessel harbor");
        var inventory=new Inventory{sceneHash=Hash(SceneManager.GetActiveScene().path),navigationFingerprint=IslandGapLandscapePass.NavFingerprint(),arrivalId=Id(h.lateArrival),shippingLane=h.shippingLane,residents=Object.FindObjectsByType<IssumResident>().Length,protectedFiles=FileHashes().Select(p=>p.Key+"|"+p.Value).ToArray(),boats=h.boats.Select((t,i)=>{var b=LocalBounds(t);return new BoatInfo{index=i,id=Id(t),name=t.name,position=t.position,rotation=t.rotation,scale=t.localScale,boundsMin=b.min,boundsMax=b.max,rendererCount=t.GetComponentsInChildren<Renderer>(true).Length,colliderCount=t.GetComponentsInChildren<Collider>(true).Length};}).ToArray()};
        File.WriteAllText(Report+"/Inspector.json",JsonUtility.ToJson(inventory,true));File.WriteAllLines(Report+"/Inspector.txt",new[]{"READ ONLY harbor inspection "+DateTime.Now.ToString("O"),"SceneSHA256="+inventory.sceneHash,"NavFingerprint="+inventory.navigationFingerprint,"Residents="+inventory.residents,"Lane="+h.shippingLane+" Arrival="+inventory.arrivalId}.Concat(inventory.boats.Select(b=>b.index+" "+b.name+" id="+b.id+" at="+b.position+" bounds="+b.boundsMin+".."+b.boundsMax+" renderers="+b.rendererCount+" colliders="+b.colliderCount)).Concat(inventory.protectedFiles));
    }
    static void Folder(string path){if(AssetDatabase.IsValidFolder(path))return;var parent=Path.GetDirectoryName(path).Replace('\\','/');Folder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(path));}
    static Dictionary<Object,string> Snapshot(HashSet<Object> excluded)
    {var result=new Dictionary<Object,string>();foreach(var root in SceneManager.GetActiveScene().GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<Transform>(true)){result.Add(t.gameObject,EditorJsonUtility.ToJson(t.gameObject));foreach(var c in t.GetComponents<Component>())if(c!=null&&!excluded.Contains(c)&&!(c is Renderer&&c.GetComponent<TextMesh>()!=null))result.Add(c,EditorJsonUtility.ToJson(c));}return result;}
    static void AssertSnapshot(Dictionary<Object,string> data){foreach(var p in data)Need(p.Key!=null&&EditorJsonUtility.ToJson(p.Key)==p.Value,"Protected scene component changed "+(p.Key!=null?p.Key.name+"/"+p.Key.GetType().Name:"destroyed"));}
    static Transform Marker(Transform root,string name){var values=root.GetComponentsInChildren<Transform>(true).Where(t=>t.name==name).ToArray();Need(values.Length==1,"Model needs one marker "+name);return values[0];}
    static GameObject FitModel(GameObject source,Transform hull,int index)
    {
        var wrapper=new GameObject("Modern Harbor • "+Models[index]);wrapper.transform.SetParent(hull,false);var model=(GameObject)PrefabUtility.InstantiatePrefab(source,wrapper.transform);
        var origin=wrapper.transform.InverseTransformPoint(Marker(model.transform,"U_Origin").position);var forward=wrapper.transform.InverseTransformPoint(Marker(model.transform,"U_Bow").position)-origin;var up=wrapper.transform.InverseTransformPoint(Marker(model.transform,"U_Up").position)-origin;
        Need(forward.sqrMagnitude>.000001f&&up.sqrMagnitude>.000001f,"Invalid FBX basis");var rotation=Quaternion.Inverse(Quaternion.LookRotation(forward,up));float factor=1/up.magnitude;
        model.transform.localPosition=rotation*(model.transform.localPosition-origin)*factor;model.transform.localRotation=rotation*model.transform.localRotation;model.transform.localScale*=factor;
        var b=LocalBounds(wrapper.transform);Need(b.size.x<new[]{1.78f,.97f,2.18f}[index]&&b.size.z<new[]{4.18f,2.35f,5.15f}[index],"Model exceeds audited hull footprint "+index+" "+b);
        if(index==1)Need(b.min.z>=-1.02f&&b.max.z<=1.19f,"Workboat exceeds existing navigation sample extent "+b);
        Need(b.min.y>-.28f&&b.max.y<2.1f,"Unexpected hull depth/height "+index+" "+b);
        Need(wrapper.GetComponentsInChildren<Collider>(true).Length==0&&wrapper.GetComponentsInChildren<Light>(true).Length==0,"Model added physics/lights");return wrapper;
    }
    static Dictionary<string,Material> Materials()
    {
        Folder(Art+"/Materials");var colors=new Dictionary<string,Color>{{"HullNavy",new Color(.055f,.13f,.19f)},{"HullTeal",new Color(.09f,.32f,.32f)},{"Enamel",new Color(.84f,.86f,.81f)},{"Steel",new Color(.50f,.57f,.60f)},{"Teak",new Color(.40f,.24f,.12f)},{"Glass",new Color(.13f,.29f,.36f,.25f)},{"Rubber",new Color(.035f,.042f,.043f)},{"SafetyOrange",new Color(.91f,.29f,.08f)},{"Dark",new Color(.08f,.10f,.105f)}};var result=new Dictionary<string,Material>();
        foreach(var item in colors)
        {
            var path=Art+"/Materials/"+item.Key+".mat";Need(!File.Exists(path),"Refuse overwrite "+path);Material mat;
            var wood=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Wood_Weathered.mat");mat=item.Key=="Teak"&&wood!=null?new Material(wood):new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.name=item.Key;mat.SetColor("_BaseColor",item.Value);mat.SetFloat("_Metallic",item.Key=="Steel"?.82f:.04f);mat.SetFloat("_Smoothness",item.Key=="Steel"?.42f:item.Key=="Rubber"?.08f:.30f);mat.enableInstancing=true;
            if(item.Key=="Glass"){mat.SetFloat("_Surface",1);mat.SetFloat("_ZWrite",0);mat.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);mat.SetFloat("_Cull",(int)CullMode.Off);mat.SetOverrideTag("RenderType","Transparent");mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.SetShaderPassEnabled("ShadowCaster",false);mat.renderQueue=(int)RenderQueue.Transparent;mat.SetFloat("_Smoothness",.7f);}
            AssetDatabase.CreateAsset(mat,path);result.Add(item.Key,mat);
        }
        return result;
    }
    static Vector3 Point(Transform visual,Transform hull,string marker)=>hull.InverseTransformPoint(Marker(visual,marker).position);
    static HashSet<string> GeneratedAssets()
    {return new HashSet<string>(AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith(Art+"/Materials/",StringComparison.Ordinal)||p.StartsWith(Art+"/Prefabs/",StringComparison.Ordinal)).Where(p=>p.EndsWith(".mat",StringComparison.Ordinal)||p.EndsWith(".prefab",StringComparison.Ordinal)));}
    public static void Install()
    {
        Guard();Need(Object.FindAnyObjectByType<ModernHarborRecord>()==null,"Modern harbor already installed");Directory.CreateDirectory(Report);var scene=SceneManager.GetActiveScene();var harbor=Object.FindAnyObjectByType<HarborLife>();Need(harbor!=null&&harbor.boats.Length==3,"Missing original harbor");
        var sources=Models.Select(n=>AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/"+n+".fbx")).ToArray();Need(sources.All(s=>s!=null),"Three reviewed Blender FBX assets required");
        string taskBackup=File.ReadAllText(Report+"/Backup.txt").Trim();Need(File.Exists(taskBackup+"/Assets/Scenes/IslandLifeFinal.unity"),"Task backup missing");
        string backup="Backups/ModernHarborInstall-"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");Directory.CreateDirectory(backup+"/Assets/Scenes");File.Copy(scene.path,backup+"/"+scene.path);File.Copy(scene.path+".meta",backup+"/"+scene.path+".meta");var previousAssets=GeneratedAssets();
        var files=FileHashes();string nav=IslandGapLandscapePass.NavFingerprint();var hulls=harbor.boats.ToArray();var ids=hulls.Select(Id).ToArray();var poses=hulls.Select(t=>(t.position,t.rotation,t.localScale,t.parent)).ToArray();Vector3 lane=harbor.shippingLane;var arrival=harbor.lateArrival;
        var old=hulls.SelectMany(t=>t.GetComponentsInChildren<Renderer>(true)).ToArray();Need(old.All(r=>r.GetComponentInParent<LODGroup>()==null),"Old boat LOD requires explicit handling");var oldStates=old.Select(r=>r.enabled).ToArray();var oldJson=old.Select(r=>EditorJsonUtility.ToJson(r)).ToArray();var excluded=new HashSet<Object>(old.Cast<Object>().Concat(hulls));var snapshot=Snapshot(excluded);
        GameObject recordRoot=null;var wrappers=new List<GameObject>();
        try
        {
            var materials=Materials();var prefabs=ModernHarborCrewAssets.Build(Art+"/Prefabs");Need(prefabs.Length>=3,"Three bound crew visual variants required");
            recordRoot=new GameObject("Island Life • Cảng giao thoa kim cổ");var record=recordRoot.AddComponent<ModernHarborRecord>();record.hulls=hulls;record.backup=backup;record.navigationFingerprint=nav;record.originalArrival=arrival;record.originalShippingLane=lane;record.previousRenderers=old;record.previousRendererStates=oldStates;
            for(int i=0;i<3;i++)
            {
                var model=FitModel(sources[i],hulls[i],i);wrappers.Add(model);
                foreach(var r in model.GetComponentsInChildren<MeshRenderer>(true)){var mats=r.sharedMaterials;for(int m=0;m<mats.Length;m++){string name=mats[m]!=null?mats[m].name:"Enamel";string key=materials.Keys.FirstOrDefault(k=>name.StartsWith(k,StringComparison.OrdinalIgnoreCase));Need(key!=null,"Unmapped boat material "+name);mats[m]=materials[key];}r.sharedMaterials=mats;r.shadowCastingMode=ShadowCastingMode.On;r.receiveShadows=true;}
            }
            for(int i=0;i<old.Length;i++)old[i].enabled=false;record.models=wrappers.ToArray();
            var crew=recordRoot.AddComponent<HarborDeckCrew>();record.crew=crew;
            HarborDeckCrew.Actor Actor(int boat,int variant,string name,string start,string end,string work,HarborDeckCrew.Role role,float phase)
            {var v=wrappers[boat].transform;return new HarborDeckCrew.Actor{name=name,hull=hulls[boat],prefab=prefabs[variant],path=new[]{Point(v,hulls[boat],start),Point(v,hulls[boat],end)},workPoint=Point(v,hulls[boat],work),workFacing=boat==0?Vector3.right:start.Contains("Port")?Vector3.right:Vector3.left,phase=phase,role=role,walkSpeed=.12f,pauseSeconds=1.8f+variant*.5f,workSeconds=4.5f+variant,bodyHeight=.46f};}
            var captain=Point(wrappers[2].transform,hulls[2],"HelmCaptain");
            crew.actors=new[]{Actor(0,0,"An • Chăm dây neo","DeckPortStart","DeckPortEnd","WorkPort",HarborDeckCrew.Role.Deckhand,.13f),Actor(2,1,"Linh • Kiểm hàng","DeckPortStart","DeckPortEnd","WorkPort",HarborDeckCrew.Role.CargoHandler,.43f),Actor(2,2,"Bảo • Boong tàu","DeckStarboardStart","DeckStarboardEnd","WorkStarboard",HarborDeckCrew.Role.Deckhand,.73f),new HarborDeckCrew.Actor{name="Hải • Thuyền trưởng",hull=hulls[2],prefab=prefabs[0],path=new[]{captain},workPoint=captain,workFacing=Vector3.forward,role=HarborDeckCrew.Role.Captain,phase=.24f,bodyHeight=.46f}};
            AssertSnapshot(snapshot);for(int i=0;i<old.Length;i++){old[i].enabled=oldStates[i];Need(EditorJsonUtility.ToJson(old[i])==oldJson[i],"Old renderer changed beyond enabled flag");old[i].enabled=false;}
            for(int i=0;i<3;i++)Need(Id(hulls[i])==ids[i]&&hulls[i].position==poses[i].position&&hulls[i].rotation==poses[i].rotation&&hulls[i].localScale==poses[i].localScale&&hulls[i].parent==poses[i].parent,"Original vessel reference/pose changed");
            Need(harbor.shippingLane==lane&&harbor.lateArrival==arrival&&harbor.boats.SequenceEqual(hulls),"Mission route/reference changed");Need(IslandGapLandscapePass.NavFingerprint()==nav,"Navigation changed");FilesUnchanged(files);
            EditorUtility.SetDirty(crew);EditorUtility.SetDirty(record);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene),"Unable to save modern harbor");
            File.WriteAllLines(Report+"/Install.txt",new[]{"PASS modern harbor saved "+DateTime.Now.ToString("O"),"Backup="+backup,"3 Blender models,4 separately managed animated crew; existing fisherman fleet/player boat source retained.","PASS all original scene components unchanged except old harbor renderer enabled flags and hull child lists. Original meshes remain for rollback.","PASS vessel IDs/poses/array order/shippingLane/lateArrival preserved; no new colliders/agents/lights; navigation and protected lighting/source files unchanged.","SceneSHA256="+Hash(scene.path)}.Concat(files.Select(p=>p.Key+"|"+p.Value)));
        }
        catch
        {
            foreach(var wrapper in wrappers)if(wrapper!=null)Object.DestroyImmediate(wrapper);if(recordRoot!=null)Object.DestroyImmediate(recordRoot);for(int i=0;i<old.Length;i++)if(old[i]!=null)old[i].enabled=oldStates[i];
            File.Copy(backup+"/Assets/Scenes/IslandLifeFinal.unity",scene.path,true);EditorSceneManager.OpenScene(scene.path);foreach(var path in GeneratedAssets().Except(previousAssets).ToArray())AssetDatabase.DeleteAsset(path);throw;
        }
    }
}
