using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static partial class IslandAgedWorldPass
{
 static Material SignWood(string name,Color tint,float age)
 {
  string path=Art+"/Materials/"+name+".mat";
  var material=AssetDatabase.LoadAssetAtPath<Material>(path);
  if(material==null){material=new Material(Shader.Find("IslandLife/Weathered Architecture")){name=name,enableInstancing=true};AssetDatabase.CreateAsset(material,path);}
  material.SetTexture("_DetailMap",AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath("SaltOak","Albedo")));
  material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath("SaltOak","Normal")));
  material.SetTexture("_MaskMap",AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath("SaltOak","Mask")));
  material.SetColor("_BaseColor",tint);material.SetFloat("_HasSource",0);material.SetFloat("_Atlas",0);material.SetFloat("_Tiling",.85f);material.SetFloat("_Age",age);
  EditorUtility.SetDirty(material);return material;
 }
 static Material SignHardware(string name,bool rope)
 {
  string path=Art+"/Materials/"+name+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
  if(material==null){material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name,enableInstancing=true};AssetDatabase.CreateAsset(material,path);}
  material.SetColor("_BaseColor",rope?new Color(.58f,.46f,.29f):new Color(.12f,.14f,.13f));material.SetFloat("_Metallic",rope?0:.65f);material.SetFloat("_Smoothness",rope?.06f:.17f);
  if(rope){material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/IslandLifeFinal/SurvivalVisual/Textures/WornCanvas.png"));material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/IslandLifeFinal/SurvivalVisual/Textures/FabricNormal.png"));material.SetTextureScale("_BaseMap",new Vector2(12,3));}
  else material.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath("LimePlaster","Normal")));
  material.SetFloat("_BumpScale",.35f);material.EnableKeyword("_NORMALMAP");EditorUtility.SetDirty(material);return material;
 }
 static void DesignSigns()
 {
  var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
  if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty||!File.Exists(Report+"/RestSignsBackup.txt"))throw new Exception("Cần scene đã lưu và checkpoint bảng/tay nghỉ");
  var record=Object.FindAnyObjectByType<IslandAgedWorldRecord>();if(record==null)throw new Exception("Thiếu dữ liệu bảng");
  var mesh=BoardMesh();if(mesh.subMeshCount!=4)throw new Exception("Model bảng phải có bốn vật liệu");
  var palette=new Dictionary<string,Material>(StringComparer.OrdinalIgnoreCase){{"WeatheredOak",SignWood("Sign-Oak",new Color(1.34f,1.24f,1.10f),.36f)},{"DarkFrame",SignWood("Sign-Frame",new Color(.72f,.69f,.60f),.55f)},{"ForgedIron",SignHardware("Sign-Iron",false)},{"HempRope",SignHardware("Sign-Hemp",true)}};
  var source=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/Models/WeatheredSignBoard.fbx");
  var sourceMaterials=source.GetComponentInChildren<MeshRenderer>().sharedMaterials;
  var materials=sourceMaterials.Select(m=>palette.TryGetValue(m.name,out var found)?found:throw new Exception("Unknown board material "+m.name)).ToArray();
  File.WriteAllText(Report+"/SignsMaterialOrder.txt",string.Join(", ",sourceMaterials.Select(m=>m.name)));
  foreach(var board in record.boards){board.filter.sharedMesh=mesh;board.filter.GetComponent<Renderer>().sharedMaterials=materials;EditorUtility.SetDirty(board.filter);}
  var layout=record.GetComponent<IslandSignDesign>();if(layout==null){
   layout=record.gameObject.AddComponent<IslandSignDesign>();var entries=new List<IslandSignDesign.Entry>();
   foreach(var board in record.boards){
    var t=board.filter.transform;
    var labels=t.parent.GetComponentsInChildren<TextMesh>(true).Where(text=>{var p=t.InverseTransformPoint(text.transform.position);return Mathf.Abs(p.x)<.70f&&Mathf.Abs(p.y)<.85f&&Mathf.Abs(p.z)<1.1f;}).OrderByDescending(text=>t.InverseTransformPoint(text.transform.position).y).ToArray();
    for(int i=0;i<labels.Length;i++){
     var text=labels[i];entries.Add(new IslandSignDesign.Entry{board=t,labels=new[]{text},original=new[]{text.text},positions=new[]{text.transform.position},scales=new[]{text.transform.localScale},sizes=new[]{text.fontSize},characterSizes=new[]{text.characterSize},canonical=0,preserveContent=labels.Length>1,offsetY=labels.Length==1?-.055f:.17f-i*.32f,maxHeight=labels.Length==1?.67f:.29f});
    }
   }
   layout.entries=entries.ToArray();
  }
  layout.Apply();layout.Fit();EditorUtility.SetDirty(layout);
  if(layout.supports==null){
   var supports=new List<IslandSignDesign.Support>();var seen=new HashSet<MeshFilter>();
   foreach(var board in record.boards)foreach(var r in board.filter.transform.parent.GetComponentsInChildren<MeshRenderer>(true)){
    if(!new[]{"Cọc","Cọc biển","Cọc bảng","Wood post"}.Contains(r.name))continue;
    var filter=r.GetComponent<MeshFilter>();if(filter==null||filter.sharedMesh==null||!seen.Add(filter))continue;
    float top=board.filter.GetComponent<Renderer>().bounds.min.y+.008f;
    if(top<=r.bounds.min.y+.1f||r.bounds.max.y<=top)continue;
    supports.Add(new IslandSignDesign.Support{filter=filter,original=filter.sharedMesh});
    string path=Art+"/Meshes/SignSupport-"+supports.Count+".asset";
    var clipped=Object.Instantiate(filter.sharedMesh);clipped.name="SignSupport-"+supports.Count;
    var vertices=clipped.vertices;
    for(int i=0;i<vertices.Length;i++){var p=filter.transform.TransformPoint(vertices[i]);p.y=Mathf.Min(p.y,top);vertices[i]=filter.transform.InverseTransformPoint(p);}
    clipped.vertices=vertices;clipped.RecalculateBounds();clipped.RecalculateNormals();
    var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(existing!=null){EditorUtility.CopySerialized(clipped,existing);Object.DestroyImmediate(clipped);clipped=existing;}else AssetDatabase.CreateAsset(clipped,path);
    filter.sharedMesh=clipped;EditorUtility.SetDirty(filter);
   }
   layout.supports=supports.ToArray();EditorUtility.SetDirty(layout);
  }
  var depth=record.GetComponent<IslandWorldTextDepth>();if(depth==null)depth=record.gameObject.AddComponent<IslandWorldTextDepth>();
  depth.paintShader=AssetDatabase.LoadAssetAtPath<Shader>(Art+"/WorldLabelPaint.shader");if(depth.paintShader==null)throw new Exception("Thiếu shader chữ có chiều sâu");EditorUtility.SetDirty(depth);
  AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
  File.WriteAllText(Report+"/SignsDesign.txt","21 existing signs: four framed planks, iron straps/rivets, hemp loops; shared four materials. Labels have title/subtitle hierarchy, fitted bounds, physical depth/lighting. Existing positions, collider and interaction transforms retained.\n");
 }
}
