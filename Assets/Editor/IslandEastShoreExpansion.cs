using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using IslandLife;
using FloatingIslandDefense;
using Object=UnityEngine.Object;

public static class IslandEastShoreExpansion
{
    public const string RootName="Island Life • Bờ Đông mở rộng";
    public const string Art="Assets/IslandLifeFinal/ReferenceGround";
    public const string Report="SketchfabReports/ReferenceGround";
    static Bounds BoundsOf(GameObject go){var renderers=go.GetComponentsInChildren<Renderer>(true).Where(r=>!r.name.Contains("Collision")).ToArray();var b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);return b;}
    static Texture2D Texture(string path){var t=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(t==null)throw new Exception("Thiếu texture "+path);return t;}
    static void BakeSmoothness(){
        var source=Texture(Art+"/Textures/forest_ground_04_Rough_1k.jpg");var rt=RenderTexture.GetTemporary(512,512,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
        var previous=RenderTexture.active;Graphics.Blit(source,rt);RenderTexture.active=rt;var texture=new Texture2D(512,512,TextureFormat.RGBA32,false,true);texture.ReadPixels(new Rect(0,0,512,512),0,0);texture.Apply();var pixels=texture.GetPixels32();
        for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(0,0,0,(byte)(255-pixels[i].r));texture.SetPixels32(pixels);texture.Apply();File.WriteAllBytes(Art+"/Textures/East-MetallicSmoothness.png",texture.EncodeToPNG());
        RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(texture);AssetDatabase.ImportAsset(Art+"/Textures/East-MetallicSmoothness.png",ImportAssetOptions.ForceSynchronousImport);
        var importer=(TextureImporter)AssetImporter.GetAtPath(Art+"/Textures/East-MetallicSmoothness.png");importer.sRGBTexture=false;importer.alphaSource=TextureImporterAlphaSource.FromInput;importer.SaveAndReimport();
    }
    static Material Surface(string name,Color tint,string albedo,string normal){
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name,enableInstancing=true};m.SetColor("_BaseColor",tint);m.SetTexture("_BaseMap",Texture(albedo));m.SetTexture("_BumpMap",Texture(normal));m.SetFloat("_BumpScale",.6f);m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_OcclusionMap",Texture(Art+"/Textures/forest_ground_04_AO_1k.jpg"));m.EnableKeyword("_OCCLUSIONMAP");m.SetFloat("_OcclusionStrength",.65f);
        m.SetTexture("_MetallicGlossMap",Texture(Art+"/Textures/East-MetallicSmoothness.png"));m.EnableKeyword("_METALLICSPECGLOSSMAP");m.SetFloat("_Smoothness",1);m.SetFloat("_Metallic",0);AssetDatabase.CreateAsset(m,Art+"/Materials/"+name+".mat");return m;
    }
    public static void BuildAndVerify(){
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");if(GameObject.Find(RootName)!=null)throw new Exception("Bờ Đông đã có, không tạo trùng.");
        string backup="Backups/EastShore-before-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");File.Copy(scene.path+".meta",backup+"/IslandLifeFinal.unity.meta");File.WriteAllText(Report+"/EastBackupPath.txt",Path.GetFullPath(backup));
        BakeSmoothness();var soil=Surface("East-Soil",new Color(1.05f,.94f,.76f),Art+"/Textures/forest_ground_04_Diffuse_1k.jpg",Art+"/Textures/forest_ground_04_nor_gl_1k.jpg");
        var grass=Surface("East-Meadow",new Color(.70f,.91f,.40f),Art+"/Textures/forest_ground_04_Diffuse_1k.jpg",Art+"/Textures/forest_ground_04_nor_gl_1k.jpg");
        var sand=Surface("East-Beach",new Color(.95f,.88f,.66f),"Assets/Art/Textures/Terrain/Terrain_WarmSand_Albedo.png","Assets/Art/Textures/Terrain/Terrain_WarmSand_Normal.png");
        var root=new GameObject(RootName).transform;var source=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/EastShoreExtension.fbx");if(source==null)throw new Exception("Thiếu model Blender bờ Đông");
        var model=(GameObject)PrefabUtility.InstantiatePrefab(source,root);model.name="Địa hình nối thêm • Blender";
        var physics=model.GetComponentsInChildren<MeshFilter>(true).First(f=>f.name.Contains("Collision"));var render=model.GetComponentsInChildren<MeshRenderer>(true).First(r=>r.name.Contains("Surface"));
        render.enabled=true;render.sharedMaterials=render.sharedMaterials.Select(m=>m.name.Contains("Grass")?grass:m.name.Contains("Beach")?sand:soil).ToArray();
        foreach(var renderer in model.GetComponentsInChildren<Renderer>(true).Where(r=>r.name.Contains("Collision")))renderer.enabled=false;
        var collision=Object.Instantiate(physics.sharedMesh);collision.name="Coastline East Meadow";AssetDatabase.CreateAsset(collision,Art+"/Meshes/Coastline East Meadow.asset");
        var floor=new GameObject("Nền đi bộ bờ Đông");floor.transform.SetParent(physics.transform.parent,false);floor.transform.localPosition=physics.transform.localPosition;floor.transform.localRotation=physics.transform.localRotation;floor.transform.localScale=physics.transform.localScale;
        var collider=floor.AddComponent<MeshCollider>();collider.sharedMesh=collision;Physics.SyncTransforms();
        var bounds=render.bounds;if(bounds.center.x<60||bounds.max.x<80)throw new Exception("Sai tọa độ bờ Đông "+bounds);
        if(!collider.Raycast(new Ray(new Vector3(68,30,-9),Vector3.down),out _,40))throw new Exception("Collider chưa phủ đồng cỏ mới");
        Decorate(root,collider);UpdateMinimap(collider);
        PrefabUtility.SaveAsPrefabAsset(root.gameObject,Art+"/Prefabs/EastShoreExtension.prefab");foreach(var material in new[]{soil,grass,sand})EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        File.AppendAllText(Report+"/EastBuild.txt","Bounds="+bounds+"\nAddedDryArea=392.34375 m2; khoảng 26 m bờ nhô ra tại z=-9.\nNavMesh cũ không bake lại; nhà/cư dân/điều khiển không đổi.\n");EastShorePlayCheck.Run();
    }
    public static void RepairFloorAndVerify(){
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");
        if(AssetDatabase.LoadAssetAtPath<Mesh>(Art+"/Meshes/EastShoreCollision.asset")!=null){string error=AssetDatabase.RenameAsset(Art+"/Meshes/EastShoreCollision.asset","Coastline East Meadow");if(!string.IsNullOrEmpty(error))throw new Exception(error);}
        AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);EastShorePlayCheck.Run();
    }
    public static void OptimizeAndVerify(){
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/IslandLifeFinal.unity");var root=GameObject.Find(RootName).transform;var model=root.Find("Địa hình nối thêm • Blender");
        var source=model.GetComponentsInChildren<MeshFilter>(true).First(f=>f.name.Contains("Surface"));var physics=model.GetComponentsInChildren<MeshFilter>(true).First(f=>f.name.Contains("Collision"));
        var floor=root.GetComponentsInChildren<MeshCollider>().Single(c=>c.sharedMesh.name=="Coastline East Meadow");var collision=floor.sharedMesh;EditorUtility.CopySerialized(physics.sharedMesh,collision);collision.name="Coastline East Meadow";EditorUtility.SetDirty(collision);floor.sharedMesh=null;floor.sharedMesh=collision;
        // Một mặt nền liền, rồi pha mép đường và cát bằng alpha; tránh đường biên răng cưa theo ô lưới.
        var flat=Object.Instantiate(source.sharedMesh);var triangles=Enumerable.Range(0,flat.subMeshCount).SelectMany(i=>flat.GetTriangles(i)).ToArray();flat.subMeshCount=1;flat.SetTriangles(triangles,0);flat.name="East Surface";
        AssetDatabase.CreateAsset(flat,Art+"/Meshes/EastSurface.asset");source.sharedMesh=flat;source.GetComponent<MeshRenderer>().sharedMaterials=new[]{AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/East-Meadow.mat")};
        void Overlay(string label,string filename,bool beach){
            var old=source.transform.Find(label);if(old!=null)Object.DestroyImmediate(old.gameObject);var mesh=Object.Instantiate(flat);var colors=new Color[mesh.vertexCount];var vertices=mesh.vertices;
            for(int i=0;i<vertices.Length;i++){var p=source.transform.TransformPoint(vertices[i]);float alpha;if(beach)alpha=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(5.35f,5.85f,p.y));else{float center=-9+Mathf.Sin((p.x-55)*.22f)*1.1f;float noise=(Mathf.PerlinNoise(p.x*3,p.z*3)-.5f)*.13f;alpha=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.40f,.90f,Mathf.Abs(p.z-center)+noise));}colors[i]=new Color(1,0,0,alpha);}
            mesh.colors=colors;AssetDatabase.CreateAsset(mesh,Art+"/Meshes/"+filename+".asset");var material=Object.Instantiate(AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/ReferenceGround.mat"));material.name=filename;
            material.SetColor("_SoilTint",beach?new Color(.95f,.88f,.66f):new Color(1.05f,.94f,.76f));if(beach){material.SetTexture("_SoilTex",Texture("Assets/Art/Textures/Terrain/Terrain_WarmSand_Albedo.png"));material.SetTexture("_SoilNormal",Texture("Assets/Art/Textures/Terrain/Terrain_WarmSand_Normal.png"));material.SetTexture("_AOTex",Texture2D.whiteTexture);material.renderQueue=2006;}
            AssetDatabase.CreateAsset(material,Art+"/Materials/"+filename+".mat");var go=new GameObject(label);go.transform.SetParent(source.transform,false);go.transform.position+=Vector3.up*(beach?.014f:.010f);go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;EditorUtility.SetDirty(material);
        }
        Overlay("Đường đất • mép tự nhiên","EastRoadBlend",false);Overlay("Cát • chuyển tiếp bờ biển","EastBeachBlend",true);Physics.SyncTransforms();
        var targets=root.GetComponentsInChildren<MeshRenderer>().Where(r=>r.sharedMaterial!=null&&r.sharedMaterial.name.StartsWith("Grass-")).ToArray();int before=targets.Sum(r=>r.GetComponent<MeshFilter>().sharedMesh.vertexCount);
        var bins=targets.ToDictionary(r=>r.sharedMaterial,r=>new List<CombineInstance>());var mats=bins.Keys.ToArray();var rng=new System.Random(281129);int count=0;
        for(int i=0;i<5000&&count<950;i++){
            var at=new Vector3(57+(float)rng.NextDouble()*25,0,-22+(float)rng.NextDouble()*26);if(!Land(floor,at,out var p)||Mathf.Abs(p.z-(-9+Mathf.Sin((p.x-55)*.22f)*1.1f))<.9f)continue;
            if(Physics.OverlapSphere(p+Vector3.up*.12f,.12f,~0,QueryTriggerInteraction.Ignore).Any(c=>c!=floor))continue;
            var material=mats[rng.Next(mats.Length)];var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/EastMeadowGrass.fbx"));go.transform.rotation=Quaternion.Euler(0,(float)rng.NextDouble()*360,0);var b=BoundsOf(go);go.transform.localScale*= (.08f+(float)rng.NextDouble()*.08f)/b.size.y;b=BoundsOf(go);go.transform.position+=p-new Vector3(b.center.x,b.min.y+.006f,b.center.z);
            foreach(var f in go.GetComponentsInChildren<MeshFilter>())bins[material].Add(new CombineInstance{mesh=f.sharedMesh,transform=f.transform.localToWorldMatrix});Object.DestroyImmediate(go);count++;
        }
        int after=0;foreach(var target in targets){var mesh=target.GetComponent<MeshFilter>().sharedMesh;mesh.Clear();mesh.indexFormat=IndexFormat.UInt32;mesh.CombineMeshes(bins[target.sharedMaterial].ToArray(),true,true);mesh.RecalculateBounds();after+=mesh.vertexCount;EditorUtility.SetDirty(mesh);}
        PrefabUtility.SaveAsPrefabAsset(root.gameObject,Art+"/Prefabs/EastShoreExtension.prefab");AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
        File.AppendAllText(Report+"/EastBuild.txt",$"GrassOptimization: clumps={count}, verticesBefore={before}, verticesAfter={after}, seed=281129.\nĐường/cát pha mép mềm; độ sâu bờ biển nối xuống đáy theo dốc liên tục.\n");EastShorePlayCheck.Run();
    }
    static bool Land(MeshCollider floor,Vector3 at,out Vector3 p){p=default;if(!floor.Raycast(new Ray(new Vector3(at.x,30,at.z),Vector3.down),out var hit,40)||hit.point.y<5.7f||hit.normal.y<.90f)return false;p=hit.point;return true;}
    static void Decorate(Transform root,MeshCollider floor){
        var rng=new System.Random(281128);var trees=new List<Vector3>();var bark=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Tree_Bark.mat");var leaves=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/M_Tree_Leaves.mat");
        for(int attempt=0;attempt<600&&trees.Count<10;attempt++){
            var at=new Vector3(60+(float)rng.NextDouble()*18,0,-19+(float)rng.NextDouble()*20);if(!Land(floor,at,out var p)||Mathf.Abs(p.z-(-9+Mathf.Sin((p.x-55)*.22f)*1.1f))<1.8f||trees.Any(t=>Vector3.Distance(t,p)<3))continue;
            if(Physics.OverlapCapsule(p+Vector3.up*.2f,p+Vector3.up*1.5f,.28f,~0,QueryTriggerInteraction.Ignore).Any(c=>c!=floor))continue;
            var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Vegetation/Trees/NormalTree_"+(trees.Count%3+1)+".fbx"),root);go.name="Cây đồng cỏ Đông • "+trees.Count;
            go.transform.rotation=Quaternion.Euler(0,(float)rng.NextDouble()*360,0);var b=BoundsOf(go);go.transform.localScale*= (2.4f+(float)rng.NextDouble()*.9f)/b.size.y;b=BoundsOf(go);go.transform.position+=p-new Vector3(b.center.x,b.min.y,b.center.z);
            foreach(var c in go.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
            foreach(var renderer in go.GetComponentsInChildren<MeshRenderer>()){var mats=renderer.sharedMaterials;for(int i=0;i<mats.Length;i++){string token=(renderer.name+" "+mats[i]?.name).ToLowerInvariant();mats[i]=token.Contains("bark")||token.Contains("trunk")||mats.Length>1&&i==0?bark:leaves;}renderer.sharedMaterials=mats;}
            // Collider thân cây đơn giản, không thêm trên tán lá.
            var trunk=new GameObject("Va chạm thân cây");trunk.transform.SetParent(root,false);trunk.transform.position=p;var cap=trunk.AddComponent<CapsuleCollider>();cap.height=.9f;cap.radius=.07f;cap.center=Vector3.up*.45f;trees.Add(p);
        }
        var bins=new Dictionary<Material,List<CombineInstance>>();var grassMats=new[]{"Grass-Olive","Grass-Sunlit","Grass-Deep"}.Select(n=>AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/"+n+".mat")).ToArray();var rock=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/Stone-Moss.mat");int tufts=0,stones=0;
        void Add(string path,Vector3 p,float height,Material material){var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));go.transform.rotation=Quaternion.Euler(0,(float)rng.NextDouble()*360,0);var b=BoundsOf(go);go.transform.localScale*=height/Mathf.Max(.001f,b.size.y);b=BoundsOf(go);go.transform.position+=p-new Vector3(b.center.x,b.min.y,b.center.z);
            if(!bins.ContainsKey(material))bins[material]=new List<CombineInstance>();foreach(var filter in go.GetComponentsInChildren<MeshFilter>())for(int i=0;i<filter.sharedMesh.subMeshCount;i++)bins[material].Add(new CombineInstance{mesh=filter.sharedMesh,subMeshIndex=i,transform=filter.transform.localToWorldMatrix});Object.DestroyImmediate(go);}
        for(int i=0;i<3000&&tufts<950;i++){
            var at=new Vector3(57+(float)rng.NextDouble()*25,0,-22+(float)rng.NextDouble()*26);if(!Land(floor,at,out var p))continue;float distance=Mathf.Abs(p.z-(-9+Mathf.Sin((p.x-55)*.22f)*1.1f));if(distance<.9f)continue;
            Add("Assets/Art/Vegetation/Plants/Grass_Large_Extruded.fbx",p-Vector3.up*.006f,.08f+(float)rng.NextDouble()*.08f,grassMats[rng.Next(3)]);tufts++;
            if(stones<45&&distance<1.5f){Add(Art+"/Models/WaystoneCluster.fbx",p,.025f,rock);stones++;}
        }
        int batch=0;foreach(var bin in bins){var mesh=new Mesh{name="EastDetails-"+batch,indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(bin.Value.ToArray(),true,true);AssetDatabase.CreateAsset(mesh,Art+"/Meshes/EastDetails-"+batch+".asset");var go=new GameObject("Cỏ và sỏi • "+bin.Key.name);go.transform.SetParent(root,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=bin.Key;r.shadowCastingMode=ShadowCastingMode.Off;batch++;}
        File.WriteAllText(Report+"/EastBuild.txt",$"Trees={trees.Count}; Grass={tufts}; StoneClusters={stones}; DetailBatches={batch}; Seed=281128\n");
    }
    static void UpdateMinimap(MeshCollider floor){
        var map=Object.FindAnyObjectByType<IssumMinimap>();var old=map.island;var target=new Texture2D(old.width,old.height,TextureFormat.RGBA32,false){name="Minimap • bờ Đông mở rộng"};
        Color32[] pixels;if(old.isReadable)pixels=old.GetPixels32();else{var rt=RenderTexture.GetTemporary(old.width,old.height,0);Graphics.Blit(old,rt);var previous=RenderTexture.active;RenderTexture.active=rt;target.ReadPixels(new Rect(0,0,old.width,old.height),0,0);target.Apply();pixels=target.GetPixels32();RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);}
        int painted=0;for(int y=0;y<old.height;y++)for(int x=0;x<old.width;x++){
            var world=new Vector3(((x+.5f)/old.width-.5f)*map.mapWidth+map.mapCenter.x,30,((y+.5f)/old.height-.5f)*map.mapWidth+map.mapCenter.y);
            if(floor.Raycast(new Ray(world,Vector3.down),out var hit,40)&&hit.point.y>5.15f){pixels[y*old.width+x]=hit.point.y<5.6f?new Color(.70f,.62f,.43f):new Color(.36f,.51f,.33f);painted++;}
        }
        target.SetPixels32(pixels);target.Apply();AssetDatabase.CreateAsset(target,Art+"/EastExpandedMinimap.asset");map.island=target;EditorUtility.SetDirty(map);File.AppendAllText(Report+"/EastBuild.txt","MinimapUpdatedPixels="+painted+"; giữ nguyên tâm, tỉ lệ và marker.\n");
    }
}
