using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using IslandLife;
using Object = UnityEngine.Object;
using static FloatingIslandDefense.EditorTools.CoastalLand;

namespace FloatingIslandDefense.EditorTools
{
    internal static class CoastalPhase
    {
        internal const string Menu = "Tools/Island Life/Phase 1/";
        internal const string SourcePath = "Assets/Scenes/FloatingIslandGameplay.unity";
        internal const string ScenePath = "Assets/Scenes/IslandLifeCoastal.unity";
        internal const string ReportPath = "SketchfabReports/IslandLifePhase1";
        private const string RootName = "Island Life • Coastal Archipelago";

        [Serializable] internal sealed class Checks
        {
            public bool sceneSaved, protectedFilesUnchanged, oldWaterHidden, fps, minimap, dryNavMesh, unityPlayMode;
            public int buildings, doors, housesOrGatesWithInteriors, islands, resources, navTriangles, landingsChecked, tripsPassed;
            public bool spawnGrounded, shoreToTown, townToHarbor, harborToFarm;
            public string scene, backup, assets, error;
            public List<string> details = new List<string>();
        }

        [MenuItem(Menu + "1 - Build Coastal Scene")]
        internal static void Build()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            if (SceneManager.sceneCount != 1 || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Save the open scene before building the isolated coastal scene.");
            if (File.Exists(SketchfabIslandFiles.FullPath(ScenePath)))
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                Debug.Log("The coastal scene is already built.");
                return;
            }

            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            var result = new Checks { scene = ScenePath };
            string reports = SketchfabIslandFiles.FullPath(ReportPath);
            Directory.CreateDirectory(reports);
            result.backup = Path.Combine(reports, "FloatingIslandGameplay.before-"+stamp+".unity.bak");
            File.Copy(SketchfabIslandFiles.FullPath(SourcePath),result.backup);
            var protectedBefore = Protected();
            result.assets = SketchfabIslandFiles.OutputBase + "/IslandLifeCoast_" + stamp;
            bool created = false;
            try
            {
                if (!AssetDatabase.CopyAsset(SourcePath,ScenePath))
                    throw new IOException("Could not copy the floating-island scene.");
                created = true;
                var scene = EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
                var roots = scene.GetRootGameObjects();
                var map = roots.Single(g=>g.name=="IssumTown");
                var player = Object.FindObjectsByType<IslandSurvival.Player.IssumFirstPersonView>().Single();
                var capsule=player.GetComponentInParent<CharacterController>();
                var simulation=Object.FindObjectsByType<Residents.IssumResidentSimulation>().Single();
                var navigation=Object.FindObjectsByType<NavMeshSurface>().Single();
                var filters=map.GetComponentsInChildren<MeshFilter>(true);
                var oldSea=filters.Single(f=>f.sharedMesh!=null&&f.sharedMesh.name=="Plane.004_0");
                oldSea.GetComponent<MeshRenderer>().enabled=false;
                foreach(var collider in oldSea.GetComponents<Collider>()) collider.enabled=false;
                foreach(var filter in filters)
                {
                    string mesh=filter.sharedMesh!=null?filter.sharedMesh.name:"";
                    if(mesh=="Sun_0" || mesh=="Moon_0") filter.GetComponent<MeshRenderer>().enabled=false;
                }
                var sun=roots.Select(r=>r.GetComponent<Light>()).First(l=>l!=null&&l.type==LightType.Directional);
                foreach(var light in map.GetComponentsInChildren<Light>()) light.enabled=false;
                SketchfabIslandFiles.EnsureAssetFolder(result.assets);
                Transform world=new GameObject(RootName).transform;
                var originalGround=simulation.ground.Where(c=>c!=null&&c.enabled).Distinct().ToArray();
                var townAnchor=FindTownAnchor(originalGround,navigation.agentTypeID);
                var land=new CoastalLand(result.assets);
                var islands=Enumerable.Range(0,Names.Length).Select(i=>land.Create(world,i,originalGround,townAnchor)).ToArray();

                var props = new CoastalScenery(result.assets);
                var sceneDecor = props.Build(world, islands, oldSea.transform, player.GetComponent<Camera>(), sun, simulation,
                    filters.Single(f=>f.sharedMesh!=null&&f.sharedMesh.name=="Mill-wind.001_0"));
                var notes=world.gameObject.AddComponent<CoastalFieldNotes>();
                notes.player=capsule.transform;
                notes.sites=sceneDecor.resources;
                notes.landingPoints=sceneDecor.landings;
                notes.destinations=Names;

                Bake(navigation,capsule,originalGround,islands,map,sceneDecor.navigationObstacles,sceneDecor.piers,result.assets);
                var minimap=Object.FindObjectsByType<IssumMinimap>().Single();
                props.UpdateMinimap(minimap,islands,notes);
                Physics.SyncTransforms();
                Inspect(result,notes,oldSea,map,capsule,townAnchor,sceneDecor.farm,navigation.agentTypeID);
                result.protectedFilesUnchanged=SketchfabIslandFiles.Changed(protectedBefore).Length==0;
                if (!result.protectedFilesUnchanged || result.landingsChecked!=5 || !result.dryNavMesh || !result.spawnGrounded)
                    throw new InvalidDataException("The new scene failed the protected file, navigation, landing, or spawn checks.");
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the coastal scene.");
                result.sceneSaved=true;
            }
            catch(Exception error)
            {
                result.error=error.ToString();
                if(created)
                {
                    EditorSceneManager.OpenScene(SourcePath,OpenSceneMode.Single);
                    AssetDatabase.DeleteAsset(ScenePath);
                }
                Debug.LogError(result.error);
            }
            Write("BuildLast.json",result);
            if (result.sceneSaved) Debug.Log("Island Life coastal scene saved. Routes: "+result.shoreToTown+", "+result.townToHarbor+", "+result.harborToFarm);
        }

