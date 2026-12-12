using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Explicit scene integration only. Existing text/collider references stay alive for quest scripts.
public static class IslandSignageDesign
{
 const string Name="Biển chỉ dẫn • gỗ biển và mái đá";
 static string folder;static int meshId;
 static Material oak,dark,iron,rope,slate;
 static readonly List<Vector3> vertices=new();static readonly List<Vector2> uv=new();static readonly List<int> indices=new();
 static Transform Node(Transform p,string n){var t=new GameObject(n).transform;t.SetParent(p,false);return t;}
 static Material Load(string p){var m=AssetDatabase.LoadAssetAtPath<Material>(p);if(m==null)throw new Exception("Missing sign material "+p);return m;}
 static string SourceText(IslandSignDesign.Entry[] entries,TextMesh text){var e=entries?.FirstOrDefault(v=>v.labels.Contains(text));if(e==null||e.original==null||e.preserveContent)return text.text;int i=Array.IndexOf(e.labels,text);return i==e.canonical?string.Join("\n",e.original.Where(v=>!string.IsNullOrWhiteSpace(v))):e.original[Mathf.Clamp(i,0,e.original.Length-1)];}
 static void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){int j=vertices.Count;vertices.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1)});indices.AddRange(new[]{j,j+1,j+2,j,j+2,j+3});}
 static void Begin(){vertices.Clear();uv.Clear();indices.Clear();}
 static Transform Mesh(Transform parent,string name,Material material){var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,folder+"/Sign-"+(meshId++)+".asset");var t=Node(parent,name);t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;t.gameObject.isStatic=true;return t;}
 static Transform Panel(Transform parent,string n,Vector3 position,Vector3 size,Material material,float bevel=.008f)
 {
  Begin();float x=size.x*.5f,y=size.y*.5f,z=size.z*.5f;float b=Mathf.Min(bevel,Mathf.Min(x,y)*.28f);var outline=new[]{new Vector2(-x+b,-y),new Vector2(x-b,-y),new Vector2(x,-y+b),new Vector2(x,y-b),new Vector2(x-b,y),new Vector2(-x+b,y),new Vector2(-x,y-b),new Vector2(-x,-y+b)};
  for(int face=-1;face<=1;face+=2)for(int i=0;i<8;i++){int next=(i+1)%8;var a=new Vector3(outline[i].x,outline[i].y,face*z);var c=new Vector3(outline[next].x,outline[next].y,face*z);int j=vertices.Count;vertices.AddRange(face<0?new[]{Vector3.back*z,c,a}:new[]{Vector3.forward*z,a,c});uv.AddRange(new[]{new Vector2(.5f,.5f),new Vector2(outline[next].x/size.x+.5f,outline[next].y/size.y+.5f),new Vector2(outline[i].x/size.x+.5f,outline[i].y/size.y+.5f)});indices.AddRange(new[]{j,j+1,j+2});}
  for(int i=0;i<8;i++){var a=outline[i];var c=outline[(i+1)%8];Quad(new Vector3(a.x,a.y,-z),new Vector3(c.x,c.y,-z),new Vector3(c.x,c.y,z),new Vector3(a.x,a.y,z));}
  var t=Mesh(parent,n,material);t.localPosition=position;return t;
 }
 static void Post(Transform parent,Vector3 bottom,Vector3 top,float width)
 {
  Begin();float height=top.y-bottom.y;for(int i=0;i<8;i++){float a=i*Mathf.PI/4,b=(i+1)*Mathf.PI/4;Vector3 A(float angle,float y,float r)=>new Vector3(Mathf.Cos(angle)*r,y,Mathf.Sin(angle)*r);Quad(A(b,0,width*.52f),A(a,0,width*.52f),A(a,height,width*.43f),A(b,height,width*.43f));}
  var t=Mesh(parent,"Cột gỗ vát tám cạnh",dark);t.position=bottom;
  for(int s=0;s<2;s++)Panel(t,"Đai sắt ôm chân cột",new Vector3(0,.05f+s*.065f,0),new Vector3(width*1.04f,.016f,width*1.04f),iron,.002f);
  Panel(t,"Chóp chống đọng nước",new Vector3(0,height+.012f,0),new Vector3(width*1.12f,.026f,width*1.12f),dark,.007f);
 }
 static void Canopy(Transform parent,float w,float h,float d)
 {
  float depth=Mathf.Max(.15f,d*1.5f),rise=Mathf.Clamp(h*.18f,.035f,.075f),top=h*.5f+rise+.038f;
  for(int side=-1;side<=1;side+=2){int count=Mathf.Clamp(Mathf.CeilToInt(w/.17f),3,16);for(int i=0;i<count;i++){float x=-w*.56f+(i+.5f)*w*1.12f/count;var tile=Panel(parent,"Phiến đá mái che",new Vector3(x,top-rise*.5f,side*depth*.25f),new Vector3(w*1.12f/count-.002f,.018f,depth*.56f),slate,.005f);tile.localRotation=Quaternion.Euler(side*24,0,0);}}
  Panel(parent,"Sống mái gỗ",new Vector3(0,top+.012f,0),new Vector3(w*1.14f,.032f,.032f),dark,.006f);
 }
 public static Transform Build(string outputFolder)
 {
  if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Build signs outside Play Mode.");if(GameObject.Find(Name)!=null)throw new InvalidOperationException("Sign redesign already installed.");
  var record=Object.FindAnyObjectByType<IslandAgedWorldRecord>();if(record==null||record.boards==null)throw new InvalidOperationException("Missing existing sign records.");
  folder=outputFolder+"/SignsMeshes";Directory.CreateDirectory(folder);AssetDatabase.Refresh();meshId=0;
  oak=Load("Assets/IslandLifeFinal/AgedWorld/Materials/Sign-Oak.mat");dark=Load("Assets/IslandLifeFinal/AgedWorld/Materials/Sign-Frame.mat");iron=Load("Assets/IslandLifeFinal/AgedWorld/Materials/Sign-Iron.mat");rope=Load("Assets/IslandLifeFinal/AgedWorld/Materials/Sign-Hemp.mat");
  slate=AssetDatabase.LoadAssetAtPath<Material>("Assets/IslandLifeFinal/JapaneseIsland/Materials/JI_Roof_Slate_1.mat")??dark;
  var root=new GameObject(Name).transform;Undo.RegisterCreatedObjectUndo(root.gameObject,"Redesign island signs");var layout=record.GetComponent<IslandSignDesign>();if(layout!=null){Undo.RecordObject(layout,"Preserve sign label layout");layout.enabled=false;}
  var supports=new HashSet<MeshRenderer>();var labels=new HashSet<TextMesh>();var lines=new List<string>();int count=0;
  foreach(var board in record.boards){if(board.filter==null||!board.filter.gameObject.activeInHierarchy)continue;var r=board.filter.GetComponent<MeshRenderer>();if(r==null||!r.enabled)continue;var source=board.filter.transform;float w=source.TransformVector(Vector3.right).magnitude,h=source.TransformVector(Vector3.up).magnitude,d=source.TransformVector(Vector3.forward).magnitude;
   if(w<.15f||h<.08f||w>4||h>1.2f)continue;
   var assembly=Node(root,"Biển gỗ thủ công • "+source.parent.name);assembly.SetPositionAndRotation(source.position,source.rotation);
   Panel(assembly,"Lưng bảng liền gỗ",Vector3.zero,new Vector3(w,h,d*.62f),dark,.012f);
   for(int i=0;i<4;i++){float ph=h*.84f/4;var t=Panel(assembly,"Ván gỗ biển • "+i,new Vector3(0,-h*.42f+(i+.5f)*ph,0),new Vector3(w*.94f,ph-.004f,d*.88f),oak,.008f);t.localRotation=Quaternion.Euler(0,(i%2==0?1:-1)*.45f,0);}
   for(int side=-1;side<=1;side+=2){Panel(assembly,"Nẹp dọc cạnh bảng",new Vector3(side*w*.475f,0,0),new Vector3(Mathf.Clamp(w*.022f,.016f,.035f),h*.96f,d*1.04f),dark,.004f);foreach(int face in new[]{-1,1})for(int row=-1;row<=1;row+=2)Panel(assembly,"Đinh sắt tán chìm",new Vector3(side*w*.451f,row*h*.33f,face*d*.55f),new Vector3(.009f,.009f,.004f),iron,.002f);}
   Canopy(assembly,w,h,d);
   var entries=layout?.entries?.Where(e=>e.board==source).ToArray();var texts=entries!=null&&entries.Length>0?entries.SelectMany(e=>e.labels).Distinct().Where(t=>t!=null).ToArray():source.parent.GetComponentsInChildren<TextMesh>(true).Where(t=>{var p=source.InverseTransformPoint(t.transform.position);return Mathf.Abs(p.x)<.80f&&Mathf.Abs(p.y)<1&&Mathf.Abs(p.z)<1.1f;}).ToArray();
   texts=texts.Where(t=>!labels.Contains(t)&&t.GetComponent<MeshRenderer>().enabled).OrderByDescending(t=>t.transform.position.y).ToArray();
   for(int i=0;i<texts.Length;i++){var text=texts[i];labels.Add(text);Undo.RecordObject(text,"Refine existing sign lettering");Undo.RecordObject(text.transform,"Fit existing sign lettering");string original=SourceText(entries,text);string plain=Regex.Replace(original,"<.*?>","");bool multiline=texts.Length==1&&plain.Contains("\n");text.richText=true;text.fontSize=80;text.fontStyle=FontStyle.Normal;text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;text.color=new Color(.96f,.91f,.76f);text.text=multiline?"<b>"+plain.Split('\n')[0]+"</b>\n<size=53><color=#D8C9A7>"+string.Join(" · ",plain.Split('\n').Skip(1))+"</color></size>":(i==0?"<b>"+plain+"</b>":plain);
    float side=Mathf.Sign(source.InverseTransformPoint(text.transform.position).z);if(side==0)side=-1;float y=texts.Length==1?0:(.5f-(i+.5f)/texts.Length)*h*.75f;text.transform.position=assembly.TransformPoint(new Vector3(0,y,side*d*.565f));text.font.RequestCharactersInTexture(plain,80,FontStyle.Normal);text.font.RequestCharactersInTexture(plain,80,FontStyle.Bold);
    var bounds=text.GetComponent<Renderer>().localBounds;float tw=bounds.size.x*text.transform.TransformVector(Vector3.right).magnitude,th=bounds.size.y*text.transform.TransformVector(Vector3.up).magnitude;float fit=Mathf.Min(w*.83f/Mathf.Max(.00001f,tw),h*.69f/texts.Length/Mathf.Max(.00001f,th));text.transform.localScale*=Mathf.Clamp(fit,.03f,10f);EditorUtility.SetDirty(text);EditorUtility.SetDirty(text.transform);
   }
   Undo.RecordObject(r,"Hide prior sign geometry");r.enabled=false;EditorUtility.SetDirty(r);
   foreach(var post in source.parent.GetComponentsInChildren<MeshRenderer>(true).Where(p=>new[]{"Cọc","Cọc biển","Cọc bảng","Wood post"}.Contains(p.name)&&p.enabled)){if(!supports.Add(post))continue;var b=post.bounds;Post(root,new Vector3(b.center.x,b.min.y,b.center.z),new Vector3(b.center.x,Mathf.Min(b.max.y,source.position.y-h*.30f),b.center.z),Mathf.Clamp(Mathf.Min(b.size.x,b.size.z),.055f,.13f));Undo.RecordObject(post,"Hide prior support geometry");post.enabled=false;EditorUtility.SetDirty(post);}
   lines.Add(source.parent.name+" | "+w.ToString("F2")+"×"+h.ToString("F2")+" | text handles preserved="+texts.Length);count++;
  }
  int flags=Flags(root);lines.Insert(0,"Redesigned boards="+count+"; tapered posts="+supports.Count+"; existing text references="+labels.Count+"; cloth pennants="+flags+". Original positions, colliders and gameplay components preserved. Source board meshes and prior layout remain in scene for rollback; no added colliders.");Directory.CreateDirectory("SketchfabReports/JapaneseIsland");File.WriteAllLines("SketchfabReports/JapaneseIsland/SignageDesign.txt",lines);return root;
 }
 static int Flags(Transform root)
 {
  var flags=Object.FindObjectsByType<MeshRenderer>().Where(r=>r.name=="Cờ chợ"&&r.enabled).OrderBy(r=>r.transform.localPosition.x).ToArray();if(flags.Length==0)return 0;
  foreach(var old in flags){float w=old.transform.TransformVector(Vector3.right).magnitude,h=old.transform.TransformVector(Vector3.up).magnitude;Begin();const int cols=7,rows=9;for(int y=0;y<rows;y++)for(int x=0;x<cols;x++){float u=x/(float)(cols-1),v=y/(float)(rows-1);vertices.Add(new Vector3((u-.5f)*w,(.5f-v)*h,Mathf.Sin(u*7+v*4)*.022f*v));uv.Add(new Vector2(u,1-v));}for(int y=0;y<rows-1;y++)for(int x=0;x<cols-1;x++){int j=y*cols+x;indices.AddRange(new[]{j,j+cols,j+1,j+1,j+cols,j+cols+1});}int back=vertices.Count;var frontVertices=vertices.ToArray();var frontUV=uv.ToArray();var frontIndices=indices.ToArray();vertices.AddRange(frontVertices);uv.AddRange(frontUV);for(int j=0;j<frontIndices.Length;j+=3)indices.AddRange(new[]{frontIndices[j]+back,frontIndices[j+2]+back,frontIndices[j+1]+back});
   var flag=Mesh(root,"Cờ vải chợ • nếp gấp mềm",old.sharedMaterial);flag.SetPositionAndRotation(old.transform.position,old.transform.rotation);Undo.RecordObject(old,"Replace block pennants");old.enabled=false;EditorUtility.SetDirty(old);
  }
  var chain=Node(root,"Dây thừng chùng treo cờ").gameObject.AddComponent<LineRenderer>();chain.sharedMaterial=rope;chain.useWorldSpace=true;chain.widthMultiplier=.008f;chain.positionCount=48;chain.numCapVertices=3;chain.shadowCastingMode=ShadowCastingMode.Off;
  Vector3 a=flags[0].transform.TransformPoint(new Vector3(-.5f,.5f,0)),b=flags[flags.Length-1].transform.TransformPoint(new Vector3(.5f,.5f,0));for(int i=0;i<48;i++){float t=i/47f;var p=Vector3.Lerp(a,b,t);p.y-=Mathf.Sin(t*Mathf.PI)*.20f;chain.SetPosition(i,p);}return flags.Length;
 }
}
