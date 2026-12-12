using UnityEngine;
using IslandLife;
using IslandSurvival.Player;
using FloatingIslandDefense.Residents;

// Poses and props follow the existing job/schedule/fleet; no replacement navigation AI.
[DefaultExecutionOrder(90)]
public sealed class IslandResidentWork : MonoBehaviour
{
 public IssumResident resident;
 public IslandBlenderAvatar avatar;
 public IslandOccupationEffects effects;
 public Transform hoe,paddle,rod,parcel,crops,shop;
 public bool bindMarket;public Vector3 counterSize;public bool ShopBound {get;private set;}
 bool triedShop;
 public float height=.46f,rodLength=.35f;
 public string CurrentTask {get;private set;}="Nghỉ";
 public Vector3 FishingLineOrigin {get;private set;}
 public int WorkFrames {get;private set;}
 public int FishingFrames {get;private set;}
 public int RowingFrames {get;private set;}
 public int FarmerImpacts {get;private set;}
 public int CustomerSales {get;private set;}
 AnimatorCullingMode originalCulling;Transform rodTip;Transform chest,la,ra,le,re,lh,rh;Quaternion chestRest,lar,rar,ler,rer;
 float blend,nextImpact,nextSale;bool lastWorking;
 void Start(){if(rod!=null)rodTip=rod.Find("ToolTip");originalCulling=avatar.animator.cullingMode;foreach(var t in avatar.GetComponentsInChildren<Transform>()){switch(t.name){case "Chest":chest=t;break;case "UpperArm_L":la=t;break;case "UpperArm_R":ra=t;break;case "Forearm_L":le=t;break;case "Forearm_R":re=t;break;case "Hand_L":lh=t;break;case "Hand_R":rh=t;break;}}chestRest=chest.localRotation;lar=la.localRotation;rar=ra.localRotation;ler=le.localRotation;rer=re.localRotation;}
 void Show(Transform t,bool shown){if(t!=null&&t.gameObject.activeSelf!=shown)t.gameObject.SetActive(shown);}
 void BindShop(){if(triedShop||shop==null||resident.agent==null||!resident.agent.enabled||!resident.agent.isOnNavMesh)return;triedShop=true;if(!bindMarket){ShopBound=true;return;}var agent=resident.agent;var filter=new UnityEngine.AI.NavMeshQueryFilter{agentTypeID=agent.agentTypeID,areaMask=agent.areaMask};var path=new UnityEngine.AI.NavMeshPath();foreach(var offset in new[]{Vector3.right*(counterSize.x*.5f+.15f),Vector3.left*(counterSize.x*.5f+.15f),Vector3.forward*(counterSize.z*.5f+.15f),Vector3.back*(counterSize.z*.5f+.15f)}){var at=shop.position+offset;at.y=resident.work.position.y;if(!UnityEngine.AI.NavMesh.SamplePosition(at,out var hit,1f,filter)||Mathf.Abs(hit.position.y-shop.position.y)>1f||!agent.CalculatePath(hit.position,path)||path.status!=UnityEngine.AI.NavMeshPathStatus.PathComplete)continue;var marker=new GameObject("Điểm bán hàng tại chợ • "+resident.displayName).transform;marker.SetParent(effects.transform,false);marker.position=hit.position;resident.work=marker;resident.workLabel="Quầy chợ ven biển";ShopBound=true;break;}}
 void LateUpdate(){
  if(Time.deltaTime<=0||avatar==null||chest==null)return;BindShop();
  bool fishing=false;Vector3 water=default;var sea=CoastalSeafaring.Active;
  bool afloat=sea!=null&&sea.TryGetCrewWork(resident,out fishing,out water);
  bool stopped=resident.agent!=null&&resident.agent.enabled&&resident.agent.isOnNavMesh&&resident.agent.velocity.sqrMagnitude<.001f;
  bool working=afloat||resident.isActiveAndEnabled&&resident.state==ResidentState.Working&&stopped;
  avatar.animator.cullingMode=working?AnimatorCullingMode.AlwaysAnimate:originalCulling;
  blend=Mathf.MoveTowards(blend,working?1:0,Time.deltaTime*4);
  Show(hoe,working&&!afloat&&resident.job==ResidentJob.Farmer);
  Show(paddle,afloat&&!fishing);Show(rod,afloat&&fishing);
  Show(parcel,working&&!afloat&&resident.job==ResidentJob.Merchant);
  if(!working&&blend<=0){if(lastWorking)ResetArms();lastWorking=false;CurrentTask="Nghỉ / di chuyển";return;}
  ResetArms();lastWorking=true;if(!working)return;
  WorkFrames++;var facing=resident.job==ResidentJob.Merchant?shop:resident.job==ResidentJob.Farmer?crops:null;if(!afloat&&facing!=null){var look=Vector3.ProjectOnPlane(facing.position-resident.transform.position,Vector3.up);if(look.sqrMagnitude>.0001f)resident.transform.rotation=Quaternion.RotateTowards(resident.transform.rotation,Quaternion.LookRotation(look),Time.deltaTime*160);}var root=resident.transform;var forward=root.forward;var right=Vector3.ProjectOnPlane(ra.position-la.position,Vector3.up).normalized;var origin=root.position;
  float phase=Time.time*(afloat?2.5f:2.0f)+(resident.scheduleOffset%17)*.37f;
  Vector3 target;
  if(afloat){
   if(fishing){FishingFrames++;CurrentTask="Thả câu / kéo cá";target=origin+Vector3.up*height*(.67f+Mathf.Sin(phase)*.05f)+forward*height*.26f;}
   else{RowingFrames++;CurrentTask="Chèo thuyền";target=origin+Vector3.up*height*(.65f+Mathf.Sin(phase)*.09f)+forward*height*(.22f+Mathf.Cos(phase)*.18f)+right*height*.13f;}
  }else if(resident.job==ResidentJob.Farmer){
   float stage=Mathf.Repeat(Time.time+resident.scheduleOffset*.1f,9);
   CurrentTask=stage<5?"Cuốc đất / chăm ruộng":stage<7?"Gieo hạt":"Thu hoạch";
   chest.localRotation=chestRest*Quaternion.Euler((stage<5?18:32)*blend,0,0);
   target=origin+Vector3.up*height*(.40f+Mathf.Max(0,Mathf.Sin(phase))*.16f)+forward*height*.38f;
   if(stage<5&&Mathf.Sin(phase)<-.80f&&Time.time>=nextImpact){nextImpact=Time.time+1.7f;FarmerImpacts++;effects?.Burst(origin+forward*height*.43f,false,5);}
   if(crops!=null)crops.localScale=Vector3.one*(resident.planted?.65f:1f);
  }else if(resident.job==ResidentJob.Merchant){
   if(resident.stock<=0)effects?.Restock(resident);
   CurrentTask=resident.stock>0?"Sắp hàng / phục vụ khách":"Kiểm kê / chờ tiếp tế";
   target=origin+Vector3.up*height*.61f+forward*height*(.28f+.06f*Mathf.Sin(phase));
   if(Time.time>=nextSale&&resident.shopOpen&&resident.stock>0){nextSale=Time.time+8;var customer=effects!=null?effects.CustomerNear(resident):null;if(customer!=null&&resident.TrySell()){CustomerSales++;CurrentTask="Giao hàng cho "+customer.displayName;}}
  }else{
   int craft=Mathf.Abs(resident.scheduleOffset)%3;
   CurrentTask=resident.job==ResidentJob.Carrier?"Phân loại / đóng kiện giao hàng":resident.job==ResidentJob.Guard?"Quan sát / kiểm tra trang bị":craft==0?"Chăm bồn cây khu phố":craft==1?"Sửa đồ gỗ / bảo dưỡng dụng cụ":"Ghi sổ / chuẩn bị vật tư";
   float bend=resident.job==ResidentJob.Guard?2:craft==0?21:8;
   chest.localRotation=chestRest*Quaternion.Euler((bend+Mathf.Sin(phase)*3)*blend,0,0);
   target=origin+Vector3.up*height*(craft==0?.42f:.60f)+forward*height*(.25f+Mathf.Sin(phase)*.055f);
  }
  AimArm(ra,re,rh,target+right*height*.11f,right+forward*.3f);
  Vector3 leftTarget=target-right*height*.10f;
  if(afloat){Vector3 shaft=fishing?(forward+Vector3.up*(.45f+Mathf.Sin(phase)*.10f)).normalized:(origin+right*height*.70f+forward*height*.25f+Vector3.up*(sea.Surface-origin.y)-rh.position).normalized;leftTarget=rh.position+shaft*height*.18f;}
  else if(resident.job==ResidentJob.Farmer){var tip=origin+forward*height*.43f+Vector3.up*height*(.05f+Mathf.Max(0,Mathf.Sin(phase))*.40f);leftTarget=rh.position+(tip-rh.position).normalized*height*.18f;}
  AimArm(la,le,lh,leftTarget,-right+forward*.3f);
  if(hoe!=null&&hoe.gameObject.activeSelf){hoe.position=rh.position;var tip=origin+forward*height*.43f+Vector3.up*height*(.05f+Mathf.Max(0,Mathf.Sin(phase))*.40f);hoe.rotation=Quaternion.FromToRotation(Vector3.up,(tip-rh.position).normalized);}
  if(afloat){var tool=fishing?rod:paddle;if(tool!=null){tool.position=rh.position;Vector3 direction=fishing?(forward+Vector3.up*(.45f+Mathf.Sin(phase)*.10f)).normalized:(origin+right*height*.70f+forward*height*.25f+Vector3.up*(sea.Surface-origin.y)-rh.position).normalized;tool.rotation=Quaternion.FromToRotation(Vector3.up,direction);FishingLineOrigin=fishing&&rodTip!=null?rodTip.position:tool.position+direction*rodLength;if(fishing&&Mathf.Sin(phase)>.94f&&Time.time>=nextImpact){nextImpact=Time.time+2.5f;effects?.Burst(water,true,5);}}}
  if(parcel!=null&&parcel.gameObject.activeSelf){parcel.position=(lh.position+rh.position)*.5f;parcel.rotation=root.rotation;}
  resident.activity=CurrentTask;
 }
 void ResetArms(){chest.localRotation=chestRest;la.localRotation=lar;ra.localRotation=rar;le.localRotation=ler;re.localRotation=rer;}
 void AimArm(Transform upper,Transform elbow,Transform hand,Vector3 target,Vector3 pole){
  float a=Vector3.Distance(upper.position,elbow.position),b=Vector3.Distance(elbow.position,hand.position);Vector3 d=target-upper.position;float length=Mathf.Clamp(d.magnitude,Mathf.Abs(a-b)+.0001f,a+b-.0001f);Vector3 dir=d.normalized;Vector3 side=Vector3.ProjectOnPlane(pole,dir).normalized;float along=(a*a+length*length-b*b)/(2*length);Vector3 bend=upper.position+dir*along+side*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
  upper.rotation=Quaternion.Slerp(upper.rotation,Quaternion.FromToRotation(elbow.position-upper.position,bend-upper.position)*upper.rotation,blend);
  elbow.rotation=Quaternion.Slerp(elbow.rotation,Quaternion.FromToRotation(hand.position-elbow.position,target-elbow.position)*elbow.rotation,blend);
 }
}






