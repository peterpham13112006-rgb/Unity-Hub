using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using IslandLife;
using Object=UnityEngine.Object;

// Uses an opaque physical backing and separate front/back glyphs. No per-frame billboard logic.
[InitializeOnLoad] public static class IslandRegionalSignRepair
{
    public const string Report="SketchfabReports/IslandTransitFix";
    const string Materials="Assets/IslandLifeFinal/JapaneseIsland/Materials/";
    static IslandRegionalSignRepair(){EditorApplication.update+=Poll;}
    static void Poll()
    {
        var request=Report+"/SignAction.request";
        if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
        var action=File.ReadAllText(request).Trim();File.Delete(request);
        try{if(action=="Inspect")Inspect();else if(action=="Repair")Repair();else throw new InvalidOperationException(action);File.WriteAllText(Report+"/SignResult.txt",action+" OK "+DateTime.Now);}
        catch(Exception e){File.WriteAllText(Report+"/SignFailure.txt",e.ToString());Debug.LogException(e);}
    }
    static Material Mat(string name)=>AssetDatabase.LoadAssetAtPath<Material>(Materials+name+".mat")??throw new Exception("Missing existing sign material "+name);
    static Transform Node(Transform parent,string name){var t=new GameObject(name).transform;t.SetParent(parent,false);return t;}
    static void Box(Transform parent,string name,Vector3 p,Vector3 size,Material mat)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(parent,false);g.transform.localPosition=p;g.transform.localScale=size;Object.DestroyImmediate(g.GetComponent<Collider>());g.GetComponent<Renderer>().sharedMaterial=mat;g.isStatic=true;
    }
    static void Label(Transform face,string name,string value,float y,float height,float width,Color color)
    {
        var t=Node(face,name);t.localPosition=new Vector3(0,y,-.061f);
        var text=t.gameObject.AddComponent<TextMesh>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=80;text.characterSize=.1f;text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;text.fontStyle=name=="Phím tương tác"?FontStyle.Normal:FontStyle.Bold;text.text=value;text.color=color;
        text.font.RequestCharactersInTexture(value,text.fontSize,text.fontStyle);
        var r=t.GetComponent<MeshRenderer>();r.sharedMaterial=text.font.material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
        var b=r.localBounds;
        if(b.size.x<=.00001f||b.size.y<=.00001f)throw new Exception("Text mesh has no measurable glyph bounds: "+value);
        float scale=Mathf.Min(width/b.size.x,height/b.size.y);t.localScale=Vector3.one*scale;
        // Keep the visible glyph rectangle centered even for accented capitals with asymmetric bearings.
        t.localPosition-=new Vector3(b.center.x*scale,b.center.y*scale,0);
    }
    public static void Build(Transform sign,string title)
    {
        foreach(Transform child in sign.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
        var wood=Mat("JI_Wood_Cedar");var dark=Mat("JI_Wood_Dark");var trim=Mat("JI_Wood_Honey");var metal=Mat("JI_Metal");
        foreach(float x in new[]{-.355f,.355f})Box(sign,"Cột gỗ nguyên vị trí",new Vector3(x,.36f,0),new Vector3(.045f,.72f,.045f),dark);
        Box(sign,"Ván nền kín • chặn chữ mặt sau",new Vector3(0,.61f,0),new Vector3(.92f,.38f,.060f),dark);
        foreach(int side in new[]{-1,1})
        {
            for(int row=0;row<3;row++)Box(sign,"Ván gỗ có vân • "+side+" / "+row,new Vector3(0,.49f+row*.12f,side*.034f),new Vector3(.87f,.112f,.008f),row==1?wood:dark);
            foreach(float x in new[]{-.455f,.455f})Box(sign,"Nẹp dọc",new Vector3(x,.61f,side*.041f),new Vector3(.035f,.39f,.025f),trim);
            foreach(float y in new[]{.425f,.795f})Box(sign,"Nẹp ngang",new Vector3(0,y,side*.041f),new Vector3(.94f,.028f,.025f),trim);
            foreach(float x in new[]{-.415f,.415f})foreach(float y in new[]{.45f,.77f})Box(sign,"Đinh giữ biển",new Vector3(x,y,side*.057f),new Vector3(.016f,.016f,.008f),metal);
        }
        string[] parts=title.Split(new[]{'·'},2);string island=parts[0].Trim(),district=parts.Length>1?parts[1].Trim():"Bảng việc trên đảo";
        for(int side=0;side<2;side++)
        {
            var face=Node(sign,side==0?"Mặt trước • chữ đúng chiều":"Mặt sau • chữ đúng chiều");face.localRotation=Quaternion.Euler(0,side==0?0:180,0);
            Label(face,"Tên đảo",island,.725f,.070f,.80f,new Color(1,.92f,.70f));
            Label(face,"Tên khu",district,.615f,.062f,.80f,new Color(.96f,.91f,.78f));
            Label(face,"Phím tương tác","U nhận việc · F7 sổ hợp đồng",.510f,.043f,.80f,new Color(.92f,.87f,.73f));
        }
        var binder=sign.GetComponent<IslandReadableSign>();if(binder==null)binder=sign.gameObject.AddComponent<IslandReadableSign>();binder.labels=sign.GetComponentsInChildren<TextMesh>();binder.letteringShader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/IslandLifeUI/IslandBoardText.shader");if(binder.letteringShader==null)throw new Exception("Regional sign lettering shader missing");binder.Refresh();EditorUtility.SetDirty(binder);
        var lod=sign.GetComponent<LODGroup>();if(lod==null)lod=sign.gameObject.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(.012f,sign.GetComponentsInChildren<Renderer>())});lod.RecalculateBounds();
    }
    static IEnumerable<(IslandArchipelagoExpansion.District district,Transform sign)> Boards()
    {
        var expansion=Object.FindAnyObjectByType<IslandArchipelagoExpansion>();if(expansion==null)throw new Exception("Expansion missing");
        foreach(var d in expansion.districts){var sign=d.terrain.transform.parent.Cast<Transform>().FirstOrDefault(t=>t.name=="Bảng hợp đồng • U / F7");if(sign==null)throw new Exception("Missing board in "+d.name);yield return(d,sign);}
    }
    static void Inspect()
    {
        Directory.CreateDirectory(Report);var rows=new List<string>();int count=0;
        foreach(var item in Boards())
        {
            var sign=item.sign;rows.Add(item.district.name+" root="+sign.position+" yaw="+sign.eulerAngles+" scale="+sign.lossyScale+" distanceToCamp="+Vector3.Distance(sign.position,item.district.stations[0].position));
            foreach(var text in sign.GetComponentsInChildren<TextMesh>()){var r=text.GetComponent<MeshRenderer>();rows.Add(" text="+text.name+" value="+text.text.Replace("\n"," | ")+" localRot="+text.transform.localEulerAngles+" scale="+text.transform.localScale+" localBounds="+r.localBounds+" shader="+r.sharedMaterial.shader.name);}
            count++;
        }
        rows.Insert(0,"Boards="+count);File.WriteAllLines(Report+"/SignsInspect.txt",rows);
    }
    static void Repair()
    {
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.path!="Assets/Scenes/IslandLifeFinal.unity"||scene.isDirty)throw new Exception("Need clean main scene");
        Directory.CreateDirectory(Report);string backup="Backups/RegionalSigns-"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(backup);File.Copy(scene.path,backup+"/IslandLifeFinal.unity");var rows=new List<string>{"Backup="+Path.GetFullPath(backup)};
        try
        {
            foreach(var item in Boards())
            {
                var sign=item.sign;var p=sign.position;var q=sign.rotation;var scale=sign.localScale;var oldColliders=sign.GetComponentsInChildren<Collider>();if(oldColliders.Length!=0)throw new Exception("Unexpected physical collider on board "+item.district.name);
                if(item.district.name.Contains("Rừng")){Photo(sign,"Sign-before-front",false);Photo(sign,"Sign-before-back",true);}
                var camp=item.district.stations[0].position;var direction=Vector3.ProjectOnPlane(item.district.originalLanding-camp,Vector3.up).normalized;sign.SetPositionAndRotation(camp+direction*.55f,Quaternion.LookRotation(-direction));Build(sign,item.district.name);if(sign.localScale!=scale||sign.GetComponentsInChildren<Collider>().Length!=0)throw new Exception("Board scale/physics changed");
                var labels=sign.GetComponentsInChildren<TextMesh>();if(labels.Length!=6)throw new Exception("Expected three labels per face");
                foreach(var text in labels){var b=text.GetComponent<MeshRenderer>().localBounds;var s=text.transform.localScale;if(b.size.x*s.x>.805f||b.size.y*s.y>.075f||s.x<=0)throw new Exception("Unfitted label "+text.name);}
                if(item.district.name.Contains("Rừng")){Photo(sign,"Sign-after-front",false);Photo(sign,"Sign-after-back",true);}
                EditorUtility.SetDirty(sign);rows.Add(item.district.name+" two faces, opaque backing, six fitted labels; root "+p+" -> "+sign.position+"; camp distance "+Vector3.Distance(p,camp).ToString("F2")+" -> "+Vector3.Distance(sign.position,camp).ToString("F2")+"m; scale and physics unchanged");
            }
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllLines(Report+"/Signs.txt",rows);Inspect();
        }
        catch{EditorSceneManager.OpenScene(scene.path);throw;}
    }
    static void Photo(Transform sign,string name,bool back)
    {
        var target=sign.TransformPoint(new Vector3(0,.61f,0));var eye=target+sign.forward*(back?1.65f:-1.65f)+Vector3.up*.05f;
        var node=new GameObject("QA transient sign camera"){hideFlags=HideFlags.HideAndDontSave};var camera=node.AddComponent<Camera>();camera.nearClipPlane=.01f;camera.farClipPlane=100;camera.fieldOfView=40;camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));camera.allowHDR=false;
        var rt=RenderTexture.GetTemporary(1024,640,24);var prior=RenderTexture.active;
        try{camera.targetTexture=rt;RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=rt});RenderTexture.active=rt;var pixels=new Texture2D(1024,640,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,1024,640),0,0);pixels.Apply();File.WriteAllBytes(Report+"/"+name+".png",pixels.EncodeToPNG());Object.DestroyImmediate(pixels);}
        finally{RenderTexture.active=prior;camera.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(node);}
    }
}
