using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using IslandSurvival.Environment;

namespace IslandSurvival.EditorTools
{
    public static class WildlifeHabitatTools
    {
        [MenuItem("Island Survival/Wildlife/Validate Habitats")]
        public static void ValidateHabitats()
        {
            WildlifeHabitat.Invalidate();int total=0,invalid=0;
            var bodies=Object.FindObjectsByType<HabitatBody>(FindObjectsSortMode.None);
            foreach(var body in bodies)
            {
                if(!body.isActiveAndEnabled || body.species==null) continue;
                total++;
                if(body.IsValidNow()) continue;
                invalid++;Debug.LogWarning("[Habitat] Invalid "+body.species.habitat+" position: "+body.name+" at "+body.transform.position,body);
            }
            foreach(var animal in Object.FindObjectsByType<AnimalAI>(FindObjectsSortMode.None))
            {
                if(animal.GetComponent<HabitatBody>()!=null) continue;
                total++;var profile=animal.EffectiveSpecies;
                bool valid=WildlifeHabitat.Project(profile,animal.transform.position,out var point);
                if(profile.habitat==Habitat.Water) valid&=Mathf.Abs(point.y-animal.transform.position.y)<.1f;
                if(valid) continue;
                invalid++;Debug.LogWarning("[Habitat] Invalid authored "+profile.habitat+" position: "+animal.name,animal);
            }
            Debug.Log("[Habitat] "+total+" active/authored animals checked, "+invalid+" invalid. Pooled inactive animals are excluded.");
        }

        [MenuItem("Island Survival/Wildlife/Bake Land Navigation (Current Scene)")]
        public static void BakeLandNavigation()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) {Debug.LogWarning("Bake land navigation outside Play mode.");return;}
            var terrain=Terrain.activeTerrain;
            if(terrain==null || terrain.terrainData==null) {Debug.LogError("No active Terrain in this scene.");return;}
            if(NavMesh.GetSettingsCount()==0) {Debug.LogError("No NavMesh agent settings available.");return;}
            WildlifeHabitat.Invalidate();
            Mesh land=null;
            try
            {
                // Only dry triangles enter the terrain build source. The original
                // terrain asset and its heights/paint remain unchanged.
                land=MakeDryTerrain(terrain);
                if(land.vertexCount==0 || land.triangles.Length==0) {Debug.LogWarning("No valid dry terrain found.");return;}
                var sources=new List<NavMeshBuildSource>();var markups=new List<NavMeshBuildMarkup>();
                foreach(var collider in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
                {
                    bool water=collider.gameObject.layer==4 || collider.name=="Tropical_Ocean_Water" || collider.name=="Freshwater_Lake_Water" || collider.GetComponentInParent<WaterZone>()!=null;
                    if(!water && collider.GetComponentInParent<AnimalAI>()==null && collider.GetComponentInParent<IslandSurvival.Player.PlayerController>()==null) continue;
                    markups.Add(new NavMeshBuildMarkup {root=collider.transform,overrideArea=false,ignoreFromBuild=true});
                }
                var size=terrain.terrainData.size;var origin=terrain.transform.position;
                var bounds=new Bounds(origin+size*.5f,size+Vector3.one*4f);
                NavMeshBuilder.CollectSources(bounds,~(1<<4),NavMeshCollectGeometry.PhysicsColliders,0,markups,sources);
                sources.RemoveAll(source=>source.shape==NavMeshBuildSourceShape.Terrain);
                sources.Add(new NavMeshBuildSource {shape=NavMeshBuildSourceShape.Mesh,sourceObject=land,transform=Matrix4x4.identity,area=0});
                int waterArea=NavMesh.GetAreaFromName("Water");if(waterArea<0) waterArea=1;
                foreach(var name in new[] {"Tropical_Ocean_Water","Freshwater_Lake_Water"})
                {
                    var go=GameObject.Find(name);if(go==null) continue;var renderer=go.GetComponent<Renderer>();if(renderer==null) continue;
                    var b=renderer.bounds;float surface=go.transform.position.y;
                    sources.Add(new NavMeshBuildSource {shape=NavMeshBuildSourceShape.ModifierBox,area=waterArea,
                        transform=Matrix4x4.TRS(new Vector3(b.center.x,surface-30f,b.center.z),Quaternion.identity,Vector3.one),
                        size=new Vector3(b.size.x,60f,b.size.z)});
                }
                var settings=NavMesh.GetSettingsByIndex(0);
                settings.agentRadius=.5f;settings.agentHeight=1f;settings.agentClimb=.3f;settings.agentSlope=45f;
                const string folder="Assets/Scripts/Environment/Resources/Wildlife";
                if(!AssetDatabase.IsValidFolder("Assets/Scripts/Environment/Resources")) AssetDatabase.CreateFolder("Assets/Scripts/Environment","Resources");
                if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Scripts/Environment/Resources","Wildlife");
                const string path=folder+"/IslandLandNavMesh.asset";
                var data=AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
                if(data!=null)
                {
                    if(!NavMeshBuilder.UpdateNavMeshData(data,settings,sources,bounds)) {Debug.LogError("NavMesh update failed.");return;}
                    EditorUtility.SetDirty(data);
                }
                else
                {
                    data=NavMeshBuilder.BuildNavMeshData(settings,sources,bounds,Vector3.zero,Quaternion.identity);
                    if(data==null) {Debug.LogError("NavMesh bake returned no data.");return;}
                    data.name="IslandLandNavMesh";AssetDatabase.CreateAsset(data,path);
                }
                AssetDatabase.SaveAssetIfDirty(data);Selection.activeObject=data;
                Debug.Log("Baked dry-land navigation: "+path+". Existing animals load it on the next Play. Runtime vegetation also uses local obstacle checks.",data);
            }
            finally {if(land!=null) Object.DestroyImmediate(land);}
        }

