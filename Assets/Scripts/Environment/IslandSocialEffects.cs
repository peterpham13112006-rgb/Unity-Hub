using UnityEngine;
using IslandLife;
using UnityEngine.Rendering;

public sealed class IslandSocialEffects:MonoBehaviour
{
 public IslandResidentSocial social;public GameObject deliveryPrefab;
 ParticleSystem sparks;Material material;Texture2D dot;TextMesh marker,reward;Transform parcel;
 float rewardAt;Vector3 rewardPosition;
 public int BurstCount {get;private set;}
 public int PoolCount=>sparks!=null?1:0;
 void Awake(){material=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")){renderQueue=3000};material.SetFloat("_Surface",1);material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);material.SetFloat("_ZWrite",0);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");dot=new Texture2D(24,24,TextureFormat.RGBA32,false);for(int y=0;y<24;y++)for(int x=0;x<24;x++){float r=new Vector2((x-11.5f)/11.5f,(y-11.5f)/11.5f).magnitude;dot.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-r),2)));}dot.Apply(false,true);material.SetTexture("_BaseMap",dot);
  var go=new GameObject("Phản hồi tương tác • pool chung");go.transform.SetParent(transform,false);sparks=go.AddComponent<ParticleSystem>();sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);var m=sparks.main;m.maxParticles=128;m.simulationSpace=ParticleSystemSimulationSpace.World;m.useUnscaledTime=true;var e=sparks.emission;e.enabled=false;var s=sparks.shape;s.enabled=false;go.GetComponent<ParticleSystemRenderer>().sharedMaterial=material;sparks.Play();
  marker=Text("Dấu mục tiêu công việc","!",new Color(1,.77f,.28f));reward=Text("Thưởng nổi dùng lại","",new Color(1,.84f,.40f));reward.gameObject.SetActive(false);
  if(deliveryPrefab!=null){parcel=Instantiate(deliveryPrefab,transform).transform;parcel.name="Kiện hàng nhiệm vụ • không collider";parcel.localScale*=.11f;foreach(var t in parcel.GetComponentsInChildren<Transform>())t.gameObject.layer=2;parcel.gameObject.SetActive(false);}
 }
 TextMesh Text(string name,string value,Color color){var go=new GameObject(name);go.transform.SetParent(transform,false);var t=go.AddComponent<TextMesh>();t.text=value;var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.font=font;go.GetComponent<MeshRenderer>().sharedMaterial=font.material;t.fontSize=48;t.characterSize=.013f;t.anchor=TextAnchor.MiddleCenter;t.color=color;return t;}
 void Burst(Vector3 p,Color color,int count){BurstCount++;for(int i=0;i<count;i++)sparks.Emit(new ParticleSystem.EmitParams{position=p,velocity=new Vector3(Random.Range(-.12f,.12f),Random.Range(.1f,.26f),Random.Range(-.12f,.12f)),startColor=color,startSize=.018f,startLifetime=.55f},1);}
 public void Farm(Vector3 p)=>Burst(p+Vector3.up*.03f,new Color(.45f,.59f,.22f,.8f),8);
 public void Water(Vector3 p){var sea=CoastalSeafaring.Active;if(sea!=null&&sea.TryFindFishingWater(p,out var water))p=water;Burst(p+Vector3.up*.035f,new Color(.60f,.85f,.91f,.7f),10);}
 public void Trade(Vector3 p)=>Burst(p,new Color(.96f,.74f,.26f,.8f),8);
 public void Reward(Vector3 p,int coins){Burst(p,new Color(1,.81f,.23f,.9f),18);rewardAt=Time.unscaledTime;rewardPosition=p;reward.text="+"+coins+" xu";reward.gameObject.SetActive(true);}
 void LateUpdate(){if(social==null)return;var target=social.Objective;bool shown=target!=null&&social.day.CareerPlaying;marker.gameObject.SetActive(shown);if(shown)marker.transform.position=target.position+Vector3.up*(.70f+Mathf.Sin(Time.unscaledTime*2.1f)*.025f);
  var camera=social.day.atmosphere.playerView;if(camera!=null){marker.transform.rotation=camera.transform.rotation;reward.transform.rotation=camera.transform.rotation;}
  if(reward.gameObject.activeSelf){float t=(Time.unscaledTime-rewardAt)/1.5f;reward.transform.position=rewardPosition+Vector3.up*t*.20f;reward.color=new Color(1,.84f,.40f,1-t);if(t>=1)reward.gameObject.SetActive(false);}
  if(parcel!=null){bool carrying=social.ActiveJob==IslandResidentSocial.Job.Delivery&&social.day.CareerPlaying;parcel.gameObject.SetActive(carrying);if(carrying){var p=social.day.notes.player;parcel.position=p.position+Vector3.up*.23f+p.right*.14f-p.forward*.035f;parcel.rotation=p.rotation;}}
 }
 void OnDestroy(){if(material!=null)Destroy(material);if(dot!=null)Destroy(dot);}
}




