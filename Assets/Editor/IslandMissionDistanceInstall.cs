using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using IslandLife;
using IslandLife.UI;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class IslandMissionDistanceInstall
{
    const string Report="SketchfabReports/SceneryGapPolish";
    static IslandMissionDistanceInstall(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        string request=Report+"/HUDInstall.request";
        if(!File.Exists(request)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        File.Delete(request);
        try
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty)throw new InvalidOperationException("Need saved main scene in Edit Mode");
            var day=Object.FindAnyObjectByType<FirstDay>(FindObjectsInactive.Include);
            if(day==null||day.minimap==null||day.notes==null)throw new InvalidOperationException("Missing production FirstDay/map/player");
            string backup="Backups/MissionDistanceHUD-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");
            var parent=day.transform.Find("Survival additions • guidance and night pack");
            if(parent==null)throw new InvalidOperationException("Existing guidance parent missing");
            var hud=parent.GetComponent<IslandMissionDistanceHUD>();if(hud==null)hud=parent.gameObject.AddComponent<IslandMissionDistanceHUD>();hud.day=day;
            EditorUtility.SetDirty(hud);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText(Report+"/HUDInstall.txt","Installed="+DateTime.Now+"\nParent="+parent.name+"\nBackup="+Path.GetFullPath(backup)+"\nNo camera, collider or navigation changes.\n");
        }
        catch(Exception e){File.WriteAllText(Report+"/HUDInstallFailure.txt",e.ToString());Debug.LogException(e);}
    }
}