        private static Mesh MakeDryTerrain(Terrain terrain)
        {
            var size=terrain.terrainData.size;var origin=terrain.transform.position;
            int width=Mathf.CeilToInt(size.x/2f),height=Mathf.CeilToInt(size.z/2f);
            var vertices=new Vector3[(width+1)*(height+1)];var dry=new bool[vertices.Length];
            for(int z=0;z<=height;z++) for(int x=0;x<=width;x++)
            {
                int index=z*(width+1)+x;
                var p=origin+new Vector3(x*size.x/width,0,z*size.z/height);
                p.y=terrain.SampleHeight(p)+origin.y;vertices[index]=p;
                dry[index]=!WildlifeHabitat.SurfaceAt(p,out float level,out _) || p.y>level+.15f;
            }
            var triangles=new List<int>();
            for(int z=0;z<height;z++) for(int x=0;x<width;x++)
            {
                int a=z*(width+1)+x,b=a+1,c=a+width+1,d=c+1;
                AddDryTriangle(a,c,b,vertices,dry,triangles);AddDryTriangle(b,c,d,vertices,dry,triangles);
            }
            var mesh=new Mesh {name="TemporaryDryTerrainForNavMesh",indexFormat=IndexFormat.UInt32};
            mesh.vertices=vertices;mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return mesh;
        }
        private static void AddDryTriangle(int a,int b,int c,Vector3[] vertices,bool[] dry,List<int> triangles)
        {
            if(!dry[a] || !dry[b] || !dry[c]) return;
            var center=(vertices[a]+vertices[b]+vertices[c])/3f;
            if(WildlifeHabitat.SurfaceAt(center,out float level,out _) && center.y<level+.15f) return;
            triangles.Add(a);triangles.Add(b);triangles.Add(c);
        }
    }

    [CustomEditor(typeof(AnimalAI))]
    public sealed class AnimalHabitatInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var animal=(AnimalAI)target;
            EditorGUILayout.LabelField("Habitat",animal.EffectiveSpecies.habitat.ToString());
            if(Application.isPlaying) EditorGUILayout.LabelField("Movement",animal.UsesNavMesh ? "NavMeshAgent" : "Habitat-constrained terrain steering");
            if(GUILayout.Button("Validate Habitats")) WildlifeHabitatTools.ValidateHabitats();
        }
    }
    [CustomEditor(typeof(HabitatBody))]
    public sealed class HabitatBodyInspector : Editor
    {
        public override void OnInspectorGUI() {DrawDefaultInspector();if(GUILayout.Button("Validate Habitats")) WildlifeHabitatTools.ValidateHabitats();}
    }
    [CustomEditor(typeof(MarineEcology))]
    public sealed class MarineHabitatInspector : Editor
    {
        public override void OnInspectorGUI() {DrawDefaultInspector();if(GUILayout.Button("Validate Habitats")) WildlifeHabitatTools.ValidateHabitats();}
    }
}
