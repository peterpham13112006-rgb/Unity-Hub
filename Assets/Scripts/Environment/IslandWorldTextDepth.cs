using System.Collections.Generic;
using UnityEngine;

// World labels respect scene depth; OnGUI/Canvas text is unaffected.
public sealed class IslandWorldTextDepth:MonoBehaviour
{
 public Shader paintShader;
 readonly Dictionary<Font,Material> materials=new();float nextScan;
 void OnEnable(){Font.textureRebuilt+=Rebuilt;}
 void Start(){Scan();}
 void Update(){if(Time.unscaledTime>=nextScan){nextScan=Time.unscaledTime+1;Scan();}}
 void Rebuilt(Font font){if(materials.TryGetValue(font,out var m)&&m!=null)m.mainTexture=font.material.mainTexture;}
 void Scan(){
  if(paintShader==null||!paintShader.isSupported)return;
  foreach(var text in FindObjectsByType<TextMesh>(FindObjectsInactive.Include)){
   if(text.font==null||text.GetComponentInParent<IslandReadableSign>()!=null)continue;
   if(!materials.TryGetValue(text.font,out var m)){m=new Material(paintShader){name="Chữ thế giới • kiểm tra chiều sâu",hideFlags=HideFlags.HideAndDontSave};materials[text.font]=m;}
   m.mainTexture=text.font.material.mainTexture;var renderer=text.GetComponent<MeshRenderer>();if(renderer!=null&&renderer.sharedMaterial!=m)renderer.sharedMaterial=m;
  }
 }
 void OnDisable(){Font.textureRebuilt-=Rebuilt;}
 void OnDestroy(){foreach(var m in materials.Values)if(m!=null)Destroy(m);}
}
