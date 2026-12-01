using FloatingIslandDefense;
using UnityEngine;

namespace IslandLife
{
    public sealed class CoastalExpedition : MonoBehaviour
    {
        public FirstDay day;
        public Transform relicPoint, gatePoint;
        public GameObject displayedRelic;
        public IssumDoor castleGate;
        private GUIStyle compass;
        public Transform Objective => day != null && day.BeaconLit ?
            day.ExpeditionStage == 0 ? relicPoint : day.ExpeditionStage == 1 ? gatePoint : null : null;

        public void SetRelicVisible(bool visible)
        {
            if(displayedRelic!=null) displayedRelic.SetActive(visible);
        }

        public bool OpenCastleGate()
        {
            if (castleGate==null || !castleGate.isActiveAndEnabled) return false;
            if (castleGate.IsMoving) castleGate.Advance(1f);
            return castleGate.IsOpen || castleGate.TryToggle(null);
        }

        private void OnGUI()
        {
            if (Event.current.type!=EventType.Repaint || Time.timeScale<=0 || day==null ||
                !day.BeaconLit || IssumRoomEntrance.Active!=null) return;
            var player=day.notes.player;
            int heading=Mathf.RoundToInt(Mathf.Repeat(player.eulerAngles.y,360));
            var objective=Objective;
            string label;
            if (objective==null) label=$"La bàn {heading:000}°";
            else
            {
                var travel=Vector3.ProjectOnPlane(objective.position-player.position,Vector3.up);
                float angle=Vector3.SignedAngle(player.forward,travel,Vector3.up);
                string direction=Mathf.Abs(angle)<18 ? "▲" : Mathf.Abs(angle)>155 ? "▼" : angle>0 ? "▶" : "◀";
                label=$"{direction}  {heading:000}°  ·  {travel.magnitude:0} m";
            }
            compass ??= new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=14,fontStyle=FontStyle.Bold};
            compass.normal.textColor=new Color(.97f,.81f,.49f);
            var rect=new Rect((Screen.width-145)*.5f,18,145,29);
            GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.035f,.075f,.10f,.88f),0,7);
            GUI.Label(rect,label,compass);
        }
    }
}
