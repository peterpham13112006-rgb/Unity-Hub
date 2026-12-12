using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using IslandLife;
using FloatingIslandDefense;
using Object = UnityEngine.Object;

public static partial class ArchipelagoExpansionPass
{
    const string SettlementArt = Art + "/Settlement";
    static readonly Vector3[] SettlementCenters = { new(82,0,-64),new(-125,0,54),new(128,0,59),new(-71,0,-109),new(68,0,-121),new(144,0,-10) };
    sealed class StreetLine { public Vector3[] points; public float width; public bool approach; }
    struct TownLot { public Vector3 center,right,forward;public Vector2 half; }
    sealed class TownSite
    {
        public IslandArchipelagoExpansion.District district;
        public Quaternion axes;
        public readonly List<StreetLine> roads = new();
        public readonly List<Bounds> occupied = new();
        public readonly List<TownLot> lots = new();
        public System.Random random;
        public Transform layer;
        public float R(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        public Vector3 World(float x,float z)=>district.center+axes*new Vector3(x,0,z);
        public float RoadDistance(Vector3 p,bool includeApproaches=true) { float v=float.MaxValue;foreach(var road in roads)if(includeApproaches||!road.approach)for(int j=1;j<road.points.Length;j++)v=Mathf.Min(v,SegmentDistance(p,road.points[j-1],road.points[j]));return v; }
        public Vector3 NearestRoad(Vector3 p)
        {
            float best=float.MaxValue;var result=p;
            foreach(var road in roads)if(!road.approach)for(int i=1;i<road.points.Length;i++)
            {var a=road.points[i-1];var b=road.points[i];var delta=Vector3.ProjectOnPlane(b-a,Vector3.up);var q=a+delta*Mathf.Clamp01(Vector3.Dot(Vector3.ProjectOnPlane(p-a,Vector3.up),delta)/Mathf.Max(.001f,delta.sqrMagnitude));float dist=Vector3.ProjectOnPlane(p-q,Vector3.up).sqrMagnitude;if(dist<best){best=dist;result=q;}}
            return result;
        }
    }
    static readonly List<string> settlementLog = new();
    static Collider[] protectedScene;

