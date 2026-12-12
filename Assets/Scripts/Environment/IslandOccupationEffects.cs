using UnityEngine;
using IslandLife;
using FloatingIslandDefense.Residents;
using UnityEngine.Rendering;

public sealed class IslandOccupationEffects : MonoBehaviour
{
 public IssumResident[] residents;
 public Transform viewer;
 IssumResidentSimulation simulation;SurvivalWetness wet;
 public int RestockedBatches {get;private set;}
 public bool Restock(IssumResident seller){if(simulation==null||simulation.millGoods<=0||seller.stock>0)return false;simulation.millGoods--;seller.stock+=4;RestockedBatches++;return true;}
 Vector3[] previous;float[] distance;ParticleSystem particles;Material material;Texture2D dot;
 public int Bursts {get;private set;}
 public int WalkingBursts {get;private set;}
 public int PoolCount=>particles!=null?1:0;
 void Awake(){simulation=FindAnyObjectByType<IssumResidentSimulation>();wet=FindAnyObjectByType<SurvivalWetness>();previous=new Vector3[residents.Length];distance=new float[residents.Length];for(int i=0;i<residents.Length;i++)previous[i]=residents[i].transform.position;
  dot=new Texture2D(24,24,TextureFormat.RGBA32,false);for(int y=0;y<24;y++)for(int x=0;x<24;x++){float r=new Vector2((x-11.5f)/11.5f,(y-11.5f)/11.5f).magnitude;dot.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-r),2)));}dot.Apply(false,true);
  material=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")){renderQueue=3000};material.SetTexture("_BaseMap",dot);material.SetFloat("_Surface",1);material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);material.SetFloat("_ZWrite",0);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
  var go=new GameObject("Hạt nghề nghiệp • pool chung");go.transform.SetParent(transform,false);particles=go.AddComponent<ParticleSystem>();particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);var m=particles.main;m.maxParticles=384;m.startLifetime=.35f;m.simulationSpace=ParticleSystemSimulationSpace.World;m.gravityModifier=.4f;var e=particles.emission;e.enabled=false;var sh=particles.shape;sh.enabled=false;var renderer=particles.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;particles.Play();
 }
 public IssumResident CustomerNear(IssumResident seller){foreach(var r in residents)if(r!=seller&&r.isActiveAndEnabled&&r.job!=ResidentJob.Merchant&&(r.transform.position-seller.transform.position).sqrMagnitude<.65f*.65f)return r;return null;}
 void Update(){if(Time.deltaTime<=0)return;for(int i=0;i<residents.Length;i++){var r=residents[i];Vector3 at=r.transform.position;float step=Vector3.ProjectOnPlane(at-previous[i],Vector3.up).magnitude;previous[i]=at;if(!r.isActiveAndEnabled||r.state!=ResidentState.Walking||step>.7f){distance[i]=0;continue;}distance[i]+=step;if(distance[i]<.24f)continue;distance[i]=0;if(viewer==null||(viewer.position-at).sqrMagnitude>64)continue;if(Physics.Raycast(at+Vector3.up*.12f,Vector3.down,out var hit,.25f,~(1<<4),QueryTriggerInteraction.Ignore)&&hit.normal.y>.7f){bool water=false;Vector3 contact=hit.point;if(wet!=null&&wet.wetness>.2f){for(int k=0;k<Mathf.Min(wet.puddles.Length,wet.radii.Length);k++){var q=wet.puddles[k];var radius=wet.radii[k];if(Mathf.Abs(q.y-contact.y)<.13f&&new Vector2((q.x-contact.x)/radius.x,(q.z-contact.z)/radius.y).sqrMagnitude<1){water=true;contact.y=q.y;break;}}}if(water||wet==null||wet.wetness<.65f)Burst(contact,water,2);WalkingBursts++;}}}
 public void Burst(Vector3 p,bool water,int count){if(particles==null||viewer==null||(p-viewer.position).sqrMagnitude>144)return;Bursts++;for(int i=0;i<count;i++)particles.Emit(new ParticleSystem.EmitParams{position=p+Vector3.up*.015f,velocity=new Vector3(Random.Range(-.05f,.05f),Random.Range(.10f,.21f),Random.Range(-.05f,.05f)),startColor=water?new Color(.65f,.83f,.88f,.55f):new Color(.48f,.36f,.20f,.22f),startSize=water?.014f:.028f,startLifetime=.25f},1);}
 void OnDestroy(){if(material!=null)Destroy(material);if(dot!=null)Destroy(dot);}
}

