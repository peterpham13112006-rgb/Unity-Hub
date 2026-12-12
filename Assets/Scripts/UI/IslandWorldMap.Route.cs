using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using FloatingIslandDefense;

namespace IslandLife.UI
{
 public sealed partial class IslandWorldMap
 {
  sealed class RouteLeg {public Vector3[] points;public bool sea;}
  readonly List<RouteLeg> routeLegs=new List<RouteLeg>();
  bool routeDirty=true;float routeAt;Vector3 routedFrom,routedTo,nextTurn;
  float walkingDistance;int departure=-1,arrival=-1;
  public int RouteCornerCount {get {int n=0;foreach(var l in routeLegs)n+=l.points.Length;return n;}}
  public bool HasWalkingRoute=>routeLegs.Count>0;
  public bool RequiresBoat=>departure>=0;
  public float WalkingDistance=>walkingDistance;
  public float NavigationHeading=>day!=null&&day.atmosphere!=null?day.atmosphere.playerView.transform.eulerAngles.y:source!=null&&source.player!=null?source.player.eulerAngles.y:0;
  public float NavigationTurnAngle=>source!=null&&source.player!=null?Mathf.DeltaAngle(NavigationHeading,Quaternion.LookRotation(Vector3.ProjectOnPlane(nextTurn-PlayerOnMap,Vector3.up).sqrMagnitude>.0001f?Vector3.ProjectOnPlane(nextTurn-PlayerOnMap,Vector3.up):Vector3.forward).eulerAngles.y):0;
  public string RouteSummary {get;private set;}="Chọn điểm đến để chỉ đường";
  NavMeshQueryFilter Filter(){int type=0;if(day!=null&&day.coastalAgents!=null)foreach(var agent in day.coastalAgents)if(agent!=null){type=agent.agentTypeID;break;}return new NavMeshQueryFilter{agentTypeID=type,areaMask=NavMesh.AllAreas};}
  static float Length(Vector3[] corners){float d=0;for(int i=1;i<corners.Length;i++)d+=Vector3.Distance(corners[i-1],corners[i]);return d;}
  static Vector3[] Path(Vector3 a,Vector3 b,NavMeshQueryFilter filter){if(!NavMesh.SamplePosition(a,out var start,1f,filter)||Mathf.Abs(start.position.y-a.y)>1.2f||!NavMesh.SamplePosition(b,out var end,1f,filter)||Mathf.Abs(end.position.y-b.y)>1.2f)return null;var p=new NavMeshPath();return NavMesh.CalculatePath(start.position,end.position,filter,p)&&p.status==NavMeshPathStatus.PathComplete&&p.corners.Length>0?p.corners:null;}
  public void RebuildRoute(){routeLegs.Clear();departure=arrival=-1;walkingDistance=0;if(!HasWaypoint||source==null||source.player==null){RouteSummary="Chọn điểm đến để chỉ đường";return;}var from=PlayerOnMap;var to=Waypoint;var filter=Filter();routedFrom=from;routedTo=Waypoint;routeDirty=false;routeAt=Time.unscaledTime+.75f;
   // House markers may be on a wall: approach the real threshold instead of the building center.
   IssumDoor closest=null;float best=4.5f;foreach(var door in SelectedName.StartsWith("Nhà",StringComparison.OrdinalIgnoreCase)?FindObjectsByType<IssumDoor>():Array.Empty<IssumDoor>()){float d=Vector3.Distance(door.threshold,to);if(d<best){best=d;closest=door;}}if(SelectedName=="Nhà Vọng Triều"){var house=GameObject.Find("Nhà Gỗ Vọng Triều");if(house!=null){var entrance=house.GetComponentInChildren<IssumDoor>();if(entrance!=null)closest=entrance;}}if(closest!=null)to=closest.threshold+closest.outward.normalized*.35f;
   if(Vector3.Distance(from,to)<.65f){RouteSummary="Đã tới điểm đến";nextTurn=to;return;}
   var direct=Path(from,to,filter);if(direct!=null){routeLegs.Add(new RouteLeg{points=direct});walkingDistance=Length(direct);RouteSummary="Đi bộ · "+walkingDistance.ToString("0")+" m";}
   else if(day!=null&&day.notes!=null&&day.notes.landingPoints!=null){var docks=day.notes.landingPoints;var starts=new Vector3[docks.Length][];var ends=new Vector3[docks.Length][];for(int i=0;i<docks.Length;i++)if(docks[i]!=null){starts[i]=Path(from,docks[i].position,filter);ends[i]=Path(docks[i].position,to,filter);}float score=float.PositiveInfinity;for(int i=0;i<docks.Length;i++)for(int j=0;j<docks.Length;j++)if(i!=j&&starts[i]!=null&&ends[j]!=null){float cost=Length(starts[i])+Length(ends[j])+Vector3.Distance(docks[i].position,docks[j].position)*.15f;if(cost<score){score=cost;departure=i;arrival=j;}}
    if(departure>=0){routeLegs.Add(new RouteLeg{points=starts[departure]});routeLegs.Add(new RouteLeg{sea=true,points=new[]{docks[departure].position,docks[arrival].position}});routeLegs.Add(new RouteLeg{points=ends[arrival]});walkingDistance=Length(starts[departure])+Length(ends[arrival]);RouteSummary="Qua bến · đi bộ "+walkingDistance.ToString("0")+" m";}}
   if(routeLegs.Count==0)RouteSummary="Chưa có lối đi tới điểm này";
   nextTurn=to;if(routeLegs.Count>0){var corners=routeLegs[0].points;nextTurn=corners[corners.Length-1];foreach(var p in corners)if(Vector3.ProjectOnPlane(p-from,Vector3.up).sqrMagnitude>.16f){nextTurn=p;break;}}
   routedFrom=from;routedTo=Waypoint;routeDirty=false;routeAt=Time.unscaledTime+.75f;
  }
  void UpdateRoute(){if(!HasWaypoint)return;if(routeDirty||Time.unscaledTime>=routeAt&&((PlayerOnMap-routedFrom).sqrMagnitude>.04f||(Waypoint-routedTo).sqrMagnitude>.01f))RebuildRoute();}
  void DrawRouteMap(float scale){UpdateRoute();foreach(var leg in routeLegs)for(int i=1;i<leg.points.Length;i++){var a=ScreenForWorld(leg.points[i-1])-mapRect.position;var b=ScreenForWorld(leg.points[i])-mapRect.position;if(leg.sea){int n=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)/12));for(int j=0;j<n;j+=2)DrawLine(Vector2.Lerp(a,b,j/(float)n),Vector2.Lerp(a,b,Mathf.Min(j+1,n)/(float)n),new Color(.4f,.82f,1,.8f),2*scale);}else DrawLine(a,b,new Color(1,.79f,.31f,.95f),3*scale);}}
  public void DrawMinimapRoute(Rect rect,float scale){if(!HasWaypoint||source==null)return;foreach(var leg in routeLegs){if(leg.sea)continue;for(int i=1;i<leg.points.Length;i++){Vector2 a=source.LocalPositionFor(leg.points[i-1]),b=source.LocalPositionFor(leg.points[i]);int steps=Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(a,b)*rect.width/4),1,100);for(int j=0;j<=steps;j++){var p=Vector2.Lerp(a,b,j/(float)steps);if((p-Vector2.one*.5f).sqrMagnitude>.215f)continue;Fill(new Rect(rect.x+p.x*rect.width-1.5f*scale,rect.y+p.y*rect.height-1.5f*scale,3*scale,3*scale),new Color(1,.79f,.31f,.9f),2*scale);}}}}
  void OnGUIRoute(){if(open||!HasWaypoint||source==null||Time.timeScale<=0||Cursor.lockState!=CursorLockMode.Locked||IslandResidentSocial.BlocksGameplayInput)return;var mini=IssumMinimap.Layout(Screen.width,Screen.height);float width=Mathf.Clamp(mini.width+35,190,285);var rect=new Rect(Screen.width-width-15,mini.yMax+72,width,105);Chrome.Panel(rect,14,new Color(.07f,.13f,.17f,.60f));var style=new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=13};style.normal.textColor=new Color(.94f,.94f,.86f);GUI.Label(new Rect(rect.x+12,rect.y+7,width-24,24),SelectedName,style);string hint=RouteSummary;if(HasWalkingRoute){var delta=nextTurn-PlayerOnMap;float angle=NavigationTurnAngle;hint=(Mathf.Abs(angle)<25?"↑ Đi thẳng":angle>0?"→ Rẽ phải":"← Rẽ trái")+" · "+delta.magnitude.ToString("0")+" m";if(RequiresBoat){var names=day.notes.destinations;string boatHint="Chuột phải chọn "+(arrival<names.Length?names[arrival]:"đảo đích");hint=delta.magnitude<.65f?"Tại bến · "+boatHint:hint+"\nTới bến · "+boatHint;}}if(IssumRoomEntrance.Active!=null)hint="Ra khỏi nhà để tiếp tục chỉ đường";GUI.Label(new Rect(rect.x+12,rect.y+33,width-24,65),hint==RouteSummary?RouteSummary:RouteSummary+"\n"+hint,style);}
 }
}





