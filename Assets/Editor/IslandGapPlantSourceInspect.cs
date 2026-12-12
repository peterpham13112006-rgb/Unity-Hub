using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// Read-only model-asset transforms and mesh measurements; no main-scene objects are created.
[InitializeOnLoad] public static class IslandGapPlantSourceInspect
{
    const string Report="SketchfabReports/GapLandscape";
    static IslandGapPlantSourceInspect(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        string file=Report+"/PlantSourceInspect.request";if(!File.Exists(file)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        File.Delete(file);try{Inspect();}catch(Exception e){File.WriteAllText(Report+"/PlantSourceInspectFailure.txt",e.ToString());}
    }
    static Bounds BoundsOf(List<Vector3> points)
    {var b=new Bounds(points[0],Vector3.zero);foreach(var p in points)b.Encapsulate(p);return b;}
    public static void Inspect()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.isDirty)throw new Exception("Need clean Edit scene");
        var paths=Enumerable.Range(1,5).Select(i=>"Assets/Art/Vegetation/Plants/Flower_"+i+"_Clump.fbx").Concat(new[]{"Assets/Art/Vegetation/Bushes/Bush_Small.fbx","Assets/IslandLifeFinal/SurvivalVisual/Models/SurvivalGrass.fbx","Assets/IslandLifeFinal/ReferenceGround/Models/EastMeadowGrass.fbx","Assets/IslandLifeFinal/ReferenceGround/Models/WaystoneCluster.fbx"});
        var rows=new List<string>{"READ ONLY native source asset transform and bounds inspection "+DateTime.Now,"Current=filter.localToWorldMatrix; root-relative=root.worldToLocalMatrix*filter.localToWorldMatrix; no scene/asset properties changed."};
        foreach(string path in paths)
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(source==null)throw new Exception("Missing source "+path);
            rows.Add("SOURCE "+path+" rootEuler="+source.transform.localEulerAngles.ToString("F6")+" rootScale="+source.transform.localScale.ToString("F6")+" rootPos="+source.transform.localPosition.ToString("F6"));
            var current=new List<Vector3>();var relative=new List<Vector3>();var flowerCurrent=new List<Vector3>();var flowerRelative=new List<Vector3>();var leafCurrent=new List<Vector3>();var leafRelative=new List<Vector3>();
            foreach(var f in source.GetComponentsInChildren<MeshFilter>(true))
            {
                if(f.sharedMesh==null)continue;var vertices=f.sharedMesh.vertices;var renderer=f.GetComponent<MeshRenderer>();var cm=f.transform.localToWorldMatrix;var rm=source.transform.worldToLocalMatrix*cm;
                current.AddRange(vertices.Select(cm.MultiplyPoint3x4));relative.AddRange(vertices.Select(rm.MultiplyPoint3x4));rows.Add(" FILTER "+f.name+" localEuler="+f.transform.localEulerAngles.ToString("F6")+" rawMeshBounds="+f.sharedMesh.bounds+" vertices="+vertices.Length);
                for(int s=0;s<f.sharedMesh.subMeshCount;s++)
                {
                    string material=renderer!=null&&s<renderer.sharedMaterials.Length&&renderer.sharedMaterials[s]!=null?renderer.sharedMaterials[s].name:"none";rows.Add(" SUBMESH "+s+" material="+material);
                    var ids=f.sharedMesh.GetIndices(s).Distinct();bool petal=material.IndexOf("Flower",StringComparison.OrdinalIgnoreCase)>=0;bool green=material.IndexOf("Leaf",StringComparison.OrdinalIgnoreCase)>=0||material.IndexOf("Leaves",StringComparison.OrdinalIgnoreCase)>=0||material.IndexOf("Bush",StringComparison.OrdinalIgnoreCase)>=0;
                    foreach(int id in ids){if(petal){flowerCurrent.Add(cm.MultiplyPoint3x4(vertices[id]));flowerRelative.Add(rm.MultiplyPoint3x4(vertices[id]));}if(green){leafCurrent.Add(cm.MultiplyPoint3x4(vertices[id]));leafRelative.Add(rm.MultiplyPoint3x4(vertices[id]));}}
                }
            }
            var a=BoundsOf(current);var b=BoundsOf(relative);rows.Add(" CURRENT bounds="+a+" size="+a.size.ToString("F6")+" ratioWidthHeight="+(Mathf.Max(a.size.x,a.size.z)/a.size.y).ToString("F6"));rows.Add(" ROOT_RELATIVE bounds="+b+" size="+b.size.ToString("F6")+" ratioWidthHeight="+(Mathf.Max(b.size.x,b.size.z)/b.size.y).ToString("F6"));
            if(flowerRelative.Count>0&&leafRelative.Count==leafCurrent.Count&&leafRelative.Count>0)
            {
                float min=leafRelative.Min(p=>p.y),max=leafRelative.Max(p=>p.y);var bottom=Enumerable.Range(0,leafRelative.Count).Where(i=>leafRelative[i].y<=min+(max-min)*.10f).ToArray();
                Vector3 Mean(IEnumerable<Vector3> values){var list=values.ToArray();return new Vector3(list.Average(p=>p.x),list.Average(p=>p.y),list.Average(p=>p.z));}
                var currentAxis=(Mean(flowerCurrent)-Mean(bottom.Select(i=>leafCurrent[i]))).normalized;var relativeAxis=(Mean(flowerRelative)-Mean(bottom.Select(i=>leafRelative[i]))).normalized;
                rows.Add(" STEM_BASE_TO_PETALS currentAxis="+currentAxis.ToString("F6")+" dotUp="+Vector3.Dot(currentAxis,Vector3.up).ToString("F6")+" rootRelativeAxis="+relativeAxis.ToString("F6")+" dotUp="+Vector3.Dot(relativeAxis,Vector3.up).ToString("F6"));
            }
        }
        if(scene.isDirty)throw new Exception("Read-only inspection changed scene dirty state");File.WriteAllLines(Report+"/PlantSourceInspect.txt",rows);
    }
}
