using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    public static class SketchfabIslandStage15
    {
        [Serializable] private sealed class Entry { public int index; public string meshName, role, reason; }
        [Serializable] private sealed class Policy { public Entry[] entries; }
        [Serializable] private sealed class Repair { public string name; public Vector3 before, after; }
        [Serializable] private sealed class RayCheck { public string mesh; public bool hit; }
        [Serializable] private sealed class Route { public string from, to, status; public bool startSampled, endSampled, complete; public Vector3 start, end; }
        [Serializable] private sealed class Preparation
        {
            public string sourceScene, sourceSceneHash, scene, folder, navAsset, error;
            public bool actualUnityExecution, sourceSceneUnchanged, navigationAboveWater, allRoutesPassed;
            public int groundColliders, buildingColliders, skippedMeshes, navTriangles;
            public float waterLevel;
            public List<Repair> repairs = new List<Repair>();
            public List<Route> routes = new List<Route>();
            public List<RayCheck> raycasts = new List<RayCheck>();
            public List<string> messages = new List<string>();
            public FloatingIslandGameplayChecks.SpawnReport spawn;
            public FloatingIslandGameplayChecks.EdgeReport boundaries;
            public FloatingIslandGameplayChecks.SupportReport navigationSupport;
            public bool stage1;
            public FileHash[] protectedBaseline;
        }
        private const string Last = "SketchfabReports/Stage15Last.json";
        private const string PrepName = "SketchfabIslandGameplayPrep.unity";
        private const string GameplayScene = "Assets/Scenes/FloatingIslandGameplay.unity";
        private const string Stage1Last = "SketchfabReports/Stage1Last.json";

        [MenuItem("Tools/Floating Island Defense/Stage 1.5/1 - Prepare Gameplay Scene")]
        public static void Prepare() { PrepareScene(false); }

        [MenuItem("Tools/Floating Island Defense/Stage 1/1 - Build FloatingIslandGameplay")]
        public static void PrepareStage1() { PrepareScene(true); }

        private static void PrepareScene(bool stage1)
        {
            SketchfabIslandFiles.RequireEditorIdle();
            Scene original = SceneManager.GetActiveScene();
            if (original.path != "Assets/Scenes/SketchfabIslandTest.unity" || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open Assets/Scenes/SketchfabIslandTest.unity as the only loaded scene, outside Play mode.");
            if(original.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<NavMeshSurface>(true)).Any())
                throw new InvalidOperationException("The test scene already contains navigation. Use an isolated imported-map test scene to avoid mixing NavMesh data.");
            var reference = SketchfabIslandFiles.VerifySource();
            var protectedBefore = SketchfabIslandFiles.Snapshot(reference);
            string oldHash = SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(original.path));
            if(stage1 && File.Exists(SketchfabIslandFiles.FullPath(GameplayScene)) && SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(GameplayScene))!=oldHash)
                throw new InvalidOperationException("FloatingIslandGameplay already has changes. Use Stage 1 / Open and Validate. It will not be overwritten.");
            var result = new Preparation { sourceScene = original.path, sourceSceneHash = oldHash, actualUnityExecution = true, stage1 = stage1, protectedBaseline = protectedBefore };
            Scene prep = default;
            using (var logs = new SketchfabLogScope())
            {
                try
                {
                    result.folder = AssetDatabase.GenerateUniqueAssetPath(SketchfabIslandFiles.OutputBase + "/GameplayPrep_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));
                    SketchfabIslandFiles.EnsureAssetFolder(result.folder);
                    string backup = SketchfabIslandFiles.ReportDirectory(result.folder);
                    File.Copy(SketchfabIslandFiles.FullPath(original.path), Path.Combine(backup, "SketchfabIslandTest.before.unity"));
                    File.Copy(SketchfabIslandFiles.FullPath(original.path + ".meta"), Path.Combine(backup, "SketchfabIslandTest.before.unity.meta"));
                    result.scene = stage1 ? GameplayScene : (File.Exists(SketchfabIslandFiles.FullPath("Assets/Scenes/" + PrepName)) ? result.folder + "/" + PrepName : "Assets/Scenes/" + PrepName);
                    if(stage1 && File.Exists(SketchfabIslandFiles.FullPath(result.scene)))
                    {
                        if(SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(result.scene)) != oldHash)
                            throw new InvalidOperationException("FloatingIslandGameplay already has changes. No overwrite performed. Open and validate the existing gameplay scene instead.");
                        File.Copy(SketchfabIslandFiles.FullPath(result.scene),Path.Combine(backup,"FloatingIslandGameplay.before.unity"));
                        File.Copy(SketchfabIslandFiles.FullPath(result.scene+".meta"),Path.Combine(backup,"FloatingIslandGameplay.before.unity.meta"));
                    }
                    else File.Copy(SketchfabIslandFiles.FullPath(original.path), SketchfabIslandFiles.FullPath(result.scene), false);
                    AssetDatabase.ImportAsset(result.scene, ImportAssetOptions.ForceSynchronousImport);
                    prep = EditorSceneManager.OpenScene(result.scene, OpenSceneMode.Additive); SceneManager.SetActiveScene(prep);
                    var root = prep.GetRootGameObjects().First(g => g.name == "IssumTown");
                    foreach (string name in new[] { "Tower_2_AO.001_0", "House_4_AO.002_0" })
                    {
                        var candidates = root.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToArray();
                        if (candidates.Length != 1) throw new InvalidDataException("Ambiguous repair target: " + name);
                        var target = candidates[0]; var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(target);
                        if (source == null) throw new InvalidDataException("Missing original prefab transform: " + name);
                        result.repairs.Add(new Repair { name = name, before = target.localPosition, after = source.localPosition });
                        target.localPosition = source.localPosition;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(target);
                    }
                    var policy = JsonUtility.FromJson<Policy>(File.ReadAllText(SketchfabIslandFiles.FullPath(SketchfabIslandFiles.ToolFolder + "/Stage15Classification.json")));
                    var roles = policy.entries.GroupBy(e => e.meshName).ToDictionary(g => g.Key, g => g.First());
                    var filters = root.GetComponentsInChildren<MeshFilter>(true);
                    var water = filters.First(f => f.sharedMesh != null && f.sharedMesh.name == "Plane.004_0").GetComponent<Renderer>();
                    result.waterLevel = water.bounds.max.y;
                    var navigation = new GameObject("Navigation_WalkableOnly"); SceneManager.MoveGameObjectToScene(navigation, prep);
                    var sources = new List<NavMeshBuildSource>(); var anchors = new Dictionary<string, Vector3>();
                    var focusRenderers = new List<Renderer>();
                    foreach (var filter in filters)
                    {
                        if (filter.sharedMesh == null || !roles.TryGetValue(filter.sharedMesh.name, out var entry) || entry.role == "Excluded") { result.skippedMeshes++; continue; }
                        var renderer = filter.GetComponent<MeshRenderer>(); if (renderer == null) continue;
                        focusRenderers.Add(renderer);
                        if (entry.role == "Walkable")
                        {
                            if (!filter.sharedMesh.isReadable) throw new InvalidOperationException("Readable mesh required for walkable geometry: " + entry.meshName);
                            EnsureStaticGroundCollider(filter);
                            result.groundColliders++;
                            Mesh walk = WalkableMesh(filter, result.waterLevel, out Vector3 anchor);
                            if (walk == null) { result.messages.Add("No eligible top triangles above water: " + entry.meshName); continue; }
                            string asset = result.folder + "/NavSource_" + entry.index + ".asset"; AssetDatabase.CreateAsset(walk, asset);
                            sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = walk, transform = Matrix4x4.identity, area = 0 });
                            anchors[entry.meshName] = anchor;
                        }
                        else if (entry.role == "Building")
                        {
                            var box=EnsureBuildingCollider(filter);
                            result.buildingColliders++;
                            Bounds b = renderer.bounds; Vector3 size = b.size;
                            sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, area = 1,
                                transform = Matrix4x4.TRS(box.transform.TransformPoint(box.center),box.transform.rotation,Vector3.one), size = Vector3.Scale(box.size,Abs(box.transform.lossyScale)) });
                        }
                    }
                    Physics.SyncTransforms();
                    foreach (var item in anchors)
                    {
                        var filter=filters.First(f=>f.sharedMesh!=null&&f.sharedMesh.name==item.Key);
                        var collider=FindGroundCollider(filter);
                        result.raycasts.Add(new RayCheck {mesh=item.Key,hit=collider!=null&&collider.Raycast(new Ray(item.Value+Vector3.up*.3f,Vector3.down),out _,.6f)});
                    }
                    var settings = NavMesh.GetSettingsByIndex(0); settings.agentRadius = .3f; settings.agentHeight = 1.8f;
                    settings.agentClimb = .4f; settings.agentSlope = 45f; settings.overrideVoxelSize = true; settings.voxelSize = .1f;
                    if(stage1){var dimensions=IssumCalibrationTools.ForMap(root);settings.agentRadius=dimensions.radius;settings.agentHeight=dimensions.height;settings.agentClimb=dimensions.step;settings.voxelSize=dimensions.voxel;}
                    Bounds bounds = NavigationBounds(sources,settings.agentHeight);
                    var data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
                    if (data == null) throw new InvalidOperationException("No NavMeshData produced.");
                    result.navAsset = result.folder + "/ResidentWalkableNavigation.asset"; AssetDatabase.CreateAsset(data, result.navAsset);
                    var surface = navigation.AddComponent<NavMeshSurface>(); surface.agentTypeID = settings.agentTypeID;
                    surface.collectObjects = CollectObjects.Children; surface.navMeshData = data; surface.AddData();
                    // Sources are curated assets, rebuilt by this command, not by collecting the visible island.
                    var tri = NavMesh.CalculateTriangulation(); result.navTriangles = tri.indices.Length / 3; result.navigationAboveWater = true;
                    for (int i = 0; i < tri.indices.Length; i += 3)
                        if ((tri.vertices[tri.indices[i]].y + tri.vertices[tri.indices[i+1]].y + tri.vertices[tri.indices[i+2]].y) / 3f < result.waterLevel)
                            result.navigationAboveWater = false;
                    RefineAnchors(filters,anchors,settings.agentTypeID,result.waterLevel);
                    CheckRoute(anchors, "mff_island_large_0", "mff_stone_path_0.001_0", settings.agentTypeID, result);
                    CheckRoute(anchors, "mff_island_large_0", "Castle-stairs.001_0", settings.agentTypeID, result);
                    CheckRoute(anchors, "Castle-stairs.001_0", "Castle-bridge.001_0", settings.agentTypeID, result);
                    CheckRoute(anchors, "mff_island_large_0", "Bridge-wooden-dark.001_0", settings.agentTypeID, result);
                    CheckRoute(anchors, "Bridge-wooden-dark.001_0", "mff_island_small_0", settings.agentTypeID, result);
                    result.allRoutesPassed = result.routes.Count > 0 && result.routes.All(r => r.complete);
                    if (focusRenderers.Count > 0)
                    {
                        Bounds focus = focusRenderers[0].bounds; foreach (var r in focusRenderers) focus.Encapsulate(r.bounds);
                        var camera = prep.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>()).First();
                        camera.orthographic = true; SketchfabIslandFiles.Frame(camera, focus, 45f, -42f);
                    }
                    if(stage1)
                    {
                        FloatingIslandGameplayChecks.CreateSpawn(prep,root,WalkableMeshNames(),settings.agentTypeID);
                        result.spawn=FloatingIslandGameplayChecks.ValidateSpawn(prep,root,WalkableMeshNames(),settings.agentTypeID);
                        if(!result.spawn.passed)throw new InvalidOperationException("PlayerSpawn failed validation: "+result.spawn.error);
                        result.boundaries=FloatingIslandGameplayChecks.InspectBoundaries();
                        result.navigationSupport=FloatingIslandGameplayChecks.InspectNavigationSupport(root,WalkableMeshNames());
                        IssumFirstPersonSetup.Install(prep,root);
                    }
                    if (!EditorSceneManager.SaveScene(prep, result.scene)) throw new IOException("Could not save gameplay preparation scene.");
                }
                catch (Exception exception) { result.error = exception.ToString(); Debug.LogException(exception); }
                finally
                {
                    if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
                    if (prep.IsValid() && prep.isLoaded) EditorSceneManager.CloseScene(prep, true);
                    result.sourceSceneUnchanged = oldHash == SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(original.path));
                    result.messages.AddRange(logs.Messages);
                    result.messages.AddRange(SketchfabIslandFiles.Changed(protectedBefore).Select(p => "Protected file changed: " + p));
                    string last = SketchfabIslandFiles.FullPath(stage1 ? Stage1Last : Last); Directory.CreateDirectory(Path.GetDirectoryName(last));
                    File.WriteAllText(last, JsonUtility.ToJson(result, true));
                    if (!string.IsNullOrEmpty(result.folder)) File.WriteAllText(SketchfabIslandFiles.FullPath(result.folder + "/PreparationReport.json"), JsonUtility.ToJson(result, true));
                }
            }
            string phase=stage1 ? "Stage 1" : "Stage 1.5";
            if(!string.IsNullOrEmpty(result.error))
            {
                Debug.LogError(phase+" preparation FAILED. The error report was saved; this is not a successful build. Fix the error and rerun Build before Open/Validate. See SketchfabReports/"+(stage1 ? "Stage1Last.json" : "Stage15Last.json"));
                return;
            }
            Debug.Log(phase+" preparation saved. NavMesh routes passed: " + result.allRoutesPassed + ". Run Validate; no overall success is implied.");
        }

        // Unity Object equality recognizes missing/detached native components; ?? does not.
        private static MeshCollider EnsureStaticGroundCollider(MeshFilter filter)
        {
            if(filter==null||filter.sharedMesh==null)throw new InvalidDataException("A ground MeshFilter/sharedMesh is missing.");
            var collider=FindGroundCollider(filter);
            if(collider==null)
            {
                if(filter.GetComponents<Collider>().Any(c=>c!=null&&c.enabled))throw new InvalidDataException("An existing collider needs review before adding a ground MeshCollider: "+filter.name);
                collider=filter.gameObject.AddComponent<MeshCollider>();
            }
            if(collider==null)throw new InvalidOperationException("Could not create MeshCollider on "+filter.name);
            var body=collider.GetComponentInParent<Rigidbody>();
            if(body!=null&&!body.isKinematic)throw new InvalidOperationException("Non-convex ground collider cannot use a dynamic Rigidbody: "+filter.name);
            collider.convex=false;collider.isTrigger=false;collider.enabled=true;
            collider.sharedMesh=filter.sharedMesh;
            if(collider.sharedMesh==null||collider.sharedMesh!=filter.sharedMesh)
                throw new InvalidOperationException("Ground collider does not reference the required sharedMesh: "+filter.name);
            if(PrefabUtility.IsPartOfPrefabInstance(collider))PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
            return collider;
        }

        private static MeshCollider FindGroundCollider(MeshFilter filter)
        {
            if(filter==null||filter.sharedMesh==null)return null;
            var local=filter.GetComponents<MeshCollider>().Where(c=>c!=null).ToArray();
            var related=new List<MeshCollider>();
            foreach(var collider in filter.GetComponentsInChildren<MeshCollider>(true))
                if(collider!=null&&collider.transform!=filter.transform&&collider.sharedMesh==filter.sharedMesh)
                    AddRelatedCollider(filter,collider,related);
            for(var parent=filter.transform.parent;parent!=null;parent=parent.parent)
                foreach(var collider in parent.GetComponents<MeshCollider>())
                    if(collider!=null&&collider.sharedMesh==filter.sharedMesh)AddRelatedCollider(filter,collider,related);
            var candidates=local.Concat(related).Distinct().ToArray();
            if(candidates.Length>1)throw new InvalidDataException("Multiple colliders cover the same ground mesh: "+filter.name+". No duplicate was created or deleted.");
            return candidates.Length==1 ? candidates[0] : null;
        }
        private static void AddRelatedCollider(MeshFilter filter,MeshCollider collider,List<MeshCollider> related)
        {
            Matrix4x4 a=filter.transform.localToWorldMatrix,b=collider.transform.localToWorldMatrix;
            for(int i=0;i<16;i++)
                if(Mathf.Abs(a[i]-b[i])>.00001f)
                    throw new InvalidDataException("A parent/child collider uses this mesh in a different transform space: "+filter.name+" -> "+collider.name+". Review it before adding another collider.");
            related.Add(collider);
        }
        private static BoxCollider EnsureBuildingCollider(MeshFilter filter)
        {
            if(filter==null||filter.sharedMesh==null)throw new InvalidDataException("A building MeshFilter/sharedMesh is missing.");
            var boxes=filter.GetComponents<BoxCollider>().Where(c=>c!=null).ToArray();
            if(boxes.Length>1)throw new InvalidDataException("Multiple building BoxColliders: "+filter.name);
            var box=boxes.Length==1 ? boxes[0] : null;
            if(box==null)
            {
                if(filter.GetComponents<Collider>().Any(c=>c!=null&&c.enabled))throw new InvalidDataException("An existing collider needs review before adding a building BoxCollider: "+filter.name);
                box=filter.gameObject.AddComponent<BoxCollider>();
            }
            if(box==null)throw new InvalidOperationException("Could not create BoxCollider on "+filter.name);
            box.center=filter.sharedMesh.bounds.center;box.size=filter.sharedMesh.bounds.size;
            box.enabled=true;box.isTrigger=false;
            if(PrefabUtility.IsPartOfPrefabInstance(box))PrefabUtility.RecordPrefabInstancePropertyModifications(box);
            return box;
        }

        [Serializable] private sealed class ColliderRegression
        {
            public bool actualUnityInspection,editorFakeNullObserved,groundCreatedAndReused,parentColliderReused,groundConfigured,groundRayHit,buildingCreatedAndReused,buildingConfigured,noDuplicateComponents,passed;
            public List<string> errors=new List<string>();
        }
        [MenuItem("Tools/Floating Island Defense/Stage 1/5 - Test Collider Creation")]
        public static void TestColliderCreation()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var report=new ColliderRegression{actualUnityInspection=true};GameObject ground=null,building=null;Mesh mesh=null,buildingMesh=null;
            Scene originalScene=SceneManager.GetActiveScene(),temporaryScene=default;
            try
            {
                // A disposable in-memory scene keeps temporary probes out of the user's scene.
                temporaryScene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
                SceneManager.SetActiveScene(temporaryScene);
                mesh=new Mesh{name="Temporary_Stage1_ColliderRegression"};
                mesh.vertices=new[]{new Vector3(-1,0,-1),new Vector3(-1,0,1),new Vector3(1,0,1),new Vector3(1,0,-1)};
                mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateBounds();
                ground=new GameObject("Temporary Stage1 Ground Collider Test"){hideFlags=HideFlags.HideAndDontSave};
                ground.transform.position=Vector3.up*1000f;
                var filter=ground.AddComponent<MeshFilter>();filter.sharedMesh=mesh;
                var missing=filter.GetComponent<MeshCollider>();
                report.editorFakeNullObserved=missing==null&&!ReferenceEquals(missing,null);
                var first=EnsureStaticGroundCollider(filter);var second=EnsureStaticGroundCollider(filter);
                report.groundCreatedAndReused=first!=null&&first==second;
                report.groundConfigured=first!=null&&first.sharedMesh==mesh&&!first.convex&&!first.isTrigger&&first.enabled;
                Physics.SyncTransforms();
                report.groundRayHit=first!=null&&first.Raycast(new Ray(ground.transform.position+new Vector3(.1f,.5f,.2f),Vector3.down),out _,1f);
                var child=new GameObject("Temporary Equivalent Ground Child"){hideFlags=HideFlags.HideAndDontSave};child.transform.SetParent(ground.transform,false);
                var childFilter=child.AddComponent<MeshFilter>();childFilter.sharedMesh=mesh;
                report.parentColliderReused=EnsureStaticGroundCollider(childFilter)==first&&child.GetComponents<MeshCollider>().Length==0;
                buildingMesh=new Mesh{name="Temporary_Stage1_BuildingBounds"};buildingMesh.vertices=new[]{new Vector3(-1,0,-1),new Vector3(1,2,1)};buildingMesh.RecalculateBounds();
                building=new GameObject("Temporary Stage1 Building Collider Test"){hideFlags=HideFlags.HideAndDontSave};
                var buildingFilter=building.AddComponent<MeshFilter>();buildingFilter.sharedMesh=buildingMesh;
                var box=EnsureBuildingCollider(buildingFilter);
                report.buildingCreatedAndReused=box!=null&&box==EnsureBuildingCollider(buildingFilter);
                report.buildingConfigured=box!=null&&box.enabled&&!box.isTrigger&&box.center==buildingMesh.bounds.center&&box.size==buildingMesh.bounds.size;
                report.noDuplicateComponents=ground.GetComponentsInChildren<MeshCollider>(true).Length==1&&building.GetComponents<BoxCollider>().Length==1;
                report.passed=report.groundCreatedAndReused&&report.parentColliderReused&&report.groundConfigured&&report.groundRayHit&&report.buildingCreatedAndReused&&report.buildingConfigured&&report.noDuplicateComponents;
            }
            catch(Exception exception){report.errors.Add(exception.ToString());}
            finally
            {
                if(ground!=null)Object.DestroyImmediate(ground);
                if(building!=null)Object.DestroyImmediate(building);
                if(mesh!=null)Object.DestroyImmediate(mesh);
                if(buildingMesh!=null)Object.DestroyImmediate(buildingMesh);
                if(originalScene.IsValid()&&originalScene.isLoaded)SceneManager.SetActiveScene(originalScene);
                if(temporaryScene.IsValid()&&temporaryScene.isLoaded)EditorSceneManager.CloseScene(temporaryScene,true);
            }
            string folder=SketchfabIslandFiles.FullPath("SketchfabReports");Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,"ColliderRegression_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss")+".json");
            File.WriteAllText(path,JsonUtility.ToJson(report,true));
            if(report.passed)Debug.Log("Collider regression checks passed in Unity. This does not validate the island NavMesh or PlayerSpawn. Report: "+path);
            else Debug.LogError("Collider regression checks FAILED. Report: "+path);
        }

        private static Vector3 Abs(Vector3 value)=>new Vector3(Mathf.Abs(value.x),Mathf.Abs(value.y),Mathf.Abs(value.z));
        private static Bounds NavigationBounds(List<NavMeshBuildSource> sources,float height)
        {
            bool any=false;Bounds bounds=default;
            foreach(var source in sources)
                if(source.shape==NavMeshBuildSourceShape.Mesh&&source.sourceObject is Mesh mesh)
                {if(!any){bounds=mesh.bounds;any=true;}else bounds.Encapsulate(mesh.bounds);}
            if(!any)throw new InvalidDataException("No curated ground geometry available for NavMesh.");
            bounds.Expand(new Vector3(height*2f,height*4f,height*2f));return bounds;
        }
        private static void RefineAnchors(MeshFilter[] filters,Dictionary<string,Vector3> anchors,int agentType,float water)
        {
            var query=new NavMeshQueryFilter{agentTypeID=agentType,areaMask=NavMesh.AllAreas};
            foreach(string name in anchors.Keys.ToArray())
            {
                var filter=filters.First(f=>f.sharedMesh!=null&&f.sharedMesh.name==name);Mesh eligible=null;bool found=false;
                try
                {
                    eligible=WalkableMesh(filter,water,out _);if(eligible==null){anchors.Remove(name);continue;}
                    var vertices=eligible.vertices;var indices=eligible.triangles;var collider=FindGroundCollider(filter);
                    for(int i=0;i<indices.Length;i+=3)
                    {
                        var point=(vertices[indices[i]]+vertices[indices[i+1]]+vertices[indices[i+2]])/3f;
                        if(!NavMesh.SamplePosition(point,out var hit,.15f,query)||collider==null)continue;
                        if(!collider.Raycast(new Ray(hit.position+Vector3.up*.2f,Vector3.down),out var support,.4f)||Mathf.Abs(support.point.y-hit.position.y)>.15f)continue;
                        anchors[name]=hit.position;found=true;break;
                    }
                    if(!found)anchors.Remove(name);
                }
                finally{if(eligible!=null)Object.DestroyImmediate(eligible);}
            }
        }
        internal static string RebuildNavigation(Scene scene,GameObject map,string folder)
        {
            var dimensions=IssumCalibrationTools.ForMap(map);
            var policy=JsonUtility.FromJson<Policy>(File.ReadAllText(SketchfabIslandFiles.FullPath(SketchfabIslandFiles.ToolFolder+"/Stage15Classification.json")));
            var roles=policy.entries.ToDictionary(e=>e.meshName,e=>e);
            var filters=map.GetComponentsInChildren<MeshFilter>(true);
            float water=filters.Single(f=>f.sharedMesh!=null&&f.sharedMesh.name=="Plane.004_0").GetComponent<Renderer>().bounds.max.y;
            var sources=new List<NavMeshBuildSource>();
            foreach(var filter in filters)
            {
                if(filter.sharedMesh==null||!roles.TryGetValue(filter.sharedMesh.name,out var entry)||entry.role=="Excluded")continue;
                if(entry.role=="Walkable")
                {
                    EnsureStaticGroundCollider(filter);var mesh=WalkableMesh(filter,water,out _);if(mesh==null)continue;
                    AssetDatabase.CreateAsset(mesh,folder+"/NavSource_"+entry.index+".asset");
                    sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,sourceObject=mesh,transform=Matrix4x4.identity,area=0});
                }
                else if(entry.role=="Building")
                {
                    var box=EnsureBuildingCollider(filter);
                    sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,area=1,transform=Matrix4x4.TRS(box.transform.TransformPoint(box.center),box.transform.rotation,Vector3.one),size=Vector3.Scale(box.size,Abs(box.transform.lossyScale))});
                }
            }
            var settings=NavMesh.GetSettingsByIndex(0);settings.agentHeight=dimensions.height;settings.agentRadius=dimensions.radius;settings.agentClimb=dimensions.step;settings.agentSlope=45f;settings.overrideVoxelSize=true;settings.voxelSize=dimensions.voxel;
            var data=NavMeshBuilder.BuildNavMeshData(settings,sources,NavigationBounds(sources,dimensions.height),Vector3.zero,Quaternion.identity);
            if(data==null)throw new InvalidOperationException("Calibrated NavMesh bake returned no data.");
            string asset=folder+"/ResidentWalkableNavigation.asset";AssetDatabase.CreateAsset(data,asset);
            var surfaces=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<NavMeshSurface>()).ToArray();
            if(surfaces.Length!=1)throw new InvalidDataException("Expected one existing navigation surface.");
            var surface=surfaces[0];surface.RemoveData();surface.agentTypeID=settings.agentTypeID;surface.navMeshData=data;surface.AddData();
            if(NavMesh.CalculateTriangulation().indices.Length==0)throw new InvalidOperationException("Calibrated navigation is empty.");
            Physics.SyncTransforms();return asset;
        }
        internal static string PrepareSpawnAndRepairRecord(Scene scene,GameObject map,string navAsset)
        {
            var surface=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<NavMeshSurface>()).Single();
            var spawn=FloatingIslandGameplayChecks.CreateSpawn(scene,map,WalkableMeshNames(),surface.agentTypeID);
            var player=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<IslandSurvival.Player.PlayerController>(true)).Single();
            var capsule=player.GetComponent<CharacterController>();capsule.enabled=false;player.transform.SetPositionAndRotation(spawn.position,spawn.rotation);capsule.enabled=true;
            Physics.SyncTransforms();
            var check=FloatingIslandGameplayChecks.ValidateSpawn(scene,map,WalkableMeshNames(),surface.agentTypeID);
            if(!check.passed)throw new InvalidOperationException("Repaired spawn failed support/clearance/navigation checks: "+check.error);
            string last=SketchfabIslandFiles.FullPath(Stage1Last);
            if(File.Exists(last))
            {
                var result=JsonUtility.FromJson<Preparation>(File.ReadAllText(last));result.navAsset=navAsset;result.spawn=check;result.navTriangles=NavMesh.CalculateTriangulation().indices.Length/3;
                var live=new ValidationReport();RefreshLiveChecks(result,live);
                result.messages.AddRange(live.errors.Select(e=>"Post-calibration check: "+e));
                return JsonUtility.ToJson(result,true);
            }
            return null;
        }

        private static Mesh WalkableMesh(MeshFilter filter, float water, out Vector3 anchor)
        {
            var original = filter.sharedMesh; var vertices = original.vertices; var normals = original.normals;
            var matrix = filter.transform.localToWorldMatrix; var normalMatrix = matrix.inverse.transpose;
            for (int i=0;i<vertices.Length;i++) vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
            var indices = original.triangles; var chosen = new List<int>(); anchor = Vector3.zero; float largest = 0;
            for (int i=0;i<indices.Length;i+=3)
            {
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                Vector3 face = Vector3.Cross(vertices[b]-vertices[a], vertices[c]-vertices[a]);
                Vector3 normal = normals.Length == vertices.Length ? normalMatrix.MultiplyVector(normals[a]+normals[b]+normals[c]).normalized : face.normalized;
                var geometric=face.normalized;if(Vector3.Dot(geometric,normal)<0f)geometric=-geometric;
                if (geometric.y < Mathf.Cos(45f*Mathf.Deg2Rad) || Mathf.Min(vertices[a].y, Mathf.Min(vertices[b].y,vertices[c].y)) < water+.05f) continue;
                chosen.Add(a);chosen.Add(matrix.determinant < 0 ? c : b);chosen.Add(matrix.determinant < 0 ? b : c);
                if(face.sqrMagnitude>largest) {largest=face.sqrMagnitude;anchor=(vertices[a]+vertices[b]+vertices[c])/3f;}
            }
            if(chosen.Count==0) return null;
            var mesh = new Mesh {name="WalkableTop_"+original.name,indexFormat=original.indexFormat};mesh.vertices=vertices;mesh.SetTriangles(chosen,0);mesh.RecalculateBounds();return mesh;
        }
        private static void CheckRoute(Dictionary<string,Vector3> anchors,string from,string to,int type,Preparation result)
        {
            var route=new Route {from=from,to=to,status="Missing eligible source anchor"};result.routes.Add(route);
            if(!anchors.TryGetValue(from,out var a)||!anchors.TryGetValue(to,out var b))return;
            var filter=new NavMeshQueryFilter {agentTypeID=type,areaMask=NavMesh.AllAreas};
            route.startSampled=NavMesh.SamplePosition(a,out var start,1.2f,filter);route.endSampled=NavMesh.SamplePosition(b,out var end,1.2f,filter);
            route.start=route.startSampled?start.position:a;route.end=route.endSampled?end.position:b;
            var path=new NavMeshPath();route.complete=route.startSampled&&route.endSampled&&NavMesh.CalculatePath(start.position,end.position,filter,path)&&path.status==NavMeshPathStatus.PathComplete;
            route.status=route.complete?"PathComplete":"No complete connection; review actual geometry. No automatic link was added.";
        }
        [MenuItem("Tools/Floating Island Defense/Stage 1.5/2 - Open Prepared Scene")]
        public static void OpenPrepared() { OpenPreparedScene(Last); }

        [MenuItem("Tools/Floating Island Defense/Stage 1/2 - Open FloatingIslandGameplay")]
        public static void OpenStage1() { OpenPreparedScene(Stage1Last); }

        private static void OpenPreparedScene(string last)
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var result=JsonUtility.FromJson<Preparation>(File.ReadAllText(SketchfabIslandFiles.FullPath(last)));
            if(!string.IsNullOrEmpty(result.error)) throw new InvalidOperationException(result.error);
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(result.scene,OpenSceneMode.Single);
        }
        [MenuItem("Tools/Floating Island Defense/Stage 1.5/3 - Validate Prepared Scene")]
        public static void ValidatePrepared() { ValidatePreparedScene(Last); }

        [MenuItem("Tools/Floating Island Defense/Stage 1/3 - Validate FloatingIslandGameplay")]
        public static void ValidateStage1() { ValidatePreparedScene(Stage1Last); }

        private static void ValidatePreparedScene(string last)
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var result=JsonUtility.FromJson<Preparation>(File.ReadAllText(SketchfabIslandFiles.FullPath(last)));
            if(!string.IsNullOrEmpty(result.error)) throw new InvalidOperationException(result.error);
            var run=Directory.GetFiles(SketchfabIslandFiles.FullPath(SketchfabIslandFiles.OutputBase),"ImportRun.json",SearchOption.AllDirectories)
                .Select(p=>JsonUtility.FromJson<ImportRun>(File.ReadAllText(p))).First(r=>r.scenePath==result.sourceScene);
            run.scenePath=result.scene;
            if(result.stage1 && result.protectedBaseline!=null)run.protectedBefore=result.protectedBaseline;
            if(result.stage1)
            {
                var fpsBaseline=IssumFirstPersonSetup.ProtectedBaseline(result.scene);
                if(fpsBaseline!=null)run.protectedBefore=fpsBaseline;
            }
            var report=SketchfabIslandValidation.Run(run);
            try
            {
                RefreshLiveChecks(result,report);
                if(result.stage1)
                {
                    var scene=SceneManager.GetActiveScene();
                    var root=scene.GetRootGameObjects().First(g=>g.name=="IssumTown");
                    IssumFirstPersonSetup.Validate(scene,root,report);
                    var surface=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<NavMeshSurface>()).FirstOrDefault();
                    if(surface==null)report.errors.Add("No navigation surface for PlayerSpawn validation.");
                    else
                    {
                        result.spawn=FloatingIslandGameplayChecks.ValidateSpawn(scene,root,WalkableMeshNames(),surface.agentTypeID);
                        if(!result.spawn.passed)report.errors.Add("PlayerSpawn validation failed: "+result.spawn.error);
                    }
                    result.boundaries=FloatingIslandGameplayChecks.InspectBoundaries();
                    result.navigationSupport=FloatingIslandGameplayChecks.InspectNavigationSupport(root,WalkableMeshNames());
                    if(result.navigationSupport.testedNavMeshTriangles==0||result.navigationSupport.unsupportedSamples>0)
                        report.errors.Add("NavMesh ground support failed: "+result.navigationSupport.unsupportedSamples+" unsupported out of "+result.navigationSupport.testedNavMeshTriangles+" sampled triangles.");
                    report.warnings.Add("Review sampled navigation boundaries for island-edge fall risks. No edge barriers or NPCs were added.");
                }
            }
            catch(Exception exception) {report.errors.Add("Live gameplay checks failed: "+exception);}
            EditorUtility.RevealInFinder(report.reportFolder);
            if(!result.navigationAboveWater||result.navTriangles==0)report.errors.Add("Prepared NavMesh is empty or contains triangles below the water exclusion height.");
            foreach(var route in result.routes.Where(r=>!r.complete))report.errors.Add("Navigation route unresolved: "+route.from+" -> "+route.to+": "+route.status);
            foreach(var ray in result.raycasts.Where(r=>!r.hit))report.errors.Add("Ground collider raycast failed: "+ray.mesh);
            if(!result.sourceSceneUnchanged)report.errors.Add("Original test scene differs from the preparation snapshot.");
            File.WriteAllText(Path.Combine(report.reportFolder,"NavigationAndColliders.json"),JsonUtility.ToJson(result,true));
            report.warnings.Add("Fresh navigation/raycast details: NavigationAndColliders.json. Curated surfaces only; no automatic links or NPCs.");
            SketchfabIslandValidation.WriteReport(report);
            if(result.stage1)
                File.WriteAllText(Path.Combine(report.reportFolder,"Stage1Completion.json"),JsonUtility.ToJson(new Completion
                {scene=result.scene,actualUnityInspection=true,passed=report.structuralChecksPassed,errors=report.errors.ToArray(),spawn=result.spawn,groundRaycasts=result.raycasts.Count,routes=result.routes.Count,navTriangles=result.navTriangles},true));
            Debug.Log("Final gameplay validation: "+report.structuralChecksPassed+". Report: "+report.reportFolder);
        }
        [Serializable] private sealed class Completion
        {
            public string scene;
            public bool actualUnityInspection,passed;
            public string[] errors;
            public FloatingIslandGameplayChecks.SpawnReport spawn;
            public int groundRaycasts,routes,navTriangles;
        }
        private static string[] WalkableMeshNames()
        {
            var policy=JsonUtility.FromJson<Policy>(File.ReadAllText(SketchfabIslandFiles.FullPath(SketchfabIslandFiles.ToolFolder+"/Stage15Classification.json")));
            return policy.entries.Where(e=>e.role=="Walkable").Select(e=>e.meshName).ToArray();
        }
        private static void RefreshLiveChecks(Preparation result,ValidationReport report)
        {
            var scene=SceneManager.GetActiveScene();
            var root=scene.GetRootGameObjects().First(g=>g.name=="IssumTown");
            var policy=JsonUtility.FromJson<Policy>(File.ReadAllText(SketchfabIslandFiles.FullPath(SketchfabIslandFiles.ToolFolder+"/Stage15Classification.json")));
            var roles=policy.entries.ToDictionary(e=>e.meshName,e=>e.role);
            var filters=root.GetComponentsInChildren<MeshFilter>(true);
            result.waterLevel=filters.First(f=>f.sharedMesh!=null&&f.sharedMesh.name=="Plane.004_0").GetComponent<Renderer>().bounds.max.y;
            var anchors=new Dictionary<string,Vector3>();result.raycasts.Clear();result.routes.Clear();Physics.SyncTransforms();
            foreach(var filter in filters)
            {
                if(filter.sharedMesh==null||!roles.TryGetValue(filter.sharedMesh.name,out var role))continue;
                if(role=="Excluded")
                {
                    if(filter.GetComponents<Collider>().Any(c=>c.enabled))report.errors.Add("Unexpected collider on excluded mesh: "+filter.sharedMesh.name);
                    continue;
                }
                if(role=="Building")
                {
                    var boxes=filter.GetComponents<BoxCollider>().Where(c=>c!=null).ToArray();
                    if(boxes.Length>1)report.errors.Add("Duplicate building BoxColliders: "+filter.sharedMesh.name);
                    var box=boxes.Length==1 ? boxes[0] : null;
                    if(box==null||!box.enabled||box.isTrigger)report.errors.Add("Missing/disabled solid building collider: "+filter.sharedMesh.name);
                    continue;
                }
                var collider=FindGroundCollider(filter);
                Mesh walk=null;
                try
                {
                    walk=WalkableMesh(filter,result.waterLevel,out var anchor);
                    if(walk==null) {report.errors.Add("No eligible above-water walkable geometry: "+filter.sharedMesh.name);continue;}
                    anchors[filter.sharedMesh.name]=anchor;
                    bool hit=collider!=null&&collider.enabled&&!collider.convex&&!collider.isTrigger&&collider.sharedMesh==filter.sharedMesh&&collider.Raycast(new Ray(anchor+Vector3.up*.3f,Vector3.down),out _,.6f);
                    result.raycasts.Add(new RayCheck{mesh=filter.sharedMesh.name,hit=hit});
                }
                finally {if(walk!=null)Object.DestroyImmediate(walk);}
            }
            foreach(var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if(skin.GetComponents<Collider>().Length>0)report.errors.Add("Collider attached to animated/skinned mesh: "+skin.name);
            var surface=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<NavMeshSurface>()).FirstOrDefault();
            if(surface==null||surface.navMeshData==null) {report.errors.Add("Prepared NavMeshSurface or saved NavMeshData is missing.");result.navTriangles=0;result.allRoutesPassed=false;return;}
            Physics.SyncTransforms();
            var tri=NavMesh.CalculateTriangulation();result.navTriangles=tri.indices.Length/3;result.navigationAboveWater=true;
            for(int i=0;i<tri.indices.Length;i+=3)
                if((tri.vertices[tri.indices[i]].y+tri.vertices[tri.indices[i+1]].y+tri.vertices[tri.indices[i+2]].y)/3f<result.waterLevel)result.navigationAboveWater=false;
            RefineAnchors(filters,anchors,surface.agentTypeID,result.waterLevel);
            CheckRoute(anchors,"mff_island_large_0","mff_stone_path_0.001_0",surface.agentTypeID,result);
            CheckRoute(anchors,"mff_island_large_0","Castle-stairs.001_0",surface.agentTypeID,result);
            CheckRoute(anchors,"Castle-stairs.001_0","Castle-bridge.001_0",surface.agentTypeID,result);
            CheckRoute(anchors,"mff_island_large_0","Bridge-wooden-dark.001_0",surface.agentTypeID,result);
            CheckRoute(anchors,"Bridge-wooden-dark.001_0","mff_island_small_0",surface.agentTypeID,result);
            result.allRoutesPassed=result.routes.Count==5&&result.routes.All(r=>r.complete);
            result.sourceSceneUnchanged=File.Exists(SketchfabIslandFiles.FullPath(result.sourceScene))&&SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(result.sourceScene))==result.sourceSceneHash;
        }
        internal static string[] PhysicalMeshNames()
        {
            var policy=JsonUtility.FromJson<Policy>(File.ReadAllText(SketchfabIslandFiles.FullPath(SketchfabIslandFiles.ToolFolder+"/Stage15Classification.json")));
            return policy.entries.Where(e=>e.role!="Excluded").Select(e=>e.meshName).Distinct().ToArray();
        }
    }
}
