using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using IslandLife;
using IslandLife.UI;
using Object=UnityEngine.Object;

[InitializeOnLoad] public static class IslandSurvivalPolishPass
{
    const string Report="SketchfabReports/SurvivalPolish";
    static IslandSurvivalPolishPass(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        var request=Report+"/Install.request";
        if(!File.Exists(request)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        File.Delete(request);
        try{Install();}catch(Exception e){File.WriteAllText(Report+"/InstallFailure.txt",e.ToString());Debug.LogException(e);}
    }
    static void Install()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty)throw new InvalidOperationException("Need saved main scene");
        var day=Object.FindAnyObjectByType<FirstDay>(FindObjectsInactive.Include);var watch=Object.FindAnyObjectByType<IssumNightwatch>(FindObjectsInactive.Include);var map=Object.FindAnyObjectByType<IslandWorldMap>(FindObjectsInactive.Include);
        if(day==null||watch==null||watch.wolf==null||watch.wolfVisual==null||watch.wolfVisual.animator==null)throw new InvalidOperationException("Missing production refs: day="+(day!=null)+" watch="+(watch!=null)+" wolf="+(watch!=null&&watch.wolf!=null)+" visual="+(watch!=null&&watch.wolfVisual!=null)+" animator="+(watch!=null&&watch.wolfVisual!=null&&watch.wolfVisual.animator!=null));
        string backup="Backups/SurvivalPolishInstall-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");
        // A dedicated additive parent leaves the existing gameplay roots and physics untouched.
        var parent=day.transform.Find("Survival additions • guidance and night pack");
        if(parent==null){parent=new GameObject("Survival additions • guidance and night pack").transform;parent.SetParent(day.transform,false);}
        var pack=parent.GetComponent<IslandNightPack>();if(pack==null)pack=parent.gameObject.AddComponent<IslandNightPack>();
        pack.watch=watch;pack.maximumHunters=12;watch.nightPack=pack;
        var trail=parent.GetComponent<IslandMissionTrail>();if(trail==null)trail=parent.gameObject.AddComponent<IslandMissionTrail>();trail.day=day;trail.worldMap=map;
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Editor changed to Play during installation; no scene save attempted");
        EditorUtility.SetDirty(pack);EditorUtility.SetDirty(watch);EditorUtility.SetDirty(trail);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        Directory.CreateDirectory(Report);File.WriteAllText(Report+"/Install.txt","Installed "+DateTime.Now+"\nBackup="+Path.GetFullPath(backup)+"\nParent="+parent.name+"\n12 pooled WolfNew rig/animator, production Nightwatch health/death\n24 ground route markers, first local walking leg\nNo existing physics/NavMesh/camera/quests moved or rebuilt\n");
    }
}
