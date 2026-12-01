using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using IslandLife;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace FloatingIslandDefense.EditorTools {
public static class IslandLifeNorthPassageTools {
    private const string ScenePath="Assets/Scenes/IslandLifeFinal.unity",Root="Issum North Passage",Folder="Assets/IslandLifeFinal/NorthPassage";
    [MenuItem("Tools/Island Life/North Passage/0 - Open and view passage")]
    public static void Open(){if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Dừng Play và lưu chỉnh sửa trước khi mở lại Scene.");EditorSceneManager.OpenScene(ScenePath);Selection.activeGameObject=GameObject.Find(Root);if(SceneView.lastActiveSceneView!=null)SceneView.lastActiveSceneView.LookAt(new Vector3(-17.25f,6.5f,22.2f),Quaternion.Euler(40,-60,0),6);}
    [MenuItem("Tools/Island Life/North Passage/1 - Build approved passage")]
    public static void Build(){
        if(EditorApplication.isPlayingOrWillChangePlaymode||SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Dừng Play và lưu Scene trước khi dựng.");
        if(SceneManager.GetActiveScene().path!=ScenePath)EditorSceneManager.OpenScene(ScenePath);
        string stamp=DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");var backup="Backups/NorthPassage-"+stamp;Directory.CreateDirectory(backup);File.Copy(ScenePath,backup+"/IslandLifeFinal.unity");File.Copy(ScenePath+".meta",backup+"/IslandLifeFinal.unity.meta");
        var ground=Object.FindObjectsByType<MeshCollider>().Single(c=>c.name=="Issum • Đảo chính");
        var previous=Object.FindAnyObjectByType<NorthPassageLayout>();
        var root=new GameObject(Root+".pending");Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.RegisterCreatedObjectUndo(root,"Tạo lối qua dốc");
        var data=root.AddComponent<NorthPassageLayout>();if(previous!=null){data.centerX=previous.centerX;data.startZ=previous.startZ;data.endZ=previous.endZ;data.width=previous.width;data.maximumSlope=previous.maximumSlope;}
        data.originalTerrain=ground.sharedMesh;data.generatedFolder=Folder+"/Pass-"+stamp;EnsureFolder(data.generatedFolder);
        try {
            int count=Mathf.CeilToInt((data.endZ-data.startZ)/.125f)+1;
            var raw=new float[count,3];var height=new float[count,3];
            Vector3 Floor(float x,float z){if(!ground.Raycast(new Ray(new Vector3(x,30,z),Vector3.down),out var hit,50))throw new InvalidDataException("Không có nền ở đoạn nối.");return hit.point;}
            float Z(int i)=>Mathf.Lerp(data.startZ,data.endZ,i/(float)(count-1));
            float X(int lane)=>data.centerX+(lane-1)*data.width*.5f;
            for(int i=0;i<count;i++)for(int lane=0;lane<3;lane++)raw[i,lane]=Floor(X(lane),Z(i)).y+.025f;
            // Bao mặt đất bằng một đường liên tục có giới hạn dốc, giữ nguyên asset đất nguồn.
            float gradient=Mathf.Tan(data.maximumSlope*Mathf.Deg2Rad);
            for(int i=0;i<count;i++)for(int lane=0;lane<3;lane++){height[i,lane]=raw[i,lane];for(int j=0;j<count;j++)height[i,lane]=Mathf.Max(height[i,lane],raw[j,lane]-gradient*Mathf.Abs(Z(i)-Z(j)));}
            for(int lane=0;lane<3;lane++)if(height[0,lane]-raw[0,lane]>.04f||height[count-1,lane]-raw[count-1,lane]>.04f)throw new InvalidDataException("Cần kéo dài dốc để hai đầu nối sát nền.");
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            for(int side=0;side<2;side++)for(int i=0;i<count;i++)for(int lane=0;lane<3;lane++){vertices.Add(new Vector3(X(lane),height[i,lane]-side*.08f,Z(i)));uv.Add(new Vector2(lane*.5f,i*.125f));}
            int bottom=count*3;
            void Tri(int a,int b,int c){triangles.Add(a);triangles.Add(b);triangles.Add(c);}
            void Quad(int a,int b,int c,int d){Tri(a,b,c);Tri(c,b,d);}
            for(int i=0;i<count-1;i++)for(int lane=0;lane<2;lane++){int a=i*3+lane,b=a+3,c=a+1,d=b+1;Quad(a,b,c,d);Quad(a+bottom,c+bottom,b+bottom,d+bottom);}
            for(int i=0;i<count-1;i++){int a=i*3,b=a+3;Quad(a,a+bottom,b,b+bottom);a+=2;b+=2;Quad(a,b,a+bottom,b+bottom);}
            for(int lane=0;lane<2;lane++){Quad(lane,lane+1,lane+bottom,lane+1+bottom);int a=(count-1)*3+lane;Quad(a,a+bottom,a+1,a+1+bottom);}
            var mesh=new Mesh{name="Sàn gỗ nối dốc"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            for(int i=0;i<triangles.Count;i+=3){Vector3 a=vertices[triangles[i]],b=vertices[triangles[i+1]],c=vertices[triangles[i+2]];var normal=Vector3.Cross(b-a,c-a).normalized;if(normal.y>0&&Vector3.Angle(normal,Vector3.up)>35)throw new InvalidDataException("Mặt dốc tổng hợp quá lớn.");}
            AssetDatabase.CreateAsset(mesh,data.generatedFolder+"/NorthPassage.asset");data.deck=mesh;
            var model=new GameObject("Sàn gỗ");model.transform.SetParent(root.transform,false);model.AddComponent<MeshFilter>().sharedMesh=mesh;
            model.AddComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Experiments/FloatingIslandDefense/CoastalDiscovery_20261115_164933_361/Timber.mat");model.AddComponent<MeshCollider>().sharedMesh=mesh;
            foreach(float z in new[]{22f,22.5f})for(int lane=0;lane<3;lane+=2){int i=Mathf.RoundToInt((z-data.startZ)/(data.endZ-data.startZ)*(count-1));float floor=Floor(X(lane),Z(i)).y,top=height[i,lane]-.08f;if(top-floor<.1f)continue;var post=GameObject.CreatePrimitive(PrimitiveType.Cube);post.name="Trụ đỡ";post.transform.SetParent(root.transform,false);post.transform.position=new Vector3(X(lane),.5f*(floor+top),Z(i));post.transform.localScale=new Vector3(.12f,top-floor,.12f);post.GetComponent<MeshRenderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Experiments/FloatingIslandDefense/CoastalDiscovery_20261115_164933_361/Limestone.mat");}
            data.centerline=Enumerable.Range(0,count).Select(i=>new Vector3(data.centerX,height[i,1],Z(i))).ToArray();
            Transform Marker(string name,Vector3 p){var marker=new GameObject(name).transform;marker.SetParent(root.transform,false);marker.position=p;return marker;}
            data.entry=Marker("Đầu dốc",data.centerline[0]);data.exit=Marker("Cuối dốc",data.centerline[count-1]);
            if(previous!=null)Undo.DestroyObjectImmediate(previous.gameObject);root.name=Root;
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());Undo.CollapseUndoOperations(undo);
            Directory.CreateDirectory("SketchfabReports/NorthPassage");File.WriteAllText("SketchfabReports/NorthPassage/InstallLast.txt",$"Backup: {backup}\nAssets: {data.generatedFolder}\nEntry: {data.entry.position:F3}\nExit: {data.exit.position:F3}\nWidth: {data.width}\nMaximum longitudinal slope: {data.maximumSlope}\n");
        }catch{Undo.RevertAllDownToGroup(undo);throw;}
    }
    public static string Signature(NorthPassageLayout data)=>string.Join("|",data.centerline.Select(p=>p.ToString("F4")));
    private static void EnsureFolder(string path){if(AssetDatabase.IsValidFolder(path))return;var parent=Path.GetDirectoryName(path).Replace('\\','/');EnsureFolder(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(path));}
}
}
