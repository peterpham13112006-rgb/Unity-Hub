using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using IslandLife;
using IslandSurvival.Environment;
using FloatingIslandDefense;
using Object = UnityEngine.Object;

// Chỉ thêm thú hiền vào tuyến đã kiểm tra trên mesh; root chịu trách nhiệm sao lưu/lưu Scene.
public static class IslandWildlifeRefresh
{
    public const string Root = "Island Life • Động vật cảnh quan";
    public const string Art = "Assets/IslandLifeFinal/WildlifeRefresh";
    public const string Report = "SketchfabReports/WildlifeRefresh";
    private static readonly string[] Names = { "Đảo chính", "Đảo Rừng", "Đảo Mỏ", "Đảo Đồng Cỏ", "Đảo Bí Ẩn" };
    private static readonly Vector2[] Centers = { new Vector2(7,-3),new Vector2(-75,54),new Vector2(77,59),new Vector2(-71,-60),new Vector2(68,-73) };
    private static readonly Vector2[] Radii = { new Vector2(53,42),new Vector2(25,17),new Vector2(20,20),new Vector2(21,15),new Vector2(17,20) };
    private static MeshCollider[] floors;
    private static readonly Dictionary<string,Material> palette = new();

    public static void Apply() => Populate(false);
    public static void Supplement() => Populate(true);

