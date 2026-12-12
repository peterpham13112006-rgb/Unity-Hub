using UnityEngine;

[DefaultExecutionOrder(125),DisallowMultipleComponent]
public sealed class IslandNPCExpression:MonoBehaviour
{
 public SkinnedMeshRenderer[] faces;public int seed;public Transform viewer;
 int[] indices;float nextBlink,blinkStart=-100;public int BlinkCount{get;private set;}
 void Start(){indices=new int[faces.Length];for(int i=0;i<faces.Length;i++){indices[i]=-1;var mesh=faces[i].sharedMesh;for(int j=0;j<mesh.blendShapeCount;j++)if(mesh.GetBlendShapeName(j).EndsWith("Blink"))indices[i]=j;}nextBlink=Time.time+1.1f+Mathf.Repeat(seed*.618034f,3.7f);}
 void LateUpdate(){if(Time.deltaTime<=0||indices==null)return;bool near=viewer==null||(viewer.position-transform.position).sqrMagnitude<36;if(!near)return;if(Time.time>=nextBlink){blinkStart=Time.time;nextBlink=Time.time+2.8f+Mathf.Repeat(seed*.213f+Time.time*.17f,3.1f);BlinkCount++;}float t=(Time.time-blinkStart)/.18f;float weight=t<0||t>1?0:Mathf.Sin(t*Mathf.PI)*100;for(int i=0;i<faces.Length;i++)if(faces[i]!=null&&indices[i]>=0)faces[i].SetBlendShapeWeight(indices[i],weight);}
 void OnDisable(){if(indices==null)return;for(int i=0;i<faces.Length;i++)if(faces[i]!=null&&indices[i]>=0)faces[i].SetBlendShapeWeight(indices[i],0);}
}
