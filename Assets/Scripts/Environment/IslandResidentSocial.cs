using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using IslandSurvival.Player;
using FloatingIslandDefense;
using FloatingIslandDefense.Residents;

namespace IslandLife
{
 [DefaultExecutionOrder(-600)]
 public sealed partial class IslandResidentSocial:MonoBehaviour
 {
  public enum Job {None,Farm,Delivery,Fishing}
  [Serializable] public sealed class Stock {public string id;public int count;}
  [Serializable] public sealed class ProgressData {
   public int grain,meals,completedTotal,step,completedDay;public Job job;
   public string owner,recipient;public List<string> completed=new();public List<Stock> stocks=new();public int fishStock=8;
  }
  public sealed class Speaker {public string id,name;public Transform point;public IssumResident resident;public IslandResidentWork work;public bool fisher,market;}
  public FirstDay day;public IslandOccupationEffects occupationEffects;
  public IslandSocialEffects effects;
  public static IslandResidentSocial Active {get;private set;}
  public static bool BlocksGameplayInput=>Active!=null&&(Active.open||Time.frameCount<=Active.blockedFrame);
  readonly List<Speaker> speakers=new();ProgressData data=new();
  Speaker focused,selected;bool open;float oldTime;CursorLockMode oldCursor;bool oldVisible;
  int blockedFrame=-1;float actionEnd=-1,biteAt=-1;Speaker actionOwner;
  string message;float messageUntil;int page;
  public bool IsOpen=>open;public string SelectedId=>selected?.id;
  public Job ActiveJob=>data.job;public int Step=>data.step;public int Grain=>data.grain;public int Meals=>data.meals;public int Completed=>data.completedTotal;
  public float ActionFraction=>actionEnd<0?0:1-Mathf.Clamp01((actionEnd-Time.time)/2f);
  public bool FarmActionActive=>actionEnd>=0;
  public bool FarmToolReady=>data.job==Job.Farm&&data.step<3&&Find(data.owner)?.work?.crops!=null&&Near(Find(data.owner).work.crops,1.15f);
  public bool FishingToolReady=>data.job==Job.Fishing&&Near(day.fishingSpot,1.50f);
  public bool FishingLineOut=>biteAt>=0&&Time.time<=biteAt+3;
  public bool FishingBite=>FishingLineOut&&Time.time>=biteAt;
  public float LastCastAt {get;private set;}=-100;
  public float LastReelAt {get;private set;}=-100;
  public Vector3 FishingWater {get;private set;}
  public IEnumerable<Speaker> Speakers=>speakers;
  public ProgressData Saved {get{data.stocks=speakers.Where(s=>s.resident!=null&&s.market).Select(s=>new Stock{id=s.id,count=s.resident.stock}).ToList();return JsonUtility.FromJson<ProgressData>(JsonUtility.ToJson(data));}}
  void Awake(){Active=this;day.careers=this;foreach(var r in FindObjectsByType<IssumResident>()){var work=r.GetComponentInChildren<IslandResidentWork>();speakers.Add(new Speaker{id=r.identity,name=r.displayName,point=r.transform,resident=r,work=work,market=r.job==ResidentJob.Merchant,fisher=work!=null&&work.rod!=null});}AddSpecial("harbor-fisher","Ngư dân bến cảng",day.fishingTeacher,true,false);AddSpecial("fish-market","Người bán cá",day.fishMerchant,true,true);}
  void AddSpecial(string id,string name,Transform p,bool fisher,bool market){if(p!=null)speakers.Add(new Speaker{id=id,name=name,point=p,fisher=fisher,market=market});}
  public void Restore(ProgressData value){data=value!=null?JsonUtility.FromJson<ProgressData>(JsonUtility.ToJson(value)):new ProgressData();data.grain=Mathf.Clamp(data.grain,0,99);data.meals=Mathf.Clamp(data.meals,0,99);data.completedTotal=Mathf.Max(0,data.completedTotal);data.step=Mathf.Clamp(data.step,0,3);data.fishStock=Mathf.Clamp(data.fishStock,0,99);data.completed??=new();data.stocks??=new();foreach(var stock in data.stocks){var s=Find(stock.id);if(s?.resident!=null&&s.market)s.resident.stock=Mathf.Clamp(stock.count,0,99);}if(!Enum.IsDefined(typeof(Job),data.job)||data.job!=Job.None&&Find(data.owner)==null)ClearJob();actionEnd=biteAt=-1;}
  public Speaker Find(string id)=>speakers.FirstOrDefault(s=>s.id==id);
  bool Near(Transform t,float range=1.05f)=>t!=null&&day.notes.player!=null&&IssumRoomEntrance.Active==null&&(day.notes.player.position-t.position).sqrMagnitude<=range*range;
  bool Reachable(Speaker s){if(!Near(s.point)||s.resident!=null&&(!s.resident.isActiveAndEnabled||s.resident.state==ResidentState.Sleeping))return false;Vector3 from=day.notes.player.position+Vector3.up*.27f,to=s.point.position+Vector3.up*.27f;if(Physics.Linecast(from,to,out var hit,~(1<<2),QueryTriggerInteraction.Ignore)&&!hit.transform.IsChildOf(s.point)&&hit.transform!=s.point)return false;return true;}
  public bool ShopOpen(Speaker s)=>s!=null&&s.market&&(s.resident!=null?s.resident.shopOpen:Mathf.Repeat(day.atmosphere.Minutes,1440)>=360&&Mathf.Repeat(day.atmosphere.Minutes,1440)<1080);
  public bool Open(string id){var s=Find(id);if(open||!day.CareerPlaying||Time.timeScale<=0||UI.IslandWorldMap.BlocksGameplayInput||IslandPlayModes.MenuOpen||s==null||!Reachable(s))return false;selected=s;open=true;page=0;oldTime=Time.timeScale;oldCursor=Cursor.lockState;oldVisible=Cursor.visible;Time.timeScale=0;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;Tell(Greeting(s));return true;}
  public bool OpenBag(){if(open||!day.CareerPlaying||Time.timeScale<=0||UI.IslandWorldMap.BlocksGameplayInput||IslandPlayModes.MenuOpen)return false;selected=new Speaker{id="player-bag",name="Hành trang nghề nghiệp",point=day.notes.player};open=true;page=3;oldTime=Time.timeScale;oldCursor=Cursor.lockState;oldVisible=Cursor.visible;Time.timeScale=0;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;Tell("Lúa, cá và bữa ăn dùng chung với hoạt động ngoài đảo. Xu được lưu cùng tiến trình.");return true;}
  public void Close(){if(!open)return;open=false;blockedFrame=Time.frameCount;Time.timeScale=oldTime;Cursor.lockState=oldCursor;Cursor.visible=oldVisible;day.SaveCareerProgress();}
  void OnDisable(){if(open)Close();if(Active==this)Active=null;}
  void Tell(string text){message=text;messageUntil=Time.unscaledTime+5;}
  string Key(Speaker s,Job job)=>s.id+"|"+job+"|"+day.CareerDate;
  public bool DoneToday(Speaker s,Job job)=>data.completed.Contains(Key(s,job));
  public bool Accept(Job job){if(!open||selected==null||!Reachable(selected)||data.job!=Job.None||job==Job.None||DoneToday(selected,job))return false;
   if(job==Job.Farm&&(selected.resident==null||selected.resident.job!=ResidentJob.Farmer||selected.work?.crops==null))return false;
   if(job==Job.Fishing&&!selected.fisher)return false;
   if(job==Job.Delivery&&!selected.market)return false;
   Speaker recipient=null;if(job==Job.Delivery){recipient=speakers.Where(s=>s.market&&s.id!=selected.id&&s.resident!=null).OrderBy(s=>(s.point.position-selected.point.position).sqrMagnitude).FirstOrDefault();if(recipient==null)return false;}
   data.job=job;data.owner=selected.id;data.recipient=recipient?.id;data.step=0;day.SaveCareerProgress();Tell(job==Job.Farm?"Tôi cho bạn mượn dụng cụ. Đến luống cây, bấm H để làm đất, gieo và thu hoạch, rồi quay lại tôi.":job==Job.Delivery?"Mang kiện hàng này đến "+recipient.name+". Gặp họ, bấm T và chọn giao kiện hàng.":"Hãy tự câu 2 cá: H tại điểm câu ở bờ hoặc R khi đi thuyền. Cá mua ở chợ không tính. Mang cá về cho tôi.");return true;}
  public bool TurnIn(){if(!open||selected==null||!Reachable(selected)||data.job==Job.None)return false;var owner=Find(data.owner);if(owner==null)return false;Job job=data.job;
   bool valid=job==Job.Delivery?selected.id==data.recipient:selected.id==data.owner&&(job==Job.Farm?data.step>=3:data.step>=2&&day.SeaCatch>=2);
   if(!valid||DoneToday(owner,job))return false;if(job==Job.Fishing&&!day.TradeCareerFish(-2))return false;
   if(job==Job.Farm)data.grain=Mathf.Min(99,data.grain+3);data.completed.Add(Key(owner,job));data.completedTotal++;data.completedDay=day.CareerDate;ClearJob();int reward=job==Job.Farm?12:job==Job.Delivery?16:18;day.CareerReward(reward);effects?.Reward(selected.point.position+Vector3.up*.5f,reward);Tell("Cảm ơn bạn! +"+reward+" xu, uy tín làng +1"+(job==Job.Farm?", nhận thêm 3 lúa.":"."));return true;}
  void ClearJob(){data.job=Job.None;data.owner=data.recipient=null;data.step=0;actionEnd=biteAt=-1;}
  public void CancelJob(){ClearJob();day.SaveCareerProgress();Tell("Đã trả lại công việc và kiện hàng. Bạn có thể nhận việc khác.");}
  public bool BeginFarm(){var owner=Find(data.owner);if(open||!day.CareerPlaying||Time.timeScale<=0||data.job!=Job.Farm||data.step>=3||actionEnd>=0||owner?.work?.crops==null||!Near(owner.work.crops,.85f))return false;actionOwner=owner;actionEnd=Time.time+2;day.atmosphere.playerView.GetComponent<IssumVillageCamera>()?.PlayHandMotion();return true;}
  public bool CastOrReel(){if(open||!day.CareerPlaying||Time.timeScale<=0||data.job!=Job.Fishing||!Near(day.fishingSpot,1.25f)||CoastalSeafaring.Active!=null&&CoastalSeafaring.Active.IsBoarded)return false;
   if(biteAt<0){var sea=CoastalSeafaring.Active;if(sea==null||!sea.TryFindFishingWater(day.fishingSpot.position,out var water)){Tell("Chưa tìm thấy mặt nước trống để thả câu.");return false;}FishingWater=water;biteAt=Time.time+2.5f;LastCastAt=Time.time;Tell("Đã thả câu. Chờ phao giật rồi bấm H.");effects?.Water(FishingWater);return true;}
   if(Time.time<biteAt){Tell("Phao chưa giật, hãy chờ cá cắn.");return false;}if(Time.time>biteAt+3){biteAt=-1;Tell("Cá đã thoát. Bấm H để thả lại.");return false;}
   if(day.SeaCatch>=999)return false;biteAt=-1;LastReelAt=Time.time;day.AddSeaCatch();effects?.Water(day.fishingSpot.position);Tell("Câu được cá! Cá biển trong túi: "+day.SeaCatch);return true;
  }
  public void RecordCatch(){if(data.job==Job.Fishing)data.step=Mathf.Min(2,data.step+1);}
  public static readonly string[] Goods={"Lúa","Cá biển","Bữa ăn"};public static readonly int[] BuyPrice={4,9,8},SellPrice={2,6,4};
  public int Count(int item)=>item==0?data.grain:item==1?day.SeaCatch:data.meals;
  public int ShopStock=>selected?.resident!=null?selected.resident.stock:data.fishStock;
  public bool Trade(int item,bool buy){if(!open||selected==null||item<0||item>2||!Reachable(selected)||!ShopOpen(selected))return false;int count=Count(item),price=buy?BuyPrice[item]:SellPrice[item];
   if(buy&&(ShopStock<=0||count>=(item==1?999:99)||day.notes.Coins<price)||!buy&&count<=0)return false;
   if(buy&&!day.notes.TrySpendCoins(price))return false;if(item==0)data.grain+=buy?1:-1;else if(item==1)day.TradeCareerFish(buy?1:-1);else data.meals+=buy?1:-1;
   if(!buy)day.notes.AddCoins(price);if(selected.resident!=null)selected.resident.stock=Mathf.Clamp(selected.resident.stock+(buy?-1:1),0,99);else data.fishStock=Mathf.Clamp(data.fishStock+(buy?-1:1),0,99);
   day.SaveCareerProgress();effects?.Trade(selected.point.position+Vector3.up*.3f);Tell((buy?"Đã mua ":"Đã bán ")+Goods[item]+" · "+(buy?"-":"+")+price+" xu");return true;
  }
  public bool Eat(){if(data.meals<=0||day.nightwatch==null||!day.nightwatch.EatMarketMeal())return false;data.meals--;day.SaveCareerProgress();Tell("Đã ăn, hồi 24 máu.");effects?.Trade(day.notes.player.position+Vector3.up*.3f);return true;}
  public Transform Objective=>data.job==Job.Delivery?Find(data.recipient)?.point:data.job==Job.Farm&&data.step<3?Find(data.owner)?.work?.crops:data.job==Job.Fishing&&data.step<2?day.fishingSpot:Find(data.owner)?.point;
  public string Instruction=>data.job==Job.Farm?(data.step<3?"Giúp "+Find(data.owner)?.name+" chăm ruộng · "+data.step+"/3":"Trở lại "+Find(data.owner)?.name+" · nhận 12 xu và 3 lúa"):data.job==Job.Delivery?"Giao kiện hàng cho "+Find(data.recipient)?.name+" · thưởng 16 xu":data.job==Job.Fishing?(data.step<2?"Tự câu cá · "+data.step+"/2 · H ở bờ hoặc R trên thuyền":"Mang 2 cá về "+Find(data.owner)?.name+" · thưởng 18 xu"):"Chưa nhận công việc từ cư dân";
  void Update(){
   if(open){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;if(Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.T)||Input.GetKeyDown(KeyCode.N))Close();return;}
   focused=null;if(!day.CareerPlaying||Time.timeScale<=0||UI.IslandWorldMap.BlocksGameplayInput||IslandPlayModes.MenuOpen)return;
   if(Input.GetKeyDown(KeyCode.N)){OpenBag();return;}
   focused=speakers.Where(Reachable).OrderBy(s=>(s.point.position-day.notes.player.position).sqrMagnitude).FirstOrDefault();
   if(Input.GetKeyDown(KeyCode.T)&&focused!=null){Open(focused.id);return;}
   if(actionEnd>=0){if(actionOwner?.work?.crops==null||!Near(actionOwner.work.crops,.9f)){actionEnd=-1;Tell("Đã dừng làm ruộng vì rời luống cây.");}else if(Time.time>=actionEnd){actionEnd=-1;data.step=Mathf.Min(3,data.step+1);occupationEffects?.Burst(actionOwner.work.crops.position,false,7);effects?.Farm(actionOwner.work.crops.position);day.SaveCareerProgress();Tell(data.step==3?"Đã chăm ruộng xong. Trở lại người giao việc.":"Hoàn thành bước "+data.step+"/3.");}}
   if(Input.GetKeyDown(KeyCode.H)){if(data.job==Job.Farm)BeginFarm();else if(data.job==Job.Fishing)CastOrReel();}
  }
  string Greeting(Speaker s){if(s.id=="player-bag")return "Hành trang nghề nghiệp: hàng hóa, bữa ăn và công việc bạn đang làm.";string prefix=data.completedTotal>=3?"Làng nhộn nhịp hơn nhờ những chuyến giúp đỡ của bạn. ":"Chào bạn! ";if(s.fisher)return prefix+"Biển hôm nay có cá. Tôi cần người phụ chuyến đánh bắt và mang cá về bến.";if(s.market)return prefix+"Tôi đang lo hàng cho quầy. Bạn có thể mua bán hoặc nhận một chuyến giao hàng.";if(s.resident?.job==ResidentJob.Farmer)return prefix+"Ruộng cần làm đất, gieo trồng và thu hoạch. Bạn muốn giúp một tay không?";if(s.resident?.job==ResidentJob.Guard)return prefix+"Tôi canh đường lên thành. Khi trời tối, hãy đi theo đèn lồng và nhớ đường về nhà.";return prefix+"Tôi sống ở "+s.resident?.homeLabel+". Hãy ghé thăm người làm ruộng, người bán hàng và ngư dân ở bến để tìm việc.";}
 }
}