    private static void Populate(bool supplement)
    {
        var found = GameObject.Find(Root);
        if (!supplement && found != null) throw new InvalidOperationException("Động vật cảnh quan đã có; không sinh trùng.");
        if (supplement && found == null) throw new InvalidOperationException("Cần Apply trước khi bổ sung population còn thiếu.");
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "IslandLifeFinal") throw new InvalidOperationException("Cần Scene IslandLifeFinal đang mở.");
        Directory.CreateDirectory(Report);
        Directory.CreateDirectory(Art + "/Materials");
        AssetDatabase.Refresh();
        palette.Clear();
        floors = Object.FindObjectsByType<MeshCollider>().Where(c=>c.sharedMesh!=null &&
            (c.sharedMesh.name.StartsWith("Coastline ",StringComparison.Ordinal) || c.sharedMesh.name.StartsWith("Coast_",StringComparison.Ordinal) ||
             c.sharedMesh.name.StartsWith("mff_island_",StringComparison.Ordinal) || c.name=="Issum • Đảo chính" ||
             c.name=="Đảo Rừng" || c.name=="Đảo Mỏ" || c.name=="Đảo Đồng Cỏ" || c.name=="Đảo Bí Ẩn")).ToArray();
        if (floors.Length == 0) throw new InvalidOperationException("Không tìm thấy collider nền đảo.");
        var original = Object.FindObjectsByType<IssumAnimal>();
        var legacy = Object.FindObjectsByType<AnimalAI>();
        var root = supplement ? found.transform : new GameObject(Root).transform;
        var previous = root.GetComponentsInChildren<IslandScenicAnimal>(true);
        var rows = new List<string> { "Mode="+(supplement?"Supplement":"Apply"),"ExistingIssumAnimals="+original.Length,"ExistingAnimalAI="+legacy.Length,"ExistingScenicAnimals="+previous.Length,"ColliderAdded=0; NavMeshAgentAdded=0; Seed=301135" };
        rows.AddRange(floors.Select(c=>"Floor="+c.name+"; Mesh="+c.sharedMesh.name+"; Bounds="+c.bounds));
        var day = Object.FindAnyObjectByType<FirstDay>();
        var obstacles = Object.FindObjectsByType<Renderer>().Where(r=>r.bounds.size.y>.3f && r.bounds.size.x<12 && r.bounds.size.z<12 &&
            (r.name.Contains("Vỏ nhà") || r.name.Contains("Mô hình nhà") || r.name.Contains("Mái") || r.name.Contains("Lâu đài"))).Select(r=>r.bounds).ToArray();
        var doors = Object.FindObjectsByType<IssumDoor>().Select(d=>d.threshold).ToArray();
        var occupied = previous.Select(a=>a.transform.position).ToList();
        int rabbits=0,crabs=0;
        for(int island=0;island<5;island++)
        {
            int wantedRabbit = island==0?2:island==1||island==3?1:0;
            int wantedCrab = island==0?2:1;
            int existingRabbit=previous.Count(a=>a.island==Names[island]&&a.kind=="Thỏ");
            int existingCrab=previous.Count(a=>a.island==Names[island]&&a.kind=="Cua");
            wantedRabbit=Mathf.Max(0,wantedRabbit-existingRabbit);
            wantedCrab=Mathf.Max(0,wantedCrab-existingCrab);
            if(legacy.Count(a=>a.animalType==AnimalType.Rabbit)>=4)wantedRabbit=0;
            if(legacy.Count(a=>a.animalType==AnimalType.BeachCrab)>=6)wantedCrab=0;
            for(int kind=0;kind<2;kind++)for(int index=0;index<(kind==0?wantedRabbit:wantedCrab);index++)
            {
                bool crab=kind==1;
                int identity=index+(crab?existingCrab:existingRabbit);
                var rng=new System.Random(301135+island*101+kind*23+identity*7);
                Vector3[] route=null;
                for(int attempt=0;attempt<1800 && route==null;attempt++)
                {
                    float angle=(float)rng.NextDouble()*Mathf.PI*2;
                    float radius=crab?.72f+(float)rng.NextDouble()*.43f:.28f+(float)rng.NextDouble()*.48f;
                    var at=new Vector3(Centers[island].x+Mathf.Cos(angle)*Radii[island].x*radius,0,Centers[island].y+Mathf.Sin(angle)*Radii[island].y*radius);
                    if(!Ground(at,crab,out var center)||occupied.Any(p=>Vector3.Distance(p,center)<2.5f)||!Free(center,crab,obstacles,doors))continue;
                    var candidate=new List<Vector3>();bool valid=true;
                    for(int n=0;n<4;n++)
                    {
                        float a=angle+n*Mathf.PI*.5f;float size=crab?.35f:.6f;
                        if(!Ground(center+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*size,crab,out var point)||!Free(point,crab,obstacles,doors)){valid=false;break;}
                        candidate.Add(point);
                    }
                    if(!valid)continue;
                    for(int n=0;n<4&&valid;n++)for(int s=0;s<=12;s++)
                    {
                        var p=Vector3.Lerp(candidate[n],candidate[(n+1)%4],s/12f);
                        if(!Ground(p,crab,out var hit)||Mathf.Abs(p.y-hit.y)>.05f||!Free(hit,crab,obstacles,doors)){valid=false;break;}
                    }
                    if(valid)route=candidate.ToArray();
                }
                if(route==null){rows.Add("Skipped="+Names[island]+" "+(crab?"Cua":"Thỏ")+"; không đủ tuyến an toàn");continue;}
                var actor=new GameObject((crab?"Cua":"Thỏ")+" • "+Names[island]+" • "+identity);
                actor.transform.SetParent(root,false);actor.transform.position=route[0];
                var path="Assets/Art/Characters/Creatures/"+(crab?"BeachCrab":"IslandRabbit")+".obj";
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(source==null)throw new FileNotFoundException(path);
                var model=(GameObject)PrefabUtility.InstantiatePrefab(source,actor.transform);
                var renderers=model.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
                float target=crab?.065f:.18f;model.transform.localScale*=target/bounds.size.y;bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
                model.transform.position+=route[0]-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                foreach(var c in model.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
                foreach(var renderer in renderers)
                {
                    var mats=renderer.sharedMaterials;
                    for(int m=0;m<mats.Length;m++)mats[m]=Material(mats[m]!=null?mats[m].name:renderer.name,crab);
                    renderer.sharedMaterials=mats;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
                }
                var motion=actor.AddComponent<IslandScenicAnimal>();motion.kind=crab?"Cua":"Thỏ";motion.island=Names[island];motion.seed=301135+island*101+kind*23+identity*7;motion.route=route;motion.ground=floors;motion.visual=model.transform;motion.player=day!=null?day.notes.player:null;motion.speed=crab?.12f:.22f;motion.minimumGround=crab?5.16f:5.72f;motion.maximumGround=crab?5.85f:12.5f;
                occupied.Add(route[0]);if(crab)crabs++;else rabbits++;
                rows.Add(actor.name+" | "+route[0].ToString("F3")+" | points="+route.Length+" | asset="+path);
            }
        }
        rows.Add("AddedRabbits="+rabbits+"; AddedCrabs="+crabs+"; AddedTotal="+(rabbits+crabs));
        var total=root.GetComponentsInChildren<IslandScenicAnimal>(true);
        rows.Add("TotalRabbits="+total.Count(a=>a.kind=="Thỏ")+"; TotalCrabs="+total.Count(a=>a.kind=="Cua")+"; Total="+total.Length);
        rows.AddRange(total.GroupBy(a=>a.island).Select(g=>"Population="+g.Key+"; Rabbits="+g.Count(a=>a.kind=="Thỏ")+"; Crabs="+g.Count(a=>a.kind=="Cua")));
        File.WriteAllLines(Report+(supplement?"/Supplement.txt":"/Apply.txt"),rows);AssetDatabase.SaveAssets();
        if(!supplement&&rabbits+crabs==0)throw new InvalidOperationException("Không có tuyến thú nào an toàn; cần khảo sát lại.");
    }

