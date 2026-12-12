using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using IslandLife;
using Object=UnityEngine.Object;

// Explicit read-only inventory. It never edits a scene, source asset, renderer or active flag.
[InitializeOnLoad] public static class IslandSceneryInventory
{
    const string Report="SketchfabReports/SceneryInventory";
    static IslandSceneryInventory(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        var request=Report+"/Action.request";
        if(!File.Exists(request)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        string action=File.ReadAllText(request).Trim();File.Delete(request);
        try{if(action!="Inspect")throw new ArgumentException(action);Inspect();File.WriteAllText(Report+"/Result.txt","Inspect OK "+DateTime.Now.ToString("O"));}
        catch(Exception e){Directory.CreateDirectory(Report);File.WriteAllText(Report+"/Failure.txt",e.ToString());Debug.LogException(e);}
    }
    static string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
    static string Source(MeshFilter f)=>AssetDatabase.GetAssetPath(f.sharedMesh).Replace('\\','/');
    static bool Primitive(MeshFilter f)
    {
        var p=Source(f);return p==""||p.Contains("unity default resources")||p.Contains("unity_builtin_extra");
    }
    static bool Word(string value,params string[] words)=>words.Any(w=>value.IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0);
    static string Kind(MeshFilter f)
    {
        var path=PathOf(f.transform);var mesh=f.sharedMesh.name;var source=Source(f);var text=path+" "+mesh+" "+source;
        if(Word(text,"/Vegetation/","Tree","Tán cây","Cây bóng","Cây khối","Thân cây","Tán tròn","Coconut","Palm","thông","Spruce","Anh đào","MangoTree","BananaPlant"))return "Vegetation";
        if(Word(text,"Đá ven","Đá bờ","Boulder","/Rocks/","Rock_","Waystone","Trụ đá tự nhiên","Đá cảnh","Đá xám","Đá rêu"))return "Rock";
        if(source.StartsWith("Assets/Art/Props/",StringComparison.Ordinal))return "OriginalProp";
        if(Primitive(f)&&Word(text,"Mẫu trưng bày","Hàng bày","Thùng","Tảng đá","Tán lá","Bụi cây","Quả trên","Đống củi","Sạp hàng","Ghế đá"))return "OtherPrimitiveScenery";
        return null;
    }
    public static void Inspect()
    {
        var scene=SceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Need saved main scene in Edit Mode");
        Directory.CreateDirectory(Report);
        var all=Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None)
            .Where(f=>f.sharedMesh!=null&&f.gameObject.scene==scene&&f.GetComponent<MeshRenderer>()!=null).ToArray();
        var selected=all.Where(f=>Kind(f)!=null).ToArray();
        var rows=new List<string>{"READ ONLY saved main-scene scenery inventory "+DateTime.Now.ToString("O"),
            "Scenery components="+selected.Length+" activeVisible="+selected.Count(f=>f.gameObject.activeInHierarchy&&f.GetComponent<MeshRenderer>().enabled),
            "Primitive means built-in/no asset mesh only; not evidence of a defect. Active visible items are grouped below. No objects/geometry/materials/flags changed."};
        foreach(var g in selected.GroupBy(Kind))rows.Add("KIND "+g.Key+" total="+g.Count()+" active="+g.Count(f=>f.gameObject.activeInHierarchy&&f.GetComponent<MeshRenderer>().enabled));
        foreach(var g in selected.Where(f=>f.gameObject.activeInHierarchy&&f.GetComponent<MeshRenderer>().enabled)
            .GroupBy(f=>(kind:Kind(f),asset:Source(f),mesh:f.sharedMesh.name,vertices:f.sharedMesh.vertexCount))
            .OrderByDescending(g=>g.Key.kind=="Vegetation"&&g.Any(Primitive)).ThenByDescending(g=>g.Count()))
        {
            var items=g.ToArray();var first=items[0];var mats=items.SelectMany(f=>f.GetComponent<MeshRenderer>().sharedMaterials).Where(m=>m!=null).Distinct().ToArray();
            rows.Add("GROUP kind="+g.Key.kind+" count="+items.Length+" primitive="+Primitive(first)+" vertices="+g.Key.vertices+" mesh="+g.Key.mesh+" source="+g.Key.asset);
            rows.Add(" REGIONS "+string.Join(";",items.GroupBy(f=>IslandRegionContext.RegionFor(f.GetComponent<MeshRenderer>().bounds.center)).Select(r=>r.Key+"="+r.Count())));
            rows.Add(" MATERIALS "+string.Join(";",mats.Take(12).Select(m=>m.name+"/"+(m.shader!=null?m.shader.name:"NULL")+" baseMap="+(m.HasProperty("_BaseMap")&&m.GetTexture("_BaseMap")!=null)+" normal="+(m.HasProperty("_BumpMap")&&m.GetTexture("_BumpMap")!=null))));
            foreach(var f in items.Take(5)){var r=f.GetComponent<MeshRenderer>();rows.Add(" SAMPLE "+PathOf(f.transform)+" | world="+r.bounds+" | root="+f.transform.root.name);}
        }
        rows.Add("Unused reviewed OBJ sources (all scene states):");
        foreach(string name in new[]{"CampLogSeat","PeltDryingFrame","WeaponRack_Spears","DriftwoodLog_A","DriftwoodLog_B","BurlapSack","CoconutDrop"})
            rows.Add(" SOURCE "+name+" count="+all.Count(f=>Path.GetFileNameWithoutExtension(Source(f))==name)+" active="+all.Count(f=>Path.GetFileNameWithoutExtension(Source(f))==name&&f.gameObject.activeInHierarchy&&f.GetComponent<MeshRenderer>().enabled));
        File.WriteAllLines(Report+"/Inventory.txt",rows);
        // Keep the exact provenance of primitive rocks separate from the grouped sample limit.
        File.WriteAllLines(Report+"/PrimitiveRockDetails.txt",selected.Where(f=>Kind(f)=="Rock"&&Primitive(f)&&f.sharedMesh.name=="Sphere"&&f.gameObject.activeInHierarchy&&f.GetComponent<MeshRenderer>().enabled)
            .Select(f=>PathOf(f.transform)+" | name="+f.name+" region="+IslandRegionContext.RegionFor(f.GetComponent<MeshRenderer>().bounds.center)+" world="+f.GetComponent<MeshRenderer>().bounds+" root="+f.transform.root.name));
        if(scene.isDirty)throw new InvalidOperationException("Unexpected scene dirty state after read-only inventory");
    }
}
