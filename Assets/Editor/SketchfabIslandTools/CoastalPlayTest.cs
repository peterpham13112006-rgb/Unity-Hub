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
    internal static class CoastalPlayTest
    {
        private const string Key="IslandLifeCoastalPlayTest";

        [Serializable] private sealed class Result
        {
            public bool played, spawnSupported, minimapVisible, fpsCamera, rainParticles, weatherTransition, nightObserved;
            public int traversableLandings, completeIslandFootpaths, uniqueResourcesGathered, duplicateYields, errors;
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

        static CoastalPlayTest()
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

        [MenuItem(CoastalPhase.Menu+"2 - Validate in Play Mode")]
        private static void Run()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            if(SceneManager.GetActiveScene().path!=CoastalPhase.ScenePath) throw new InvalidOperationException("Open IslandLifeCoastal.");
            SessionState.SetBool(Key,true);
            EditorApplication.EnterPlaymode();
        }

        private static void Start()
        {
            result = new Result { played = EditorApplication.isPlaying };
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
                for (int i=notes.landingPoints.Length-1;i>=0;i--)
                {
                    if(!notes.Travel(i)||!CoastalPhase.Supported(notes.player.position)||Vector3.Distance(notes.player.position,notes.landingPoints[i].position)>.05f)
                    { result.issues.Add("Unsupported landing "+i);continue; }
                    result.traversableLandings++;
                    if(i==0) continue;
                    var site=notes.sites[i-1];
                    if(CoastalPhase.Route(notes.player.position,site.transform.position,nav)) result.completeIslandFootpaths++;
                    else result.issues.Add("No path from dock to "+site.resourceName);
                    if(site.Gather()>0) result.uniqueResourcesGathered++;
                    result.duplicateYields+=site.Gather();
                }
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
            CoastalPhase.Write("PlayLast.json",result);
            Debug.Log($"Island Life checked {result.traversableLandings} landings and {result.completeIslandFootpaths} island paths.");
            EditorApplication.ExitPlaymode();
        }
    }
}
