using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using IslandLife;
using Object=UnityEngine.Object;

// Read-only diagnostics for the additive tree collision/carving components.
[InitializeOnLoad] public static class IslandGapPhysicsInspect
{
    static IslandGapPhysicsInspect(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        const string request="SketchfabReports/GapLandscape/PhysicsInspect.request";
        if(!File.Exists(request)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        File.Delete(request);try{Inspect();}catch(Exception e){File.WriteAllText("SketchfabReports/GapLandscape/PhysicsInspectFailure.txt",e.ToString());}
    }
    public static void Inspect()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty)throw new Exception("Need saved main Edit scene");
        var record=Object.FindAnyObjectByType<IslandGapLandscapeRecord>();if(record==null)throw new Exception("Gap record missing");
        var rows=new List<string>{"Read-only physics/carver inspection "+DateTime.Now,"Trunks="+record.treeColliders.Length+" carvers="+record.treeCarvers.Length};
        for(int i=0;i<record.treeColliders.Length;i++)
        {
            var trunk=record.treeColliders[i];var carve=record.treeCarvers[i];
            rows.Add("TRUNK "+i+" "+(trunk==null?"NULL":trunk.name+" id="+trunk.GetEntityId()+" active="+trunk.gameObject.activeInHierarchy+" enabled="+trunk.enabled+" radius="+trunk.radius.ToString("R")+" height="+trunk.height.ToString("R")+" center="+trunk.center.ToString("F6")+" position="+trunk.transform.position+" scale="+trunk.transform.lossyScale));
            rows.Add("CARVER "+i+" "+(carve==null?"NULL":carve.name+" id="+carve.GetEntityId()+" active="+carve.gameObject.activeInHierarchy+" enabled="+carve.enabled+" carving="+carve.carving+" stationary="+carve.carveOnlyStationary+" shape="+carve.shape+" radius="+carve.radius.ToString("R")+" height="+carve.height.ToString("R")+" size="+carve.size.ToString("F6")+" center="+carve.center.ToString("F6")+" moveThreshold="+carve.carvingMoveThreshold+" stationaryTime="+carve.carvingTimeToStationary));
            if(carve!=null&&trunk!=null){var extents=new SerializedObject(carve).FindProperty("m_Extents").vector3Value;float full=extents.y*2;rows.Add("CAPSULE VOLUME "+i+" extent="+extents.ToString("F6")+" actualFullHeight="+full.ToString("R")+" obstacleBottom="+(carve.center.y-extents.y).ToString("R")+" obstacleTop="+(carve.center.y+extents.y).ToString("R")+" trunkBottom="+(trunk.center.y-trunk.height*.5f).ToString("R")+" trunkTop="+(trunk.center.y+trunk.height*.5f).ToString("R"));}
            if(carve!=null){rows.Add("JSON "+EditorJsonUtility.ToJson(carve));if(i==0){var so=new SerializedObject(carve);var p=so.GetIterator();while(p.NextVisible(true))rows.Add("PROPERTY "+p.propertyPath+" type="+p.propertyType+" value="+(p.propertyType==SerializedPropertyType.Boolean?p.boolValue.ToString():p.propertyType==SerializedPropertyType.Float?p.floatValue.ToString("R"):p.propertyType==SerializedPropertyType.Integer||p.propertyType==SerializedPropertyType.Enum?p.intValue.ToString():p.propertyType==SerializedPropertyType.Vector3?p.vector3Value.ToString("F6"):"[non-scalar]"));}}
        }
        if(scene.isDirty)throw new Exception("Inspect unexpectedly marked scene dirty");File.WriteAllLines("SketchfabReports/GapLandscape/PhysicsInspect.txt",rows);
    }
}
