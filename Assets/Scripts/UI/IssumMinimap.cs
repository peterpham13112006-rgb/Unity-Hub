using System;
using System.Collections.Generic;
using UnityEngine;
using IslandLife.UI;

namespace FloatingIslandDefense
{
    [DisallowMultipleComponent]
    public sealed class IssumMinimap : MonoBehaviour
    {
        [Serializable] public struct Point { public string kind; public Vector3 world; }
        public Texture2D island;
        public Texture2D[] icons;
        public Transform player;
        public Vector2 mapCenter;
        public float mapWidth;
        public Point[] points;
        public float visibleWorldWidth = 38;
        public Vector3 PlayerOnMap => IssumRoomEntrance.Active != null && IssumRoomEntrance.Active.islandReturn != null
            ? IssumRoomEntrance.Active.islandReturn.position : player.position;
        public float DisplayWidth => Mathf.Clamp(visibleWorldWidth, 12, Mathf.Max(12, mapWidth));
        public string AreaName { get {
            return IslandLife.IslandRegionContext.RegionName(IslandLife.IslandRegionContext.RegionFor(PlayerOnMap)).ToUpperInvariant();
        } }
        private Material face;
        private GUIStyle text, small;
        private readonly List<Vector2> occupied = new List<Vector2>(64);

