using System;
using System.Collections.Generic;
using System.Linq;
using IslandLife;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    [InitializeOnLoad]
    internal static class CoastalSurveyPlayTest
    {
        private const string Key="IslandLifeCoastalSurveyPlayTest";

        [Serializable] private sealed class Result
        {
            public bool played, spawnSupported, minimapVisible, fpsCamera, rainParticles, weatherTransition, nightObserved;
            public int traversableLandings, completeIslandFootpaths, uniqueResourcesGathered, duplicateYields, errors;
            public string scene;
            public bool completed, passed, rejectedEarlyTurnIn, rejectedRemoteTurnIn, rewardedOnce, dryNavigation, portConnectedToSpawn, boardOnDryGround, boardConnectedToFarm;
            public int totalSampleUnits, coins;
            public bool doorEnteredAndExited, windmillRotated, birdsMoved, residentsMoved;
            public List<string> issues = new List<string>();
        }

        private static Result result;
        private static CoastalAtmosphere atmosphere;
        private static CoastalFieldNotes notes;
        private static float start;
        private static Vector3 firstBird;
        private static Quaternion firstRotor;
        private static Vector3[] firstResidents;
        private static int stage;

        static CoastalSurveyPlayTest()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (!SessionState.GetBool(Key,false)) return;
                if (state==PlayModeStateChange.EnteredPlayMode)
                    EditorApplication.delayCall += Start;
                if (state==PlayModeStateChange.ExitingPlayMode)
                {
                    SessionState.EraseBool(Key);
                    EditorApplication.update-=Tick;
                    Application.logMessageReceived-=Count;
                }
            };
        }

        [MenuItem("Tools/Island Life/Phase 2/2 - Validate Coastal Survey in Play Mode")]
        private static void Run()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            if(SceneManager.GetActiveScene().path!=CoastalPhase.ScenePath) throw new InvalidOperationException("Open IslandLifeCoastal.");
            SessionState.SetBool(Key,true);
            EditorApplication.EnterPlaymode();
        }

        private static void Start()
        {
            result = new Result { played = EditorApplication.isPlaying, scene = SceneManager.GetActiveScene().path };
            Application.logMessageReceived+=Count;
            try
            {
                atmosphere=Object.FindObjectsByType<CoastalAtmosphere>().Single();
                notes=Object.FindObjectsByType<CoastalFieldNotes>().Single();
                var capsule=notes.player.GetComponent<CharacterController>();
                result.spawnSupported=CoastalPhase.Supported(notes.player.position);
                var view=notes.player.GetComponentInChildren<IslandSurvival.Player.IssumFirstPersonView>();
                result.fpsCamera=view!=null&&view.GetComponent<Camera>().enabled;
                result.minimapVisible=Object.FindObjectsByType<IssumMinimap>().Any(m=>m.island!=null&&m.isActiveAndEnabled);
                var nav=new NavMeshQueryFilter{agentTypeID=Object.FindObjectsByType<NavMeshSurface>().Single().agentTypeID,areaMask=1};
                Vector3 spawn = notes.player.position;
                result.portConnectedToSpawn = CoastalPhase.Route(spawn, notes.landingPoints[0].position, nav);
                var triangles = NavMesh.CalculateTriangulation();
                result.dryNavigation = triangles.indices.Length > 0 && triangles.vertices.All(v => v.y > CoastalLand.SeaLevel + .045f);
                var board = notes.surveyBoard;
                result.boardOnDryGround = board != null && CoastalPhase.Supported(board.position);
                result.boardConnectedToFarm = board != null &&
                    CoastalWayfinding.TryGetSites(notes, out _, out Vector3 farm) &&
                    CoastalPhase.Route(notes.landingPoints[0].position, board.position, nav) &&
                    CoastalPhase.Route(board.position, farm, nav) && CoastalPhase.Route(farm, board.position, nav);
                if (!notes.Travel(0)) throw new InvalidOperationException("Cannot travel to Issum harbor.");
                if (notes.surveyBoard != null) MovePlayer(capsule, notes.surveyBoard.position);
                result.rejectedEarlyTurnIn = !notes.TryTurnInSurvey() && notes.Coins == 0;
                for (int i=notes.landingPoints.Length-1;i>=0;i--)
                {
                    if(!notes.Travel(i)||!CoastalPhase.Supported(notes.player.position)||Vector3.Distance(notes.player.position,notes.landingPoints[i].position)>.05f)
                    { result.issues.Add("Unsupported landing "+i);continue; }
                    result.traversableLandings++;
                    if(i==0) continue;
                    var site=notes.sites[i-1];
                    if(CoastalPhase.Route(notes.player.position,site.transform.position,nav)) result.completeIslandFootpaths++;
                    else result.issues.Add("No path from dock to "+site.resourceName);
                    if (notes.GatherSample(site) != 0) result.issues.Add("Collected out of range: " + site.resourceName);
                    MovePlayer(capsule,site.transform.position + Vector3.up * .06f);
                    if(notes.GatherSample(site)>0) result.uniqueResourcesGathered++;
                    result.duplicateYields+=notes.GatherSample(site);
                }
                if (!notes.Travel(1)) throw new InvalidOperationException("Cannot travel away from Issum for remote turn-in check.");
                result.rejectedRemoteTurnIn = !notes.TryTurnInSurvey() && notes.Coins == 0;
                if (!notes.Travel(0)) throw new InvalidOperationException("Cannot return to Issum for survey turn-in.");
                if (notes.surveyBoard != null) MovePlayer(capsule, notes.surveyBoard.position);
                bool rewarded = notes.TryTurnInSurvey();
                result.rewardedOnce = rewarded && notes.SurveyTurnedIn && notes.SurveySamples == notes.SurveyGoal &&
                    notes.Coins == CoastalFieldNotes.SurveyReward && !notes.TryTurnInSurvey() &&
                    notes.Coins == CoastalFieldNotes.SurveyReward;
                result.totalSampleUnits = notes.Samples;
                result.coins = notes.Coins;
                var room=Object.FindObjectsByType<IssumRoomEntrance>().First(e=>e.door.name=="House_4_AO.001_0");
                capsule.enabled=false;
                notes.player.position=room.islandReturn.position;
                capsule.enabled=true;
                Physics.SyncTransforms();
                room.door.TryToggle(null); room.door.Advance(1);
                for(int i=0;i<35 && IssumRoomEntrance.Active==null;i++)
                {
                    capsule.Move(-room.door.outward*.024f+Vector3.down*.018f);
                    room.Traverse(-room.door.outward);
                }
                result.doorEnteredAndExited=IssumRoomEntrance.Active==room && room.ReturnToIsland();
                notes.Travel(0);
                firstRotor=atmosphere.millRotor.localRotation;
                firstBird=atmosphere.birds[0].position;
                firstResidents=atmosphere.townClock.residents.Select(r=>r.transform.position).ToArray();
                start=Time.unscaledTime;
                stage=0;
                EditorApplication.update+=Tick;
            }
            catch(Exception e) {result.issues.Add(e.ToString());Finish();}
        }

        private static void MovePlayer(CharacterController capsule, Vector3 position)
        {
            capsule.enabled = false;
            capsule.transform.position = position;
            capsule.enabled = true;
            Physics.SyncTransforms();
        }

        private static void Tick()
        {
            float elapsed=Time.unscaledTime-start;
            if(elapsed>2 && stage==0)
            {
                result.windmillRotated=Quaternion.Angle(firstRotor,atmosphere.millRotor.localRotation)>5;
                result.birdsMoved=Vector3.Distance(firstBird,atmosphere.birds[0].position)>.3f;
                atmosphere.townClock.currentMinute=775;
                stage++;
            }
            if(elapsed>5 && stage==1)
            {
                result.weatherTransition=atmosphere.Weather=="Mưa";
                result.rainParticles=atmosphere.rain.particleCount>0;
                atmosphere.townClock.currentMinute=1320;
                stage++;
            }
            if(elapsed<12) return;
            result.nightObserved=atmosphere.Hour>=22 && atmosphere.sun.intensity<.4f;
            result.residentsMoved=atmosphere.townClock.residents.Where((r,i)=>Vector3.Distance(r.transform.position,firstResidents[i])>.15f).Any();
            result.completed = true;
            Finish();
        }

        private static void Count(string message,string stack,LogType type)
        {
            if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)
            {
                result.errors++;
                if(result.issues.Count<20) result.issues.Add(message);
            }
        }

        private static void Finish()
        {
            result.passed = result.completed && result.errors == 0 && result.issues.Count == 0 &&
                result.spawnSupported && result.minimapVisible && result.fpsCamera && result.dryNavigation && result.portConnectedToSpawn &&
                result.boardOnDryGround && result.boardConnectedToFarm &&
                result.traversableLandings == 5 && result.completeIslandFootpaths == 4 && result.uniqueResourcesGathered == 4 &&
                result.duplicateYields == 0 && result.rejectedEarlyTurnIn && result.rejectedRemoteTurnIn && result.rewardedOnce &&
                result.doorEnteredAndExited && result.weatherTransition && result.rainParticles && result.nightObserved &&
                result.windmillRotated && result.birdsMoved && result.residentsMoved;
            var folder = SketchfabIslandFiles.FullPath("SketchfabReports/IslandLifePhase2");
            System.IO.Directory.CreateDirectory(folder);
            System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "SurveyPlayLast.json"), JsonUtility.ToJson(result, true));
            Debug.Log($"Island Life coastal survey check: passed={result.passed}, samples={result.uniqueResourcesGathered}, reward={result.coins}.");
            EditorApplication.ExitPlaymode();
        }
    }
}



