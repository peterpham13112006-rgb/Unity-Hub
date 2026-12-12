using System.Collections.Generic;
using IslandLife.UI;
using UnityEngine;

namespace IslandLife
{
 public sealed partial class FirstDay
 {
  private IslandWorldMap worldMap;
  private GUIStyle liquidTitle,liquidBody;
  private Vector2 summaryScroll;
  private float liquidSavedUntil;
  private IslandLiquidChrome Chrome=>IslandLiquidChrome.For(atmosphere.playerView);
  private void EnsureFinalInterface()
  {
   if(worldMap!=null||minimap==null)return;
   var chrome=Chrome;
   worldMap=minimap.GetComponent<IslandWorldMap>();if(worldMap==null)worldMap=minimap.gameObject.AddComponent<IslandWorldMap>();
   worldMap.source=minimap;worldMap.day=this;
   worldMap.CanOpen=()=>!IslandPlayModes.MenuOpen&&!journal&&(screenMode==ScreenMode.Paused||(screenMode==ScreenMode.Playing&&Time.timeScale>0));
  }
  private void DrawLiquidMenu()
  {
   if(screenMode==ScreenMode.Title){DrawParchmentIntro();return;}
   if(StoryScreenActive)DrawStoryBackdrop();
   float scale=Mathf.Clamp(Screen.height/850f,.9f,1.28f);
   float width=Mathf.Min(530*scale,Screen.width-28),height=Mathf.Min((screenMode==ScreenMode.Summary?570:400)*scale,Screen.height-28);
   var panel=new Rect((Screen.width-width)*.5f,(Screen.height-height)*.5f,width,height);
   Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.012f,.024f,.03f,.23f));
   Chrome.Panel(panel,38*scale,new Color(.42f,.48f,.50f,.30f));
   if(liquidTitle==null){liquidTitle=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,wordWrap=true};liquidBody=new GUIStyle(GUI.skin.label){wordWrap=true};}
   liquidTitle.fontSize=Mathf.RoundToInt((screenMode==ScreenMode.Summary?24:31)*scale);liquidTitle.normal.textColor=Color.white;liquidBody.fontSize=Mathf.RoundToInt(17*scale);liquidBody.normal.textColor=new Color(.95f,.98f,1);
   string heading=screenMode==ScreenMode.Paused?"TẠM DỪNG":screenMode==ScreenMode.Settings?"CÀI ĐẶT":screenMode==ScreenMode.Title?"ISLAND LIFE":"HOÀN THÀNH NGÀY ĐẦU TIÊN";
   GUI.Label(new Rect(panel.x+24*scale,panel.y+25*scale,panel.width-48*scale,46*scale),heading,liquidTitle);
   float x=panel.x+64*scale,w=panel.width-128*scale,y=panel.y+99*scale,h=48*scale,gap=14*scale;
   bool Pill(string label,int row)=>Chrome.Button(new Rect(x,y+row*(h+gap),w,h),label,Mathf.RoundToInt(19*scale));
   switch(screenMode)
   {
    case ScreenMode.Paused:
     if(Pill("Tiếp tục chơi",0))ShowScreen(ScreenMode.Playing);
     if(Pill("Lưu tiến độ",1)){SaveFinal();Notify("Đã lưu tiến độ.");liquidSavedUntil=Time.unscaledTime+2.5f;}
     if(Pill("Cài đặt",2))OpenFinalSettings();
     if(Pill("Về menu chính",3)){SaveFinal();Restart();}
     break;
    case ScreenMode.Title:
     if(Pill("Trò chơi mới",0))StartFinalGame(false);
     GUI.enabled=pendingSave!=null;if(Pill("Tiếp tục",1))StartFinalGame(true);GUI.enabled=true;
     if(Pill("Cài đặt",2))OpenFinalSettings();
     if(Pill("Thoát",3))Application.Quit();
     break;
    case ScreenMode.Settings:
     GUI.Label(new Rect(x,y,w,40*scale),$"Độ nhạy chuột · {finalSensitivity:0.0}",liquidBody);
     finalSensitivity=GUI.HorizontalSlider(new Rect(x,y+48*scale,w,28*scale),finalSensitivity,.5f,5f);
     if(Pill("Lưu và quay lại",2)){PlayerPrefs.SetFloat("IslandLife.Final.Mouse",finalSensitivity);PlayerPrefs.Save();atmosphere.playerView.GetComponent<IslandSurvival.Player.IssumFirstPersonView>().sensitivity=finalSensitivity;ShowScreen(returnScreen);}
     break;
    case ScreenMode.Summary:
     var rows=new List<string>{$"{notes.Coins} xu kiếm được  ·  {Visited}/{discoveries.Length} địa danh","Gặp trưởng làng · Giao 3 thùng · Dẫn tàu về bến"};
     if(soldFish)rows.Add("Đã học câu và bán 2 cá · 10 kinh nghiệm");if(treasure)rows.Add("Đã mở rương bí mật · Bùa biển");
     string places="";for(int i=0;i<discoveryNames.Length;i++)if((discoveryMask&(1<<i))!=0)places+=(places.Length>0?" · ":"")+discoveryNames[i];if(places.Length>0)rows.Add(places);rows.Add(InventoryLine());
     var bodyRect=new Rect(panel.x+30*scale,panel.y+90*scale,panel.width-60*scale,panel.height-240*scale);float content=0;foreach(var row in rows)content+=liquidBody.CalcHeight(new GUIContent(row),bodyRect.width-20)+10*scale;
     summaryScroll=GUI.BeginScrollView(bodyRect,summaryScroll,new Rect(0,0,bodyRect.width-22,Mathf.Max(content,bodyRect.height)));float at=0;foreach(var row in rows){float rowHeight=liquidBody.CalcHeight(new GUIContent(row),bodyRect.width-22);GUI.Label(new Rect(0,at,bodyRect.width-22,rowHeight),row,liquidBody);at+=rowHeight+10*scale;}GUI.EndScrollView();
     if(Chrome.Button(new Rect(x,panel.yMax-132*scale,w,h),"Tiếp tục sang ngày 2",Mathf.RoundToInt(18*scale)))NextDay();
     if(Chrome.Button(new Rect(x,panel.yMax-70*scale,w,h),"Về menu chính",Mathf.RoundToInt(18*scale)))Restart();
     break;
   }
   if(screenMode==ScreenMode.Paused&&Time.unscaledTime<liquidSavedUntil){var alignment=liquidBody.alignment;liquidBody.alignment=TextAnchor.MiddleCenter;GUI.Label(new Rect(panel.x+24*scale,panel.yMax-37*scale,panel.width-48*scale,24*scale),"Đã lưu tiến độ",liquidBody);liquidBody.alignment=alignment;}
  }
 }
}