    private static bool Ground(Vector3 at,bool crab,out Vector3 point)
    {
        point=at;float top=float.NegativeInfinity;
        foreach(var floor in floors)if(floor.Raycast(new Ray(new Vector3(at.x,40,at.z),Vector3.down),out var hit,55)&&hit.normal.y>.84f&&hit.point.y>(crab?5.16f:5.72f)&&hit.point.y<(crab?5.85f:12.5f)&&hit.point.y>top){point=hit.point;top=point.y;}
        return !float.IsNegativeInfinity(top);
    }
    private static bool Free(Vector3 p,bool crab,Bounds[] obstacles,Vector3[] doors)
    {
        if(doors.Any(d=>Vector2.Distance(new Vector2(d.x,d.z),new Vector2(p.x,p.z))<1.1f))return false;
        if(obstacles.Any(b=>p.x>b.min.x-.3f&&p.x<b.max.x+.3f&&p.z>b.min.z-.3f&&p.z<b.max.z+.3f))return false;
        return Physics.OverlapCapsule(p+Vector3.up*.04f,p+Vector3.up*(crab?.09f:.20f),crab?.065f:.10f,~0,QueryTriggerInteraction.Ignore).All(c=>floors.Contains(c));
    }
    private static Material Material(string token,bool crab)
    {
        string key=token.Contains("IronDark")?"Eyes":token.Contains("InnerEar")?"Ear":crab?"Crab":"Rabbit";
        if(palette.TryGetValue(key,out var mat))return mat;
        mat=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/"+key+".mat");
        if(mat!=null){palette[key]=mat;return mat;}
        mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Wildlife • "+key};
        mat.SetColor("_BaseColor",key=="Eyes"?new Color(.025f,.025f,.02f):key=="Ear"?new Color(.84f,.60f,.55f):key=="Crab"?new Color(.55f,.19f,.07f):new Color(.68f,.62f,.49f));
        mat.SetFloat("_Smoothness",key=="Eyes"?.35f:.13f);mat.enableInstancing=true;AssetDatabase.CreateAsset(mat,Art+"/Materials/"+key+".mat");palette[key]=mat;return mat;
    }
}
