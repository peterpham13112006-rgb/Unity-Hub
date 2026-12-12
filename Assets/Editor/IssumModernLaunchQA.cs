using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using IslandLife;
using UObj = UnityEngine.Object;

public static class IssumModernLaunchQA
{
    private const string ScenePath = "Assets/Scenes/IslandLifeFinal.unity";

    public static void Run()
    {
        var output = Path.Combine(Path.GetTempPath(), "IslandLife-ModernLaunchQA");
        Directory.CreateDirectory(output);
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch verification only");
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var harbor = UObj.FindObjectsByType<HarborLife>()
            .Single(x => x.name == "Issum Harbor District");
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var classic = harbor.boats.ToArray();
        var oldPositions = classic.Select(x => x.localPosition).ToArray();
        Transform root = null;
        Mesh mesh = null;
        Material[] materials = null;
        try
        {
            typeof(HarborLife).GetMethod("Awake", flags).Invoke(harbor, null);
            root = harbor.transform.Find("Ca no Issum - Modern Launch");
            Require(root != null, "HarborLife did not spawn a launch");
            var renderer = root.GetComponent<MeshRenderer>();
            mesh = root.GetComponent<MeshFilter>().sharedMesh;
            materials = renderer.sharedMaterials;
            Require(mesh.vertexCount > 250 && mesh.subMeshCount == 8 && materials.Length == 8, "Incomplete geometry or palette");
            Require(materials.All(x => x != null && x.shader != null && x.shader.isSupported), "Invalid launch shader");
            Require(root.GetComponentsInChildren<Collider>().Length == 0, "Decorative boat must not block the route");
            Require(classic.Length == 3 && classic.Select(x => x.localPosition).SequenceEqual(oldPositions), "Existing boats moved");
            var nearest = classic.Min(x => Vector3.Distance(root.position, x.position));
            Require(nearest > 4.8f, "Berth too close to existing boats");
            foreach (var boat in classic)
            {
                foreach (var old in boat.GetComponentsInChildren<Renderer>())
                    Require(!renderer.bounds.Intersects(old.bounds), "Model overlaps a classic boat renderer");
            }
            Vector3 before = root.localPosition;
            object launch = typeof(HarborLife).GetField("modernLaunch", flags).GetValue(harbor);
            launch.GetType().GetMethod("Rock", flags).Invoke(launch, new object[] { 2.6f });
            Require(Mathf.Abs(root.localPosition.y-before.y)>0.001f &&
                Mathf.Abs(root.localPosition.x-before.x)<.001f && Mathf.Abs(root.localPosition.z-before.z)<.001f,
                "Mooring animation changed the berth or failed to move");
            var image = Capture(output, root.position);
            var result = $"PASS scene={scene.path}; legacyBoats={classic.Length}; modernBoats=1; nearestLegacy={nearest:F2}m; vertices={mesh.vertexCount}; triangles={mesh.triangles.Length/3}; materials={materials.Length}; screenshot={image}";
            File.WriteAllText(Path.Combine(output,"Result.txt"),result);
            Debug.Log("ISSUM_MODERN_LAUNCH_QA " + result);
        }
        finally
        {
            // The temporary model and camera are never saved to the scene.
            typeof(HarborLife).GetField("modernLaunch",flags).SetValue(harbor,null);
            if(root != null) UObj.DestroyImmediate(root.gameObject);
            if(mesh != null) UObj.DestroyImmediate(mesh);
            if(materials != null) foreach(var material in materials) UObj.DestroyImmediate(material);
        }
    }

    private static string Capture(string directory,Vector3 boat)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return "graphics-unavailable";
        var rig=new GameObject("Temporary launch QA camera");
        var rt=new RenderTexture(1152,648,24,RenderTextureFormat.ARGB32);
        var pixels=new Texture2D(1152,648,TextureFormat.RGB24,false);
        var active=RenderTexture.active;
        try
        {
            var camera=rig.AddComponent<Camera>();
            camera.enabled=false;
            camera.fieldOfView=46f;
            camera.nearClipPlane=.08f;
            rig.transform.position=boat + new Vector3(-3.3f,3.4f,5.4f);
            rig.transform.LookAt(boat + new Vector3(.2f,.48f,1.35f));
            if (!RenderPipeline.SupportsRenderRequest(camera,new RenderPipeline.StandardRequest {destination=rt}))
                return "render-request-unavailable";
            RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest {destination=rt});
            RenderTexture.active=rt;
            pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            pixels.Apply();
            var path=Path.Combine(directory,"Issum-ModernLaunch.png");
            File.WriteAllBytes(path,pixels.EncodeToPNG());
            return path;
        }
        catch(Exception ex) { return "capture-unavailable: "+ex.GetType().Name; }
        finally
        {
            RenderTexture.active=active;
            UObj.DestroyImmediate(pixels);
            UObj.DestroyImmediate(rt);
            UObj.DestroyImmediate(rig);
        }
    }

    private static void Require(bool condition,string reason)
    {
        if(!condition) throw new InvalidOperationException("Modern launch QA: "+reason);
    }
}