    public static void BuildSettlements()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Need saved main scene in Edit Mode");
        if(Object.FindAnyObjectByType<IslandSettlementRevision>()!=null)throw new Exception("Settlement revision already installed; do not duplicate");
        record=Object.FindAnyObjectByType<IslandArchipelagoExpansion>();if(record==null||record.districts.Length!=6)throw new Exception("Six live archipelago districts missing");
        root=record.transform;var day=Object.FindAnyObjectByType<FirstDay>();
        var oldNav=Object.FindObjectsByType<NavMeshSurface>().First(s=>AssetDatabase.GetAssetPath(s.navMeshData).EndsWith("/CoastalNavigation.asset",StringComparison.Ordinal));agentType=oldNav.agentTypeID;filter=new NavMeshQueryFilter{agentTypeID=agentType,areaMask=NavMesh.AllAreas};
        var annex=record.districts.Select(d=>d.terrain).ToArray();oldFloors=Object.FindObjectsByType<MeshCollider>().Where(c=>c.enabled&&!annex.Contains(c)&&c.sharedMesh!=null&&(c.sharedMesh.name.StartsWith("Coast")||c.sharedMesh.name.StartsWith("mff_island_")||c.sharedMesh.name=="BenDongCoast"||c.name=="Issum • Đảo chính"||c.name=="Plane")).ToArray();
        protectedScene=Object.FindObjectsByType<Collider>().Where(c=>c.enabled&&!c.isTrigger&&!c.transform.IsChildOf(root)&&!oldFloors.Contains(c)&&!(c is CharacterController)&&c.GetComponentInParent<NavMeshAgent>()==null).ToArray();
        Directory.CreateDirectory(IslandSettlementRevisionPass.Report);Directory.CreateDirectory(SettlementArt);AssetDatabase.Refresh();
        string backup="Backups/OrganicSettlements-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(backup);var savedPaths=new List<string>{scene.path};
        foreach(var d in record.districts){savedPaths.Add(AssetDatabase.GetAssetPath(d.terrain.sharedMesh));savedPaths.Add(AssetDatabase.GetAssetPath(d.navigation.navMeshData));foreach(var c in d.terrain.transform.parent.GetComponentsInChildren<MeshCollider>())if(c.name.Contains("nối liên tục"))savedPaths.Add(AssetDatabase.GetAssetPath(c.sharedMesh));}
        foreach(var s in Object.FindObjectsByType<NavMeshSurface>())if(s.navMeshData!=null){var p=AssetDatabase.GetAssetPath(s.navMeshData);if(!string.IsNullOrEmpty(p)&&!p.EndsWith("/CoastalNavigation.asset",StringComparison.Ordinal)&&!savedPaths.Contains(p))savedPaths.Add(p);}
        foreach(var path in savedPaths.Where(p=>!string.IsNullOrEmpty(p)).Distinct()){string dest=backup+"/"+path;Directory.CreateDirectory(Path.GetDirectoryName(dest));File.Copy(path,dest,true);}
        File.WriteAllLines(backup+"/RestorePaths.txt",savedPaths.Distinct());File.WriteAllText(IslandSettlementRevisionPass.Report+"/BackupPath.txt",Path.GetFullPath(backup));
        settlementLog.Clear();settlementLog.Add("Backup="+Path.GetFullPath(backup));
        try
        {
            var all=Node(root,"Khu dân cư tự nhiên • sáu đảo • nhà và thành trung tâm");var revision=all.gameObject.AddComponent<IslandSettlementRevision>();revision.backup=Path.GetFullPath(backup);revision.districts=new IslandSettlementRevision.District[6];
            for(int i=0;i<6;i++)
            {
                File.WriteAllText(IslandSettlementRevisionPass.Report+"/Building.txt","Building district "+i+" "+Names[i]);
                var d=record.districts[i];d.navigation.RemoveData();d.connection.enabled=false;d.center=SettlementCenters[i];
                var site=new TownSite{district=d,axes=Quaternion.LookRotation(Vector3.ProjectOnPlane(d.center-d.originalLanding,Vector3.up).normalized),random=new System.Random(71193+i*977),layer=Node(d.terrain.transform.parent,"Khu dân cư • ngõ tự nhiên và sân nhà")};
                CreateStreets(site,i);ReshapeDistrict(site,i);Physics.SyncTransforms();
                var landmark=BuildLandmark(site,i);
                RearrangeWorkshops(site,i);
                var homes=BuildHomes(site,i);
                RelocateDistrictFlora(site,i);
                PaintSettlement(site);
                var doors=d.terrain.transform.parent.GetComponentsInChildren<IssumDoor>();var leaves=doors.SelectMany(x=>new[]{x.firstBlocker,x.secondBlocker}).Where(c=>c!=null).ToArray();var flags=leaves.Select(c=>c.enabled).ToArray();
                try{foreach(var leaf in leaves)leaf.enabled=false;d.connection.enabled=true;Physics.SyncTransforms();BuildNavigation(d.terrain.transform.parent,d,i,d.originalLanding);}finally{for(int k=0;k<leaves.Length;k++)leaves[k].enabled=flags[k];}
                d.connection.enabled=true;d.connection.UpdateLink();AlignDistrictStations(d);
                var entrances=homes.Select(h=>h.Find("DoorOutside")).ToArray();
                revision.districts[i]=new IslandSettlementRevision.District{index=i,name=Names[i],root=site.layer,homes=homes.ToArray(),landmark=landmark,entrances=entrances,ground=new[]{d.terrain},navigation=d.navigation,link=d.connection,arrival=d.originalLanding,center=d.center,street=site.roads.SelectMany(r=>r.points).ToArray(),workshops=d.buildings};
                settlementLog.Add(i+" "+Names[i]+" homes="+homes.Count+" residentialStyles="+homes.Select(h=>h.name.Split('•').Last().Trim()).Distinct().Count()+" workshops="+d.buildings.Length+" landmark="+landmark.name);
            }
            IslandJapaneseLayoutRevision.Apply(SettlementArt);
            var input=day.notes.player.GetComponent<IssumDoorInteraction>();var newDoors=revision.districts.SelectMany(d=>d.root.GetComponentsInChildren<IssumDoor>()).ToArray();input.doors=input.doors.Where(d=>d!=null).Concat(newDoors).Distinct().ToArray();revision.addedDoorCount=newDoors.Length;EditorUtility.SetDirty(input);
            RegisterSettlementShelters(day,revision);RebindDistrictWorkers();SetSettlementSeats(revision);RecalibrateContracts(day);
            record.newStructures+=revision.districts.Sum(d=>d.homes.Length+1);EditorUtility.SetDirty(record);EditorUtility.SetDirty(revision);
            var mini=Object.FindAnyObjectByType<IssumMinimap>();mini.mapCenter=new Vector2(10,-32);mini.mapWidth=360;EditorUtility.SetDirty(mini);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            settlementLog.Add("300 actual dwellings; 6 castle-like landmarks; native doors registered="+revision.addedDoorCount+"; original mainland navigation asset unchanged");File.WriteAllLines(IslandSettlementRevisionPass.Report+"/Build.txt",settlementLog);File.Delete(IslandSettlementRevisionPass.Report+"/Building.txt");
        }
        catch
        {
            foreach(var d in record.districts)if(d.navigation!=null)d.navigation.RemoveData();
            foreach(var path in savedPaths.Where(p=>!string.IsNullOrEmpty(p)).Distinct())File.Copy(backup+"/"+path,path,true);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);EditorSceneManager.OpenScene(scene.path);throw;
        }
    }
    static void CreateStreets(TownSite s,int index)
    {
        var main=new List<Vector3>{s.district.originalLanding};for(int k=0;k<=12;k++){float z=-24+k*4;main.Add(s.World(Mathf.Sin(z*.17f+index)*1.6f,z));}s.roads.Add(new StreetLine{points=main.ToArray(),width=.8f});
        for(int lane=0;lane<5;lane++){var points=new List<Vector3>();float z=-18+lane*8;for(int k=0;k<=12;k++){float x=-27+k*4.5f;points.Add(s.World(x,z+Mathf.Sin(x*.16f+lane*1.3f+index)*1.25f+x*(lane%2==0?.055f:-.045f)));}s.roads.Add(new StreetLine{points=points.ToArray(),width=.50f});}
    }
    static void ReshapeDistrict(TownSite s,int index)
    {
        var d=s.district;const int n=97;float rx=36,rz=30;var vertices=new Vector3[n*n];var uv=new Vector2[n*n];var colors=new Color[n*n];var tris=new List<int>();
        for(int z=0;z<n;z++)for(int x=0;x<n;x++)
        {
            float dx=(x/(float)(n-1)*2-1)*rx,dz=(z/(float)(n-1)*2-1)*rz,r=Mathf.Sqrt(dx*dx/(rx*rx)+dz*dz/(rz*rz));var p=d.center+new Vector3(dx,0,dz);float h=6.38f+Mathf.Sin(dx*.22f+index)*Mathf.Cos(dz*.21f)*.045f;
            if(r>.77f)h=Mathf.Lerp(h,4.35f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.77f,1.01f,r)));
            if(Ground(oldFloors,p,out var original))h=original.y-.025f;
            var axis=Vector3.ProjectOnPlane(d.center-d.originalLanding,Vector3.up);float t=Mathf.Clamp01(Vector3.Dot(Vector3.ProjectOnPlane(p-d.originalLanding,Vector3.up),axis)/axis.sqrMagnitude),blend=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.5f,2.2f,SegmentDistance(p,d.originalLanding,d.center)));
            h=Mathf.Lerp(h,Mathf.Lerp(d.originalLanding.y,6.38f,t)-.008f,blend);p.y=h;int a=z*n+x;vertices[a]=p;uv[a]=new Vector2(p.x,p.z);colors[a]=new Color(Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,.95f,r)),0,0,1);
        }
        for(int z=0;z<n-1;z++)for(int x=0;x<n-1;x++){float px=(x+.5f)/(n-1)*2-1,pz=(z+.5f)/(n-1)*2-1;if(px*px+pz*pz>1)continue;int a=z*n+x;tris.AddRange(new[]{a,a+n,a+1,a+1,a+n,a+n+1});}
        var mesh=d.terrain.sharedMesh;d.terrain.sharedMesh=null;mesh.Clear();mesh.vertices=vertices;mesh.uv=uv;mesh.colors=colors;mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();d.terrain.sharedMesh=mesh;EditorUtility.SetDirty(mesh);
        var spine=d.terrain.transform.parent.GetComponentsInChildren<MeshCollider>().First(c=>c!=d.terrain&&c.name.Contains("nối liên tục"));var bridge=spine.sharedMesh;var v=new List<Vector3>();var t2=new List<int>();var uv2=new List<Vector2>();var side=Vector3.Cross((d.center-d.originalLanding).normalized,Vector3.up).normalized*.78f;
        for(int k=0;k<=64;k++){var p=Vector3.Lerp(d.originalLanding,new Vector3(d.center.x,6.38f,d.center.z),k/64f)+Vector3.up*.018f;v.Add(p-side);v.Add(p+side);uv2.Add(new Vector2(0,k*.5f));uv2.Add(new Vector2(1,k*.5f));if(k>0){int a=(k-1)*2;t2.AddRange(new[]{a,a+1,a+2,a+1,a+3,a+2});}}
        spine.sharedMesh=null;bridge.Clear();bridge.SetVertices(v);bridge.SetUVs(0,uv2);bridge.SetTriangles(t2,0);bridge.RecalculateNormals();bridge.RecalculateBounds();spine.sharedMesh=bridge;EditorUtility.SetDirty(bridge);
        d.stations[0].position=new Vector3(d.center.x,6.40f,d.center.z);var sign=d.terrain.transform.parent.Cast<Transform>().FirstOrDefault(t=>t.name=="Bảng hợp đồng • U / F7");if(sign!=null){var delta=Vector3.ProjectOnPlane(d.originalLanding-d.center,Vector3.up).normalized;sign.SetPositionAndRotation(d.stations[0].position+delta*.65f,Quaternion.LookRotation(-delta));}
    }
    static bool Plot(TownSite s,Vector3 q,Vector2 footprint,Quaternion rotation,out Vector3 p,out Bounds box,bool nearRoad=true)
    {
        p=q;box=default;if(!NewGround(s.district,q,out p)||p.y<6.03f)return false;
        if(SegmentDistance(p,s.district.originalLanding,s.district.center)<1.65f)return false;
        var e=footprint*.5f;float high=p.y,low=p.y;foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1}){if(!NewGround(s.district,p+rotation*new Vector3(x*e.x,0,z*e.y),out var sample)||sample.y<5.95f)return false;high=Mathf.Max(high,sample.y);low=Mathf.Min(low,sample.y);}if(high-low>.17f)return false;p.y=high+.005f;
        float width=Mathf.Abs((rotation*Vector3.right).x)*footprint.x+Mathf.Abs((rotation*Vector3.forward).x)*footprint.y;
        float depth=Mathf.Abs((rotation*Vector3.right).z)*footprint.x+Mathf.Abs((rotation*Vector3.forward).z)*footprint.y;
        box=new Bounds(p+Vector3.up*.6f,new Vector3(width+.20f,1.4f,depth+.20f));var b=box;
        var lot=LotAt(p,rotation,footprint);
        if(s.lots.Any(v=>LotsOverlap(v,lot))||protectedScene.Any(c=>c.bounds.Intersects(b)))return false;
        if(nearRoad&&s.RoadDistance(p,false)<Mathf.Min(footprint.x,footprint.y)*.5f+.50f)return false;
        foreach(var road in s.roads.Where(r=>r.approach))for(int k=1;k<road.points.Length;k++)for(int j=0;j<=8;j++)if(LotDistance(lot,Vector3.Lerp(road.points[k-1],road.points[k],j/8f))<.16f)return false;
        return true;
    }
    static TownLot LotAt(Vector3 p,Quaternion rotation,Vector2 footprint)=>new TownLot{center=p-rotation*Vector3.forward*.18f,right=rotation*Vector3.right,forward=rotation*Vector3.forward,half=footprint*.5f+Vector2.one*.065f};
    static float LotDistance(TownLot lot,Vector3 p){var d=p-lot.center;return new Vector2(Mathf.Max(0,Mathf.Abs(Vector3.Dot(d,lot.right))-lot.half.x),Mathf.Max(0,Mathf.Abs(Vector3.Dot(d,lot.forward))-lot.half.y)).magnitude;}
    static bool LotsOverlap(TownLot a,TownLot b){var delta=b.center-a.center;foreach(var axis in new[]{a.right,a.forward,b.right,b.forward}){float ar=a.half.x*Mathf.Abs(Vector3.Dot(a.right,axis))+a.half.y*Mathf.Abs(Vector3.Dot(a.forward,axis));float br=b.half.x*Mathf.Abs(Vector3.Dot(b.right,axis))+b.half.y*Mathf.Abs(Vector3.Dot(b.forward,axis));if(Mathf.Abs(Vector3.Dot(delta,axis))>=ar+br)return false;}return true;}
    static Transform BuildLandmark(TownSite s,int i)
    {
        string kind=IslandSettlementArchitecture.LandmarkKind(i);var footprint=IslandSettlementArchitecture.Footprint(kind);Vector3 p=default;Bounds b=default;bool found=false;
        foreach(var q in new[]{s.World(-6,12),s.World(7,13),s.World(-11,5),s.World(10,5),s.World(0,17)})if(Plot(s,q,footprint,s.axes,out p,out b,false)){found=true;break;}
        if(!found)throw new Exception("No safe landmark plot "+i);
        var g=IslandSettlementArchitecture.Create(kind,s.layer,p,s.axes,SettlementArt);IslandSettlementArchitecture.FitGround(g,q=>NewGround(s.district,q,out var at)?at.y:q.y);s.occupied.Add(b);s.lots.Add(LotAt(p,s.axes,footprint));var entrance=g.transform.Find("DoorOutside");if(entrance!=null)s.roads.Add(new StreetLine{points=new[]{s.NearestRoad(entrance.position),entrance.position},width=.50f,approach=true});return g.transform;
    }
    static void RearrangeWorkshops(TownSite s,int index)
    {
        for(int k=0;k<s.district.buildings.Length;k++)
        {
            var g=s.district.buildings[k].gameObject;string kind=Styles[index].First(x=>g.name.Contains(x));var size=ArchipelagoArchitecture.Footprint(kind);bool placed=false;
            for(int attempt=0;attempt<1800;attempt++)
            {
                Vector3 q=attempt<20?s.World(-7+(k%4)*4.2f+s.R(-.6f,.6f),-5+(k/4)*4.3f+s.R(-.6f,.6f)):s.World(s.R(-17,17),s.R(-15,15));var road=s.NearestRoad(q);var away=Vector3.ProjectOnPlane(q-road,Vector3.up);if(away.sqrMagnitude<.01f)continue;var rotation=Quaternion.LookRotation(away.normalized)*Quaternion.Euler(0,s.R(-12,12),0);
                if(!Plot(s,q,size,rotation,out var p,out var b))continue;
                foreach(var old in g.GetComponentsInChildren<Transform>().Where(t=>t.name=="Fitted stone foundation"||t.name=="Fitted first tower stair").ToArray())Object.DestroyImmediate(old.gameObject);
                g.transform.SetPositionAndRotation(p,rotation);ArchipelagoArchitecture.FitApproach(g,a=>NewGround(s.district,a,out var at)?at.y:a.y);if(kind=="Watchtower")TowerApproach(g,s.district);
                var service=s.district.stations[k+1];var outside=g.transform.Find("DoorOutside");var q2=outside!=null?outside.position:g.transform.position-g.transform.forward*size.y*.6f;if(NewGround(s.district,q2,out var ground))q2.y=ground.y+.025f;service.position=q2;PrefabUtility.RecordPrefabInstancePropertyModifications(service);s.roads.Add(new StreetLine{points=new[]{s.NearestRoad(service.position),service.position},width=.28f,approach=true});s.occupied.Add(b);s.lots.Add(LotAt(p,rotation,size));placed=true;break;
            }
            if(!placed)throw new Exception("Cannot organically place workshop "+index+" "+k);
        }
    }
    static List<Transform> BuildHomes(TownSite s,int index)
    {
        var homes=new List<Transform>();var kinds=IslandSettlementArchitecture.StylesFor(index);
        for(int attempt=0;attempt<18000&&homes.Count<50;attempt++)
        {
            string kind=kinds[homes.Count%kinds.Length];var footprint=IslandSettlementArchitecture.Footprint(kind);Vector3 q;
            if(attempt<700){int lane=(attempt/2)%5;float x=-24+(attempt/10%19)*2.65f+s.R(-.45f,.45f);float z=-18+lane*8+Mathf.Sin(x*.16f+lane*1.3f+index)*1.25f+x*(lane%2==0?.055f:-.045f);q=s.World(x,z+(attempt%2==0?1:-1)*(footprint.y*.5f+s.R(.7f,1.2f)));}
            else q=s.World(s.R(-29,29),s.R(-24,24));
            var nearest=s.NearestRoad(q);var direction=Vector3.ProjectOnPlane(q-nearest,Vector3.up);if(direction.sqrMagnitude<.01f||direction.magnitude>5.5f)continue;var rotation=Quaternion.LookRotation(direction.normalized)*Quaternion.Euler(0,s.R(-15,15),0);
            if(!Plot(s,q,footprint,rotation,out var p,out var box))continue;
            var go=IslandSettlementArchitecture.Create(kind,s.layer,p,rotation,SettlementArt);go.name="Nhà dân "+(homes.Count+1).ToString("D2")+" • "+kind;IslandSettlementArchitecture.FitGround(go,a=>NewGround(s.district,a,out var at)?at.y:a.y);
            var entrance=go.transform.Find("DoorOutside");if(entrance==null)throw new Exception("Missing house entry marker "+kind);
            homes.Add(go.transform);s.occupied.Add(box);s.lots.Add(LotAt(p,rotation,footprint));s.roads.Add(new StreetLine{points=new[]{s.NearestRoad(entrance.position),entrance.position},width=.23f,approach=true});
        }
        if(homes.Count<50)throw new Exception("Too few actual homes "+index+" count="+homes.Count);return homes;
    }
    static void RelocateDistrictFlora(TownSite s,int index)
    {
        var flora=s.district.terrain.transform.parent.Find("Vành rừng và tầng cây thấp");if(flora==null)return;var taken=new List<Vector3>();
        foreach(Transform plant in flora)
        {
            bool tree=plant.name.StartsWith("Cây •")&&!plant.name.Contains("Bush");bool found=false;
            for(int attempt=0;attempt<2200;attempt++)
            {
                var q=s.district.center+new Vector3(s.R(-35,35),0,s.R(-29,29));if(!NewGround(s.district,q,out var p)||p.y<(tree?5.95f:5.7f)||s.RoadDistance(p)<(tree?1.1f:.7f)||s.occupied.Any(b=>b.SqrDistance(p+Vector3.up*.4f)<(tree?1.4f:.35f))||taken.Any(v=>Vector3.ProjectOnPlane(v-p,Vector3.up).sqrMagnitude<(tree?1.0f:.08f))||protectedScene.Any(c=>c.bounds.SqrDistance(p)<.25f))continue;
                plant.position=p;plant.rotation=Quaternion.Euler(0,s.R(0,360),0);taken.Add(p);found=true;break;
            }
            if(!found)throw new Exception("Cannot place reused flora "+index+" "+plant.name);
        }
    }
    static void PaintSettlement(TownSite s)
    {
        var mesh=s.district.terrain.sharedMesh;var vertices=mesh.vertices;var colors=mesh.colors;
        for(int i=0;i<vertices.Length;i++){float road=0,near=float.MaxValue;foreach(var bound in s.occupied){var p=vertices[i];p.y=bound.center.y;near=Mathf.Min(near,Mathf.Sqrt(bound.SqrDistance(p)));}float served=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,4.5f,near));foreach(var lane in s.roads)for(int j=1;j<lane.points.Length;j++){float dist=SegmentDistance(vertices[i],lane.points[j-1],lane.points[j]);float mask=lane.approach||lane==s.roads[0]?1:served;road=Mathf.Max(road,mask*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(lane.width,lane.width+.45f,dist))));}colors[i].r=Mathf.Max(colors[i].r,road);}mesh.colors=colors;EditorUtility.SetDirty(mesh);
    }
    static void AlignDistrictStations(IslandArchipelagoExpansion.District d)
    {
        foreach(var station in d.stations){if(!NavMesh.SamplePosition(station.position,out var hit,.65f,filter))throw new Exception("Missing station nav "+station.name);station.position=hit.position;EditorUtility.SetDirty(station);PrefabUtility.RecordPrefabInstancePropertyModifications(station);}
    }
    public static void RefineSettlementRoads()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty)throw new Exception("Need saved main scene");var revision=Object.FindAnyObjectByType<IslandSettlementRevision>();record=Object.FindAnyObjectByType<IslandArchipelagoExpansion>();if(revision==null)throw new Exception("Settlement registry missing");string backup="Backups/SettlementPathPaint-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(backup);var report=new List<string>{"Backup="+Path.GetFullPath(backup)};
        for(int index=0;index<6;index++){var d=record.districts[index];var mesh=d.terrain.sharedMesh;var path=AssetDatabase.GetAssetPath(mesh);File.Copy(path,backup+"/Land-"+index+".asset");var positions=mesh.vertices;var triangles=mesh.triangles;var colors=mesh.colors;for(int k=0;k<colors.Length;k++){float x=(positions[k].x-d.center.x)/36,z=(positions[k].z-d.center.z)/30;colors[k].r=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,.95f,Mathf.Sqrt(x*x+z*z)));}mesh.colors=colors;var s=new TownSite{district=d,axes=Quaternion.LookRotation(Vector3.ProjectOnPlane(d.center-d.originalLanding,Vector3.up).normalized)};CreateStreets(s,index);foreach(var t in revision.districts[index].homes.Concat(d.buildings).Concat(new[]{revision.districts[index].landmark})){s.occupied.Add(Box(t.gameObject));var entry=t.Find("DoorOutside")??t.Find("ServicePoint");if(entry!=null)s.roads.Add(new StreetLine{points=new[]{s.NearestRoad(entry.position),entry.position},width=.24f,approach=true});}PaintSettlement(s);if(!positions.SequenceEqual(mesh.vertices)||!triangles.SequenceEqual(mesh.triangles))throw new Exception("Road paint unexpectedly changed physical geometry");report.Add(index+" branch roads limited to served housing clusters; main spine and entrances retained; vertices/triangles/colliders/navigation unchanged");}
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllLines(IslandSettlementRevisionPass.Report+"/PathPolish.txt",report);
    }
    static void RegisterSettlementShelters(FirstDay day,IslandSettlementRevision revision)
    {
        var rooms=record.shelters.ToList();var rain=day.atmosphere.rainShelters.ToList();
        foreach(var home in revision.districts.SelectMany(d=>d.homes.Concat(new[]{d.landmark})))
        {var b=Box(home.gameObject);float w=b.size.x,d=b.size.z;var mesh=home.GetComponentsInChildren<Renderer>().FirstOrDefault();rooms.Add(new IslandArchipelagoExpansion.Shelter{frame=home,localBounds=new Bounds(new Vector3(0,.45f,0),new Vector3(w*.7f,1,d*.65f))});rain.Add(new CoastalAtmosphere.RainShelter{origin=home,halfWidth=w*.45f,frontEave=new Vector2(-d*.4f,.8f),ridge=new Vector2(0,1.3f),rearEave=new Vector2(d*.4f,.8f)});}
        record.shelters=rooms.ToArray();day.atmosphere.rainShelters=rain.ToArray();EditorUtility.SetDirty(day.atmosphere);
    }
    static void RebindDistrictWorkers()
    {
        foreach(var worker in Object.FindObjectsByType<IslandDistrictWorker>())
        {var station=worker.stations[worker.seed%worker.stations.Length];if(!NavMesh.SamplePosition(station.position,out var hit,.5f,filter))throw new Exception("Worker spawn nav missing");worker.agent.enabled=false;worker.transform.position=hit.position;worker.agent.speed=.38f+(worker.seed%2)*.025f;worker.agent.enabled=true;EditorUtility.SetDirty(worker.agent);EditorUtility.SetDirty(worker.transform);}
    }
    static void RecalibrateContracts(FirstDay day)
    {
        var quests=day.GetComponent<IslandExpeditionContracts>();for(int i=0;i<quests.regions.Length;i++){var region=quests.regions[i];region.radius=75;var challenge=region.contracts[2];float distance=0;var last=region.basePoint.position;var path=new NavMeshPath();foreach(var step in challenge.steps.Select(s=>s.point).Concat(new[]{region.basePoint})){if(!NavMesh.CalculatePath(last,step.position,filter,path)||path.status!=NavMeshPathStatus.PathComplete)throw new Exception("Challenge route missing "+i);for(int j=1;j<path.corners.Length;j++)distance+=Vector3.Distance(path.corners[j-1],path.corners[j]);last=step.position;}challenge.timeLimit=Mathf.Max(150,Mathf.Ceil((distance/day.notes.player.GetComponent<IslandSurvival.Player.PlayerController>().runSpeed*1.35f+48)/5)*5);challenge.brief="Vận hành theo nhịp an toàn và giao vật tư trong "+challenge.timeLimit.ToString("0")+" giây; hết giờ nhận lại tại căn cứ.";settlementLog.Add("Challenge "+i+" route="+distance+" deadline="+challenge.timeLimit);}EditorUtility.SetDirty(quests);
    }
    static readonly string[] SeatNames={"Thành cảng Vọng Hải","Thành Kiểm Lâm","Pháo đài Huyền Thiết","Dinh thự Đồng Cỏ","Thành cổ Nguyệt Thạch","Thành Bến Đông"};
    static void SetSettlementSeats(IslandSettlementRevision revision)
    {
        // The existing contract square remains on its tested approach; each keep is a separate landmark.
        for(int i=0;i<6;i++){var castle=revision.districts[i].landmark;castle.name="Tọa lạc • "+SeatNames[i];EditorUtility.SetDirty(castle);}
    }
    public static void FinishSettlementSeats()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty)throw new Exception("Need clean saved main scene");record=Object.FindAnyObjectByType<IslandArchipelagoExpansion>();var revision=Object.FindAnyObjectByType<IslandSettlementRevision>();if(revision==null)throw new Exception("Settlements missing");var day=Object.FindAnyObjectByType<FirstDay>();agentType=record.districts[0].navigation.agentTypeID;filter=new NavMeshQueryFilter{agentTypeID=agentType,areaMask=NavMesh.AllAreas};
        string backup="Backups/SettlementSeats-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");
        SetSettlementSeats(revision);var input=day.notes.player.GetComponent<IssumDoorInteraction>();input.doors=Object.FindObjectsByType<IssumDoor>();EditorUtility.SetDirty(input);EditorUtility.SetDirty(revision);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllText(IslandSettlementRevisionPass.Report+"/Seats.txt","Six named castle-like landmarks. Tested contract squares and authored challenge deadlines retained; player doors refreshed; saved main scene.\nBackup="+Path.GetFullPath(backup));
    }
}