        public Vector2 PositionFor(Vector3 world) => new Vector2((world.x-mapCenter.x)/mapWidth+.5f,.5f-(world.z-mapCenter.y)/mapWidth);
        public Vector2 LocalPositionFor(Vector3 world) => new Vector2(.5f+(world.x-PlayerOnMap.x)/DisplayWidth,.5f-(world.z-PlayerOnMap.z)/DisplayWidth);
        public static Rect Layout(int width,int height)
        {
            float diameter=Mathf.Clamp(Mathf.Min(width,height)*.255f,124,230);
            float margin=Mathf.Clamp(height*.028f,12,26);
            return new Rect(width-diameter-margin,margin,diameter,diameter);
        }
        private static void Fill(Rect r,Color c,float radius=0) => GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,radius);
        private static void Ring(Rect r,Color c,float width)
        { GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,width,r.width*.5f); }
        private void Styles(float s)
        {
            if(text==null){text=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,wordWrap=false};small=new GUIStyle(text){fontStyle=FontStyle.Normal};}
            text.fontSize=Mathf.Max(11,Mathf.RoundToInt(12*s));small.fontSize=Mathf.Max(10,Mathf.RoundToInt(10*s));
            text.normal.textColor=new Color(.94f,.98f,1);small.normal.textColor=new Color(.78f,.88f,.90f);
        }
        private bool Marker(Rect map,Vector3 world,int icon,float size,Color color,bool edge=false,float yaw=0)
        {
            Vector2 delta=LocalPositionFor(world)-Vector2.one*.5f;
            bool outside=delta.magnitude>.425f;
            if(outside&&!edge)return false;
            if(outside)delta=delta.normalized*.425f;
            var p=map.center+delta*map.width;
            if(!edge){foreach(var old in occupied)if(Vector2.Distance(old,p)<size*1.2f)return false;occupied.Add(p);}
            Fill(new Rect(p.x-size*.62f,p.y-size*.62f,size*1.24f,size*1.24f),new Color(.02f,.055f,.065f,.86f),size);
            var matrix=GUI.matrix;var previous=GUI.color;
            if(yaw!=0)GUIUtility.RotateAroundPivot(yaw,p);
            GUI.color=color;
            if(icons!=null&&icon>=0&&icon<icons.Length&&icons[icon]!=null)GUI.DrawTexture(new Rect(p.x-size*.5f,p.y-size*.5f,size,size),icons[icon]);
            else Fill(new Rect(p.x-size*.25f,p.y-size*.25f,size*.5f,size*.5f),color,size);
            GUI.color=previous;GUI.matrix=matrix;
            return true;
        }
        private void OnGUI()
        {
            if(IslandLife.FirstDay.StoryScreenActive||IslandWorldMap.IsOpen||island==null||player==null||mapWidth<=0)return;
            var map=Layout(Screen.width,Screen.height);var overlay=IslandWorldMap.Active;
            var e=Event.current;
            if(e.type==EventType.MouseUp&&e.button==0&&Vector2.Distance(e.mousePosition,map.center)<map.width*.5f&&overlay!=null)
            {overlay.Toggle();e.Use();return;}
            if(e.type!=EventType.Repaint)return;
            int depth=GUI.depth;GUI.depth=-790;
            float s=map.width/200;Styles(s);
            var camera=overlay!=null&&overlay.day!=null&&overlay.day.atmosphere!=null?overlay.day.atmosphere.playerView:Camera.main;
            var chrome=IslandLiquidChrome.For(camera);
            chrome.Panel(new Rect(map.x-5*s,map.y-5*s,map.width+10*s,map.height+10*s),(map.width+10*s)*.5f,new Color(.21f,.33f,.36f,.36f));
            if(face==null){var shader=Resources.Load<Shader>("IslandLifeUI/IslandMinimap");if(shader!=null&&shader.isSupported)face=new Material(shader){hideFlags=HideFlags.HideAndDontSave};}
            if(face!=null){var uv=PositionFor(PlayerOnMap);face.SetVector("_View",new Vector4(uv.x,1-uv.y,DisplayWidth/mapWidth,0));Graphics.DrawTexture(map,island,face);}
            else GUI.DrawTexture(map,island,ScaleMode.StretchToFill,true,0,Color.white,0,map.width*.5f);
            Ring(map,new Color(.73f,.91f,.94f,.62f),1.5f*s);
            Ring(new Rect(map.x-4*s,map.y-4*s,map.width+8*s,map.height+8*s),new Color(.86f,.95f,1,.28f),.8f*s);
            if(overlay!=null)overlay.DrawMinimapRoute(map,s);
            occupied.Clear();
            // Priority markers reserve space before ordinary landmarks.
            if(overlay!=null&&overlay.day!=null&&overlay.day.Objective!=null)
                Marker(map,overlay.day.Objective.position,-1,13*s,new Color(1,.78f,.30f),true);
            if(overlay!=null&&overlay.HasWaypoint)Marker(map,overlay.Waypoint,-1,12*s,new Color(.35f,.94f,1),true);
            if(points!=null)foreach(var p in points){int icon=p.kind=="Home"?1:p.kind=="Market"?2:p.kind=="Work"?3:4;Marker(map,p.world,icon,11*s,p.kind=="Market"?new Color(1,.82f,.49f):new Color(.86f,.94f,.94f));}
            Fill(new Rect(map.center.x-11*s,map.center.y-11*s,22*s,22*s),new Color(.22f,.9f,1,.18f),11*s);
            Marker(map,PlayerOnMap,0,18*s,Color.white,true,camera!=null?camera.transform.eulerAngles.y:player.eulerAngles.y);
            Fill(new Rect(map.center.x-10*s,map.y-5*s,20*s,20*s),new Color(.035f,.105f,.13f,.95f),10*s);
            GUI.Label(new Rect(map.center.x-10*s,map.y-5*s,20*s,20*s),"N",text);
            var scaleBar=new Rect(map.center.x-17*s,map.yMax-25*s,34*s,2*s);Fill(scaleBar,new Color(.93f,.97f,1,.8f));
            GUI.Label(new Rect(map.center.x-30*s,map.yMax-22*s,60*s,17*s),(DisplayWidth*.17f).ToString("0")+" m",small);
            var footer=new Rect(map.x-3*s,map.yMax+11*s,map.width+6*s,47*s);
            chrome.Panel(footer,16*s,new Color(.075f,.18f,.20f,.50f));
            GUI.Label(new Rect(footer.x,footer.y+3*s,footer.width,19*s),AreaName,text);
            string hint=overlay!=null&&overlay.HasWaypoint?Vector3.ProjectOnPlane(overlay.Waypoint-PlayerOnMap,Vector3.up).magnitude.ToString("0")+" m · Điểm đã chọn":"Tab · Bản đồ    Alt · Chuột";
            GUI.Label(new Rect(footer.x,footer.y+23*s,footer.width,18*s),hint,small);
            GUI.depth=depth;
        }
        private void OnDestroy(){if(face!=null)Destroy(face);}
    }
}



