using System;
using UnityEngine;

namespace FloatingIslandDefense
{
    [DisallowMultipleComponent]
    public sealed class IssumMinimap : MonoBehaviour
    {
        [Serializable] public struct Point
        {
            public string kind;
            public Vector3 world;
        }

        public Texture2D island;
        public Texture2D[] icons;
        public Transform player;
        public Vector2 mapCenter;
        public float mapWidth;
        public Point[] points;
        private Texture2D rim;
        private Texture2D Rim
        {
            get
            {
                if(rim!=null)return rim;
                const int size=128;
                rim=new Texture2D(size,size,TextureFormat.RGBA32,false);
                rim.wrapMode=TextureWrapMode.Clamp;
                for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                {
                    float radius=new Vector2((x+.5f)/64f-1,(y+.5f)/64f-1).magnitude;
                    float alpha=Mathf.Clamp01((1-radius)*128)*Mathf.Clamp01((radius-.945f)*128);
                    rim.SetPixel(x,y,new Color(.89f,.95f,1f,alpha));
                }
                rim.Apply();
                return rim;
            }
        }
        private void OnDestroy(){if(rim!=null)Destroy(rim);}

        public Vector2 PositionFor(Vector3 world)
        {
            return new Vector2((world.x - mapCenter.x) / mapWidth + .5f, .5f - (world.z - mapCenter.y) / mapWidth);
        }

        public static Rect Layout(int width, int height)
        {
            float diameter = Mathf.Clamp(Mathf.Min(width, height) * .24f, 102f, 220f);
            float margin = Mathf.Clamp(height * .025f, 10f, 24f);
            return new Rect(width - diameter - margin, margin, diameter, diameter);
        }

        private void OnGUI()
        {
            if (IslandLife.UI.IslandWorldMap.IsOpen || island == null || player == null || icons == null || icons.Length < 5) return;
            var rect = Layout(Screen.width, Screen.height);
            if(Event.current.type==EventType.MouseUp&&Event.current.button==0&&
                Vector2.Distance(Event.current.mousePosition,rect.center)<rect.width*.5f&&IslandLife.UI.IslandWorldMap.Active!=null)
            {IslandLife.UI.IslandWorldMap.Active.Toggle();Event.current.Use();return;}
            if(Event.current.type!=EventType.Repaint)return;
            var overlay=IslandLife.UI.IslandWorldMap.Active;
            if(overlay!=null&&overlay.day!=null)IslandLife.UI.IslandLiquidChrome.For(overlay.day.atmosphere.playerView).Panel(new Rect(rect.x-5,rect.y-5,rect.width+10,rect.height+10),(rect.width+10)*.5f,new Color(.40f,.49f,.54f,.28f));
            var oldColor=GUI.color;GUI.color=new Color(oldColor.r,oldColor.g,oldColor.b,oldColor.a*.92f);
            GUI.DrawTexture(rect, island, ScaleMode.StretchToFill, true);
            GUI.color=oldColor;
            GUI.DrawTexture(new Rect(rect.x-3,rect.y-3,rect.width+6,rect.height+6),Rim);
            float size = rect.width * .069f;
            foreach (var point in points)
            {
                int index = point.kind == "Home" ? 1 : point.kind == "Market" ? 2 : point.kind == "Work" ? 3 : 4;
                DrawMarker(rect, PositionFor(point.world), icons[index], size, 0f);
            }
            var room = IssumRoomEntrance.Active;
            Vector3 playerOnMap = room != null ? room.islandReturn.position : player.position;
            DrawMarker(rect, PositionFor(playerOnMap), icons[0], size * 1.38f, player.eulerAngles.y);
        }

        private static void DrawMarker(Rect map, Vector2 position, Texture2D icon, float size, float yaw)
        {
            if (icon == null || (position - Vector2.one * .5f).sqrMagnitude > .46f * .46f) return;
            var point = map.position + position * map.width;
            var previous = GUI.matrix;
            GUIUtility.RotateAroundPivot(yaw, point);
            GUI.DrawTexture(new Rect(point.x - size * .5f, point.y - size * .5f, size, size), icon, ScaleMode.StretchToFill, true);
            GUI.matrix = previous;
        }
    }
}

