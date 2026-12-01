using System;
using System.IO;
using System.Linq;
using IslandLife;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static class CoastalWestPath
    {
        [MenuItem(CoastalPhase.Menu + "3 - Verify Western Footpath")]
        private static void Repair()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != CoastalPhase.ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open the saved IslandLifeCoastal scene first.");
            var notes = Object.FindObjectsByType<CoastalFieldNotes>().Single();
            var capsule = notes.player.GetComponent<CharacterController>();
            var surface = Object.FindObjectsByType<NavMeshSurface>().Single();
            int type = surface.agentTypeID;
            var filter = new NavMeshQueryFilter { agentTypeID = type, areaMask = 1 };
            var harbor = notes.landingPoints[0].position;
            var reference = new Vector3(-11.41f, 6.10f, -.98f);
            var folder = SketchfabIslandFiles.FullPath(CoastalPhase.ReportPath);
            string file = Path.Combine(folder, "BuildLast.json");
            var result = JsonUtility.FromJson<CoastalPhase.Checks>(File.ReadAllText(file));

            if (CoastalPhase.Route(reference, harbor, filter)) return;
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            File.Copy(SketchfabIslandFiles.FullPath(CoastalPhase.ScenePath),
                Path.Combine(folder,"IslandLifeCoastal.before-footpath-"+stamp+".unity.bak"));
            var vertices = NavMesh.CalculateTriangulation().vertices.ToList();
            for (float x=-25f;x<-6f;x+=.36f)
                for(float z=-10f;z<10f;z+=.36f)
                    if(Physics.Raycast(new Vector3(x,16,z),Vector3.down,out var hit,13,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                        NavMesh.SamplePosition(hit.point,out var nav,.24f,filter) && Mathf.Abs(nav.position.y-hit.point.y)<.21f)
                        vertices.Add(nav.position);
            var harborSide = vertices.Where(v=>v.x < -8f && v.x > -25f && Mathf.Abs(v.z-reference.z)<9f && Mathf.Abs(v.y-reference.y)<2.4f)
                .OrderBy(v=>Vector3.Distance(v,reference)).Distinct().Where(v=>CoastalPhase.Route(v,harbor,filter)).Take(170).ToArray();
            var villageSide = vertices.Where(v=>Vector3.Distance(v,reference)<5.5f && v.y < 8)
                .OrderBy(v=>Vector3.Distance(v,reference)).Distinct().Where(v=>CoastalPhase.Route(v,reference,filter)).Take(170).ToArray();
            foreach (var pair in harborSide.SelectMany(a=>villageSide.Select(b=>(a,b))).OrderBy(p=>Vector3.Distance(p.a,p.b)))
            {
                var a=pair.a; var b=pair.b;
                float span=Vector3.Distance(a,b);
                if(span<.22f||span>7.2f||Mathf.Abs(a.y-b.y)>.55f*span) continue;
                var node = new GameObject("Lối đi ven đá");
                node.transform.SetParent(notes.transform,false);
                if (!BuildPath(node.transform,a,b,capsule))
                {
                    Object.DestroyImmediate(node);
                    continue;
                }
                var link=node.AddComponent<NavMeshLink>();
                link.agentTypeID=type; link.startPoint=a; link.endPoint=b; link.width=.16f; link.bidirectional=true;
                link.UpdateLink();
                if(!CoastalPhase.Route(reference,harbor,filter)) { Object.DestroyImmediate(node);continue; }
                result.shoreToTown=true;
                result.details.RemoveAll(s=>s.StartsWith("One or more dry paths"));
                result.details.Add("West village footpath verified end-to-end with capsule clearance and a short NavMesh link.");
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the western footpath.");
                CoastalPhase.Write("BuildLast.json",result);
                Debug.Log("Verified western footpath joins the harbor.");
                return;
            }
            Debug.LogWarning($"West footpath: {harborSide.Length} harbor candidates and {villageSide.Length} village candidates. No safe traversal link found.");
        }

        private static bool BuildPath(Transform root, Vector3 a, Vector3 b, CharacterController capsule)
        {
            float length=Vector3.Distance(a,b);
            var forward=(b-a).normalized;
            bool bridgeNeeded=false;
            for(int i=1;i<20;i++)
            {
                var point=Vector3.Lerp(a,b,i/20f);
                var r = capsule.radius*.83f;
                if(Physics.CheckCapsule(point+Vector3.up*(r+.065f),point+Vector3.up*(capsule.height-r+.027f),
                    r,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
                bridgeNeeded|=!CoastalPhase.Supported(point);
            }
            if (!bridgeNeeded) return true;
            var wood=AssetDatabase.LoadAssetAtPath<Material>(
                JsonUtility.FromJson<CoastalPhase.Checks>(File.ReadAllText(Path.Combine(SketchfabIslandFiles.FullPath(CoastalPhase.ReportPath),"BuildLast.json"))).assets+"/Salt oak.mat");
            if(wood==null) return false;
            var frame=CoastalLand.Node(root,"Footbridge",Vector3.Lerp(a,b,.5f)-Vector3.up*.022f);
            frame.rotation=Quaternion.LookRotation(forward,Vector3.up);
            CoastalLand.Shape(frame,"Walkable deck",PrimitiveType.Cube,new Vector3(0,-.029f,0),new Vector3(.49f,.067f,length+.12f),wood,true);
            int planks=Mathf.CeilToInt(length/.155f);
            for(int i=0;i<planks;i++)
                CoastalLand.Shape(frame,"Oak tread",PrimitiveType.Cube,new Vector3(0,.013f,(i+.5f)*length/planks-length*.5f),
                    new Vector3(.51f,.025f,length/planks*.88f),wood);
            Physics.SyncTransforms();
            return true;
        }
    }
}


