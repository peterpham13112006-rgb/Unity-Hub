using System;
using UnityEngine;
using FloatingIslandDefense;

namespace IslandLife
{
 // Progress belongs to the existing save slot; no additional PlayerPrefs profile.
 public sealed class IslandRegionalJourney:MonoBehaviour
 {
  [Serializable]public sealed class Region{public string name,mission;public string[] steps;public Transform camp;public Transform[] points;public int reward=18;}
  public Region[] regions=Array.Empty<Region>();public FirstDay day;public CoastalFieldNotes notes;
  public int[] progress=Array.Empty<int>();public int ActionCount{get;private set;}public int CurrentRegion{get;private set;}=-1;
  Transform Target(int i)=>progress[i]==0||progress[i]>regions[i].points.Length?regions[i].camp:regions[i].points[progress[i]-1];
  public Transform ObjectiveFor(int i)=>i>=0&&i<regions.Length&&progress.Length==regions.Length&&progress[i]<regions[i].points.Length+2?Target(i):null;
  void DrawTarget(int i){var target=ObjectiveFor(i);if(target==null||day==null)return;var camera=day.atmosphere.playerView.GetComponent<Camera>();if(camera==null)return;var p=camera.WorldToScreenPoint(target.position+Vector3.up*.38f);if(p.z<=0||p.x<24||p.x>Screen.width-24||p.y<30||p.y>Screen.height-30)return;var style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=15,fontStyle=FontStyle.Bold};style.normal.textColor=new Color(1,.80f,.35f);GUI.Label(new Rect(p.x-90,Screen.height-p.y-28,180,28),"◆ "+Vector3.Distance(notes.player.position,target.position).ToString("0")+" m",style);}
  public void Restore(int[] data){progress=new int[regions.Length];if(data!=null)for(int i=0;i<Mathf.Min(data.Length,progress.Length);i++)progress[i]=Mathf.Clamp(data[i],0,regions[i].points.Length+2);}
  void Awake(){Restore(null);}
  public bool Interact(int i){if(i<0||i>=regions.Length||progress[i]>=regions[i].points.Length+2||notes==null||notes.player==null)return false;var t=Target(i);if(t==null||(notes.player.position-t.position).sqrMagnitude>1.4f*1.4f||Physics.Linecast(notes.player.position+Vector3.up*.25f,t.position+Vector3.up*.25f,out var hit,~0,QueryTriggerInteraction.Ignore)&&hit.distance+ .04f<Vector3.Distance(notes.player.position+Vector3.up*.25f,t.position+Vector3.up*.25f))return false;progress[i]++;ActionCount++;if(progress[i]==regions[i].points.Length+2)notes.AddCoins(regions[i].reward);day.StoreRegionalJourney();return true;}
  void Update(){if(notes==null||notes.player==null||regions.Length==0)return;CurrentRegion=IslandRegionContext.Resolve(notes);if(CurrentRegion>=regions.Length)CurrentRegion=-1;
   if(CurrentRegion>=0&&Time.timeScale>0&&day!=null&&!IslandPlayModes.MenuOpen&&!IslandResidentSocial.BlocksGameplayInput&&!UI.IslandWorldMap.BlocksGameplayInput&&Cursor.lockState==CursorLockMode.Locked&&Input.GetKeyDown(KeyCode.Y))Interact(CurrentRegion);
  }
  void OnGUI(){if(day!=null&&day.GetComponent<IslandExpeditionContracts>()!=null&&day.GetComponent<IslandExpeditionContracts>().ShowsHUD)return;if(CurrentRegion<0||Time.timeScale<=0||notes==null||Cursor.lockState!=CursorLockMode.Locked||IssumRoomEntrance.Active!=null)return;int i=CurrentRegion;DrawTarget(i);var r=regions[i];int n=progress[i];string task=n==0?"Đến căn cứ nhận việc":n<=r.points.Length?r.steps[n-1]:n==r.points.Length+1?"Trở về căn cứ nhận thưởng":"Đã hoàn thành · +"+r.reward+" xu";var target=Target(i);bool close=target!=null&&(notes.player.position-target.position).sqrMagnitude<1.96f;float w=Mathf.Min(300,Screen.width*.27f);var rect=new Rect(Screen.width-w-18,Screen.height-138,w,118);GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.035f,.08f,.075f,.86f),0,14);var style=new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=14};style.normal.textColor=new Color(.91f,.91f,.80f);GUI.Label(new Rect(rect.x+14,rect.y+9,w-28,24),r.name+" · "+r.mission,style);GUI.Label(new Rect(rect.x+14,rect.y+37,w-28,48),task,style);if(n<r.points.Length+2)GUI.Label(new Rect(rect.x+14,rect.y+89,w-28,24),(close?"[Y] ":"Đích "+Vector3.Distance(notes.player.position,target.position).ToString("0")+" m · ")+"Nhật ký vùng "+Mathf.Max(0,n-1)+"/"+r.points.Length,style);}
 }
 public sealed partial class FirstDay
 {
  public void StoreRegionalJourney(){SaveFinal();}
 }
}




