using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    [InitializeOnLoad]
    internal static class IssumInteriorPlayCheck
    {
        private const string RunKey = "IssumInteriorPlayCheck";

        [Serializable] private sealed class Report
        {
            public bool played;
            public int portals, entries, exits, approaches, thresholdExits, wallStops, staircases, climbed, descended;
            public string[] issues;
        }

        static IssumInteriorPlayCheck()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(RunKey,false)) return;
                SessionState.EraseBool(RunKey);
                EditorApplication.delayCall += Check;
            };
        }

        [MenuItem(IssumInteriorUpgrade.Menu + "2 - Test Interiors in Play Mode")]
        private static void Run()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            if (SceneManager.GetActiveScene().path != IssumInteriorUpgrade.ScenePath ||
                GameObject.Find(IssumInteriorUpgrade.RootName) == null)
                throw new InvalidOperationException("Install interiors and open FloatingIslandGameplay first.");
            SessionState.SetBool(RunKey,true);
            EditorApplication.EnterPlaymode();
        }

        private static void Check()
        {
            var report = new Report { played = EditorApplication.isPlaying };
            var notes = new System.Collections.Generic.List<string>();
            var portals = Object.FindObjectsByType<IssumRoomEntrance>().Where(e=>e.Upgraded).ToArray();
            var rooms = new System.Collections.Generic.HashSet<Transform>();
            report.portals = portals.Length;
            foreach (var p in portals)
            {
                try
                {
                    if (!p.door.TryToggle(null)) throw new InvalidOperationException("gate did not open");
                    p.door.Advance(1f);
                    Place(p.player,p.islandReturn.position);
                    for (int step=0; step<35 && IssumRoomEntrance.Active == null; step++)
                    {
                        p.player.Move(-p.door.outward*.027f + Vector3.down*.023f);
                        p.Traverse(-p.door.outward);
                    }
                    if (IssumRoomEntrance.Active == p) report.approaches++;
                    else
                    {
                        notes.Add(p.name+" outer threshold stopped at "+p.door.transform.InverseTransformPoint(p.player.transform.position)+" reach "+p.approachDistance);
                        if (!p.EnterRoom()) throw new InvalidOperationException("enter failed");
                    }
                    report.entries++;
                    var capsule = p.player;
                    var entry = p.entry;
                    var room = p.room;
                    if (rooms.Add(room))
                    {
                        // Try walking sideways through the frame's wall and beyond the enclosed room.
                        float start = Vector3.Dot(capsule.transform.position - entry.position, entry.right);
                        bool side = false;
                        for (int i=0;i<145;i++)
                            side |= (capsule.Move(entry.right*.038f+Vector3.down*.027f)&CollisionFlags.Sides)!=0;
                        float end = Vector3.Dot(capsule.transform.position-entry.position,entry.right);
                        if (side && end-start < 5.2f) report.wallStops++;
                        else notes.Add(p.name+" wall did not stop player");
                        var bottom = room.Find("Bottom of stairs");
                        var top = room.Find("Upper landing");
                        if (bottom != null && top != null)
                        {
                            report.staircases++;
                            Place(capsule,bottom.position);
                            Walk(capsule,room.forward,Vector3.Dot(top.position-bottom.position,room.forward));
                            if (capsule.transform.position.y > top.position.y-.085f &&
                                Vector3.Dot(capsule.transform.position-bottom.position,room.forward) >
                                Vector3.Dot(top.position-bottom.position,room.forward)-.12f)
                                report.climbed++;
                            else notes.Add(p.name+" stair ascent ended at "+room.InverseTransformPoint(capsule.transform.position));
                            Place(capsule,top.position);
                            Walk(capsule,-room.forward,Vector3.Dot(top.position-bottom.position,room.forward));
                            if (capsule.transform.position.y < bottom.position.y+.075f &&
                                Vector3.Dot(capsule.transform.position-bottom.position,room.forward)<.12f) report.descended++;
                            else notes.Add(p.name+" stair descent ended at "+room.InverseTransformPoint(capsule.transform.position));
                        }
                    }
                    Place(p.player,p.entry.position);
                    for (int step=0; step<30 && IssumRoomEntrance.Active == p; step++)
                    {
                        p.player.Move(-p.exit.forward*.027f + Vector3.down*.023f);
                        p.Traverse(-p.exit.forward);
                    }
                    if (IssumRoomEntrance.Active == null) { report.exits++; report.thresholdExits++; }
                    else if (p.ReturnToIsland()) { report.exits++; notes.Add(p.name+" exit threshold blocked"); }
                    else notes.Add(p.name+" return failed");
                }
                catch(Exception err)
                {
                    notes.Add(p.name+" "+err.Message);
                    if (IssumRoomEntrance.Active == p) p.ReturnToIsland();
                }
            }
            report.issues = notes.ToArray();
            IssumInteriorUpgrade.Write("PlayLast.json", report);
            Debug.Log($"Issum interiors Play test: {report.entries}/{report.portals} entries, {report.climbed}/{report.staircases} stair ascents.");
            EditorApplication.ExitPlaymode();
        }

        private static void Walk(CharacterController capsule,Vector3 direction,float distance)
        {
            int steps=Mathf.CeilToInt(distance/.024f);
            for(int i=0;i<steps;i++) capsule.Move(direction*(distance/steps)+Vector3.down*.018f);
        }

        private static void Place(CharacterController capsule,Vector3 point)
        {
            capsule.enabled=false;
            capsule.transform.position=point;
            capsule.enabled=true;
            Physics.SyncTransforms();
        }
    }
}


