using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static partial class IslandHousingRepair
{
 [MenuItem("Tools/Island Life/Repair/4 - Fit road overlays to collision ground")]
 public static void FitRoads(){Need(!EditorApplication.isPlayingOrWillChangePlaymode,"Stop Play first");var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();Need(scene.path=="Assets/Scenes/IslandLifeFinal.unity"&&!scene.isDirty,"Need saved main scene");string backup="Backups/GroundFit-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");AuditRoadHeights(true);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);}
 static void AuditRoadHeights(bool apply)
 {
  var ground=Grounds();var lines=new List<string>();int changedMeshes=0,total=0;string folder=Art+"/GroundFit-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");if(apply){Directory.CreateDirectory(folder);AssetDatabase.Refresh();}
  bool Sample(Vector3 p,out float y){y=-100;foreach(var c in ground)if(c.Raycast(new Ray(new Vector3(p.x,65,p.z),Vector3.down),out var hit,90)&&hit.normal.y>.65f&&hit.point.y>y)y=hit.point.y;return y>5;}
  foreach(var renderer in Object.FindObjectsByType<MeshRenderer>()){
   var f=renderer.GetComponent<MeshFilter>();if(!renderer.enabled||f==null||f.sharedMesh==null||!f.sharedMesh.isReadable||renderer.GetComponent<Collider>()!=null||!renderer.sharedMaterials.Any(m=>m!=null&&(m.shader.name=="IslandLife/Natural Island Ground"||m.shader.name=="IslandLife/Reference Ground PBR"||m.shader.name=="IslandLife/Survival Wet Ground")))continue;
   var mesh=f.sharedMesh;var vertices=mesh.vertices;int count=0;float worst=0;var colors=mesh.colors;
   for(int i=0;i<vertices.Length;i++){
    if(colors.Length==vertices.Length&&colors[i].a<.02f)continue;var p=f.transform.TransformPoint(vertices[i]);if(!Sample(p,out float y))continue;float delta=p.y-y;
    if(Mathf.Abs(delta)>.07f&&Mathf.Abs(delta)<1.5f){count++;worst=Mathf.Max(worst,Mathf.Abs(delta));if(apply){p.y=y+.012f;vertices[i]=f.transform.InverseTransformPoint(p);}}
   }
   if(count==0)continue;lines.Add(IslandNaturalLandscapePass.PathOf(f.transform)+" | vertices="+count+" max height mismatch="+worst.ToString("F3"));total+=count;
   if(apply){var copy=Object.Instantiate(mesh);copy.name=mesh.name+" • khớp nền va chạm";copy.vertices=vertices;copy.RecalculateNormals();copy.RecalculateTangents();copy.RecalculateBounds();AssetDatabase.CreateAsset(copy,folder+"/Road-"+changedMeshes+".asset");f.sharedMesh=copy;EditorUtility.SetDirty(f);changedMeshes++;}
  }
  lines.Insert(0,"Apply="+apply+"; meshes="+lines.Count+"; raised or sunken road vertices="+total+"; physics/nav meshes untouched.");File.WriteAllLines(Report+(apply?"/GroundFit.txt":"/GroundHeightAudit.txt"),lines);
 }
}
