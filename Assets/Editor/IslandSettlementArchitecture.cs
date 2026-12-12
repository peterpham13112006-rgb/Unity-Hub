using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.AI.Navigation;
using FloatingIslandDefense;
using Object = UnityEngine.Object;

// Cached residential meshes for the actual Island Life settlement pass.
// This authoring helper has no initialization hooks and never edits a scene by itself.
public static class IslandSettlementArchitecture
{
    const string Materials = "Assets/IslandLifeFinal/JapaneseIsland/Materials/";
    const string Wood="JI_Wood_Cedar", Dark="JI_Wood_Dark", Honey="JI_Wood_Honey", Stone="JI_Stone_Gray", Moss="JI_Stone_Moss", Plaster="JI_Plaster_Warm", Metal="JI_Metal";
    static readonly Dictionary<string,Material> palette=new Dictionary<string,Material>();
    public sealed class HouseSpec
    {
        public readonly float width,depth,height,rise,floor;
        public readonly string wall,roof,shape;
        public readonly int detail;
        public HouseSpec(float w,float d,float h,float r,string wall,string roof,string shape,int detail,float floor=.03f)
        {width=w;depth=d;height=h;rise=r;this.wall=wall;this.roof=roof;this.shape=shape;this.detail=detail;this.floor=floor;}
    }
    static readonly Dictionary<string,HouseSpec> specs=new Dictionary<string,HouseSpec>
    {
        {"HarborGable",new HouseSpec(1.40f,1.50f,.82f,.43f,Plaster,"Teal","gable",0)},
        {"FisherStilts",new HouseSpec(1.35f,1.70f,.80f,.29f,Wood,"Slate","hip",1,.12f)},
        {"NetmakersLean",new HouseSpec(1.65f,1.25f,.78f,.27f,Honey,"Slate","lean",2)},
        {"SailmakersLoft",new HouseSpec(1.40f,1.65f,1.42f,.36f,Plaster,"Teal","gable",3)},
        {"ForesterLog",new HouseSpec(1.50f,1.45f,.80f,.53f,Honey,"Slate","gable",4)},
        {"WoodlandAFrame",new HouseSpec(1.55f,1.60f,.76f,.80f,Wood,"Jade","steep",5)},
        {"RangerVeranda",new HouseSpec(1.90f,1.40f,.86f,.35f,Wood,"Slate","hip",6)},
        {"TimberGambrel",new HouseSpec(1.55f,1.70f,.94f,.60f,Honey,"Slate","gambrel",7)},
        {"StoneMiners",new HouseSpec(1.45f,1.45f,.83f,.39f,Stone,"Slate","gable",8)},
        {"QuarryTerrace",new HouseSpec(1.90f,1.35f,.86f,.12f,Stone,"Slate","terrace",9)},
        {"SmithsTownhouse",new HouseSpec(1.38f,1.60f,1.46f,.42f,Plaster,"Slate","gable",10)},
        {"MasonsRoundbay",new HouseSpec(1.70f,1.55f,.89f,.40f,Moss,"Jade","hip",11)},
        {"MeadowFarmhouse",new HouseSpec(1.95f,1.55f,.88f,.55f,Plaster,"Teal","gambrel",12)},
        {"GardenCottage",new HouseSpec(1.65f,1.50f,.82f,.42f,Plaster,"Jade","hip",13)},
        {"MillersLoft",new HouseSpec(1.45f,1.60f,1.38f,.52f,Honey,"Slate","gambrel",14)},
        {"SunroomHome",new HouseSpec(1.75f,1.60f,.83f,.38f,Plaster,"Jade","gable",15)},
        {"ScholarsGable",new HouseSpec(1.45f,1.60f,1.15f,.68f,Plaster,"Slate","steep",16)},
        {"MossStoneLodge",new HouseSpec(1.70f,1.45f,.84f,.45f,Moss,"Jade","gable",17)},
        {"ArchivistsTower",new HouseSpec(1.35f,1.45f,1.62f,.30f,Stone,"Slate","hip",18)},
        {"CourtyardHermit",new HouseSpec(1.90f,1.55f,.80f,.26f,Stone,"Teal","hip",19)},
        {"MinkaFarmstead",new HouseSpec(1.95f,1.55f,.90f,.60f,Plaster,"Jade","hip",20)},
        {"MachiyaTownhome",new HouseSpec(1.35f,1.80f,1.42f,.34f,Plaster,"Teal","curved",21)},
        {"TeaGardenHome",new HouseSpec(1.85f,1.45f,.83f,.33f,Plaster,"Teal","curved",22)},
        {"BambooCourtyard",new HouseSpec(1.65f,1.60f,.88f,.42f,Honey,"Jade","curved",23)}
    };
    static readonly string[][] regional={
        new[]{"HarborGable","FisherStilts","NetmakersLean","SailmakersLoft","GardenCottage","StoneMiners","RangerVeranda","MeadowFarmhouse"},
        new[]{"ForesterLog","WoodlandAFrame","RangerVeranda","TimberGambrel","MossStoneLodge","GardenCottage","MeadowFarmhouse","HarborGable"},
        new[]{"StoneMiners","QuarryTerrace","SmithsTownhouse","MasonsRoundbay","ForesterLog","TimberGambrel","ArchivistsTower","HarborGable"},
        new[]{"MeadowFarmhouse","GardenCottage","MillersLoft","SunroomHome","RangerVeranda","TimberGambrel","MinkaFarmstead","HarborGable"},
        new[]{"ScholarsGable","MossStoneLodge","ArchivistsTower","CourtyardHermit","MasonsRoundbay","StoneMiners","GardenCottage","SailmakersLoft"},
        new[]{"MinkaFarmstead","MachiyaTownhome","TeaGardenHome","BambooCourtyard","GardenCottage","FisherStilts","SunroomHome","HarborGable"}
    };
    static readonly string[] landmarks={"Seat_HarborCitadel","Seat_ForestWatchhold","Seat_IronBastion","Seat_MeadowManor","Seat_MoonstoneSanctum","Seat_ShogunKeep"};
    public static string[] StylesFor(int island)=>(string[])regional[Mathf.Clamp(island,0,5)].Clone();
    public static string LandmarkKind(int island)=>landmarks[Mathf.Clamp(island,0,5)];
    public static bool IsHouse(string kind)=>specs.ContainsKey(kind);
    public static Vector2 Footprint(string kind)
    {
        if(specs.TryGetValue(kind,out var s))return new Vector2(s.width+.50f+(s.detail==11?.28f:0),s.depth+1.0f);
        if(Array.IndexOf(landmarks,kind)>=0)return new Vector2(6.1f,6.2f);
        throw new ArgumentException("Unknown settlement architecture: "+kind);
    }
    public static GameObject Create(string kind,Transform parent,Vector3 position,Quaternion rotation,string outputFolder)
    {
        Footprint(kind);string folder=outputFolder+"/ResidentialArchitecture";EnsureFolder(folder);
        string path=folder+"/"+kind+".prefab";var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if(prefab==null)
        {
            var root=new GameObject(kind);
            try
            {
                var kit=new Kit(root.transform);
                if(specs.TryGetValue(kind,out var s))BuildHome(kit,s);else BuildLandmark(kit,kind);
                kit.Finish(folder,kind);
                if(s!=null)Door(root.transform,s.depth,s.floor,.50f,.67f,s.detail>=20?Dark:Wood);else Door(root.transform,3.0f,.03f,.88f,1.05f,Dark);
                var lod=root.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.006f,root.GetComponentsInChildren<Renderer>())});lod.RecalculateBounds();
                prefab=PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{Object.DestroyImmediate(root);}
        }
        var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);instance.transform.SetPositionAndRotation(position,rotation);UpdateDoorWorld(instance);
        return instance;
    }
    public static void FitGround(GameObject instance,Func<Vector3,float> ground)
    {
        var start=instance.transform.Find("ApproachStart");var end=instance.transform.Find("ApproachEnd");var ramp=instance.transform.Find("EntranceApproach");
        if(start!=null&&end!=null&&ramp!=null)
        {
            var a=start.position;a.y=ground(a)+.004f;var b=end.position;var direction=(b-a).normalized;
            ramp.SetPositionAndRotation((a+b)*.5f-Vector3.up*.012f,Quaternion.LookRotation(Vector3.Cross(instance.transform.right,direction),direction));
            ramp.localScale=new Vector3(specs.ContainsKey(instance.name)? .60f:.70f,Vector3.Distance(a,b),.024f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(ramp);
        }
        var foundation=instance.transform.Find("Structure collision • clear entrance/COL_0");var box=foundation!=null?foundation.GetComponent<BoxCollider>():null;
        if(box!=null)
        {
            float floor=foundation.TransformPoint(box.center+Vector3.up*box.size.y*.5f).y,low=floor;
            foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1}){var p=foundation.TransformPoint(box.center+new Vector3(x*box.size.x*.5f,0,z*box.size.z*.5f));low=Mathf.Min(low,ground(p)-.015f);}
            var skirt=GameObject.CreatePrimitive(PrimitiveType.Cube);skirt.name="Ground-fitted stone foundation";skirt.transform.SetParent(instance.transform,false);
            
            skirt.transform.position=new Vector3(instance.transform.position.x,(floor+low)*.5f,instance.transform.position.z);
            skirt.transform.localScale=new Vector3(box.size.x,Mathf.Max(.045f,floor-low),box.size.z);skirt.GetComponent<Renderer>().sharedMaterial=Mat(Stone);skirt.isStatic=true;
            var lod=instance.GetComponent<LODGroup>();if(lod!=null){var levels=lod.GetLODs();if(levels.Length>0){levels[0].renderers=levels[0].renderers.Concat(new[]{skirt.GetComponent<Renderer>()}).ToArray();lod.SetLODs(levels);lod.RecalculateBounds();}}
        }
        UpdateDoorWorld(instance);
    }
    public static void UpdateDoorWorld(GameObject instance)
    {
        var threshold=instance.transform.Find("DoorThreshold");
        foreach(var d in instance.GetComponentsInChildren<IssumDoor>())
        {d.threshold=threshold!=null?threshold.position:d.transform.position;d.outward=-instance.transform.forward;d.throughPassage=true;EditorUtility.SetDirty(d);PrefabUtility.RecordPrefabInstancePropertyModifications(d);}
    }
    static void EnsureFolder(string path)
    {path=path.Replace('\\','/').TrimEnd('/');if(AssetDatabase.IsValidFolder(path))return;int n=path.LastIndexOf('/');if(n<0)throw new ArgumentException(path);EnsureFolder(path.Substring(0,n));AssetDatabase.CreateFolder(path.Substring(0,n),path.Substring(n+1));}
    static Material Mat(string name)
    {if(palette.TryGetValue(name,out var m)&&m!=null)return m;m=AssetDatabase.LoadAssetAtPath<Material>(Materials+name+".mat");if(m==null)throw new FileNotFoundException(Materials+name+".mat");return palette[name]=m;}

    // Geometry is merged per reused material; collider and moving door nodes stay separate.
    sealed class Shape
    {
        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> triangles = new List<int>();
        public void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            int n = vertices.Count; vertices.AddRange(new[] { a, b, c });
            uv.AddRange(new[] { new Vector2(0, 0), new Vector2(Vector3.Distance(a,b)*2, 0), new Vector2(0,Vector3.Distance(a,c)*2) });
            triangles.AddRange(new[] { n, n + 1, n + 2 });
        }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int n = vertices.Count; vertices.AddRange(new[] { a, b, c, d });
            uv.AddRange(new[] { Vector2.zero, new Vector2(0, Vector3.Distance(a,b)*2), new Vector2(Vector3.Distance(b,c)*2,Vector3.Distance(a,b)*2),new Vector2(Vector3.Distance(b,c)*2,0) });
            triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
        }
    }
    sealed class Kit
    {
        public readonly Transform root;
        readonly Dictionary<string, Shape> bins = new Dictionary<string, Shape>();
        readonly List<(Vector3 center, Vector3 size, Quaternion rotation)> collisions = new List<(Vector3, Vector3, Quaternion)>();
        public Kit(Transform root) { this.root = root; }
        Shape S(string material) { if (!bins.TryGetValue(material,out var s)) bins[material]=s=new Shape(); return s; }
        public void Box(Vector3 center, Vector3 size, string material, bool collide=false, Quaternion? rotation=null)
        {
            var q = rotation ?? Quaternion.identity; var e = size*.5f;
            Vector3 P(float x,float y,float z)=>center+q*new Vector3(x*e.x,y*e.y,z*e.z);
            var s = S(material);
            s.Quad(P(-1,-1,-1),P(-1,1,-1),P(1,1,-1),P(1,-1,-1));
            s.Quad(P(1,-1,1),P(1,1,1),P(-1,1,1),P(-1,-1,1));
            s.Quad(P(1,-1,-1),P(1,1,-1),P(1,1,1),P(1,-1,1));
            s.Quad(P(-1,-1,1),P(-1,1,1),P(-1,1,-1),P(-1,-1,-1));
            s.Quad(P(-1,1,-1),P(-1,1,1),P(1,1,1),P(1,1,-1));
            s.Quad(P(-1,-1,1),P(-1,-1,-1),P(1,-1,-1),P(1,-1,1));
            if(collide) collisions.Add((center,size,q));
        }
        public void Beam(Vector3 a,Vector3 b,float width,string material,bool collide=false,float depth=-1)
        { Box((a+b)*.5f,new Vector3(width,(b-a).magnitude,depth<0?width:depth),material,collide,Quaternion.FromToRotation(Vector3.up,b-a)); }
        public void Tube(Vector3 a,Vector3 b,float bottom,float top,string material,int sides=10)
        {
            var q=Quaternion.FromToRotation(Vector3.up,b-a);float h=(b-a).magnitude;
            Vector3 P(float angle,float radius,float y)=>a+q*new Vector3(Mathf.Cos(angle)*radius,y,Mathf.Sin(angle)*radius);
            var s=S(material);
            for(int i=0;i<sides;i++) {float u=i*Mathf.PI*2/sides,v=(i+1)*Mathf.PI*2/sides;var p=P(u,bottom,0);var r=P(v,bottom,0);var t=P(u,top,h);var z=P(v,top,h);s.Quad(p,t,z,r);s.Tri(a,p,r);s.Tri(b,z,t);}
        }
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,string material,bool twoSided=false)
        {S(material).Quad(a,b,c,d);if(twoSided)S(material).Quad(d,c,b,a);}
        public void Tri(Vector3 a,Vector3 b,Vector3 c,string material,bool twoSided=false)
        {S(material).Tri(a,b,c);if(twoSided)S(material).Tri(c,b,a);}
        public void Marker(string name,Vector3 p) {var t=new GameObject(name).transform;t.SetParent(root,false);t.localPosition=p;}
        public void Ramp(float d,float floor)
        {
            var a=new Vector3(0,0,-d*.5f-.45f);var b=new Vector3(0,floor,-d*.5f);Marker("ApproachStart",a);Marker("ApproachEnd",b);
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name="EntranceApproach";g.transform.SetParent(root,false);g.transform.localPosition=(a+b)*.5f-Vector3.up*.01f;g.transform.localRotation=Quaternion.LookRotation(Vector3.Cross(Vector3.right,(b-a).normalized),(b-a).normalized);g.transform.localScale=new Vector3(.55f,(b-a).magnitude,.02f);g.GetComponent<Renderer>().sharedMaterial=Mat(Wood);g.isStatic=true;
        }
        public void Finish(string folder,string kind)
        {
            foreach(var pair in bins)
            {
                var mesh=new Mesh {name=kind+" · "+pair.Key,indexFormat=IndexFormat.UInt32};
                mesh.SetVertices(pair.Value.vertices);mesh.SetUVs(0,pair.Value.uv);mesh.SetTriangles(pair.Value.triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh,folder+"/"+kind+"-"+pair.Key+".asset");
                var g=new GameObject(pair.Key);g.transform.SetParent(root,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=Mat(pair.Key);r.receiveShadows=true;
                r.shadowCastingMode=pair.Key=="JI_WindowGlass"?ShadowCastingMode.Off:ShadowCastingMode.On;g.isStatic=true;
            }
            var collisionRoot=new GameObject("Structure collision • clear entrance").transform;collisionRoot.SetParent(root,false);
            int n=0;foreach(var c in collisions){var g=new GameObject("COL_"+n++);g.transform.SetParent(collisionRoot,false);g.transform.localPosition=c.center;g.transform.localRotation=c.rotation;g.AddComponent<BoxCollider>().size=c.size;g.isStatic=true;}
            root.gameObject.isStatic=true;
        }
    }


    static void Door(Transform root,float depth,float floor,float width,float height,string material)
    {
        var entrance=new GameObject("Openable residential entrance").transform;entrance.SetParent(root,false);entrance.localPosition=new Vector3(0,floor,-depth*.5f-.004f);
        var hinge=new GameObject("Door hinge • native F interaction").transform;hinge.SetParent(entrance,false);hinge.localPosition=new Vector3(-width*.5f,0,0);
        var blocker=hinge.gameObject.AddComponent<BoxCollider>();blocker.center=new Vector3(width*.5f,height*.5f,0);blocker.size=new Vector3(width-.015f,height,.025f);
        var modifier=hinge.gameObject.AddComponent<NavMeshModifier>();modifier.ignoreFromBuild=true;
        var leaf=GameObject.CreatePrimitive(PrimitiveType.Cube);leaf.name="Weathered door leaf";Object.DestroyImmediate(leaf.GetComponent<Collider>());leaf.transform.SetParent(hinge,false);leaf.transform.localPosition=blocker.center;leaf.transform.localScale=blocker.size;leaf.GetComponent<Renderer>().sharedMaterial=Mat(material);
        foreach(float y in new[]{height*.15f,height*.78f})
        {var band=GameObject.CreatePrimitive(PrimitiveType.Cube);band.name="Forged hinge strap";Object.DestroyImmediate(band.GetComponent<Collider>());band.transform.SetParent(hinge,false);band.transform.localPosition=new Vector3(width*.40f,y,-.018f);band.transform.localScale=new Vector3(width*.72f,.024f,.014f);band.GetComponent<Renderer>().sharedMaterial=Mat(Metal);}
        var handle=GameObject.CreatePrimitive(PrimitiveType.Cube);handle.name="Door handle";Object.DestroyImmediate(handle.GetComponent<Collider>());handle.transform.SetParent(hinge,false);handle.transform.localPosition=new Vector3(width*.83f,height*.49f,-.029f);handle.transform.localScale=new Vector3(.018f,.065f,.035f);handle.GetComponent<Renderer>().sharedMaterial=Mat(Metal);
        var zone=entrance.gameObject.AddComponent<BoxCollider>();zone.isTrigger=true;zone.center=new Vector3(0,height*.5f,0);zone.size=new Vector3(width+.08f,height+.10f,.12f);
        var door=entrance.gameObject.AddComponent<IssumDoor>();door.first=hinge;door.firstBlocker=blocker;door.firstAngle=-106;door.targetZone=zone;door.throughPassage=true;door.originalBlockers=Array.Empty<BoxCollider>();
    }
    static void Floor(Kit k,float w,float d,float y)
    {
        k.Box(new Vector3(0,y-.065f,0),new Vector3(w,.13f,d),Stone,true);
        for(int i=0;i<10;i++)k.Box(new Vector3((i-4.5f)*w/10,y+.004f,0),new Vector3(w/10-.006f,.012f,d-.05f),i%3==0?Honey:Wood);
    }
    static void Markers(Kit k,float d,float floor)
    {
        k.Ramp(d,floor);k.Marker("DoorThreshold",new Vector3(0,floor,-d*.5f));k.Marker("DoorOutside",new Vector3(0,0,-d*.5f-.70f));
        k.Marker("RoomCenter",new Vector3(0,floor+.015f,0));k.Marker("ServicePoint",new Vector3(0,0,-d*.5f-.50f));
    }
    static void WallWithWindows(Kit k,float w,float d,float floor,float height,string material,bool lattice)
    {
        float bottom=floor,top=floor+height,winBottom=bottom+.33f,winTop=bottom+.65f,halfWindow=.25f;
        foreach(int side in new[]{-1,1})
        {
            float strip=(d-.5f)*.5f;
            foreach(int z in new[]{-1,1})k.Box(new Vector3(side*w*.5f,(bottom+top)*.5f,z*(halfWindow+strip*.5f)),new Vector3(.06f,height,strip),material,true);
            k.Box(new Vector3(side*w*.5f,(bottom+winBottom)*.5f,0),new Vector3(.06f,winBottom-bottom,.5f),material,true);
            k.Box(new Vector3(side*w*.5f,(winTop+top)*.5f,0),new Vector3(.06f,top-winTop,.5f),material,true);
            k.Box(new Vector3(side*(w*.5f+.004f),(winBottom+winTop)*.5f,0),new Vector3(.008f,winTop-winBottom,.5f),"JI_WindowGlass");
            foreach(float z in new[]{-.27f,0,.27f})k.Box(new Vector3(side*(w*.5f+.022f),(winBottom+winTop)*.5f,z),new Vector3(.04f,.36f,.022f),Dark);
            foreach(float y in new[]{winBottom-.015f,winTop+.015f})k.Box(new Vector3(side*(w*.5f+.022f),y,0),new Vector3(.045f,.025f,.58f),Honey);
            if(lattice)foreach(float z in new[]{-.15f,-.075f,.075f,.15f})k.Box(new Vector3(side*(w*.5f+.03f),(winBottom+winTop)*.5f,z),new Vector3(.025f,.32f,.012f),Dark);
        }
        k.Box(new Vector3(0,(bottom+top)*.5f,d*.5f),new Vector3(w,height,.06f),material,true);
        const float opening=.55f;float frontSide=(w-opening)*.5f;
        foreach(int x in new[]{-1,1})k.Box(new Vector3(x*(opening*.5f+frontSide*.5f),(bottom+top)*.5f,-d*.5f),new Vector3(frontSide,height,.06f),material,true);
        if(height>=1.30f){k.Box(new Vector3(0,bottom+.83f,-d*.5f),new Vector3(opening,.24f,.06f),material,true);k.Box(new Vector3(0,(bottom+1.25f+top)*.5f,-d*.5f),new Vector3(opening,top-bottom-1.25f,.06f),material,true);k.Box(new Vector3(0,bottom+1.10f,-d*.5f),new Vector3(.38f,.30f,.008f),"JI_WindowGlass");foreach(float x in new[]{-.20f,0,.20f})k.Box(new Vector3(x,bottom+1.10f,-d*.5f-.035f),new Vector3(.025f,.34f,.035f),Dark);}else k.Box(new Vector3(0,(bottom+.71f+top)*.5f,-d*.5f),new Vector3(opening,Mathf.Max(.04f,height-.71f),.06f),material,true);
        foreach(float x in new[]{-.285f,.285f})k.Box(new Vector3(x,bottom+.355f,-d*.5f-.02f),new Vector3(.045f,.71f,.065f),Dark,true);
        k.Box(new Vector3(0,bottom+.72f,-d*.5f-.025f),new Vector3(.62f,.05f,.07f),Honey);
    }
    static void Roof(Kit k,float w,float d,float eave,float rise,string shape,string paletteName)
    {
        string Tile(int n)=>"JI_Roof_"+paletteName+"_"+(Mathf.Abs(n)%3);
        float Profile(float u)
        {
            if(shape=="gambrel")return eave+rise*(u<.45f?1-u*.45f:Mathf.Lerp(.7975f,0,(u-.45f)/.55f));
            return eave+rise*(1-u)+(shape=="curved"?Mathf.Pow(u,5)*.14f:0);
        }
        if(shape=="terrace")
        {
            k.Box(new Vector3(0,eave+.025f,0),new Vector3(w,.06f,d),Stone);
            foreach(int x in new[]{-1,1})k.Box(new Vector3(x*(w*.5f-.025f),eave+.15f,0),new Vector3(.07f,.22f,d),Stone);
            foreach(int z in new[]{-1,1})k.Box(new Vector3(0,eave+.15f,z*(d*.5f-.025f)),new Vector3(w,.22f,.07f),Stone);
            return;
        }
        if(shape=="hip")
        {
            float ridge=d*.25f;var a=new Vector3(0,eave+rise,-ridge);var b=new Vector3(0,eave+rise,ridge);
            foreach(int side in new[]{-1,1})
            {
                var c=new Vector3(side*w*.5f,eave,-d*.5f);var f=new Vector3(side*w*.5f,eave,d*.5f);
                k.Quad(c,a,b,f,Tile(side+1),true);for(int r=1;r<6;r++){float t=r/6f;k.Beam(Vector3.Lerp(c,a,t),Vector3.Lerp(f,b,t),.018f,Dark);}
                k.Beam(c,a,.05f,Honey);k.Beam(f,b,.05f,Honey);
            }
            foreach(int z in new[]{-1,1})k.Tri(new Vector3(-w*.5f,eave,z*d*.5f),new Vector3(0,eave+rise,z*ridge),new Vector3(w*.5f,eave,z*d*.5f),Tile(z+2),true);
            k.Beam(a,b,.06f,Dark);return;
        }
        if(shape=="lean")
        {
            float Y(float x)=>eave+rise*(x/w+.5f);
            for(int c=0;c<8;c++){float x0=-w*.5f+c*w/8,x1=x0+w/8+.01f;k.Quad(new Vector3(x0,Y(x0),-d*.5f),new Vector3(x0,Y(x0),d*.5f),new Vector3(x1,Y(x1),d*.5f),new Vector3(x1,Y(x1),-d*.5f),Tile(c),true);}
            foreach(int z in new[]{-1,1})k.Tri(new Vector3(-w*.5f,eave,z*d*.5f),new Vector3(w*.5f,eave+rise,z*d*.5f),new Vector3(w*.5f,eave,z*d*.5f),Wood,true);
            k.Box(new Vector3(w*.5f,eave+rise*.5f,0),new Vector3(.03f,rise,d),Wood);return;
        }
        foreach(int side in new[]{-1,1})for(int r=0;r<5;r++)for(int c=0;c<7;c++)
        {
            float u0=r/5f,u1=(r+1)/5f,x0=side*u0*w*.5f,x1=side*u1*w*.5f,z0=-d*.5f+c*d/7,z1=z0+d/7+.009f;
            k.Quad(new Vector3(x0,Profile(u0),z0),new Vector3(x0,Profile(u0),z1),new Vector3(x1,Profile(u1),z1),new Vector3(x1,Profile(u1),z0),Tile(r+c),true);
        }
        foreach(int z in new[]{-1,1})
        {
            k.Tri(new Vector3(-w*.5f,eave,z*d*.5f),new Vector3(0,eave+rise,z*d*.5f),new Vector3(w*.5f,eave,z*d*.5f),Wood,true);
            foreach(int side in new[]{-1,1})for(int r=0;r<5;r++)k.Beam(new Vector3(side*r/5f*w*.5f,Profile(r/5f)+.018f,z*d*.5f),new Vector3(side*(r+1)/5f*w*.5f,Profile((r+1)/5f)+.018f,z*d*.5f),.045f,Dark);
        }
        k.Beam(new Vector3(0,eave+rise+.02f,-d*.5f-.025f),new Vector3(0,eave+rise+.02f,d*.5f+.025f),.055f,Honey);
    }
    static void Table(Kit k,Vector3 p,float w=.45f,float d=.26f)
    {k.Box(p+Vector3.up*.27f,new Vector3(w,.035f,d),Honey,true);foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})k.Box(p+new Vector3(x*w*.4f,.13f,z*d*.4f),new Vector3(.035f,.26f,.035f),Dark);}
    static void BoxProp(Kit k,Vector3 p,float size=.18f)
    {k.Box(p+Vector3.up*size*.5f,Vector3.one*size,Wood,true);foreach(float y in new[]{.025f,size-.025f})k.Box(p+Vector3.up*y,new Vector3(size+.007f,.020f,size+.007f),Dark);}
    static void Pot(Kit k,Vector3 p,float size=.07f)
    {k.Tube(p,p+Vector3.up*.12f,size*.65f,size,"JI_Pottery",8);k.Tube(p+Vector3.up*.12f,p+Vector3.up*.17f,size,size*.6f,"JI_Pottery",8);}
    static void Lantern(Kit k,Vector3 p)
    {k.Box(p,new Vector3(.09f,.14f,.09f),"JI_LanternPaper");foreach(float y in new[]{-.08f,.08f})k.Box(p+Vector3.up*y,new Vector3(.105f,.018f,.105f),Dark);k.Beam(p+Vector3.up*.09f,p+Vector3.up*.19f,.012f,Metal);}
    static void Interior(Kit k,HouseSpec s)
    {
        float y=s.floor;var bed=new Vector3(-s.width*.5f+.25f,y+.08f,s.depth*.5f-.34f);
        k.Box(bed,new Vector3(.34f,.13f,.60f),Dark,true);k.Box(bed+Vector3.up*.085f,new Vector3(.33f,.045f,.57f),s.detail>=20?"JI_Tatami":"JI_Linen");
        k.Box(bed+new Vector3(0,.12f,.19f),new Vector3(.25f,.055f,.13f),"JI_Linen");k.Box(bed+new Vector3(0,.12f,-.10f),new Vector3(.34f,.025f,.28f),s.detail%2==0?"JI_Indigo":"JI_Red");
        if(s.height<1.3f)Table(k,new Vector3(s.width*.5f-.29f,y,s.depth*.5f-.26f),.40f,.28f);
        else Table(k,new Vector3(-s.width*.5f+.29f,y,-.10f),.40f,.22f);
        BoxProp(k,new Vector3(s.width*.5f-.17f,y,s.depth*.5f-.15f),.17f);Pot(k,new Vector3(s.width*.5f-.28f,y+.30f,s.depth*.5f-.24f));
        k.Box(new Vector3(0,y+.08f,s.depth*.5f-.075f),new Vector3(.45f,.15f,.12f),Honey,true);
        k.Box(new Vector3(0,y+.38f,s.depth*.5f-.065f),new Vector3(.52f,.035f,.12f),Dark);for(int i=0;i<4;i++)k.Box(new Vector3((i-1.5f)*.07f,y+.43f,s.depth*.5f-.075f),new Vector3(.045f,.09f,.08f),i%2==0?"JI_Indigo":"JI_Linen");
        if(s.height>=1.30f)
        {
            float width=.29f,back=s.depth*.5f-.06f;int count=13;float rise=.76f/count,run=(s.depth-.24f)/count;
            for(int i=0;i<count;i++){float h=(i+1)*rise;k.Box(new Vector3(s.width*.5f-.23f,y+h*.5f,-s.depth*.5f+.17f+(i+.5f)*run),new Vector3(width,h,run+.003f),Wood,true);}
            k.Box(new Vector3(-.145f,y+.745f,back-.15f),new Vector3(s.width-.41f,.03f,.30f),Wood,true);
            k.Box(new Vector3(0,y+.745f,back-.05f),new Vector3(s.width-.12f,.03f,.10f),Wood,true);
            k.Marker("StairBottom",new Vector3(s.width*.5f-.23f,y+.01f,-s.depth*.5f+.13f));k.Marker("StairTop",new Vector3(s.width*.5f-.23f,y+.765f,back-.13f));k.Marker("LoftLanding",new Vector3(-.21f,y+.765f,back-.15f));
            foreach(float x in new[]{-s.width*.5f+.07f,s.width*.5f-.07f})k.Beam(new Vector3(x,y+.78f,back-.34f),new Vector3(x,y+1.02f,back-.34f),.025f,Dark);
        }
    }
    static void BuildHome(Kit k,HouseSpec s)
    {
        float w=s.width,d=s.depth,f=s.floor,h=f+s.height;Floor(k,w,d,f);Markers(k,d,f);WallWithWindows(k,w,d,f,s.height,s.wall,s.detail>=20);
        foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})k.Box(new Vector3(x*w*.5f,f+s.height*.5f,z*d*.5f),new Vector3(.075f,s.height,.075f),Dark);
        foreach(float y in new[]{f+.08f,h-.035f}){foreach(int x in new[]{-1,1})k.Box(new Vector3(x*(w*.5f+.01f),y,0),new Vector3(.065f,.05f,d+.08f),Honey);foreach(int z in new[]{-1,1})k.Box(new Vector3(0,y,z*(d*.5f+.01f)),new Vector3(w+.08f,.05f,.065f),Honey);}
        Roof(k,w+.30f,d+.32f,h+.025f,s.rise,s.shape,s.roof);Interior(k,s);Lantern(k,new Vector3(-.36f,f+.64f,-d*.5f-.12f));
        if(s.detail%4==0||s.detail==8||s.detail==17)
        {var p=new Vector3(w*.5f-.18f,h+.05f,d*.5f-.25f);k.Box(p,new Vector3(.18f,.62f,.20f),s.wall==Stone?Moss:Stone);k.Box(p+Vector3.up*.33f,new Vector3(.25f,.05f,.27f),Dark);}
        if(s.detail==0||s.detail==6||s.detail==12||s.detail==13||s.detail>=20)
        {
            k.Box(new Vector3(0,f-.012f,-d*.5f-.18f),new Vector3(w+.12f,.045f,.36f),Wood,true);
            foreach(int x in new[]{-1,1}){k.Box(new Vector3(x*(w*.5f-.03f),f+.32f,-d*.5f-.34f),new Vector3(.045f,.64f,.045f),Dark);k.Beam(new Vector3(x*(w*.5f-.03f),f+.62f,-d*.5f-.34f),new Vector3(x*(w*.5f-.03f),h,-d*.5f),.035f,Honey);}
            float y=h-.18f;for(int r=0;r<3;r++)k.Quad(new Vector3(-w*.5f-.1f,y-r*.05f,-d*.5f-r*.15f),new Vector3(w*.5f+.1f,y-r*.05f,-d*.5f-r*.15f),new Vector3(w*.5f+.1f,y-(r+1)*.05f,-d*.5f-(r+1)*.15f),new Vector3(-w*.5f-.1f,y-(r+1)*.05f,-d*.5f-(r+1)*.15f),"JI_Roof_"+s.roof+"_"+(r%3),true);
        }
        if(s.detail==1)
        {foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})k.Box(new Vector3(x*w*.42f,-.04f,z*d*.42f),new Vector3(.09f,.30f,.09f),Dark);for(int i=0;i<5;i++)k.Beam(new Vector3(-w*.5f-.035f,f+.18f,-.4f+i*.2f),new Vector3(-w*.5f-.035f,f+.65f,-.25f+i*.2f),.012f,"JI_Linen");}
        if(s.detail==2)
        {k.Box(new Vector3(w*.5f-.25f,f+.025f,-d*.5f-.26f),new Vector3(.35f,.035f,.36f),Wood);for(int i=0;i<5;i++)k.Beam(new Vector3(w*.5f-.37f+i*.06f,f+.04f,-d*.5f-.25f),new Vector3(w*.5f-.37f+i*.06f,f+.20f,-d*.5f-.30f),.015f,"JI_Linen");}
        if(s.detail==4||s.detail==7)
        {foreach(int x in new[]{-1,1})for(int i=0;i<7;i++)k.Tube(new Vector3(x*(w*.5f+.015f),f+.1f+i*.1f,-d*.5f),new Vector3(x*(w*.5f+.015f),f+.1f+i*.1f,d*.5f),.040f,.037f,Honey,7);}
        if(s.detail==5)
        {foreach(int x in new[]{-1,1})k.Beam(new Vector3(x*w*.5f,f,-d*.5f-.055f),new Vector3(0,h+s.rise,-d*.5f-.055f),.075f,Honey);}
        if(s.detail==3||s.detail==10||s.detail==14||s.detail==21)
        {foreach(int z in new[]{-1,1}){k.Box(new Vector3(0,f+.79f,z*(d*.5f+.035f)),new Vector3(w+.09f,.075f,.07f),Dark);foreach(int x in new[]{-1,1})k.Beam(new Vector3(x*w*.5f,f+.82f,z*(d*.5f+.05f)),new Vector3(x*.22f,f+1.25f,z*(d*.5f+.05f)),.045f,Honey);}
            k.Box(new Vector3(0,f+1.10f,-d*.5f-.045f),new Vector3(.35f,.27f,.015f),"JI_WindowGlass");foreach(float x in new[]{-.19f,0,.19f})k.Box(new Vector3(x,f+1.10f,-d*.5f-.06f),new Vector3(.025f,.30f,.035f),Dark);}
        if(s.detail==9)
        {for(int i=0;i<5;i++)k.Box(new Vector3((i-2)*.32f,h+.29f,-d*.5f+.05f),new Vector3(.16f,.19f,.14f),Stone);Pot(k,new Vector3(-w*.35f,h+.08f,0),.11f);}
        if(s.detail==11)
        {float x=-w*.5f-.10f;k.Tube(new Vector3(x,f+.22f,.28f),new Vector3(x,f+.63f,.28f),.20f,.20f,Stone,8);k.Tube(new Vector3(x,f+.63f,.28f),new Vector3(x,f+.91f,.28f),.24f,0,"JI_Roof_Jade_1",8);}
        if(s.detail==13||s.detail==15||s.detail==22||s.detail==23)
        {foreach(int side in new[]{-1,1}){k.Box(new Vector3(side*(w*.5f+.06f),f+.18f,0),new Vector3(.16f,.12f,.48f),Wood);for(int i=0;i<3;i++){var p=new Vector3(side*(w*.5f+.06f),f+.26f,(i-1)*.12f);k.Tube(p,p+Vector3.up*.12f,.018f,.009f,"JI_Bamboo_Stem",6);k.Quad(p+new Vector3(-.055f,.08f,0),p+new Vector3(0,.12f,.03f),p+new Vector3(.055f,.08f,0),p+new Vector3(0,.12f,-.03f),"JI_Bamboo_Leaf",true);}}}
        if(s.detail==15)
        {for(int i=0;i<4;i++)k.Box(new Vector3(w*.5f+.035f,f+.49f,-.20f+i*.133f),new Vector3(.03f,.33f,.025f),Honey);}
        if(s.detail==18)
        {float y=f+1.10f;k.Box(new Vector3(0,y,-d*.5f-.025f),new Vector3(.30f,.32f,.02f),"JI_WindowGlass");foreach(float x in new[]{-.17f,0,.17f})k.Box(new Vector3(x,y,-d*.5f-.04f),new Vector3(.025f,.36f,.03f),Honey);}
        if(s.detail==19)
        {foreach(int x in new[]{-1,1}){k.Box(new Vector3(x*w*.5f,f+.14f,-d*.5f-.25f),new Vector3(.12f,.28f,.38f),Moss);Pot(k,new Vector3(x*w*.5f,f+.30f,-d*.5f-.22f),.085f);}}
        if(s.detail==20)
        {foreach(int side in new[]{-1,1})k.Beam(new Vector3(side*w*.5f,h+.07f,-d*.5f-.12f),new Vector3(0,h+s.rise+.10f,-d*.22f),.07f,Dark);}
        if(s.detail==23)
        {foreach(int x in new[]{-1,1})for(int i=0;i<4;i++)k.Tube(new Vector3(x*(w*.5f+.09f),f,-d*.5f+.2f+i*.25f),new Vector3(x*(w*.5f+.09f),f+.82f,-d*.5f+.2f+i*.25f),.018f,.014f,"JI_Bamboo_Stem",7);}
    }
    static void Turret(Kit k,Vector3 p,float height,float radius,string wall,string roof,bool battlement)
    {
        k.Tube(p,p+Vector3.up*height,radius,radius*.93f,wall,12);k.Box(p+Vector3.up*height*.5f,new Vector3(radius*1.40f,height,radius*1.40f),wall,true);
        foreach(float y in new[]{.18f,height*.55f,height-.10f})k.Tube(p+Vector3.up*y,p+Vector3.up*(y+.07f),radius*1.04f,radius*1.04f,Dark,12);
        if(battlement){for(int i=0;i<10;i++){float a=i*Mathf.PI/5;k.Box(p+new Vector3(Mathf.Cos(a)*radius,height+.12f,Mathf.Sin(a)*radius),new Vector3(.17f,.25f,.17f),wall);}}
        else{k.Tube(p+Vector3.up*height,p+Vector3.up*(height+.62f),radius*1.20f,0,"JI_Roof_"+roof+"_1",12);k.Tube(p+Vector3.up*(height+.62f),p+Vector3.up*(height+.92f),.012f,.012f,Dark,6);k.Quad(p+new Vector3(0,height+.90f,0),p+new Vector3(.36f,height+.83f,0),p+new Vector3(.32f,height+.65f,0),p+new Vector3(0,height+.70f,0),"JI_Indigo",true);}
        foreach(int z in new[]{-1,1})k.Box(p+new Vector3(0,height*.68f,z*(radius+.005f)),new Vector3(.08f,.25f,.018f),Dark);
    }
    static void GreatHall(Kit k,float w,float d,float h,string wall,string shape,string roof)
    {
        Floor(k,w,d,.03f);Markers(k,d,.03f);
        foreach(int x in new[]{-1,1})k.Box(new Vector3(x*(w*.25f+.23f),h*.5f,-d*.5f),new Vector3(w*.5f-.46f,h,.12f),wall,true);
        k.Box(new Vector3(0,(h+1.12f)*.5f,-d*.5f),new Vector3(.94f,h-1.12f,.12f),wall,true);
        foreach(int x in new[]{-1,1})k.Box(new Vector3(x*w*.5f,h*.5f,0),new Vector3(.12f,h,d),wall,true);
        k.Box(new Vector3(0,h*.5f,d*.5f),new Vector3(w,h,.12f),wall,true);
        foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})k.Box(new Vector3(x*w*.5f,h*.5f,z*d*.5f),new Vector3(.14f,h,.14f),Dark);
        Roof(k,w+.35f,d+.35f,h+.04f,.70f,shape,roof);
        Table(k,new Vector3(0,.03f,d*.5f-.55f),1.0f,.40f);k.Box(new Vector3(0,.33f,d*.5f-.55f),new Vector3(.70f,.018f,.30f),"JI_Linen");
        foreach(int x in new[]{-1,1}){BoxProp(k,new Vector3(x*(w*.5f-.30f),.03f,d*.5f-.28f),.28f);Lantern(k,new Vector3(x*.66f,.96f,-d*.5f-.15f));}
    }
    static void CourtWall(Kit k,bool timber,string wall)
    {
        foreach(int x in new[]{-1,1})
        {
            if(timber)for(int i=0;i<12;i++)k.Tube(new Vector3(x*2.33f,0,-2.2f+i*.39f),new Vector3(x*2.33f,1.15f,-2.2f+i*.39f),.07f,.045f,Wood,7);
            else{k.Box(new Vector3(x*2.33f,.42f,0),new Vector3(.18f,1.24f,4.55f),wall,true);for(int i=0;i<10;i++)k.Box(new Vector3(x*2.33f,1.15f,-2.08f+i*.46f),new Vector3(.23f,.22f,.23f),wall);}
            k.Box(new Vector3(x*1.54f,.40f,-2.28f),new Vector3(1.45f,1.2f,.18f),wall,true);
        }
    }
    static void BuildLandmark(Kit k,string kind)
    {
        int n=Array.IndexOf(landmarks,kind);string wall=n==1?Honey:n==3||n==5?Plaster:n==4?Moss:Stone;
        GreatHall(k,3.25f,3.0f,n==5?1.75f:1.45f,wall,n==5?"curved":"gable",n==1||n==2?"Slate":n==4?"Jade":"Teal");CourtWall(k,n==1,wall);
        if(n==0)
        {foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})Turret(k,new Vector3(x*2.23f,0,z*2.16f),z<0?2.05f:2.65f,.43f,Stone,"Slate",z<0);k.Box(new Vector3(0,1.90f,0),new Vector3(1.5f,.30f,1.5f),Stone);Roof(k,1.80f,1.80f,2.08f,.80f,"hip","Slate");}
        if(n==1)
        {foreach(int x in new[]{-1,1})Turret(k,new Vector3(x*2.16f,0,-2.12f),x<0?3.25f:2.0f,.36f,Honey,"Slate",false);foreach(int x in new[]{-1,1})for(int y=0;y<7;y++)k.Beam(new Vector3(x*1.65f,.15f+y*.18f,-1.55f),new Vector3(x*1.65f,.15f+y*.18f,1.55f),.10f,Wood);k.Beam(new Vector3(-2.15f,1.42f,-1.95f),new Vector3(2.15f,1.42f,-1.95f),.15f,Dark);}
        if(n==2)
        {foreach(int x in new[]{-1,1}){Turret(k,new Vector3(x*2.15f,0,-2.10f),2.4f,.46f,Stone,"Slate",true);k.Box(new Vector3(x*.86f,2.12f,1.05f),new Vector3(.43f,1.65f,.43f),Moss);k.Box(new Vector3(x*.86f,3.0f,1.05f),new Vector3(.58f,.14f,.58f),Metal);for(int y=0;y<4;y++)k.Box(new Vector3(x*.86f,1.45f+y*.38f,1.05f),new Vector3(.47f,.08f,.47f),Dark);}k.Box(new Vector3(0,1.1f,-2.29f),new Vector3(1.25f,.22f,.25f),Metal);}
        if(n==3)
        {Turret(k,new Vector3(-2.12f,0,-2.10f),3.1f,.40f,Plaster,"Teal",false);Turret(k,new Vector3(2.12f,0,-2.10f),1.75f,.38f,Stone,"Teal",false);foreach(int x in new[]{-1,1})for(int z=0;z<4;z++)k.Beam(new Vector3(x*1.69f,.1f,-1.35f+z*.85f),new Vector3(x*1.69f,1.4f,-.9f+z*.85f),.07f,Dark);k.Box(new Vector3(-2.12f,2.65f,-2.515f),new Vector3(.42f,.42f,.025f),"JI_Linen");k.Beam(new Vector3(-2.12f,2.65f,-2.54f),new Vector3(-2.12f,2.81f,-2.54f),.018f,Dark);k.Beam(new Vector3(-2.12f,2.65f,-2.54f),new Vector3(-1.99f,2.65f,-2.54f),.018f,Dark);}
        if(n==4)
        {foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1}){var p=new Vector3(x*2.14f,0,z*2.10f);Turret(k,p,2.15f+(z>0?.65f:0),.36f,Moss,"Jade",true);k.Tube(p+Vector3.up*2.85f,p+Vector3.up*3.25f,.12f,0,Metal,6);}k.Box(new Vector3(0,2.20f,0),new Vector3(1.35f,.38f,1.35f),Moss);k.Tube(new Vector3(0,2.40f,0),new Vector3(0,3.5f,0),.48f,.22f,Moss,8);k.Tube(new Vector3(0,3.5f,0),new Vector3(0,3.8f,0),.53f,.06f,"JI_Roof_Jade_1",8);}
        if(n==5)
        {foreach(int x in new[]{-1,1})Turret(k,new Vector3(x*2.15f,0,-2.10f),1.5f,.37f,Stone,"Jade",false);for(int level=0;level<3;level++){float w=2.70f-level*.62f,d=2.30f-level*.48f,y=1.75f+level*.78f;k.Box(new Vector3(0,y+.24f,0),new Vector3(w,.48f,d),Plaster);foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})k.Box(new Vector3(x*w*.5f,y+.23f,z*d*.5f),new Vector3(.08f,.50f,.08f),Dark);Roof(k,w+.48f,d+.48f,y+.50f,.42f,"curved","Teal");}k.Tube(new Vector3(0,4.0f,0),new Vector3(0,4.45f,0),.025f,.012f,Metal,7);}
        foreach(int x in new[]{-1,1}){k.Box(new Vector3(x*.48f,.57f,-1.53f),new Vector3(.065f,1.15f,.10f),Honey);k.Box(new Vector3(x*.86f,.035f,-2.38f),new Vector3(.40f,.07f,.28f),Stone,true);}
    }
}
