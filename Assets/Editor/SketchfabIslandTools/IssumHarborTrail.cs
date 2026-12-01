using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IslandLife;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    public static class IssumHarborTrail
    {
        private const string ScenePath="Assets/Scenes/IslandLifeFinal.unity";
        private const string Group="Issum • Đường cảng và cờ thành";
        private const string Folder="Assets/IslandLifeFinal/HarborTrail";
        private const string Materials="Assets/Experiments/FloatingIslandDefense/CoastalDiscovery_20261115_164933_361/";

        [MenuItem("Tools/Island Life/Kingdom/2 - View harbor trail")]
        public static void View()
        {
            var group=GameObject.Find(Group);
            if(group==null) return;
            Selection.activeGameObject=group;
            var map=SceneView.lastActiveSceneView;
            if(map!=null) map.LookAt(new Vector3(-7,7,0),Quaternion.Euler(58,130,0),54,true);
        }

        public static void Build()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty)
                throw new InvalidOperationException("Dừng Play và lưu Scene trước khi dựng đường.");
            if(scene.path!=ScenePath) scene=EditorSceneManager.OpenScene(ScenePath);
            if(GameObject.Find(Group)!=null) return;
            var day=Object.FindObjectsByType<FirstDay>().Single();
            var simulation=day.atmosphere.townClock;
            var gate=Object.FindObjectsByType<IssumRoomEntrance>()
                .Where(p=>p.door!=null && p.door.second!=null && p.door.name.StartsWith("Castle-gate",StringComparison.Ordinal))
                .OrderBy(p=>Vector3.Distance(p.door.threshold,day.guide.position)).ToArray();
            if(gate.Length==0) throw new InvalidDataException("Không tìm thấy cổng thành tương tác.");
            var nav=new NavMeshQueryFilter{agentTypeID=simulation.residents[0].agent.agentTypeID,areaMask=1};
            var ground=Object.FindObjectsByType<MeshCollider>().Where(c=>c.sharedMesh!=null &&
                (c.name=="Issum • Đảo chính" || c.sharedMesh.name.StartsWith("mff_island_",StringComparison.Ordinal))).ToArray();
            var terrain=new HashSet<Collider>(ground);
            var path=new NavMeshPath();
            var strips=new List<Vector3>();
            var triangles=new List<int>();
            var report=new List<string>();
            var dock=day.notes.landingPoints[0].position;
            var hub=day.guide.position;
            var approach=new[] {
                gate[0].islandReturn.position,
                new Vector3(-6.3f,6.68f,-3.1f),
                new Vector3(-7.75f,6.59f,-2.63f),
                new Vector3(-6.1f,6.70f,2.0f)
            };
            MakeLeg("Bến → chợ",dock,hub);
            foreach(var endpoint in approach)
            {
                if(MakeLeg("Chợ → lối chân thành",hub,endpoint)) break;
            }
            if(triangles.Count<24) throw new InvalidDataException("Không có đủ mặt đường trên đất khô.");
            string stamp=DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            string backup="Backups/HarborTrail-"+stamp;
            Directory.CreateDirectory(backup);
            File.Copy(ScenePath,backup+"/IslandLifeFinal.unity");
            File.Copy(ScenePath+".meta",backup+"/IslandLifeFinal.unity.meta");
            string generation=Folder+"/Pass-"+stamp;
            SketchfabIslandFiles.EnsureAssetFolder(generation);
            Transform root=new GameObject(Group).transform;
            try
            {
                var mesh=new Mesh{name="Lối đất ven cảng"};
                mesh.SetVertices(strips);
                mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh,generation+"/Trail.asset");
                root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Load("Timber");
                GameObjectUtility.SetStaticEditorFlags(root.gameObject,StaticEditorFlags.BatchingStatic);
                int flags=0;
                foreach(var g in gate)
                {
                    Vector3 front=Vector3.ProjectOnPlane(g.door.outward,Vector3.up).normalized;
                    Vector3 right=Vector3.Cross(Vector3.up,front);
                    float offset=g.door.targetZone.size.x*.5f+.22f;
                    foreach(float side in new[]{-1f,1f})
                    {
                        Vector3 point=g.door.threshold+right*(side*offset)+front*.09f;
                        var banner=GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Object.DestroyImmediate(banner.GetComponent<Collider>());
                        banner.name="Cờ son thành Issum";
                        banner.transform.SetParent(root,false);
                        banner.transform.SetPositionAndRotation(point+Vector3.up*(g.door.targetZone.size.y+.10f),Quaternion.LookRotation(front));
                        banner.transform.localScale=new Vector3(.22f,.52f,.041f);
                        banner.GetComponent<MeshRenderer>().sharedMaterial=Load("Terracotta");
                        GameObjectUtility.SetStaticEditorFlags(banner,StaticEditorFlags.BatchingStatic);
                        var stripe=GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Object.DestroyImmediate(stripe.GetComponent<Collider>());
                        stripe.name="Viền vàng";
                        stripe.transform.SetParent(banner.transform,false);
                        stripe.transform.localPosition=Vector3.down*.36f;
                        stripe.transform.localScale=new Vector3(1.035f,.11f,1.09f);
                        stripe.GetComponent<MeshRenderer>().sharedMaterial=Load("Marigold");
                        GameObjectUtility.SetStaticEditorFlags(stripe,StaticEditorFlags.BatchingStatic);
                        flags++;
                    }
                }
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Không lưu được lối đi.");
                Directory.CreateDirectory("SketchfabReports/Seafaring");
                report.Insert(0,"Assets: "+generation);
                report.Add($"Đoạn đường đã gắn {triangles.Count/6}; cờ {flags}; mesh nhìn, dùng collider mặt đất hiện có.");
                File.WriteAllLines("SketchfabReports/Seafaring/Trail.txt",report);
            }
            catch
            {
                EditorSceneManager.OpenScene(ScenePath);
                AssetDatabase.DeleteAsset(generation);
                throw;
            }

            bool MakeLeg(string name,Vector3 a,Vector3 b)
            {
                if(!NavMesh.SamplePosition(a,out var start,1.25f,nav) ||
                    !NavMesh.SamplePosition(b,out var end,1.25f,nav) ||
                    !NavMesh.CalculatePath(start.position,end.position,nav,path) ||
                    path.status!=NavMeshPathStatus.PathComplete)
                {
                    report.Add(name+" chưa có kết nối NavMesh tới "+b.ToString("F2"));
                    return false;
                }
                int before=triangles.Count/6;
                var corners=path.corners;
                float length=0;
                for(int i=1;i<corners.Length;i++)
                {
                    Vector3 first=corners[i-1],last=corners[i];
                    float segment=Vector3.Distance(first,last);
                    if(segment<.015f) continue;
                    var cross=Vector3.Cross(Vector3.up,Vector3.ProjectOnPlane(last-first,Vector3.up).normalized)*.28f;
                    int pieces=Mathf.CeilToInt(segment/.40f);
                    length+=segment;
                    for(int k=0;k<pieces;k++)
                    {
                        Vector3 from=Vector3.Lerp(first,last,k/(float)pieces);
                        Vector3 to=Vector3.Lerp(first,last,(k+1)/(float)pieces);
                        if(!Floor(from-cross,out var u)||!Floor(from+cross,out var v)||
                           !Floor(to-cross,out var w)||!Floor(to+cross,out var x) ||
                           !Floor((from+to)*.5f,out var center)) continue;
                        if(Mathf.Abs(center.y-(u.y+v.y+w.y+x.y)*.25f)>.042f) continue;
                        int id=strips.Count;
                        strips.AddRange(new[]{u,v,w,x});
                        triangles.AddRange(new[]{id,id+2,id+1,id+1,id+2,id+3});
                    }
                }
                report.Add($"{name}: tuyến NavMesh {length:F1} m; đoạn đánh dấu {triangles.Count/6-before}.");
                return triangles.Count/6>before;
            }

            bool Floor(Vector3 at,out Vector3 point)
            {
                point=default;
                if(!Physics.Raycast(at+Vector3.up*.22f,Vector3.down,out var hit,.45f,~0,QueryTriggerInteraction.Ignore) ||
                    !terrain.Contains(hit.collider)||hit.point.y<=5.20f||hit.normal.y<.80f) return false;
                point=hit.point+Vector3.up*.028f;
                return true;
            }
        }

        private static Material Load(string name)=>AssetDatabase.LoadAssetAtPath<Material>(Materials+name+".mat");
    }
}
