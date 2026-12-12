using UnityEngine;
using IslandLife.UI;
using FloatingIslandDefense.Residents;
namespace IslandLife
{
 public sealed partial class IslandResidentSocial
 {
  GUIStyle uiText,uiTitle,uiSmall,uiButton;QuestLiquidGlass glass;IslandLiquidChrome chrome;
  void Styles(){if(uiText!=null)return;uiText=new GUIStyle(GUI.skin.label){fontSize=15,wordWrap=true};uiText.normal.textColor=new Color(.94f,.97f,.96f);uiTitle=new GUIStyle(uiText){fontSize=22,fontStyle=FontStyle.Bold};uiSmall=new GUIStyle(uiText){fontSize=12};uiSmall.normal.textColor=new Color(.70f,.81f,.81f);uiButton=new GUIStyle(uiText){fontSize=14,wordWrap=true,alignment=TextAnchor.MiddleCenter};uiButton.normal.background=uiButton.hover.background=uiButton.active.background=null;uiButton.normal.textColor=uiButton.hover.textColor=uiButton.active.textColor=Color.white;}
  void Panel(Rect r){if(glass==null)glass=Object.FindAnyObjectByType<QuestLiquidGlass>();if(glass!=null&&Event.current.type==EventType.Repaint)glass.Draw(r,1);else if(Event.current.type==EventType.Repaint)GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.045f,.09f,.12f,.90f),0,20);}
  bool Button(Rect r,string text,bool allowed=true){if(chrome==null)chrome=IslandLiquidChrome.For(day.atmosphere.playerView.GetComponent<Camera>());bool old=GUI.enabled;GUI.enabled=old&&allowed;bool result=chrome.Button(r,text,14);GUI.enabled=old;return result;}
  string Role(Speaker s)=>s.id=="player-bag"?"Người khám phá":s.fisher?"Nghề biển":s.market?"Người bán hàng":s.resident?.job==ResidentJob.Farmer?"Nông dân":s.resident?.job==ResidentJob.Guard?"Lính gác":"Cư dân";
  void OnGUI(){if(day==null||!day.CareerPlaying)return;Styles();if(open){GUI.depth=-80;GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.01f,.025f,.035f,.28f),0,0);float width=Mathf.Min(680,Screen.width-36),height=Mathf.Min(530,Screen.height-36);var p=new Rect((Screen.width-width)*.5f,(Screen.height-height)*.5f,width,height);Panel(p);GUI.Label(new Rect(p.x+24,p.y+19,width-130,32),selected.name,uiTitle);GUI.Label(new Rect(p.x+24,p.y+54,width-48,23),Role(selected)+"  ·  "+day.notes.Coins+" xu  ·  Uy tín làng "+data.completedTotal,uiSmall);if(Button(new Rect(p.xMax-66,p.y+17,42,34),"×")){Close();return;}
    string[] tabs={"Trò chuyện","Công việc","Mua bán","Túi nghề"};float tw=(width-56)/4;for(int i=0;i<4;i++)if(Button(new Rect(p.x+24+i*(tw+3),p.y+88,tw,35),tabs[i],i!=2||selected.market))page=i;
    var content=new Rect(p.x+24,p.y+138,width-48,height-200);DrawPage(content);
    GUI.Label(new Rect(p.x+24,p.yMax-39,width-220,24),"N túi nghề · T/Esc đóng · F nhiệm vụ cũ",uiSmall);if(Button(new Rect(p.xMax-160,p.yMax-46,136,33),"Tiếp tục khám phá"))Close();return;
   }
   if(Time.timeScale<=0||UI.IslandWorldMap.BlocksGameplayInput||IslandPlayModes.MenuOpen)return;
   if(data.job!=Job.None){var panel=new Rect(Screen.width-318,Screen.height-216,300,145);Panel(panel);GUI.Label(new Rect(panel.x+16,panel.y+10,268,22),"CÔNG VIỆC CƯ DÂN",uiSmall);GUI.Label(new Rect(panel.x+16,panel.y+35,268,65),Instruction,uiText);var goal=Objective;GUI.Label(new Rect(panel.x+16,panel.y+109,268,26),(goal!=null?Vector3.Distance(day.notes.player.position,goal.position).ToString("F0")+" m  ·  ":"")+"T nói chuyện  ·  H làm việc",uiSmall);}
   string hint=focused!=null?"[T] Nói chuyện · "+focused.name:null;
   if(data.job==Job.Farm&&Find(data.owner)?.work?.crops!=null&&Near(Find(data.owner).work.crops,.85f)&&data.step<3)hint=actionEnd>=0?"Đang "+(data.step==0?"làm đất":data.step==1?"gieo cây":"thu hoạch")+" · "+Mathf.RoundToInt(ActionFraction*100)+"%":"[H] "+(data.step==0?"Làm đất":data.step==1?"Gieo cây":"Thu hoạch");
   if(data.job==Job.Fishing&&Near(day.fishingSpot,1.25f))hint=biteAt<0?"[H] Thả câu ở bờ":Time.time<biteAt?"Đang chờ cá cắn câu…":"[H] Cá cắn câu! Kéo cần";
   if(Time.unscaledTime<messageUntil&&message!=null)hint=message;
   if(hint!=null){var rect=new Rect((Screen.width-Mathf.Min(570,Screen.width-32))*.5f,Screen.height-111,Mathf.Min(570,Screen.width-32),42);GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.025f,.065f,.08f,.88f),0,12);GUI.Label(new Rect(rect.x+12,rect.y+8,rect.width-24,34),hint,uiText);}
  }
  void DrawPage(Rect r){float y=r.y;float w=r.width;
   if(page==0){GUI.Label(new Rect(r.x,y,w,86),message??Greeting(selected),uiText);y+=103;if(Button(new Rect(r.x,y,w,42),"Hôm nay bạn cần tôi giúp gì?")){page=1;Tell(Greeting(selected));}y+=52;if(Button(new Rect(r.x,y,w,42),"Hỏi chuyện công việc và giờ sinh hoạt"))Tell(selected.fisher?"Thuyền ra biển rồi chở cá về bến. Muốn đi cùng, hãy gặp ngư dân và kiểm tra thuyền ở cầu cảng.":selected.market?"Tôi bán khi đã đến quầy và đang làm việc. Lúc ăn, nghỉ hoặc về nhà, quầy sẽ đóng.":selected.resident?.job==ResidentJob.Farmer?"Lúa từ ruộng được đưa về cối xay, rồi tiếp tế cho các sạp hàng. Hãy ghé ruộng vào ban ngày.":"Ban ngày làng làm việc, khi tối hãy về vùng có đèn. Chợ và bến cảng luôn có người cần giúp.");return;}
   if(page==1){GUI.Label(new Rect(r.x,y,w,72),data.job==Job.None?"Nhận một việc phù hợp với nghề của người đang nói chuyện. Mỗi người thưởng cho từng loại việc một lần trong ngày.":Instruction,uiText);y+=84;
    if(data.job==Job.None){if(selected.resident?.job==ResidentJob.Farmer){if(Button(new Rect(r.x,y,w,42),DoneToday(selected,Job.Farm)?"Đã giúp ruộng hôm nay":"Giúp chăm ruộng · 12 xu + 3 lúa",!DoneToday(selected,Job.Farm)))Accept(Job.Farm);y+=50;}if(selected.market){if(Button(new Rect(r.x,y,w,42),DoneToday(selected,Job.Delivery)?"Đã giao hàng hôm nay":"Nhận chuyến giao hàng · 16 xu",!DoneToday(selected,Job.Delivery)))Accept(Job.Delivery);y+=50;}if(selected.fisher){if(Button(new Rect(r.x,y,w,42),DoneToday(selected,Job.Fishing)?"Đã giúp đánh cá hôm nay":"Câu 2 cá biển · 18 xu",!DoneToday(selected,Job.Fishing)))Accept(Job.Fishing);y+=50;}if(y==r.y+84)GUI.Label(new Rect(r.x,y,w,60),"Người này không giao việc nghề. Hãy tìm nông dân, người bán hàng hoặc ngư dân ở bến.",uiText);}
    else{bool ready=data.job==Job.Delivery?selected.id==data.recipient:selected.id==data.owner&&(data.job==Job.Farm?data.step>=3:data.step>=2&&day.SeaCatch>=2);if(Button(new Rect(r.x,y,w,44),data.job==Job.Delivery?"Giao kiện hàng":"Báo hoàn thành và nhận thưởng",ready))TurnIn();y+=55;if(Button(new Rect(r.x,y,w,40),"Trả lại công việc này"))CancelJob();}if(message!=null)GUI.Label(new Rect(r.x,r.yMax-58,w,58),message,uiSmall);return;}
   if(page==2){bool trading=ShopOpen(selected);GUI.Label(new Rect(r.x,y,w,40),trading?"Tồn quầy: "+ShopStock+"  ·  Chọn mua hoặc bán từng món.":"Quầy đang đóng. Bạn vẫn có thể trò chuyện và nhận việc.",uiText);y+=45;for(int i=0;i<3;i++){GUI.Label(new Rect(r.x,y,w*.36f,40),Goods[i]+" · đang có "+Count(i),uiText);if(Button(new Rect(r.x+w*.38f,y,w*.28f,39),"Mua · "+BuyPrice[i]+" xu",trading&&ShopStock>0&&day.notes.Coins>=BuyPrice[i]))Trade(i,true);if(Button(new Rect(r.x+w*.69f,y,w*.30f,39),"Bán · "+SellPrice[i]+" xu",trading&&Count(i)>0))Trade(i,false);y+=50;}GUI.Label(new Rect(r.x,y+5,w,48),message,uiSmall);return;}
   GUI.Label(new Rect(r.x,y,w,87),"Lúa: "+data.grain+"\nCá biển: "+day.SeaCatch+"\nBữa ăn: "+data.meals+"  ·  Công việc hoàn thành: "+data.completedTotal,uiText);y+=100;if(Button(new Rect(r.x,y,w,42),"Ăn một bữa · hồi tối đa 24 máu",data.meals>0&&day.nightwatch!=null&&day.nightwatch.Health<day.nightwatch.MaxHealth))Eat();GUI.Label(new Rect(r.x,y+55,w,62),"Cá biển dùng chung với giỏ cá trên thuyền. Lúa và bữa ăn được lưu cùng tiến trình game.",uiSmall);
  }
 }
}