        private static FileHash[] Protected()
        {
            return SketchfabIslandFiles.Snapshot(SketchfabIslandFiles.VerifySource()).Concat(new[]{
                SourcePath,"Assets/Scenes/IslandSurvivalMain.unity","Assets/Scenes/SketchfabIslandTest.unity",
                "Assets/Scenes/SampleScene.unity","ProjectSettings/GraphicsSettings.asset"
            }.Select(path=>new FileHash{path=path,sha256=SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(path))})).ToArray();
        }

        private static Vector3 FindTownAnchor(MeshCollider[] colliders,int agentType)
        {
            var filter=new NavMeshQueryFilter{agentTypeID=agentType,areaMask=NavMesh.AllAreas};
            for (float x=-12;x<=-4;x+=.6f)
                for (float z=-4;z<=5;z+=.5f)
                {
                    var ray=new Ray(new Vector3(x,20,z),Vector3.down);
                    foreach(var collider in colliders)
                        if(collider.Raycast(ray,out var hit,17)&&hit.normal.y>.75f&&hit.point.y<8.2f&&hit.point.y>5.65f&&
                            NavMesh.SamplePosition(hit.point,out var nav,.27f,filter)) return nav.position;
                }
            throw new InvalidOperationException("Could not locate a west-town footpath for the coastal seam.");
        }

        private static void Bake(NavMeshSurface surface, CharacterController capsule, MeshCollider[] old,
            Island[] islands, GameObject town, Collider[] obstacles, BoxCollider[] piers,string folder)
        {
            var sources=new List<NavMeshBuildSource>();
            foreach(var island in islands)
                sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,sourceObject=island.walkable,
                    transform=Matrix4x4.identity,area=0});
            var used=new List<Mesh>();
            foreach(var collider in old)
            {
                var mesh=collider.sharedMesh;
                if(mesh==null) continue;
                var matrix=collider.transform.localToWorldMatrix;
                var verts=mesh.vertices.Select(v=>matrix.MultiplyPoint3x4(v)).ToArray();
                var triangles=mesh.triangles;
                var indices=new List<int>();
                for(int i=0;i<triangles.Length;i+=3)
                {
                    int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                    if(matrix.determinant<0) (b,c)=(c,b);
                    if(Mathf.Min(verts[a].y,Mathf.Min(verts[b].y,verts[c].y))<SeaLevel+.084f) continue;
                    if(Vector3.Cross(verts[b]-verts[a],verts[c]-verts[a]).normalized.y<.71f) continue;
                    indices.Add(a);indices.Add(b);indices.Add(c);
                }
                if(indices.Count==0) continue;
                var filtered=new Mesh{name=mesh.name+" national walkable"};
                filtered.indexFormat=mesh.indexFormat; filtered.vertices=verts; filtered.SetTriangles(indices,0);
                used.Add(filtered);
                sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,sourceObject=filtered,transform=Matrix4x4.identity,area=0});
            }
            foreach(var collider in town.GetComponentsInChildren<Collider>().Where(c=>c.enabled&&!c.isTrigger&&!old.Contains(c)))
            {
                var bounds=collider.bounds;
                if(bounds.size.y<.12f || bounds.min.y>20 || bounds.max.y<SeaLevel) continue;
                sources.Add(Blocker(collider));
            }
            foreach(var block in obstacles) sources.Add(Blocker(block));
            foreach(var pier in piers) sources.Add(BoxSource(pier,0));
            var settings=NavMesh.GetSettingsByID(surface.agentTypeID);
            settings.agentRadius=capsule.radius; settings.agentHeight=capsule.height;
            settings.agentClimb=capsule.stepOffset; settings.agentSlope=capsule.slopeLimit;
            settings.overrideVoxelSize=true; settings.voxelSize=.045f;
            settings.overrideTileSize=true; settings.tileSize=192;
            var boundsAll=new Bounds(new Vector3(0,12,0),new Vector3(236,24,234));
            NavMeshData data;
            try { data=NavMeshBuilder.BuildNavMeshData(settings,sources,boundsAll,Vector3.zero,Quaternion.identity); }
            finally { foreach(var mesh in used) Object.DestroyImmediate(mesh); }
            if(data==null) throw new InvalidOperationException("Empty coastal navigation.");
            AssetDatabase.CreateAsset(data,folder+"/CoastalNavigation.asset");
            surface.RemoveData();
            surface.navMeshData=data;
            surface.AddData();
        }

        private static NavMeshBuildSource Blocker(Collider c)
        {
            if(c is BoxCollider box) return BoxSource(box,1);
            var b=c.bounds;
            // Tall or solid features block the route within their physical footprint.
            return new NavMeshBuildSource {shape=NavMeshBuildSourceShape.Box,area=1,
                transform=Matrix4x4.Translate(b.center),size=b.size};
        }

        private static NavMeshBuildSource BoxSource(BoxCollider box,int area)
        {
            var t=box.transform;
            var scale=t.lossyScale;
            scale=new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z));
            return new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,area=area,
                transform=Matrix4x4.TRS(t.TransformPoint(box.center),t.rotation,Vector3.one),size=Vector3.Scale(box.size,scale)};
        }

        internal static void Inspect(Checks result,CoastalFieldNotes notes,MeshFilter oldSea,GameObject map,
            CharacterController capsule,Vector3 townAnchor,Vector3 farm,int type)
        {
            var tri=NavMesh.CalculateTriangulation();
            result.navTriangles=tri.indices.Length/3;
            result.dryNavMesh=tri.vertices.Length>0 && tri.vertices.All(v=>v.y>SeaLevel+.045f);
            result.islands=notes.landingPoints.Length;
            result.resources=notes.sites.Length;
            result.oldWaterHidden=!oldSea.GetComponent<Renderer>().enabled;
            result.buildings=map.GetComponentsInChildren<MeshFilter>().Count(f=>f.sharedMesh!=null&&f.sharedMesh.name.StartsWith("House_"));
            result.doors=capsule.GetComponent<IssumDoorInteraction>().doors.Count(d=>d!=null);
            result.housesOrGatesWithInteriors=Object.FindObjectsByType<IssumRoomEntrance>().Count(p=>p.room!=null&&p.entry!=null&&p.exit!=null);
            result.fps=capsule.GetComponentInChildren<IslandSurvival.Player.IssumFirstPersonView>()!=null;
            result.minimap=Object.FindObjectsByType<IssumMinimap>().Any(m=>m.island!=null);
            result.spawnGrounded=Supported(capsule.transform.position);
            var filter=new NavMeshQueryFilter{agentTypeID=type,areaMask=1};
            foreach(var marker in notes.landingPoints)
                if(Supported(marker.position)&&NavMesh.SamplePosition(marker.position,out _,.35f,filter)) result.landingsChecked++;
                else result.details.Add(marker.name+" has no supported dry spawn/navigation: "+marker.position);
            result.shoreToTown=Route(townAnchor,notes.landingPoints[0].position,filter);
            result.townToHarbor=Route(capsule.transform.position,notes.landingPoints[0].position,filter);
            result.harborToFarm=Route(notes.landingPoints[0].position,farm,filter);
            result.details.Add("West town join "+townAnchor+" | farm "+farm);
            if(!result.shoreToTown || !result.townToHarbor || !result.harborToFarm)
                result.details.Add("One or more dry paths did not reach the intended endpoint.");
        }

        internal static bool Supported(Vector3 point)
        {
            return Physics.Raycast(point+Vector3.up*.12f,Vector3.down,out var hit,.31f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                && hit.normal.y>.6f && hit.point.y>SeaLevel+.08f;
        }

        internal static bool Route(Vector3 from,Vector3 to,NavMeshQueryFilter filter)
        {
            var route=new NavMeshPath();
            return NavMesh.SamplePosition(from,out var a,.45f,filter) && NavMesh.SamplePosition(to,out var b,.45f,filter) &&
                NavMesh.CalculatePath(a.position,b.position,filter,route) && route.status==NavMeshPathStatus.PathComplete;
        }

        internal static void Write(string name,object report)
        {
            var path=SketchfabIslandFiles.FullPath(ReportPath);
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path,name),JsonUtility.ToJson(report,true));
        }
    }
}

