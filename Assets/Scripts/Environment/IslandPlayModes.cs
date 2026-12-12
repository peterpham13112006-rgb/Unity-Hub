using UnityEngine;
namespace IslandLife
{
 // Hai bộ luật dùng chung đảo và tiến độ; thử thách có hồ sơ riêng, không xóa ô lưu nhiệm vụ.
 [DefaultExecutionOrder(-500)]
 public sealed class IslandPlayModes:MonoBehaviour
 {
  public FirstDay day;
  public Transform[] checkpoints;
  public static IslandPlayModes Active{get;private set;}
  public static bool MenuOpen=>Active!=null&&Active.menu;
  public static bool IsPeaceful=>Active!=null&&Active.mode==0;
  private const string Key="IslandLife.PlayModes.v1";
  private int mode=1,step,best;
  private bool menu,running,won;
  private float left,oldScale=1;
  private CursorLockMode oldCursor;
  private GUIStyle text,title;
  public int Mode=>mode;
  public bool Running=>running;
  public int Step=>step;
  public float Remaining=>left;
  private void Awake(){Active=this;mode=Mathf.Clamp(PlayerPrefs.GetInt(Key,1),0,1);best=PlayerPrefs.GetInt(Key+".Best",0);}
  public void Choose(int value){mode=Mathf.Clamp(value,0,1);running=false;PlayerPrefs.SetInt(Key,mode);PlayerPrefs.Save();}
  public void BeginTrial(){if(mode!=1||checkpoints==null||checkpoints.Length<3)return;left=180;step=0;won=false;running=true;}
  private void Update(){
   if(CoastalFieldNotes.BlocksGameplayInput)return;
   if(FirstDay.StoryScreenActive)return;
   if(IslandResidentSocial.BlocksGameplayInput||IslandLife.UI.IslandWorldMap.BlocksGameplayInput)return;
   if(Input.GetKeyDown(KeyCode.F6)&&day!=null){Toggle();return;}
   if(menu){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;return;}
   if(!running||day==null||Time.timeScale<=0)return;
   left=Mathf.Max(0,left-Time.deltaTime);
   if(left<=0){running=false;won=false;return;}
   if(step<checkpoints.Length&&checkpoints[step]!=null&&Vector3.Distance(day.notes.player.position,checkpoints[step].position)<1.2f){
    step++;
    if(step==checkpoints.Length){running=false;won=true;int score=Mathf.CeilToInt(left);best=Mathf.Max(best,score);PlayerPrefs.SetInt(Key+".Best",best);PlayerPrefs.Save();}
   }
  }
  private void Toggle(){
   menu=!menu;
   if(menu){oldScale=Time.timeScale;oldCursor=Cursor.lockState;Time.timeScale=0;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
   else{Time.timeScale=oldScale;Cursor.lockState=oldCursor;Cursor.visible=oldCursor!=CursorLockMode.Locked;}
  }
  private void OnDisable(){if(menu){Time.timeScale=oldScale;menu=false;}if(Active==this)Active=null;}
  private void OnGUI(){
   if(FirstDay.StoryScreenActive)return;
   if(IslandLife.UI.IslandWorldMap.IsOpen)return;
   if(text==null){text=new GUIStyle(GUI.skin.label){fontSize=17,wordWrap=true};text.normal.textColor=Color.white;title=new GUIStyle(text){fontSize=22,fontStyle=FontStyle.Bold};}
   if(!menu){
    if(day!=null)IslandLife.UI.IslandLiquidChrome.For(day.atmosphere.playerView).Panel(new Rect(14,14,355,70),23,new Color(.36f,.43f,.46f,.38f));
    GUI.Label(new Rect(26,20,330,54),(mode==0?"BÌNH YÊN":"THỬ THÁCH ĐẢO")+" · F6 chọn luật\n"+(running?$"Trạm {step+1}/{checkpoints.Length} · còn {Mathf.CeilToInt(left)} giây":won?"Hoàn thành! Kỷ lục còn "+best+" giây":"Khám phá, làm nghề và nhiệm vụ"),text);
    if(running&&step<checkpoints.Length&&checkpoints[step]!=null){
     var cam=day.atmosphere.playerView;var p=cam.WorldToScreenPoint(checkpoints[step].position+Vector3.up*.65f);
     if(p.z>0)GUI.Label(new Rect(p.x-90,Screen.height-p.y,210,45),"◆ TRẠM "+(step+1),title);
    }
    return;
   }
   float x=Screen.width*.5f-275,y=Screen.height*.5f-215;
   GUI.Box(new Rect(x,y,550,430),GUIContent.none);
   GUI.Label(new Rect(x+24,y+20,500,35),"ISLAND LIFE · CHỌN LUẬT CHƠI",title);
   GUI.Label(new Rect(x+24,y+68,500,85),"Bình yên: giữ nhiệm vụ, nghề gốm, biển và ngày đêm; sói không tấn công. Không xóa tiến độ hiện tại.",text);
   if(GUI.Button(new Rect(x+24,y+145,235,40),"Chơi Bình yên")){Choose(0);Toggle();}
   GUI.Label(new Rect(x+24,y+200,500,85),"Thử thách đảo: giữ nguy hiểm ban đêm. Vòng khám phá đi qua ba trạm theo thứ tự trong 180 giây; hết giờ chỉ kết thúc vòng, không mất nhiệm vụ hay xu.",text);
   if(GUI.Button(new Rect(x+24,y+285,235,40),"Chơi Thử thách")){Choose(1);Toggle();}
   if(GUI.Button(new Rect(x+285,y+285,235,40),"Bắt đầu vòng 3 phút")){Choose(1);BeginTrial();Toggle();}
   if(GUI.Button(new Rect(x+24,y+358,495,40),"Đóng · F6"))Toggle();
  }
 }
}

