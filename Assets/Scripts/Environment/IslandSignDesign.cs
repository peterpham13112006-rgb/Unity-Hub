using System;
using System.Collections;
using UnityEngine;

public sealed class IslandSignDesign:MonoBehaviour
{
 [Serializable] public sealed class Entry
 {
  public Transform board;public TextMesh[] labels;public string[] original;
  public Vector3[] positions,scales;public int[] sizes;public float[] characterSizes;
  public int canonical;
  public bool preserveContent;public float offsetY=-.055f,maxHeight=.67f;
 }
 public Entry[] entries;
 [Serializable] public sealed class Support {public MeshFilter filter;public Mesh original;}
 public Support[] supports;
 IEnumerator Start(){Apply();yield return null;Fit();yield return null;Fit();}
 public void Apply()
 {
  if(entries==null)return;
  foreach(var e in entries){
   if(e.board==null||e.labels.Length==0)continue;
   var text=e.labels[e.canonical];string original=e.original[e.canonical];string[] lines=original.Split('\n');
   string subtitle=lines.Length>1?string.Join(" · ",lines,1,lines.Length-1):"";
   for(int i=0;i<e.labels.Length;i++)if(i!=e.canonical&&!string.IsNullOrWhiteSpace(e.original[i])){
    if(subtitle.Length>0)subtitle+=" · ";subtitle+=e.original[i].Replace("\n"," · ");
    e.labels[i].GetComponent<Renderer>().enabled=false;
   }
   text.fontSize=72;text.richText=!e.preserveContent;text.fontStyle=e.preserveContent?FontStyle.Bold:FontStyle.Normal;
   if(!e.preserveContent)text.text="<b>"+lines[0]+"</b>"+(subtitle.Length>0?"\n<size=48><color=#D4C39E>"+subtitle+"</color></size>":"");
   text.color=new Color(.94f,.87f,.70f);text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;
   text.characterSize=e.characterSizes[e.canonical]*.85f;text.transform.localScale=e.scales[e.canonical];
   float face=Mathf.Sign(e.board.InverseTransformPoint(e.positions[e.canonical]).z);if(face==0)face=-1;
   text.transform.position=e.board.TransformPoint(new Vector3(0,e.offsetY,face*.545f));
   text.font.RequestCharactersInTexture(lines[0]+subtitle,72,FontStyle.Bold);
   if(subtitle.Length>0)text.font.RequestCharactersInTexture(subtitle,48,FontStyle.Normal);
  }
 }
 public void Fit()
 {
  if(entries==null)return;
  foreach(var e in entries){
   var text=e.labels[e.canonical];if(text==null)continue;
   text.transform.localScale=e.scales[e.canonical];
   var b=text.GetComponent<Renderer>().localBounds;
   float width=b.size.x*text.transform.TransformVector(Vector3.right).magnitude;
   float height=b.size.y*text.transform.TransformVector(Vector3.up).magnitude;
   float maxWidth=e.board.TransformVector(Vector3.right).magnitude*.76f;
   float maxHeight=e.board.TransformVector(Vector3.up).magnitude*e.maxHeight;
   float scale=Mathf.Min(1,Mathf.Min(maxWidth/Mathf.Max(.0001f,width),maxHeight/Mathf.Max(.0001f,height)));
   text.transform.localScale*=scale;
  }
 }
}
