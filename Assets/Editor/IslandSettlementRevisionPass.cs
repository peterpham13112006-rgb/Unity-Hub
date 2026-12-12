using System;
using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad] public static class IslandSettlementRevisionPass
{
    public const string Report = "SketchfabReports/SettlementRevision";
    static IslandSettlementRevisionPass() { EditorApplication.update += Poll; }
    static void Poll()
    {
        var file = Report + "/Action.request";
        if (!File.Exists(file) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        var action = File.ReadAllText(file).Trim(); File.Delete(file);
        try
        {
            if (action == "Build") ArchipelagoExpansionPass.BuildSettlements();
            else if (action == "Finish") ArchipelagoExpansionPass.FinishSettlementSeats();
            else if (action == "Paths") ArchipelagoExpansionPass.RefineSettlementRoads();
            else if (action == "FinishRetry")
            {
                var failure = Report + "/Failure.txt";
                if (!File.Exists(failure) || !(File.ReadAllText(failure).Contains("Castle base is not walkable") || File.ReadAllText(failure).Contains("Challenge route missing"))) throw new InvalidOperationException("No known failed settlement finalization to recover");
                var current = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                if (current.path != "Assets/Scenes/IslandLifeFinal.unity") throw new InvalidOperationException("Main scene required");
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(current.path);
                ArchipelagoExpansionPass.FinishSettlementSeats();
            }
            else if (action == "Test") IslandSettlementQA.Run();
            else throw new InvalidOperationException(action);
            File.WriteAllText(Report + "/Result.txt", action + " OK " + DateTime.Now);
        }
        catch (Exception e) { File.WriteAllText(Report + "/Failure.txt", e.ToString()); Debug.LogException(e); }
    }
}
