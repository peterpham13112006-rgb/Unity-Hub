using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FloatingIslandDefense.Residents;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    [InitializeOnLoad]
    internal static class IssumLivingWorld
    {
        private const string ScenePath = "Assets/Scenes/FloatingIslandGameplay.unity";
        private const string Session = "IssumLivingWorldTesting";
        private const string Menu = "Tools/Floating Island Defense/Living World/";
        private const string World = "Issum Living World";

        [Serializable] private sealed class Installation
        {
            public bool saved, protectedFilesVerified;
            public string backup, error;
            public int housesAudited, doorsRepaired, castleGates, rooms, roomStyles, clouds, residents, animals, animalSources;
            public List<string> houseNotes = new List<string>();
            public List<IssumAnimalBuilder.Entry> wildlife = new List<IssumAnimalBuilder.Entry>();
        }

        [Serializable] private sealed class Runtime
        {
            public bool unityPlayed, finished, minimap, fpsCamera, singleAudio;
            public int errors, repairedDoorsTested, originalFramesStayedStill, roomsVisited, returned, roomFloorChecks, roomStyles;
            public int residents, residentsMoving, residentsWorked, residentBreaks, pathRecoveries, residentRejectedGround;
            public int animals, animalsMoving, animalsAnimated, animalTrips, cloudsMoving;
            public float seconds, fps;
            public List<string> details = new List<string>();
        }

        static IssumLivingWorld() { EditorApplication.playModeStateChanged += StateChanged; }

        [MenuItem(Menu + "1 - Install Living World")]
        private static void Install()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene = SceneManager.GetActiveScene();
            var report = new Installation();
            string folder = null;
            GameObject created = null;
            try
            {
                if (scene.path != ScenePath || scene.isDirty || SceneManager.sceneCount != 1)
                    throw new InvalidOperationException("Open the saved FloatingIslandGameplay scene by itself.");
                if (Root(scene, World) != null) { Debug.Log("Living World is already installed."); return; }
                var map = Root(scene, "IssumTown");
                var townFeatures = Root(scene, "Issum Town Features");
                var simulation = Root(scene, "Issum Residents")?.GetComponent<IssumResidentSimulation>();
                var capsule = simulation?.player?.GetComponent<CharacterController>();
                var interaction = capsule?.GetComponent<IssumDoorInteraction>();
                if (map == null || townFeatures == null || interaction == null || simulation.residents.Length == 0)
                    throw new InvalidDataException("Saved Issum map, resident simulation, or town features are missing.");
                var original = SketchfabIslandFiles.VerifySource();
                var protectedBefore = SketchfabIslandFiles.Snapshot(original).Concat(
                    new[] {"Assets/Scenes/IslandSurvivalMain.unity","Assets/Scenes/SketchfabIslandTest.unity","ProjectSettings/GraphicsSettings.asset"}
                    .Select(path=>new FileHash { path = path, sha256 = SketchfabIslandFiles.Hash(SketchfabIslandFiles.FullPath(path)) })).ToArray();
                string stamp=DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
                report.backup=SketchfabIslandFiles.FullPath("SketchfabReports/LivingWorld/FloatingIslandGameplay.before-"+stamp+".unity.bak");
                Directory.CreateDirectory(Path.GetDirectoryName(report.backup));
                File.Copy(SketchfabIslandFiles.FullPath(ScenePath),report.backup);
                folder = SketchfabIslandFiles.OutputBase + "/LivingWorld_" + stamp;
                SketchfabIslandFiles.EnsureAssetFolder(folder);
                created = new GameObject(World);
                var gates = interaction.doors.Where(d=>d.second!=null).ToArray();
                foreach (var old in interaction.doors.Where(d=>d.second==null))
                {
                    var oldName = old.name;
                    var originalFilter = map.GetComponentsInChildren<MeshFilter>().Single(f=>f.sharedMesh!=null && f.sharedMesh.name==oldName);
                    var renderer = originalFilter.GetComponent<MeshRenderer>();
                    renderer.enabled=true;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    var shell = townFeatures.GetComponentsInChildren<MeshFilter>().Single(f=>f.sharedMesh!=null && f.sharedMesh.name==oldName+"_Shell");
                    Object.DestroyImmediate(shell.gameObject);
                    Object.DestroyImmediate(old.gameObject);
                }
                var doors = new List<IssumDoorBuilder.Audit>();
                var houses = IssumDoorBuilder.Build(map, created.transform, folder, capsule, doors, housesOnly:true);
                if (houses.Length < 28) throw new InvalidDataException("Repair produced fewer interactive houses than the saved baseline.");
                report.housesAudited=doors.Count;
                report.doorsRepaired=houses.Length;
                report.castleGates=gates.Length;
                interaction.doors=gates.Concat(houses).ToArray();
                Physics.SyncTransforms();

                var wildlifeRoot = new GameObject("Issum wildlife").transform;
                wildlifeRoot.SetParent(created.transform,false);
                IssumAnimalBuilder.Build(map,wildlifeRoot,simulation,folder,report.wildlife);
                report.animals = report.wildlife.Count(e=>e.installed);
                report.animalSources = report.wildlife.Count;

                var decor=new IssumWorldDecor(folder);
                var roomsRoot=new GameObject("House interiors").transform;
                roomsRoot.SetParent(created.transform,false);
                var styles = new HashSet<int>();
                foreach(var row in doors)
                {
                    var door=houses.FirstOrDefault(d=>d.name==row.mesh);
                    if(door==null) { report.houseNotes.Add(row.mesh+" — "+row.status); continue; }
                    if (!SafeOutside(door,capsule,interaction, out Vector3 exterior))
                    {
                        report.houseNotes.Add(row.mesh+" — no supported exterior with capsule clearance");
                        continue;
                    }
                    int style=row.mesh.StartsWith("House_1") ? 0 : row.mesh.StartsWith("House_2") ? 1 : 2;
                    decor.Room(door,capsule,roomsRoot,exterior,report.rooms,style);
                    styles.Add(style);
                    report.rooms++;
                }
                report.roomStyles=styles.Count;
                var large=map.GetComponentsInChildren<MeshFilter>().Single(f=>f.sharedMesh!=null&&f.sharedMesh.name=="mff_island_large_0");
                Bounds island=large.GetComponent<Renderer>().bounds;
                report.clouds=decor.Clouds(island,created.transform).clusters.Length;
                report.residents=simulation.residents.Length;
                report.protectedFilesVerified=SketchfabIslandFiles.Changed(protectedBefore).Length==0;
                if(!report.protectedFilesVerified || report.rooms == 0) throw new InvalidDataException("The protected baseline or room checks failed.");
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the upgraded scene.");
                report.saved=true;
            }
            catch(Exception error)
            {
                report.error=error.ToString();
                if(created!=null)
                {
                    EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
                    if(folder!=null) AssetDatabase.DeleteAsset(folder);
                }
                Debug.LogError(error.Message);
            }
            Write("InstallLast.json",report);
            if(report.saved) Debug.Log($"Issum Living World saved: {report.doorsRepaired} house doors, {report.rooms} rooms, {report.animals} animals, {report.clouds} cloud groups.");
        }

        [MenuItem(Menu + "3 - Check Remaining Sheep")]
        private static void CompleteSheep()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene = SceneManager.GetActiveScene();
            var world = Root(scene,World);
            if(scene.path!=ScenePath || scene.isDirty || world==null) throw new InvalidOperationException("Open the saved Living World scene.");
            var simulation = Root(scene,"Issum Residents").GetComponent<IssumResidentSimulation>();
            var wildlife = world.transform.Find("Issum wildlife");
            var rows = new List<IssumAnimalBuilder.Entry>();
            string stamp=DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            string folder=SketchfabIslandFiles.OutputBase+"/LivingWorldSheep_"+stamp;
            string backup=SketchfabIslandFiles.FullPath("SketchfabReports/LivingWorld/FloatingIslandGameplay.before-sheep-"+stamp+".unity.bak");
            File.Copy(SketchfabIslandFiles.FullPath(ScenePath),backup);
            SketchfabIslandFiles.EnsureAssetFolder(folder);
            try
            {
                Physics.SyncTransforms();
                IssumAnimalBuilder.Build(Root(scene,"IssumTown"),wildlife,simulation,folder,rows,missingOnly:true);
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the remaining validated sheep.");
                var upgrades = new Installation { saved=true, backup=backup, animals=rows.Count(r=>r.installed), wildlife=rows };
                Write("WildlifeLast.json",upgrades);
                Debug.Log($"Living World wildlife now has {upgrades.animals} installed animals.");
            }
            catch
            {
                EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
                AssetDatabase.DeleteAsset(folder);
                throw;
            }
        }
        private static bool SafeOutside(IssumDoor door,CharacterController player,IssumDoorInteraction interaction,out Vector3 exterior)
        {
            float h=player.height, r=player.radius;
            foreach(float step in new[]{.54f,.46f,.38f,.62f,.69f})
            {
                Vector3 sample=door.threshold+door.outward*step;
                if (!Physics.Raycast(sample+Vector3.up*.34f,Vector3.down,out RaycastHit hit,.71f,~0,QueryTriggerInteraction.Ignore) ||
                    hit.normal.y<.56f || Mathf.Abs(hit.point.y-door.threshold.y)>.25f) continue;
                sample.y=hit.point.y+.017f;
                if(Physics.CheckCapsule(sample+Vector3.up*(r+.028f),sample+Vector3.up*(h-r+.012f),r*.93f,~0,QueryTriggerInteraction.Ignore)) continue;
                Vector3 eye=sample+Vector3.up*h*.88f;
                Vector3 aim=door.targetZone.bounds.center-eye;
                if(interaction.FindDoor(new Ray(eye,aim.normalized))!=door) continue;
                exterior=sample;
                return true;
            }
            exterior=default;
            return false;
        }

        [MenuItem(Menu + "2 - Validate Living World in Play Mode")]
        private static void Run()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath||scene.isDirty||Root(scene,World)==null) throw new InvalidOperationException("Open the saved Living World scene first.");
            SessionState.SetBool(Session,true);
            Write("PlayLast.json",new Runtime());
            EditorApplication.EnterPlaymode();
        }

        private static Runtime report;
        private static float start;
        private static int frames;
        private static Vector3[] cloudsBefore;
        private static void StateChanged(PlayModeStateChange state)
        {
            if(!SessionState.GetBool(Session,false)) return;
            if(state==PlayModeStateChange.EnteredPlayMode)
            {
                report=new Runtime{unityPlayed=true};
                start=Time.unscaledTime;
                frames=Time.frameCount;
                var cloud=Root(SceneManager.GetActiveScene(),World).GetComponentInChildren<IssumCloudDrift>();
                cloudsBefore=cloud.clusters.Select(c=>c.position).ToArray();
                Application.logMessageReceived+=OnLog;
                EditorApplication.delayCall+=Check;
                EditorApplication.update+=Observe;
            }
            if(state==PlayModeStateChange.ExitingPlayMode)
            {
                SessionState.EraseBool(Session);
                Application.logMessageReceived-=OnLog;
                EditorApplication.update-=Observe;
                if(report!=null) Write("PlayLast.json",report);
            }
        }

        private static void Check()
        {
            if(!EditorApplication.isPlaying) return;
            try
            {
                var scene=SceneManager.GetActiveScene();
                var world=Root(scene,World);
                var input=Root(scene,"Player_IslandSurvivor_IssumFPS").GetComponent<IssumDoorInteraction>();
                report.fpsCamera=input.view.isActiveAndEnabled&&!input.view.orthographic&&input.view.CompareTag("MainCamera");
                report.singleAudio=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<AudioListener>()).Count(a=>a.isActiveAndEnabled)==1;
                report.minimap=Root(scene,"Issum Town Features").GetComponent<IssumMinimap>().island!=null;
                var shells=world.GetComponentsInChildren<MeshFilter>().Where(f=>f.sharedMesh!=null && f.sharedMesh.name.EndsWith("_Shell"))
                    .ToDictionary(f=>f.sharedMesh.name, f=>f.transform);
                var player=input.capsule;
                Vector3 saved=player.transform.position;
                var styles=new HashSet<string>();
                foreach(var door in world.GetComponentsInChildren<IssumDoor>())
                {
                    var shell=shells[door.name+"_Shell"];
                    Matrix4x4 original=shell.localToWorldMatrix;
                    var closed=door.first.localRotation;
                    door.TryToggle(null);
                    door.Advance(1f);
                    if(Quaternion.Angle(closed,door.first.localRotation)>70f) report.repairedDoorsTested++;
                    if(shell.localToWorldMatrix==original&&!shell.IsChildOf(door.first)) report.originalFramesStayedStill++;
                    var portal=door.GetComponent<IssumRoomEntrance>();
                    if(portal!=null&&portal.EnterRoom())
                    {
                        report.roomsVisited++;
                        styles.Add(portal.roomStyle);
                        if(Physics.Raycast(player.transform.position+Vector3.up*.08f,Vector3.down,out RaycastHit floor,.26f) &&
                            floor.transform.IsChildOf(portal.room)) report.roomFloorChecks++;
                        if(portal.ReturnToIsland() && (player.transform.position-portal.islandReturn.position).sqrMagnitude<.0001f) report.returned++;
                    }
                    door.TryToggle(null);
                    door.Advance(1f);
                }
                player.enabled=false;
                player.transform.position=saved;
                player.enabled=true;
                report.roomStyles=styles.Count;
                Write("PlayLast.json",report);
            }
            catch(Exception e) { report.errors++; report.details.Add(e.ToString()); }
        }

        private static void Observe()
        {
            float elapsed=Time.unscaledTime-start;
            if(elapsed<63f) return;
            var scene=SceneManager.GetActiveScene();
            var world=Root(scene,World);
            var residents=Root(scene,"Issum Residents").GetComponent<IssumResidentSimulation>().residents;
            var animals=world.GetComponentsInChildren<IssumAnimal>();
            var clouds=world.GetComponentInChildren<IssumCloudDrift>().clusters;
            report.residents=residents.Length;
            report.residentsMoving=residents.Count(r=>r.distanceTravelled>.2f && r.motion.animatedFrames>0);
            report.residentsWorked=residents.Count(r=>r.workVisits>0&&r.workCycles>0);
            report.residentBreaks=residents.Sum(r=>r.neighborhoodBreaks);
            report.pathRecoveries=residents.Sum(r=>r.stuckRepaths);
            report.residentRejectedGround=residents.Sum(r=>r.unsupportedSamples);
            report.animals=animals.Length;
            report.animalsMoving=animals.Count(a=>a.distance>.10f);
            report.animalsAnimated=animals.Count(a=>a.poseSamples>0);
            report.animalTrips=animals.Sum(a=>a.trips);
            report.cloudsMoving=clouds.Where((c,i)=>(c.position-cloudsBefore[i]).sqrMagnitude>.04f).Count();
            report.seconds=elapsed;
            report.fps=(Time.frameCount-frames)/elapsed;
            report.finished=true;
            Write("PlayLast.json",report);
            Debug.Log($"Living World: {report.repairedDoorsTested} doors, {report.roomsVisited} rooms, {report.residentsMoving} walking residents, {report.animalsMoving} moving animals, {report.errors} errors.");
            EditorApplication.ExitPlaymode();
        }

        private static void OnLog(string message,string stack,LogType type)
        {
            if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)
            {
                report.errors++;
                if(report.details.Count<20) report.details.Add(message);
            }
        }

        private static GameObject Root(Scene scene,string name)=>scene.GetRootGameObjects().SingleOrDefault(x=>x.name==name);

        private static void Write(string file,object value)
        {
            string path=SketchfabIslandFiles.FullPath("SketchfabReports/LivingWorld");
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path,file),JsonUtility.ToJson(value,true));
        }
    }
}

