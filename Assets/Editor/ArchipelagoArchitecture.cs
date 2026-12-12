using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Authored building kit for the live archipelago expansion. Invoked explicitly by
// the integration builder; this file never polls, imports, opens, or edits scenes.
public static class ArchipelagoArchitecture
{
    public static readonly string[] Kinds = { "ForestLodge", "Sawmill", "MineHeadframe", "Forge", "Warehouse", "Greenhouse", "Windmill", "Granary", "StoneShrine", "Observatory", "Ruins", "TeaHouse", "PotteryKiln", "ToriiGate", "Watchtower" };
    const string Materials = "Assets/IslandLifeFinal/JapaneseIsland/Materials/";
    static readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();
    public static Vector2 Footprint(string kind)
    {
        switch (kind)
        {
            case "ForestLodge": return new Vector2(2.15f, 2.25f);
            case "Sawmill": return new Vector2(2.05f, 2.35f);
            case "MineHeadframe": return new Vector2(1.8f, 2.3f);
            case "Forge": return new Vector2(2.05f, 2.3f);
            case "Warehouse": return new Vector2(2.2f, 2.4f);
            case "Greenhouse": return new Vector2(2.15f, 2.3f);
            case "Windmill": return new Vector2(2.4f, 2.3f);
            case "Granary": return new Vector2(2.0f, 2.3f);
            case "StoneShrine": return new Vector2(1.85f, 2.5f);
            case "Observatory": return new Vector2(2.1f, 2.45f);
            case "Ruins": return new Vector2(2.15f, 2.4f);
            case "TeaHouse": return new Vector2(2.2f, 2.4f);
            case "PotteryKiln": return new Vector2(2.05f, 2.3f);
            case "ToriiGate": return new Vector2(2.4f, .8f);
            case "Watchtower": return new Vector2(2.0f, 3.6f);
            default: throw new ArgumentException("Unknown architecture kind: " + kind);
        }
    }
    public static GameObject Create(string kind, Transform parent, Vector3 position, Quaternion rotation, string outputFolder)
    {
        Footprint(kind); // Validate before any mutation.
        EnsureFolder(outputFolder); EnsureFolder(outputFolder + "/Architecture");
        var path = outputFolder + "/Architecture/" + kind + ".prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            var root = new GameObject(kind);
            try
            {
                var kit = new Kit(root.transform);
                Build(kind, kit);
                kit.Finish(outputFolder + "/Architecture", kind);
                prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.transform.SetPositionAndRotation(position, rotation);
        return instance;
    }
    public static void FitApproach(GameObject instance, Func<Vector3,float> groundHeight)
    {
        var start=instance.transform.Find("ApproachStart");var end=instance.transform.Find("ApproachEnd");var ramp=instance.transform.Find("EntranceApproach");
        if(start==null||end==null||ramp==null)return;
        var a=start.position;a.y=groundHeight(a)+.004f;var b=end.position;var direction=(b-a).normalized;
        ramp.position=(a+b)*.5f-Vector3.up*.01f;ramp.rotation=Quaternion.LookRotation(Vector3.Cross(instance.transform.right,direction),direction);ramp.localScale=new Vector3(.55f,Vector3.Distance(a,b),.02f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(ramp);
        var foundation=instance.transform.Find("Structure collision • clear entrance/COL_0");var box=foundation!=null?foundation.GetComponent<BoxCollider>():null;
        if(box==null)return;
        float floor=foundation.TransformPoint(box.center+Vector3.up*box.size.y*.5f).y,min=floor;
        foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1}){var p=foundation.TransformPoint(box.center+new Vector3(x*box.size.x*.5f,0,z*box.size.z*.5f));min=Mathf.Min(min,groundHeight(p)-.025f);}
        float height=Mathf.Max(.04f,floor-min);var skirt=GameObject.CreatePrimitive(PrimitiveType.Cube);skirt.name="Fitted stone foundation";Object.DestroyImmediate(skirt.GetComponent<Collider>());skirt.transform.SetParent(instance.transform,false);skirt.transform.position=new Vector3(instance.transform.position.x,(floor+min)*.5f,instance.transform.position.z);skirt.transform.localScale=new Vector3(box.size.x,height,box.size.z);skirt.GetComponent<Renderer>().sharedMaterial=Mat(Stone);skirt.isStatic=true;
    }
    static void EnsureFolder(string path)
    {
        path = path.Replace('\\', '/').TrimEnd('/');
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        if (slash < 0) throw new ArgumentException("Expected an Assets path: " + path);
        EnsureFolder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
    static Material Mat(string name)
    {
        if (palette.TryGetValue(name, out var mat) && mat != null) return mat;
        mat = AssetDatabase.LoadAssetAtPath<Material>(Materials + name + ".mat");
        if (mat == null) throw new FileNotFoundException("Required reused material: " + Materials + name + ".mat");
        return palette[name] = mat;
    }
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
    const string Wood="JI_Wood_Cedar",Dark="JI_Wood_Dark",Honey="JI_Wood_Honey",Stone="JI_Stone_Gray",Moss="JI_Stone_Moss",Metal="JI_Metal",Plaster="JI_Plaster_Warm";
    static void Foundation(Kit k,float w,float d,float level=.03f)
    {
        k.Box(new Vector3(0,level-.065f,0),new Vector3(w+.10f,.13f,d+.10f),Stone,true);
        for(int j=0;j<9;j++)k.Box(new Vector3((j-4)*w/9,level-.006f,0),new Vector3(w/9-.008f,.012f,d),j%3==0?Honey:Wood);
    }
    static void Mark(Kit k,float d,float floor=.03f)
    {if(floor>0)k.Ramp(d,floor);k.Marker("DoorThreshold",new Vector3(0,floor,-d*.5f));k.Marker("DoorOutside",new Vector3(0,floor,-d*.5f-.5f));k.Marker("RoomCenter",new Vector3(0,floor,-.15f));k.Marker("ServicePoint",new Vector3(0,0,-d*.5f-.28f));}
    static void WindowSide(Kit k,int side,float w,float d,float h,string wall)
    {
        float segment=(d-.52f)*.5f;
        foreach(int sign in new[]{-1,1})k.Box(new Vector3(side*w*.5f,h*.5f,sign*(.26f+segment*.5f)),new Vector3(.065f,h,segment),wall,true);
        k.Box(new Vector3(side*w*.5f,.17f,0),new Vector3(.065f,.34f,.52f),wall,true);
        if(h>.67f)k.Box(new Vector3(side*w*.5f,(h+.66f)*.5f,0),new Vector3(.065f,h-.66f,.52f),wall,true);
        k.Box(new Vector3(side*(w*.5f+.006f),.50f,0),new Vector3(.012f,.32f,.5f),"JI_WindowGlass");
        foreach(float z in new[]{-.27f,0,.27f})k.Box(new Vector3(side*(w*.5f+.025f),.5f,z),new Vector3(.045f,.36f,.025f),Dark);
        foreach(float y in new[]{.33f,.67f})k.Box(new Vector3(side*(w*.5f+.025f),y,0),new Vector3(.045f,.035f,.58f),Dark);
    }
    static void Shed(Kit k,float w,float d,float h,string wall=Plaster,bool sides=true,bool curved=false,string roof="Slate")
    {
        Foundation(k,w,d);Mark(k,d);
        k.Box(new Vector3(0,h*.5f,d*.5f),new Vector3(w,h,.065f),wall,true);
        if(sides){WindowSide(k,-1,w,d,h,wall);WindowSide(k,1,w,d,h,wall);}
        foreach(float x in new[]{-w*.5f,w*.5f})foreach(float z in new[]{-d*.5f,d*.5f})k.Box(new Vector3(x,h*.5f,z),new Vector3(.09f,h,.09f),Dark,true);
        k.Box(new Vector3(0,h,-d*.5f),new Vector3(w+.10f,.095f,.10f),Dark,true);
        k.Box(new Vector3(0,.07f,d*.5f-.08f),new Vector3(w-.18f,.10f,.10f),Dark);
        Roof(k,w+.28f,d+.30f,h+.05f,.34f,curved,roof);
    }
    static void Roof(Kit k,float w,float d,float eave,float rise,bool curved,string style)
    {
        int rows=curved?4:5,cols=9;float Y(float x){float t=Mathf.Abs(x)/(w*.5f);return eave+rise*(1-t)+(curved?Mathf.Pow(t,5)*.10f:0);}
        foreach(int side in new[]{-1,1})for(int r=0;r<rows;r++)for(int c=0;c<cols;c++)
        {
            float x0=side*(r/(float)rows*w*.5f),x1=side*((r+1)/(float)rows*w*.5f),z0=-d*.5f+c*d/cols,z1=z0+d/cols+.008f;
            string material="JI_Roof_"+style+"_"+((r+c)%3);
            k.Quad(new Vector3(x0,Y(x0),z0),new Vector3(x0,Y(x0),z1),new Vector3(x1,Y(x1),z1),new Vector3(x1,Y(x1),z0),material,true);
        }
        foreach(float z in new[]{-d*.5f,d*.5f})foreach(int side in new[]{-1,1})for(int r=0;r<rows;r++)
        {float x0=side*r/(float)rows*w*.5f,x1=side*(r+1)/(float)rows*w*.5f;k.Beam(new Vector3(x0,Y(x0)+.018f,z),new Vector3(x1,Y(x1)+.018f,z),.055f,Dark);}
        foreach(int side in new[]{-1,1})k.Beam(new Vector3(side*w*.5f,Y(w*.5f),-d*.5f),new Vector3(side*w*.5f,Y(w*.5f),d*.5f),.07f,Wood);
        k.Beam(new Vector3(0,eave+rise+.02f,-d*.5f-.025f),new Vector3(0,eave+rise+.02f,d*.5f+.025f),.07f,Wood);
    }
    static void Table(Kit k,Vector3 p,float w=.55f,float d=.28f,float h=.27f)
    {
        k.Box(p+Vector3.up*h,new Vector3(w,.035f,d),Wood,true);
        foreach(float x in new[]{-w*.4f,w*.4f})foreach(float z in new[]{-d*.35f,d*.35f})k.Box(p+new Vector3(x,h*.5f,z),new Vector3(.035f,h,.035f),Dark);
    }
    static void Crate(Kit k,Vector3 p,float size=.24f)
    {
        k.Box(p+Vector3.up*size*.5f,Vector3.one*size,Wood,true);
        foreach(float y in new[]{.035f,size-.035f})k.Box(p+Vector3.up*y,new Vector3(size+.008f,.025f,size+.008f),Dark);
        k.Beam(p+new Vector3(-size*.4f,.025f,-size*.505f),p+new Vector3(size*.4f,size-.025f,-size*.505f),.025f,Dark);
    }
    static void Barrel(Kit k,Vector3 p,float radius=.12f,float height=.28f)
    {
        k.Tube(p,p+Vector3.up*height,radius,radius*.95f,Wood,12);
        foreach(float y in new[]{height*.15f,height*.82f})k.Tube(p+Vector3.up*y,p+Vector3.up*(y+.025f),radius*1.02f,radius*1.02f,Metal,12);
        k.Box(p+Vector3.up*height*.5f,new Vector3(radius*1.65f,height,radius*1.65f),Wood,true);
    }
    static void Pot(Kit k,Vector3 p,float r=.07f)
    {k.Tube(p,p+Vector3.up*.10f,r*.65f,r,"JI_Pottery",10);k.Tube(p+Vector3.up*.10f,p+Vector3.up*.16f,r,r*.6f,"JI_Pottery",10);k.Tube(p+Vector3.up*.16f,p+Vector3.up*.18f,r*.62f,r*.62f,"JI_Pottery",10);}
    static void Lantern(Kit k,Vector3 p)
    {k.Box(p,new Vector3(.10f,.15f,.10f),"JI_LanternPaper");foreach(float y in new[]{-.09f,.09f})k.Box(p+Vector3.up*y,new Vector3(.12f,.025f,.12f),Dark);k.Beam(p+Vector3.up*.1f,p+Vector3.up*.23f,.012f,Metal);}
    static void Logs(Kit k,Vector3 p,int count=5)
    {for(int i=0;i<count;i++){float x=(i%3-1)*.11f,y=i/3*.10f+.06f;k.Tube(p+new Vector3(x,y,-.22f),p+new Vector3(x,y,.22f),.048f,.04f,Honey,9);}}
    static void Wheel(Kit k,Vector3 center,float radius,string mat,int spokes=8)
    {for(int i=0;i<spokes;i++){float a=i*Mathf.PI*2/spokes,b=(i+1)*Mathf.PI*2/spokes;var p=center+new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,0);var q=center+new Vector3(Mathf.Cos(b)*radius,Mathf.Sin(b)*radius,0);k.Beam(p,q,.025f,mat);k.Beam(center,p,.018f,mat);}k.Tube(center-Vector3.forward*.05f,center+Vector3.forward*.05f,.04f,.04f,Metal);}
    static void Build(string kind,Kit k)
    {
        switch(kind)
        {
            case "ForestLodge":
                Shed(k,1.72f,1.3f,.78f,Honey);k.Box(new Vector3(0,.015f,-.80f),new Vector3(1.82f,.03f,.33f),Wood,true);
                k.Box(new Vector3(.62f,1.05f,.43f),new Vector3(.20f,.78f,.22f),Stone);k.Box(new Vector3(.62f,1.46f,.43f),new Vector3(.28f,.06f,.30f),Dark);
                Logs(k,new Vector3(-.58f,.04f,-.48f));Table(k,new Vector3(.52f,.04f,.35f),.40f,.3f);Lantern(k,new Vector3(-.70f,.70f,-.73f));break;
            case "Sawmill":
                Shed(k,1.75f,1.42f,.86f,Wood,false);Table(k,new Vector3(.38f,.04f,.05f),.43f,.84f,.29f);Logs(k,new Vector3(-.55f,.04f,.22f),8);
                Wheel(k,new Vector3(.37f,.48f,.04f),.15f,Metal,16);k.Beam(new Vector3(.37f,.3f,-.33f),new Vector3(.37f,.3f,.42f),.07f,Dark);k.Marker("SawMechanism",new Vector3(.37f,.48f,.04f));break;
            case "MineHeadframe":
                Foundation(k,1.48f,1.35f);Mark(k,1.35f);foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})k.Beam(new Vector3(x*.62f,.04f,z*.53f),new Vector3(x*.34f,1.43f,z*.25f),.11f,Dark,true);
                foreach(int z in new[]{-1,1}){k.Beam(new Vector3(-.60f,.18f,z*.54f),new Vector3(.34f,1.40f,z*.25f),.06f,Wood);k.Beam(new Vector3(.60f,.18f,z*.54f),new Vector3(-.34f,1.40f,z*.25f),.06f,Wood);}
                k.Box(new Vector3(0,1.48f,0),new Vector3(.93f,.14f,.70f),Wood);Wheel(k,new Vector3(0,1.55f,-.11f),.22f,Metal);k.Beam(new Vector3(0,1.55f,-.12f),new Vector3(0,.32f,-.12f),.014f,Metal);
                k.Box(new Vector3(0,.05f,.12f),new Vector3(.45f,.025f,.48f),Dark);Crate(k,new Vector3(.45f,.04f,-.30f),.24f);break;
            case "Forge":
                Shed(k,1.75f,1.38f,.81f,Plaster);k.Box(new Vector3(-.55f,.37f,.38f),new Vector3(.44f,.66f,.40f),Stone,true);k.Box(new Vector3(-.55f,.49f,.165f),new Vector3(.25f,.20f,.014f),Dark);k.Box(new Vector3(-.55f,.42f,.15f),new Vector3(.18f,.04f,.014f),"JI_LanternPaper");
                k.Box(new Vector3(-.55f,1.05f,.38f),new Vector3(.24f,.90f,.26f),Stone);k.Box(new Vector3(-.55f,1.53f,.38f),new Vector3(.32f,.07f,.34f),Moss);
                k.Box(new Vector3(.45f,.25f,.15f),new Vector3(.25f,.40f,.23f),Stone,true);k.Box(new Vector3(.45f,.48f,.15f),new Vector3(.38f,.075f,.19f),Metal);k.Box(new Vector3(.45f,.39f,.15f),new Vector3(.13f,.16f,.12f),Metal);Logs(k,new Vector3(.54f,.04f,-.42f),4);break;
            case "Warehouse":
                Shed(k,1.85f,1.50f,.89f,Wood,true,false,"Teal");for(int j=0;j<3;j++)Crate(k,new Vector3(-.58f+j*.55f,.04f,.46f),.32f);Crate(k,new Vector3(-.58f,.36f,.46f),.26f);Barrel(k,new Vector3(.65f,.04f,-.25f));Barrel(k,new Vector3(.65f,.04f,.06f));
                k.Box(new Vector3(0,.04f,-.92f),new Vector3(1.88f,.08f,.36f),Stone,true);k.Marker("CargoCounter",new Vector3(0,.40f,.43f));break;
            case "Greenhouse":
                Foundation(k,1.85f,1.38f);Mark(k,1.38f);foreach(int x in new[]{-1,1})foreach(float z in new[]{-.69f,0,.69f})k.Box(new Vector3(x*.92f,.40f,z),new Vector3(.04f,.76f,.04f),Honey,true);
                foreach(int x in new[]{-1,1})k.Box(new Vector3(x*.92f,.40f,0),new Vector3(.008f,.70f,1.35f),"JI_WindowGlass");k.Box(new Vector3(0,.40f,.69f),new Vector3(1.82f,.70f,.008f),"JI_WindowGlass");
                foreach(float z in new[]{-.69f,0,.69f})foreach(int x in new[]{-1,1})k.Beam(new Vector3(x*.94f,.80f,z),new Vector3(0,1.12f,z),.035f,Honey);
                foreach(int x in new[]{-1,1}){k.Quad(new Vector3(x*.95f,.80f,-.72f),new Vector3(x*.95f,.80f,.72f),new Vector3(0,1.12f,.72f),new Vector3(0,1.12f,-.72f),"JI_WindowGlass",true);k.Box(new Vector3(x*.60f,.12f,.06f),new Vector3(.42f,.16f,1.08f),Dark,true);for(int j=0;j<5;j++){var p=new Vector3(x*.60f,.23f,-.35f+j*.20f);Pot(k,p,.05f);k.Tube(p+Vector3.up*.13f,p+Vector3.up*.27f,.008f,.004f,"JI_Bamboo_Stem");for(int leaf=0;leaf<4;leaf++){float a=leaf*Mathf.PI*.5f;k.Tri(p+Vector3.up*.23f,p+new Vector3(Mathf.Cos(a)*.09f,.20f,Mathf.Sin(a)*.09f),p+new Vector3(Mathf.Cos(a+.6f)*.08f,.25f,Mathf.Sin(a+.6f)*.08f),"JI_Bamboo_Leaf",true);}}}break;
            case "Windmill":
                Foundation(k,1.35f,1.35f);Mark(k,1.35f);Tower(k,.50f,.90f,Stone,true);Tower(k,.40f,.34f,Wood,false,.90f);k.Tube(new Vector3(0,1.24f,0),new Vector3(0,1.60f,0),.61f,.015f,"JI_Roof_Slate_1",12);
                var rotor=new Vector3(0,1.10f,-.55f);Wheel(k,rotor,.11f,Metal);for(int blade=0;blade<4;blade++){float a=(blade*90+25)*Mathf.Deg2Rad;var end=rotor+new Vector3(Mathf.Sin(a),Mathf.Cos(a),0)*.80f;k.Beam(rotor,end,.04f,Dark);var q=Quaternion.Euler(0,0,-blade*90-25);k.Box(rotor+new Vector3(Mathf.Sin(a),Mathf.Cos(a),0)*.53f,new Vector3(.22f,.42f,.015f),"JI_Linen",false,q);}
                k.Marker("WindmillRotor",rotor);Barrel(k,new Vector3(.40f,.04f,-.37f),.10f,.24f);break;
            case "Granary":
                Shed(k,1.60f,1.40f,.82f,Honey,true,false,"Jade");for(int j=0;j<6;j++)Barrel(k,new Vector3((j%3-1)*.40f,.04f,.10f+j/3*.36f),.11f,.25f);k.Box(new Vector3(0,.04f,-.80f),new Vector3(1.65f,.08f,.25f),Wood,true);k.Box(new Vector3(0,.015f,-.97f),new Vector3(.60f,.03f,.16f),Stone,true);Lantern(k,new Vector3(.70f,.70f,-.75f));break;
            case "StoneShrine":
                for(int i=0;i<3;i++)k.Box(new Vector3(0,.02f+i*.035f,0),new Vector3(1.60f-i*.14f,.04f,1.55f-i*.14f),i==0?Moss:Stone,true);Mark(k,1.60f,.03f);
                foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})k.Box(new Vector3(x*.48f,.49f,z*.42f),new Vector3(.15f,.78f,.15f),Stone,true);Roof(k,1.55f,1.4f,.91f,.23f,true,"Jade");k.Box(new Vector3(0,.22f,.20f),new Vector3(.38f,.27f,.32f),Moss,true);k.Tube(new Vector3(0,.36f,.20f),new Vector3(0,.64f,.20f),.08f,.08f,"JI_Indigo",8);Lantern(k,new Vector3(-.48f,.82f,-.48f));break;
            case "Observatory":
                Foundation(k,1.7f,1.55f);Mark(k,1.55f);for(int j=0;j<8;j++){float a=j*Mathf.PI/4;if(j==5||j==6||j==7)continue;var p=new Vector3(Mathf.Cos(a)*.76f,.39f,Mathf.Sin(a)*.67f);k.Box(p,new Vector3(.13f,.70f,.13f),Stone,true);}
                k.Box(new Vector3(0,.20f,.25f),new Vector3(.28f,.32f,.28f),Stone,true);k.Tube(new Vector3(0,.38f,.25f),new Vector3(0,.74f,.25f),.035f,.025f,Metal);k.Tube(new Vector3(0,.65f,.30f),new Vector3(.35f,1.06f,.60f),.07f,.09f,Metal,12);k.Tube(new Vector3(.35f,1.06f,.60f),new Vector3(.37f,1.09f,.62f),.095f,.095f,"JI_Indigo",12);
                Table(k,new Vector3(-.50f,.04f,.29f),.40f,.45f);k.Box(new Vector3(-.50f,.34f,.29f),new Vector3(.32f,.01f,.36f),"JI_Indigo");k.Marker("Telescope",new Vector3(.2f,.89f,.47f));break;
            case "Ruins":
                Foundation(k,1.8f,1.5f);Mark(k,1.5f);for(int j=0;j<5;j++)k.Box(new Vector3(-.8f,.13f+j*.13f,.37f),new Vector3(.22f,.125f,.52f-j*.035f),j%2==0?Moss:Stone,true);
                for(int j=0;j<4;j++)k.Box(new Vector3(.77f,.13f+j*.13f,.38f),new Vector3(.20f,.125f,.6f),Stone,true);Arch(k,new Vector3(0,0,.58f),.43f,.55f,Stone);k.Box(new Vector3(.40f,.11f,-.42f),new Vector3(.34f,.15f,.22f),Moss,true,Quaternion.Euler(0,28,12));k.Box(new Vector3(-.42f,.07f,-.26f),new Vector3(.28f,.08f,.20f),Stone);break;
            case "TeaHouse":
                Shed(k,1.85f,1.45f,.76f,Plaster,true,true,"Jade");k.Box(new Vector3(0,.053f,.08f),new Vector3(1.57f,.015f,1.18f),"JI_Tatami");Table(k,new Vector3(.50f,.065f,.26f),.47f,.48f,.16f);Pot(k,new Vector3(.50f,.25f,.26f),.045f);foreach(float x in new[]{-.70f,.70f})Lantern(k,new Vector3(x,.70f,-.83f));k.Box(new Vector3(-.55f,.13f,.36f),new Vector3(.42f,.14f,.24f),Wood,true);break;
            case "PotteryKiln":
                Foundation(k,1.70f,1.35f);Mark(k,1.35f);k.Tube(new Vector3(-.43f,.04f,.22f),new Vector3(-.43f,.62f,.22f),.36f,.34f,Stone,14);k.Tube(new Vector3(-.43f,.62f,.22f),new Vector3(-.43f,.88f,.22f),.34f,.06f,"JI_Pottery",14);k.Box(new Vector3(-.43f,.31f,.22f),new Vector3(.59f,.54f,.55f),Stone,true);k.Box(new Vector3(-.43f,.28f,-.141f),new Vector3(.25f,.25f,.012f),Dark);k.Box(new Vector3(-.43f,.19f,-.15f),new Vector3(.19f,.05f,.015f),"JI_LanternPaper");
                Table(k,new Vector3(.49f,.04f,.21f),.52f,.63f,.27f);for(int j=0;j<3;j++)Pot(k,new Vector3(.49f,.33f,-.02f+j*.20f));Logs(k,new Vector3(-.49f,.04f,-.40f),5);k.Marker("KilnMouth",new Vector3(-.43f,.27f,-.16f));break;
            case "ToriiGate":
                foreach(int x in new[]{-1,1}){k.Box(new Vector3(x*.85f,.05f,0),new Vector3(.30f,.10f,.32f),Moss,true);k.Beam(new Vector3(x*.85f,.10f,0),new Vector3(x*.79f,1.47f,0),.13f,"JI_Red",true);}
                k.Box(new Vector3(0,1.12f,0),new Vector3(1.96f,.11f,.12f),Dark,true);k.Beam(new Vector3(-1.12f,1.57f,0),new Vector3(-.52f,1.47f,0),.13f,Dark);k.Beam(new Vector3(-.52f,1.47f,0),new Vector3(.52f,1.47f,0),.13f,Dark);k.Beam(new Vector3(.52f,1.47f,0),new Vector3(1.12f,1.57f,0),.13f,Dark);k.Box(new Vector3(0,1.31f,-.08f),new Vector3(.25f,.28f,.04f),"JI_Indigo");Mark(k,.50f,0);break;
            case "Watchtower":
                foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})k.Box(new Vector3(x*.58f,.43f,z*.54f),new Vector3(.13f,.86f,.13f),Dark,true);k.Box(new Vector3(0,.77f,0),new Vector3(1.35f,.09f,1.30f),Wood,true);
                foreach(int side in new[]{-1,1}){k.Beam(new Vector3(side*.58f,.10f,-.54f),new Vector3(side*.58f,.73f,.54f),.065f,Wood);k.Box(new Vector3(side*.62f,1.0f,0),new Vector3(.05f,.07f,1.28f),Dark,true);}k.Box(new Vector3(0,1.0f,.60f),new Vector3(1.28f,.07f,.05f),Dark,true);
                for(int step=0;step<14;step++){float h=(step+1)*(.815f/14);k.Box(new Vector3(0,h*.5f,-1.70f+step*.075f),new Vector3(.55f,h,.11f),Wood,true);}foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})k.Box(new Vector3(x*.58f,1.20f,z*.54f),new Vector3(.065f,.86f,.065f),Dark);Roof(k,1.62f,1.57f,1.65f,.27f,false,"Teal");Mark(k,2.85f,0);k.Marker("LookoutPoint",new Vector3(0,.82f,.05f));break;
            default: throw new ArgumentException(kind);
        }
    }
    static void Tower(Kit k,float radius,float height,string material,bool doorway,float y=0)
    {
        for(int i=0;i<12;i++)
        {float a=i*Mathf.PI/6,b=(i+1)*Mathf.PI/6;var p=new Vector3(Mathf.Cos(a)*radius,y,Mathf.Sin(a)*radius);var q=new Vector3(Mathf.Cos(b)*radius,y,Mathf.Sin(b)*radius);if(doorway&&i>=8&&i<=9){if(height>.66f)k.Box((p+q)*.5f+Vector3.up*(.66f+(height-.66f)*.5f),new Vector3(Vector3.Distance(p,q)+.01f,height-.66f,.065f),material,true,Quaternion.LookRotation(Vector3.ProjectOnPlane((p+q)*.5f,Vector3.up)));continue;}k.Box((p+q)*.5f+Vector3.up*height*.5f,new Vector3(Vector3.Distance(p,q)+.01f,height,.065f),material,true,Quaternion.LookRotation(Vector3.ProjectOnPlane((p+q)*.5f,Vector3.up)));}
    }
    static void Arch(Kit k,Vector3 p,float radius,float spring,string material)
    {
        foreach(int x in new[]{-1,1})k.Box(p+new Vector3(x*(radius+.07f),spring*.5f,0),new Vector3(.14f,spring,.19f),material,true);
        for(int i=0;i<9;i++){float a=i*Mathf.PI/9,b=(i+1)*Mathf.PI/9;var center=p+new Vector3(Mathf.Cos((a+b)*.5f)*(radius+.07f),spring+Mathf.Sin((a+b)*.5f)*(radius+.07f),0);k.Box(center,new Vector3(.17f,.16f,.21f),i%3==0?Moss:material,true,Quaternion.Euler(0,0,(a+b)*.5f*Mathf.Rad2Deg-90));}
    }
}




