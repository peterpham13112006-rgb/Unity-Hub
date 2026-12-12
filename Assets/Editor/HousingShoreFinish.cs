using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

public static partial class IslandHousingRepair
{
 static void FinishShore(){var village=Object.FindAnyObjectByType<IslandSlumVillage>();var collider=village.GetComponentsInChildren<MeshCollider>().Single(c=>c.sharedMesh!=null&&c.sharedMesh.name.StartsWith("Coast_5"));var old=collider.sharedMesh;string path=Art+"/BenDongCoast.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(mesh==null){mesh=Object.Instantiate(old);mesh.name="Coast_5_Slum • mép bờ tự nhiên";AssetDatabase.CreateAsset(mesh,path);}var colors=mesh.colors;var verts=mesh.vertices;for(int i=0;i<verts.Length;i++){var p=verts[i];float angle=Mathf.Atan2(p.z,p.x);float edge=21.8f*(.95f+.035f*Mathf.Sin(angle*5)+.025f*Mathf.Cos(angle*7));colors[i].a=Mathf.SmoothStep(0,1,(edge-new Vector2(p.x,p.z).magnitude)/1.2f);}mesh.colors=colors;EditorUtility.SetDirty(mesh);collider.sharedMesh=mesh;collider.GetComponent<MeshFilter>().sharedMesh=mesh;EditorUtility.SetDirty(collider);EditorUtility.SetDirty(collider.GetComponent<MeshFilter>());AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());File.WriteAllText(Report+"/Shore.txt","Coast_5 outer square below water is transparent; circular shoreline feathered. All vertex positions, collider topology, island size and navigation retained.");}
}
