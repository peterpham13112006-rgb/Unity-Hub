using System.Collections.Generic;
using UnityEngine;
using IslandLife;

namespace IslandSurvival.Player
{
 [DefaultExecutionOrder(120), DisallowMultipleComponent]
 public sealed class IslandFirstPersonArms:MonoBehaviour
 {
  public enum Tool {None,Hoe,Rod}
  public PlayerController player;public UnityEngine.Camera view;public Transform heldTool;
  public Transform leftArm,leftElbow,leftHand,rightArm,rightElbow,rightHand;
  public Transform hoe,fishingRod,rodTip,shoreBobber;public LineRenderer shoreLine;public FirstDay day;
  public float hoeLength=.32f,rodLength=.47f;
  public Bounds[] visualObstacles=System.Array.Empty<Bounds>();
  public float Retraction {get;private set;} public int PoseFrames {get;private set;}
  public Tool VisibleTool {get;private set;} public bool ToolVisible {get;private set;}
  public int BlockedFrames {get;private set;}public int GripFrames {get;private set;}
  public bool HandsShown {get;private set;}public float MovementPresentation=>moveBlend;
  public float LeftGripError {get;private set;}public float RightGripError {get;private set;}
  public Vector3 RodTip=>rodTip!=null?rodTip.position:rightHand.position;
  public Vector3 ToolBase {get;private set;}public Vector3 ToolEnd {get;private set;}
  Quaternion la,le,lh,ra,re,rh;
  readonly RaycastHit[] hits=new RaycastHit[24];readonly Collider[] overlaps=new Collider[32];
  readonly List<Transform> fingers=new();readonly List<Quaternion> fingerRest=new();
  readonly Dictionary<string,Transform> bones=new();SkinnedMeshRenderer[] skins;
  float moveBlend,equipBlend,shoulderBlend;Tool previousTool;Vector3 smoothOrigin,leftShoulder,rightShoulder;Quaternion smoothRotation;bool firstPose=true;IssumVillageCamera villageCamera;
  void Awake(){
   la=leftArm.localRotation;le=leftElbow.localRotation;lh=leftHand.localRotation;ra=rightArm.localRotation;re=rightElbow.localRotation;rh=rightHand.localRotation;
   leftShoulder=transform.InverseTransformPoint(leftArm.position);rightShoulder=transform.InverseTransformPoint(rightArm.position);
   skins=GetComponentsInChildren<SkinnedMeshRenderer>(true);
   foreach(var b in GetComponentsInChildren<Transform>(true)){bones[b.name]=b;if(b.name.StartsWith("Finger_")){fingers.Add(b);fingerRest.Add(b.localRotation);}}
   if(day==null)day=FindAnyObjectByType<FirstDay>();
   villageCamera=view.GetComponent<IssumVillageCamera>();
  }
  void OnEnable(){firstPose=true;}
  void Show(Transform t,bool on){if(t!=null&&t.gameObject.activeSelf!=on)t.gameObject.SetActive(on);}
  bool External(Collider c)=>c!=null&&!c.transform.IsChildOf(player.transform)&&c.gameObject.layer!=4&&!c.isTrigger;
  bool Blocked(Vector3 a,Vector3 b,float radius){
   int count=Physics.OverlapCapsuleNonAlloc(a,b,radius,overlaps,~(1<<4),QueryTriggerInteraction.Ignore);
   if(count==overlaps.Length)return true;
   for(int i=0;i<count;i++)if(External(overlaps[i]))return true;
   Vector3 eye=view.transform.position,delta=b-eye;
   count=Physics.SphereCastNonAlloc(eye,.005f,delta.normalized,hits,delta.magnitude,~(1<<4),QueryTriggerInteraction.Ignore);
   for(int i=0;i<count;i++)if(External(hits[i].collider))return true;
   foreach(var obstacle in visualObstacles){if(obstacle.SqrDistance(a)>(b-a).sqrMagnitude+radius*radius)continue;var bounds=obstacle;bounds.Expand(radius*2);if(bounds.Contains(a)||bounds.Contains(b)||bounds.IntersectRay(new Ray(a,(b-a).normalized),out float distance)&&distance<(b-a).magnitude)return true;}
   return false;
  }
  public bool CurrentToolClear()=>!ToolVisible||!Blocked(ToolBase,ToolEnd,VisibleTool==Tool.Hoe?.022f:.006f);
  void LateUpdate(){
   if(player==null||view==null)return;
   leftArm.localRotation=la;leftElbow.localRotation=le;leftHand.localRotation=lh;rightArm.localRotation=ra;rightElbow.localRotation=re;rightHand.localRotation=rh;
   for(int i=0;i<fingers.Count;i++)fingers[i].localRotation=fingerRest[i];
   var social=day!=null?day.careers:null;var sea=CoastalSeafaring.Active;Tool wanted=Tool.None;
   if(!player.IsSwimming&&social!=null){if(social.FarmToolReady&&hoe!=null)wanted=Tool.Hoe;else if(fishingRod!=null&&(social.FishingToolReady||sea!=null&&sea.IsBoarded))wanted=Tool.Rod;}
   if(wanted!=previousTool){equipBlend=0;firstPose=true;previousTool=wanted;}
   float dt=Time.deltaTime;equipBlend=Mathf.MoveTowards(equipBlend,1,dt*5);moveBlend=Mathf.MoveTowards(moveBlend,player.IsMoving?1:0,dt*5);
   shoulderBlend=Mathf.MoveTowards(shoulderBlend,wanted!=Tool.None?1:0,dt*6);
   leftArm.position=transform.TransformPoint(leftShoulder+new Vector3(.060f,.060f,.110f)*shoulderBlend);
   rightArm.position=transform.TransformPoint(rightShoulder+new Vector3(-.030f,.030f,.090f)*shoulderBlend);
   VisibleTool=wanted;Show(hoe,wanted==Tool.Hoe);Show(fishingRod,wanted==Tool.Rod);
   float obstruction=0;int count=Physics.SphereCastNonAlloc(view.transform.position,.025f,view.transform.forward,hits,.26f,~(1<<4),QueryTriggerInteraction.Ignore);
   for(int i=0;i<count;i++)if(External(hits[i].collider))obstruction=Mathf.Max(obstruction,Mathf.Clamp01((.22f-hits[i].distance)/.15f));
   Retraction=obstruction>Retraction?obstruction:Mathf.MoveTowards(Retraction,obstruction,Time.unscaledDeltaTime*3);
   bool safe=true;float t=Time.time,phase=t*(player.IsRunning?11:7);Transform tool=wanted==Tool.Hoe?hoe:fishingRod;
   if(wanted!=Tool.None){
    float farm=social.FarmActionActive?social.ActionFraction:0;
    float lift=farm<.27f?Mathf.SmoothStep(0,1,farm/.27f):farm<.62f?1-Mathf.SmoothStep(0,1,(farm-.27f)/.35f):0;
    float castAt=sea!=null&&sea.IsBoarded?sea.LastPlayerCastAt:social.LastCastAt,reelAt=sea!=null&&sea.IsBoarded?sea.LastPlayerReelAt:social.LastReelAt;
    float cast=t-castAt<.6f?Mathf.Sin(Mathf.Clamp01((t-castAt)/.6f)*Mathf.PI):0,reel=t-reelAt<.7f?Mathf.Sin(Mathf.Clamp01((t-reelAt)/.7f)*Mathf.PI):0;
    Vector3 origin=new Vector3(.045f,-.075f-.025f*(1-equipBlend),.20f)+new Vector3(Mathf.Sin(phase)*.003f,Mathf.Cos(phase*2)*.0025f,0)*moveBlend;
    Vector3 direction;
    if(wanted==Tool.Hoe){float down=social.FarmActionActive?Mathf.Sin(Mathf.Clamp01((farm-.25f)/.75f)*Mathf.PI):0;origin.y+=lift*.045f;origin.z-=lift*.025f;direction=new Vector3(-.15f,.72f+lift*.45f-down*1.45f,.70f+down*.12f).normalized;}
    else{origin.y+=cast*.025f+reel*.022f;origin.z-=cast*.04f+reel*.02f;direction=new Vector3(-.25f,.75f+cast*.5f+reel*.16f,.72f-cast*.28f).normalized;}
    Quaternion rotation=Quaternion.FromToRotation(Vector3.up,direction);float follow=1-Mathf.Exp(-dt*18);
    if(firstPose){smoothOrigin=origin;smoothRotation=rotation;}else{smoothOrigin=Vector3.Lerp(smoothOrigin,origin,follow);smoothRotation=Quaternion.Slerp(smoothRotation,rotation,follow);}
    float length=wanted==Tool.Hoe?hoeLength:rodLength;safe=false;
    // Retract immediately on collision; ease out only after there is room. Never draw a blocked tool.
    for(int attempt=0;attempt<7;attempt++){float back=Mathf.Max(Retraction,attempt/6f);tool.position=transform.TransformPoint(smoothOrigin+new Vector3(0,-back*.015f+attempt*.017f,-back*.085f));tool.rotation=transform.rotation*smoothRotation*Quaternion.Euler(-back*34,0,back*12);ToolBase=tool.position;ToolEnd=wanted==Tool.Rod&&rodTip!=null?rodTip.position:tool.position+tool.up*length;if(!Blocked(ToolBase,ToolEnd,wanted==Tool.Hoe?.022f:.006f)){safe=true;Retraction=Mathf.Max(Retraction,back);break;}}
    ToolVisible=safe;Show(tool,safe);if(!safe)BlockedFrames++;
    Vector3 rightTarget=tool.position+tool.up*.025f-view.transform.forward*.017f+view.transform.right*.009f;
    Vector3 leftTarget=tool.position+tool.up*.085f-view.transform.forward*.017f-view.transform.right*.012f;
    Aim(rightArm,rightElbow,rightHand,rightTarget,view.transform.right-view.transform.up*.7f);Aim(leftArm,leftElbow,leftHand,leftTarget,-view.transform.right-view.transform.up*.7f);
    LeftGripError=Vector3.Distance(leftHand.position,leftTarget);RightGripError=Vector3.Distance(rightHand.position,rightTarget);
    Grip(rightHand,"R",tool,.025f);Grip(leftHand,"L",tool,.085f);GripFrames++;
   }else{
    ToolVisible=false;
    for(int arm=0;arm<2;arm++){
     bool left=arm==0;float side=left?-1:1;float swim=player.IsSwimming?1:0;
     float p=swim>0?t*4.2f+(left?0:Mathf.PI):phase+(left?0:Mathf.PI);
     float swing=Mathf.Sin(p),run=player.IsRunning?1:0;
     // Empty hands hang below the view at rest. Alternating arm swings enter the lower corners only with actual movement.
     Vector3 local=new Vector3(side*(.14f-.018f*Retraction)+swing*.007f*moveBlend,
      -.25f+moveBlend*(.12f+run*.012f+swing*(.025f+run*.008f)),
      -.035f+moveBlend*(.18f+run*.012f+swing*.035f)-Retraction*.04f);
     if(swim>0)local=new Vector3(side*.115f,-.11f+Mathf.Sin(p)*.035f,.14f+Mathf.Cos(p)*.045f);
     float gesture=!left&&villageCamera!=null?villageCamera.HandActionAmount:0;
     local=Vector3.Lerp(local,new Vector3(.105f,-.07f,.17f),gesture);
     Aim(left?leftArm:rightArm,left?leftElbow:rightElbow,left?leftHand:rightHand,transform.TransformPoint(local),view.transform.right*side-view.transform.up*.8f);
     if(swim==0&&gesture<.02f)RelaxWrist(left?leftHand:rightHand,left?"L":"R",view.transform.TransformDirection(new Vector3(side*.08f,-.97f,.22f+swing*.08f)));
    }
    safe=!Blocked(leftElbow.position,leftHand.position,.018f)&&!Blocked(rightElbow.position,rightHand.position,.018f);
   }
   float action=villageCamera!=null?villageCamera.HandActionAmount:0;
   HandsShown=safe&&(wanted!=Tool.None||player.IsSwimming||moveBlend>.02f||action>.02f);
   foreach(var skin in skins)skin.enabled=HandsShown;
   if(heldTool!=null&&heldTool.gameObject.activeSelf){if(wanted==Tool.None){heldTool.position=rightHand.position;heldTool.rotation=view.transform.rotation*Quaternion.Euler(15,-12,12);}foreach(var r in heldTool.GetComponentsInChildren<Renderer>())r.enabled=safe&&wanted==Tool.None&&action>.04f;}
   FishingLine(social,sea,safe);firstPose=false;PoseFrames++;
  }
  void RelaxWrist(Transform wrist,string side,Vector3 direction){if(bones.TryGetValue("Finger_C_1_"+side,out var middle)){var from=middle.position-wrist.position;if(from.sqrMagnitude>.000001f)wrist.rotation=Quaternion.FromToRotation(from.normalized,direction.normalized)*wrist.rotation;}}
  void Grip(Transform wrist,string side,Transform tool,float along){
   if(!bones.TryGetValue("Finger_C_1_"+side,out var middle))return;
   wrist.rotation=Quaternion.FromToRotation((middle.position-wrist.position).normalized,view.transform.forward*.9f+tool.up*.22f)*wrist.rotation;
   foreach(char finger in "BCDE")for(int j=1;j<3;j++){
    if(!bones.TryGetValue("Finger_"+finger+"_"+j+"_"+side,out var a)||!bones.TryGetValue("Finger_"+finger+"_"+(j+1)+"_"+side,out var b))continue;
    float offset=Vector3.Dot(a.position-tool.position,tool.up);Vector3 goal=tool.position+tool.up*Mathf.Clamp(offset,along-.03f,along+.03f)+view.transform.forward*(j==1?.010f:-.005f);
    a.rotation=Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(b.position-a.position,goal-a.position),j==1?48:65)*a.rotation;
   }
   if(bones.TryGetValue("Finger_A_1_"+side,out var thumb)&&bones.TryGetValue("Finger_A_2_"+side,out var end))thumb.rotation=Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(end.position-thumb.position,tool.position+tool.up*along-thumb.position),35)*thumb.rotation;
  }
  void FishingLine(IslandResidentSocial social,CoastalSeafaring sea,bool safe){
   bool shown=safe&&VisibleTool==Tool.Rod&&social!=null&&social.FishingLineOut&&(sea==null||!sea.IsBoarded);
   if(shoreLine!=null)shoreLine.enabled=shown;Show(shoreBobber,shown);if(!shown||shoreLine==null||shoreBobber==null)return;
   Vector3 p=social.FishingWater;
   p.y+=.008f+Mathf.Sin(Time.time*(social.FishingBite?18:2.5f))*(social.FishingBite?.009f:.002f);shoreBobber.position=p;
   shoreLine.SetPosition(0,RodTip);shoreLine.SetPosition(1,Vector3.Lerp(RodTip,p,.55f)-Vector3.up*.045f);shoreLine.SetPosition(2,p);
  }
  void OnDisable(){Show(hoe,false);Show(fishingRod,false);Show(shoreBobber,false);if(shoreLine!=null)shoreLine.enabled=false;ToolVisible=false;}
  static void Aim(Transform upper,Transform elbow,Transform hand,Vector3 goal,Vector3 pole){
   float a=Vector3.Distance(upper.position,elbow.position),b=Vector3.Distance(elbow.position,hand.position);Vector3 delta=goal-upper.position;float d=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.0001f,a+b-.0001f);Vector3 dir=delta.sqrMagnitude>.0000001f?delta.normalized:Vector3.forward;float x=(a*a+d*d-b*b)/(2*d);Vector3 bend=upper.position+dir*x+Vector3.ProjectOnPlane(pole,dir).normalized*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
   upper.rotation=Quaternion.FromToRotation(elbow.position-upper.position,bend-upper.position)*upper.rotation;elbow.rotation=Quaternion.FromToRotation(hand.position-elbow.position,upper.position+dir*d-elbow.position)*elbow.rotation;
  }
 }
}






