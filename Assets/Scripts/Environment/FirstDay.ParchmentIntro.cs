using UnityEngine;

namespace IslandLife
{
 public sealed partial class FirstDay
 {
  public static bool StoryScreenActive { get; private set; }
  public bool OpeningStoryVisible=>finalRoute&&(screenMode==ScreenMode.Title||(screenMode==ScreenMode.Settings&&returnScreen==ScreenMode.Title));
  private float paperOpenedAt=-1,paperClosingAt=-1;
  private Texture2D paperArt,sealArt,rollArt;
  private Font storyFont;
  private GUIStyle storyHeading,storyBody,storyNote,storyButton;
  private AudioSource paperAudio;
  private AudioClip paperRustle;
  private const string Biography="Tôi sinh ra ở Vọng Triều, nơi tiếng sóng len qua những vách gỗ và ngọn hải đăng dẫn thuyền cha về bến.\n\nRời đảo từ thuở trẻ, tôi theo tàu buôn qua nhiều vùng biển. Một ngày, lá thư từ quê nhà mang tin ngọn đèn đã tắt và những con đường cũ đang dần bị lãng quên.\n\nTôi trở về với cuốn sổ, đôi bàn tay và lời hẹn năm xưa: cùng dân làng dựng lại mái nhà, khơi sáng hải đăng, khám phá những hòn đảo còn giấu bí mật.\n\nTừ bến cảng này, hành trình mới bắt đầu.";
  public bool BiographyReady=>paperOpenedAt>=0&&paperClosingAt<0&&Time.unscaledTime-paperOpenedAt>=1.35f;
  public float ParchmentProgress=>paperClosingAt>=0?1-Mathf.SmoothStep(0,1,(Time.unscaledTime-paperClosingAt)/.75f):paperOpenedAt<0?0:Mathf.SmoothStep(0,1,(Time.unscaledTime-paperOpenedAt)/1.25f);
  public Rect OpeningScrollScreenRect {get{float s=Mathf.Min(Screen.width/1100f,Screen.height/820f);return new Rect((Screen.width-1100*s)*.5f+240*s,(Screen.height-820*s)*.5f+350*s,620*s,120*s);}}
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStoryScreen()=>StoryScreenActive=false;
  public bool OpenOpeningScroll(){if(screenMode!=ScreenMode.Title||paperOpenedAt>=0||paperClosingAt>=0)return false;paperOpenedAt=Time.unscaledTime;PlayPaperRustle();return true;}
  public bool RollOpeningScroll(){if(!BiographyReady)return false;paperClosingAt=Time.unscaledTime;PlayPaperRustle();return true;}
  private void UpdateOpeningStory()
  {
   if(paperClosingAt>=0&&Time.unscaledTime-paperClosingAt>=.75f){paperOpenedAt=paperClosingAt=-1;}
   if(screenMode!=ScreenMode.Title)return;
   if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.Space))OpenOpeningScroll();
   if(Input.GetKeyDown(KeyCode.Escape)&&BiographyReady)RollOpeningScroll();
  }
  private void PlayPaperRustle()
  {
   if(paperAudio==null){paperAudio=gameObject.AddComponent<AudioSource>();paperAudio.playOnAwake=false;paperAudio.spatialBlend=0;paperAudio.volume=.12f;}
   if(paperRustle==null){const int n=17640;var samples=new float[n];var random=new System.Random(20261204);float smooth=0;for(int i=0;i<n;i++){float t=i/(float)n;float v=(float)random.NextDouble()*2-1;smooth=Mathf.Lerp(smooth,v,.27f);samples[i]=(v-smooth)*Mathf.Sin(t*Mathf.PI)*(.12f+.3f*Mathf.Pow(Mathf.Sin(t*17),4));}paperRustle=AudioClip.Create("Cuộn giấy • tiếng giấy tự tạo",n,1,22050,false);paperRustle.SetData(samples,0);}paperAudio.PlayOneShot(paperRustle);
  }
  private void StoryStyles()
  {
   if(storyHeading!=null)return;
   storyFont=Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Times New Roman","Liberation Serif","Arial"},22);
   storyHeading=new GUIStyle(GUI.skin.label){font=storyFont,alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,wordWrap=false};
   storyBody=new GUIStyle(GUI.skin.label){font=storyFont,fontSize=20,wordWrap=true,richText=false,padding=new RectOffset(0,0,0,0)};
   storyNote=new GUIStyle(storyHeading){fontStyle=FontStyle.Italic,fontSize=18};
   storyButton=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=17,fontStyle=FontStyle.Bold,wordWrap=false};
   paperArt=Resources.Load<Texture2D>("IslandLifeUI/Parchment/Paper");sealArt=Resources.Load<Texture2D>("IslandLifeUI/Parchment/WaxSeal");
   rollArt=new Texture2D(128,64,TextureFormat.RGBA32,false){name="Giấy cuộn • ánh sáng hình trụ",wrapMode=TextureWrapMode.Clamp};
   for(int y=0;y<64;y++)for(int x=0;x<128;x++){float t=y/63f;float light=.43f+.62f*Mathf.Pow(Mathf.Sin(t*Mathf.PI),.7f)+.08f*Mathf.Exp(-Mathf.Pow((t-.7f)*10,2));float grain=(Mathf.PerlinNoise(x*.28f,y*.32f)-.5f)*.045f;rollArt.SetPixel(x,y,new Color((.87f+grain)*light,(.71f+grain)*light,(.46f+grain)*light,1));}rollArt.Apply(false,true);
  }
  private static void StoryFill(Rect r,Color c,float radius=0)=>GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,radius);
  private static void StoryLine(Vector2 a,Vector2 b,Color color,float width)
  {var matrix=GUI.matrix;var v=b-a;if(v.sqrMagnitude<.001f)return;GUI.matrix=matrix*Matrix4x4.TRS(new Vector3(a.x,a.y,0),Quaternion.Euler(0,0,Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg),Vector3.one);StoryFill(new Rect(0,-width*.5f,v.magnitude+1f,width),color);GUI.matrix=matrix;}
  private static void BowCurve(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color color,float width)
  {var previous=a;for(int i=1;i<=22;i++){float t=i/22f,u=1-t;var p=u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d;StoryLine(previous,p,color,width);previous=p;}}
  private static void StoryTextColor(GUIStyle style,Color color){style.normal.textColor=color;style.hover.textColor=color;style.active.textColor=color;style.focused.textColor=color;style.onNormal.textColor=color;style.onHover.textColor=color;style.onActive.textColor=color;style.onFocused.textColor=color;}
  private void StoryLabel(Rect r,string text,int size,Color color,bool italic=false)
  {var style=italic?storyNote:storyHeading;style.fontSize=size;StoryTextColor(style,color);GUI.Label(r,text,style);}
  private void DrawStoryBackdrop()
  {
   StoryFill(new Rect(0,0,Screen.width,Screen.height),new Color(.016f,.033f,.044f,.965f));
   // A quiet compass and a few dust motes, all animated without advancing the game clock.
   float s=Mathf.Min(Screen.width/1100f,Screen.height/820f);var center=new Vector2(Screen.width*.5f,Screen.height*.5f);float radius=285*s;
   for(int i=0;i<16;i++){float a=i*Mathf.PI/8;var dir=new Vector2(Mathf.Sin(a),Mathf.Cos(a));StoryLine(center+dir*radius*.87f,center+dir*radius*(i%4==0?1.18f:1),new Color(.72f,.54f,.28f,.07f),s);}
   for(int i=0;i<22;i++){float x=Mathf.Repeat(i*.618034f+Mathf.Sin(Time.unscaledTime*.11f+i)*.012f,1)*Screen.width;float y=Mathf.Repeat(i*.381966f-Time.unscaledTime*(.004f+i%3*.001f),1)*Screen.height;float a=.10f+.09f*Mathf.Sin(Time.unscaledTime*.7f+i);StoryFill(new Rect(x,y,2*s,2*s),new Color(.94f,.78f,.45f,a),s);}
  }
  private void DrawRoll(Rect r)
  {
   StoryFill(new Rect(r.x-2,r.y+6,r.width+4,r.height),new Color(.02f,.01f,0,.25f),r.height*.48f);
   GUI.DrawTexture(r,rollArt,ScaleMode.StretchToFill,true,0,Color.white,0,r.height*.46f);
   StoryFill(new Rect(r.x+13,r.y+5,r.width-26,1),new Color(1,.91f,.66f,.4f));
   StoryFill(new Rect(r.x+6,r.y+r.height*.25f,3,r.height*.5f),new Color(.29f,.15f,.06f,.42f),2);
   StoryFill(new Rect(r.xMax-9,r.y+r.height*.25f,3,r.height*.5f),new Color(.29f,.15f,.06f,.42f),2);
  }
  private void DrawRibbon(float dissolve,float y)
  {
   float alpha=1-dissolve;var ink=new Color(.35f,.045f,.045f,alpha);var silk=new Color(.69f,.15f,.13f,alpha);var glint=new Color(.91f,.43f,.29f,alpha*.6f);
   StoryFill(new Rect(531,y-57,38,118),ink,3);StoryFill(new Rect(538,y-57,24,118),silk,2);
   float spread=dissolve*70;var knot=new Vector2(550,y);
   for(int side=-1;side<=1;side+=2){var a=knot+new Vector2(side*spread,-dissolve*22);var b=a+new Vector2(side*104,-73-dissolve*14);var c=a+new Vector2(side*102,12);BowCurve(a,b,c,a+new Vector2(side*4,2),ink,16);BowCurve(a+Vector2.up*2,b+Vector2.up*2,c+Vector2.up*2,a+new Vector2(side*4,0),silk,11);BowCurve(a+Vector2.up*3,b+Vector2.up*3,c+Vector2.up*3,a+new Vector2(side*4,-1),glint,1.2f);StoryLine(a,a+new Vector2(side*(37+spread*.2f),69),ink,24);StoryLine(a,a+new Vector2(side*(37+spread*.2f),65),silk,18);}
   StoryFill(new Rect(537,y-9,26,23),ink,6);StoryFill(new Rect(541,y-7,17,17),silk,4);
  }
  private bool InkButton(Rect r,string label,bool primary=true)
  {
   bool hover=r.Contains(Event.current.mousePosition)&&GUI.enabled;bool clicked=GUI.Button(r,GUIContent.none,GUIStyle.none);Color ink=primary?new Color(.29f,.13f,.085f):new Color(.30f,.18f,.10f,.08f);
   if(hover)ink=primary?new Color(.41f,.19f,.10f):new Color(.36f,.22f,.12f,.18f);if(!GUI.enabled)ink.a*=.35f;
   StoryFill(r,ink,5);GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.49f,.29f,.12f,GUI.enabled?.7f:.25f),1,5);
   StoryTextColor(storyButton,primary?new Color(.98f,.90f,.72f,GUI.enabled?1:.4f):new Color(.27f,.17f,.10f,GUI.enabled?1:.4f));GUI.Label(r,label,storyButton);return clicked;
  }
  private void DrawParchmentIntro()
  {
   StoryStyles();var oldMatrix=GUI.matrix;var oldColor=GUI.color;bool enabled=GUI.enabled;int depth=GUI.depth;
   try {
    GUI.depth=-900;GUI.color=Color.white;DrawStoryBackdrop();float scale=Mathf.Min(Screen.width/1100f,Screen.height/820f);GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1100*scale)*.5f,(Screen.height-820*scale)*.5f,0),Quaternion.identity,new Vector3(scale,scale,1));
    float p=ParchmentProgress;bool sealedScroll=paperOpenedAt<0&&paperClosingAt<0;float bob=sealedScroll?Mathf.Sin(Time.unscaledTime*1.5f)*3:0;
    var gold=new Color(.84f,.69f,.43f);var ink=new Color(.24f,.15f,.085f);
    if(sealedScroll){
     StoryLabel(new Rect(200,127,700,75),"ISLAND LIFE",62,new Color(.97f,.89f,.72f));
     StoryLabel(new Rect(200,204,700,36),"Một lá thư từ quê nhà",22,gold,true);
     StoryLine(new Vector2(442,263),new Vector2(658,263),new Color(.8f,.62f,.32f,.36f),1);
    }
    var paper=new Rect(245,54,610,688);float height=Mathf.Lerp(82,paper.height,p);var reveal=new Rect(paper.x,410-height*.5f,paper.width,height);
    StoryFill(new Rect(reveal.x+8,reveal.y+14,reveal.width,reveal.height),new Color(0,0,0,.32f),16);
    {GUI.BeginGroup(reveal);if(paperArt!=null)GUI.DrawTexture(new Rect(0,(reveal.height-paper.height)*.5f,paper.width,paper.height),paperArt);else StoryFill(new Rect(0,0,reveal.width,reveal.height),new Color(.87f,.74f,.51f));GUI.EndGroup();}
    float rod=Mathf.Lerp(48,27,p);DrawRoll(new Rect(reveal.x-6,reveal.y-rod*.5f+bob,reveal.width+12,rod));DrawRoll(new Rect(reveal.x-6,reveal.yMax-rod*.5f+bob,reveal.width+12,rod));
    if(paperOpenedAt>=0||paperClosingAt>=0){
     float fade=Mathf.Clamp01((p-.90f)/.10f);GUI.color=new Color(1,1,1,fade);
     StoryLabel(new Rect(310,112,480,48),"NGƯỜI TRỞ VỀ",31,ink);
     StoryLabel(new Rect(310,161,480,25),"VỌNG TRIỀU  ·  NHẬT KÝ KHỞI HÀNH",12,new Color(.46f,.31f,.16f));
     StoryLine(new Vector2(330,202),new Vector2(770,202),new Color(.48f,.30f,.14f,.38f),1);
     StoryLabel(new Rect(320,218,460,32),"Những dòng đầu tiên trong cuốn sổ cũ…",18,ink,true);
     var body=new Rect(321,267,458,299);storyBody.fontSize=20;while(storyBody.fontSize>17&&storyBody.CalcHeight(new GUIContent(Biography),body.width)>body.height)storyBody.fontSize--;StoryTextColor(storyBody,ink);GUI.Label(body,Biography,storyBody);
     StoryLabel(new Rect(321,571,390,32),"Tôi sẽ viết tiếp câu chuyện của hòn đảo.",17,new Color(.38f,.23f,.13f),true);
     if(sealArt!=null)GUI.DrawTexture(new Rect(713,560,63,63),sealArt);
     GUI.enabled=BiographyReady;
     if(InkButton(new Rect(325,631,450,44),pendingSave!=null?"TIẾP TỤC HÀNH TRÌNH":"BẮT ĐẦU HÀNH TRÌNH")){StartFinalGame(pendingSave!=null);return;}
     if(pendingSave!=null&&InkButton(new Rect(325,685,185,33),"Bắt đầu mới",false)){StartFinalGame(false);return;}
     if(InkButton(new Rect(pendingSave!=null?522:325,685,pendingSave!=null?121:218,33),"Cài đặt",false)){OpenFinalSettings();return;}
     if(InkButton(new Rect(pendingSave!=null?655:555,685,pendingSave!=null?120:220,33),"Thoát",false)){Application.Quit();return;}
     StoryLabel(new Rect(783,94,34,30),"×",22,ink);if(GUI.Button(new Rect(783,94,34,30),GUIContent.none,GUIStyle.none))RollOpeningScroll();
     GUI.enabled=enabled;GUI.color=Color.white;
    }
    if(p<.5f){float dissolve=paperClosingAt>=0?Mathf.Clamp01(p*2):paperOpenedAt>=0?Mathf.Clamp01((Time.unscaledTime-paperOpenedAt)/.45f):0;DrawRibbon(dissolve,410+bob);}
    if(sealedScroll){
     if(sealArt!=null)GUI.DrawTexture(new Rect(693,440+bob,57,57),sealArt);
     StoryLabel(new Rect(250,535,600,34),"BẤM VÀO NƠ ĐỂ MỞ CUỘN GIẤY",17,new Color(.93f,.81f,.61f));
     StoryLabel(new Rect(250,578,600,30),"Đọc câu chuyện của người trở về Vọng Triều",18,new Color(.67f,.73f,.72f),true);
     if(GUI.Button(new Rect(240,350+bob,620,120),GUIContent.none,GUIStyle.none))OpenOpeningScroll();
     StoryLabel(new Rect(250,744,600,25),"Chuột trái / Enter · Mở thư",13,new Color(.55f,.62f,.62f));
    }
   }finally{GUI.matrix=oldMatrix;GUI.color=oldColor;GUI.enabled=enabled;GUI.depth=depth;}
  }
  private void DisposeStoryArt(){if(rollArt!=null)Destroy(rollArt);if(paperRustle!=null)Destroy(paperRustle);/* OS fonts are managed by Unity; explicit destruction invalidates cached GUI font references. */}
 }
}



