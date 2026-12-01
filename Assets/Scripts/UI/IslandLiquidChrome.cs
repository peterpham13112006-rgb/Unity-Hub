using UnityEngine;

namespace IslandLife.UI
{
    // Một ảnh nền làm mờ dùng chung cho menu, HUD và bản đồ; không cần camera phụ.
    public sealed class IslandLiquidChrome : MonoBehaviour
    {
        private static IslandLiquidChrome active;
        public Camera source;
        private QuestLiquidGlass capture;
        private Material face;
        private GUIStyle label;
        public int CapturedFrames => capture != null ? capture.CapturedFrames : 0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() { active = null; }
        public static IslandLiquidChrome For(Camera camera)
        {
            if (active == null)
            {
                var go = new GameObject("UI • Kính lỏng dùng chung");
                active = go.AddComponent<IslandLiquidChrome>();
            }
            active.source = camera;
            if(active.capture!=null)active.capture.source=camera;
            return active;
        }
        private void Awake()
        {
            capture=gameObject.AddComponent<QuestLiquidGlass>();
            var shader=Resources.Load<Shader>("IslandLifeUI/IslandMenuGlass");
            if(shader!=null&&shader.isSupported)face=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
        }
        public void Panel(Rect rect,float radius,Color tint,float lift=0)
        {
            if(Event.current.type!=EventType.Repaint)return;
            GUI.DrawTexture(new Rect(rect.x,rect.y+4,rect.width,rect.height),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(0,0,0,.16f),0,radius);
            if(face==null||capture.Backdrop==null||capture.CapturedFrames==0)
            {
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(tint.r,tint.g,tint.b,.75f),0,radius);
                return;
            }
            face.SetTexture("_SceneTex",capture.Backdrop);
            face.SetVector("_Panel",new Vector4(rect.x/Screen.width,rect.y/Screen.height,rect.width/Screen.width,rect.height/Screen.height));
            face.SetVector("_Size",new Vector4(rect.width,rect.height,radius,Mathf.Clamp(Screen.height/850f,.75f,1.3f)));
            face.SetColor("_Tint",tint);face.SetFloat("_Lift",lift);
            Graphics.DrawTexture(rect,Texture2D.whiteTexture,face);
        }
        public bool Button(Rect rect,string text,int fontSize=18)
        {
            bool hovered=rect.Contains(Event.current.mousePosition)&&GUI.enabled;
            bool clicked=GUI.Button(rect,GUIContent.none,GUIStyle.none);
            if(Event.current.type==EventType.Repaint)
            {
                Panel(rect,rect.height*.5f,new Color(.70f,.76f,.79f,hovered?.27f:.15f),hovered?.11f:.035f);
                if(label==null)label=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,wordWrap=false};
                label.fontSize=fontSize;label.normal.textColor=GUI.enabled?Color.white:new Color(1,1,1,.35f);
                GUI.Label(rect,text,label);
            }
            return clicked;
        }
        private void OnDestroy(){if(face!=null)Destroy(face);if(active==this)active=null;}
    }
}
