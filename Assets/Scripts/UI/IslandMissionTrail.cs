using System.Collections.Generic;
using FloatingIslandDefense;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace IslandLife.UI
{
    public sealed partial class IslandWorldMap
    {
        // Copies only the walking leg on the actor's side of the water. Never exposes mutable route storage.
        public int CopyCurrentWalkingLeg(List<Vector3> points, out Vector3 destination, out bool boat, out bool arrived)
        {
            points.Clear();UpdateRoute();boat=RequiresBoat;
            arrived=HasWaypoint&&routeLegs.Count==0&&RouteSummary.StartsWith("Đã tới",System.StringComparison.Ordinal);
            destination=arrived?nextTurn:Waypoint;
            if(!HasWaypoint||routeLegs.Count==0||routeLegs[0].sea)return 0;
            var leg=routeLegs[0].points;for(int i=0;i<leg.Length;i++)points.Add(leg[i]);
            if(leg.Length>0)destination=leg[leg.Length-1];return points.Count;
        }
    }

    // A pooled visual layer over the existing map route. It never changes a waypoint or gameplay collider.
    [DefaultExecutionOrder(250),DisallowMultipleComponent]
    public sealed class IslandMissionTrail:MonoBehaviour
    {
        public FirstDay day;
        public IslandWorldMap worldMap;
        [Range(8,32)]public int markerLimit=24;
        [Range(.4f,1.4f)]public float spacing=.72f;
        [Range(6,24)]public float previewDistance=18;
        public int VisibleMarkerCount{get;private set;}
        public Vector3 CurrentTarget{get;private set;}
        public bool FollowingMission{get;private set;}
        public bool LeadsToBoat{get;private set;}
        public bool BeaconVisible=>ring!=null&&ring.gameObject.activeSelf;
        public int LocalPathCorners=>corners.Count;
        public float VisiblePathLength{get;private set;}
        public bool DirectionArrowsVisible{get;private set;}=true;
        public static string DirectionArrowPreferenceKey
        {
            get
            {
#if UNITY_EDITOR
                return "IslandLife.MissionTrail.DirectionArrows.v1" + UnityEditor.SessionState.GetString("IslandLife.Final.SaveSuffix", "");
#else
                return "IslandLife.MissionTrail.DirectionArrows.v1";
#endif
            }
        }
        readonly List<Vector3> corners=new List<Vector3>(64);
        readonly RaycastHit[] hits=new RaycastHit[24];
        readonly RaycastHit[] terrainHits=new RaycastHit[48];
        NavMeshQueryFilter groundQuery;
        Transform poolRoot,ring,diamond;
        Transform[] arrows;
        Mesh arrowMesh,ringMesh,diamondMesh;
        Material missionMaterial,manualMaterial;
        CoastalFieldNotes notes;
        float nextRefresh;
        Vector3 lastPosition,lastWaypoint,beaconBase;
        bool hadWaypoint;
        GUIStyle promptStyle;

        void Start()
        {
            DirectionArrowsVisible=PlayerPrefs.GetInt(DirectionArrowPreferenceKey,1)!=0;
            if(day==null)day=GetComponent<FirstDay>();
            if(worldMap==null)worldMap=FindAnyObjectByType<IslandWorldMap>();
            if(day!=null)notes=day.notes;
            groundQuery=new NavMeshQueryFilter{agentTypeID=0,areaMask=NavMesh.AllAreas};
            if(day!=null&&day.coastalAgents!=null)foreach(var agent in day.coastalAgents)if(agent!=null){groundQuery.agentTypeID=agent.agentTypeID;break;}
            var shader=Resources.Load<Shader>("IslandLifeUI/IslandMissionTrail");
            if(shader==null||!shader.isSupported){Debug.LogError("Island mission trail shader unavailable",this);enabled=false;return;}
            missionMaterial=new Material(shader){name="Mission trail • gold",enableInstancing=true};missionMaterial.SetColor("_BaseColor",new Color(1,.76f,.27f,.82f));
            manualMaterial=new Material(shader){name="Selected destination trail • blue",enableInstancing=true};manualMaterial.SetColor("_BaseColor",new Color(.35f,.83f,1,.72f));
            arrowMesh=Arrow();ringMesh=Ring();diamondMesh=Diamond();poolRoot=new GameObject("Dẫn đường • dấu chân và điểm nhiệm vụ").transform;poolRoot.SetParent(transform,false);
            arrows=new Transform[Mathf.Clamp(markerLimit,8,32)];for(int i=0;i<arrows.Length;i++)arrows[i]=Visual("Mũi tên đường đi "+i,arrowMesh);
            ring=Visual("Vòng đích trên mặt đất",ringMesh);diamond=Visual("Dấu đích ba chiều",diamondMesh);Hide();
        }
        Transform Visual(string label,Mesh mesh)
        {
            var node=new GameObject(label).transform;node.SetParent(poolRoot,false);node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=node.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=missionMaterial;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;return node;
        }
        bool Allowed()
        {
            // The existing interface creates its map in FirstDay's first Update, after Start.
            if(worldMap==null)worldMap=IslandWorldMap.Active;
            return day!=null&&day.CareerPlaying&&notes!=null&&notes.player!=null&&worldMap!=null&&Time.timeScale>0&&Cursor.lockState==CursorLockMode.Locked&&
                !CoastalFieldNotes.BlocksGameplayInput&&!IslandWorldMap.BlocksGameplayInput&&!IslandResidentSocial.BlocksGameplayInput&&!IslandPlayModes.MenuOpen&&
                IssumRoomEntrance.Active==null&&!notes.IsInsidePhysicalHome()&&(CoastalSeafaring.Active==null||!CoastalSeafaring.Active.IsBoarded);
        }
        void LateUpdate()
        {
            if(arrows==null)return;
            if(Allowed()&&!FirstDay.StoryScreenActive&&Input.GetKeyDown(KeyCode.F8))SetDirectionArrows(!DirectionArrowsVisible);
            if(!Allowed()||!worldMap.HasWaypoint){Hide();hadWaypoint=false;return;}
            var position=notes.player.position;
            if(!hadWaypoint||Time.unscaledTime>=nextRefresh||(lastPosition-position).sqrMagnitude>.09f||(lastWaypoint-worldMap.Waypoint).sqrMagnitude>.01f)
            {nextRefresh=Time.unscaledTime+.35f;lastPosition=position;lastWaypoint=worldMap.Waypoint;hadWaypoint=true;RefreshVisuals();}
            if(diamond.gameObject.activeSelf){diamond.position=beaconBase+Vector3.up*(.27f+Mathf.Sin(Time.time*2.3f)*.016f);diamond.rotation=Quaternion.Euler(0,Time.time*28,0);}
        }
        public void RefreshVisuals()
        {
            if(arrows==null||!Allowed()||!worldMap.HasWaypoint){Hide();return;}
            bool boat,arrived;worldMap.CopyCurrentWalkingLeg(corners,out var end,out boat,out arrived);CurrentTarget=end;LeadsToBoat=boat;
            var mission=day.Objective;FollowingMission=mission!=null&&(worldMap.Waypoint-mission.position).sqrMagnitude<.36f;
            var material=FollowingMission?missionMaterial:manualMaterial;VisibleMarkerCount=0;VisiblePathLength=0;
            float travelled=0,next=.65f;int count=0;
            for(int segment=1;DirectionArrowsVisible&&segment<corners.Count&&count<arrows.Length;segment++)
            {
                var a=corners[segment-1];var b=corners[segment];float length=Vector3.Distance(a,b);if(length<.001f)continue;
                while(next<=travelled+length&&next<=previewDistance&&count<arrows.Length)
                {
                    var p=Vector3.Lerp(a,b,(next-travelled)/length);
                    if(Ground(p,out var at,out var normal))
                    {
                        var direction=Vector3.ProjectOnPlane(b-a,normal);if(direction.sqrMagnitude>.001f){var marker=arrows[count++];marker.SetPositionAndRotation(at+normal*.012f,Quaternion.LookRotation(direction,normal));marker.GetComponent<MeshRenderer>().sharedMaterial=material;marker.gameObject.SetActive(true);VisiblePathLength=next;}
                    }
                    next+=Mathf.Max(.4f,spacing);
                }
                travelled+=length;if(next>previewDistance)break;
            }
            VisibleMarkerCount=count;for(int i=count;i<arrows.Length;i++)arrows[i].gameObject.SetActive(false);
            bool reachable=corners.Count>0||arrived;
            if(reachable&&Ground(end,out var goal,out var up))
            {
                beaconBase=goal;ring.SetPositionAndRotation(goal+up*.014f,Quaternion.FromToRotation(Vector3.up,up));ring.GetComponent<MeshRenderer>().sharedMaterial=material;diamond.GetComponent<MeshRenderer>().sharedMaterial=material;ring.gameObject.SetActive(true);diamond.gameObject.SetActive(true);
            }
            else{ring.gameObject.SetActive(false);diamond.gameObject.SetActive(false);}
        }
        bool Ground(Vector3 point,out Vector3 at,out Vector3 normal)
        {
            at=point;normal=Vector3.up;float best=float.MaxValue;int n=Physics.RaycastNonAlloc(new Ray(point+Vector3.up*.32f,Vector3.down),hits,1.0f,~(1<<2),QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){var hit=hits[i];if(hit.collider is CharacterController||hit.collider.GetComponentInParent<NavMeshAgent>()!=null||hit.normal.y<.45f||hit.point.y>point.y+.11f||IsWater(hit.collider)||!OnWalkingSurface(hit.point))continue;float gap=Mathf.Abs(hit.point.y-point.y);if(gap<best){best=gap;at=hit.point;normal=hit.normal;}}
            if(best<float.MaxValue)return true;
            // NavMesh corners preserve turns, not every rise between them. Recover rolling ground at the same XZ.
            // The wide search accepts only registered terrain/connectors, so a roof cannot become a route marker.
            float highest=float.NegativeInfinity;n=Physics.RaycastNonAlloc(new Ray(point+Vector3.up*4,Vector3.down),terrainHits,8,~(1<<2),QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
            {var hit=terrainHits[i];if(!IslandRegionContext.IsGroundSurface(hit.collider)||hit.normal.y<.45f||hit.point.y<=highest||IsWater(hit.collider)||!OnWalkingSurface(hit.point))continue;highest=hit.point.y;at=hit.point;normal=hit.normal;}
            return highest>float.NegativeInfinity;
        }
        bool OnWalkingSurface(Vector3 point)
        {return NavMesh.SamplePosition(point,out var hit,.2f,groundQuery)&&Mathf.Abs(hit.position.y-point.y)<.15f&&Vector3.ProjectOnPlane(hit.position-point,Vector3.up).sqrMagnitude<.0225f;}
        static bool IsWater(Collider collider)
        {
            var renderer=collider.GetComponent<Renderer>();var material=renderer!=null?renderer.sharedMaterial:null;
            string value=collider.name+" "+(material!=null&&material.shader!=null?material.shader.name:"");
            return value.IndexOf("Ocean",System.StringComparison.OrdinalIgnoreCase)>=0||value.IndexOf("Water",System.StringComparison.OrdinalIgnoreCase)>=0||value.IndexOf("Mặt biển",System.StringComparison.OrdinalIgnoreCase)>=0;
        }
        void Hide()
        {
            VisibleMarkerCount=0;VisiblePathLength=0;if(arrows!=null)foreach(var arrow in arrows)if(arrow!=null)arrow.gameObject.SetActive(false);if(ring!=null)ring.gameObject.SetActive(false);if(diamond!=null)diamond.gameObject.SetActive(false);
        }
        public void CopyVisibleMarkerPositions(List<Vector3> positions){positions.Clear();if(arrows==null)return;foreach(var arrow in arrows)if(arrow!=null&&arrow.gameObject.activeSelf)positions.Add(arrow.position);}
        public void SetDirectionArrows(bool visible,bool persist=true)
        {
            DirectionArrowsVisible=visible;
            if(persist){PlayerPrefs.SetInt(DirectionArrowPreferenceKey,visible?1:0);PlayerPrefs.Save();}
            RefreshVisuals();
        }
        void OnDisable(){Hide();hadWaypoint=false;}
        void OnGUI()
        {
            if(Allowed())GUI.Label(new Rect(20,Screen.height-26,290,22),"F8 · Mũi tên đường: "+(DirectionArrowsVisible?"Bật":"Tắt"));
            if(IslandMissionDistanceHUD.ReplacesWorldMarker(day))return;
            if(!BeaconVisible||!Allowed()||day.atmosphere==null||day.atmosphere.playerView==null)return;
            float distance=Vector3.ProjectOnPlane(notes.player.position-CurrentTarget,Vector3.up).magnitude;if(distance>1.5f)return;
            var camera=day.atmosphere.playerView;var labelPoint=beaconBase+Vector3.up*.38f;var ray=labelPoint-camera.transform.position;int n=Physics.RaycastNonAlloc(new Ray(camera.transform.position,ray.normalized),hits,ray.magnitude,~(1<<2),QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)if(hits[i].distance<ray.magnitude-.18f&&!hits[i].transform.IsChildOf(notes.player)&&!(hits[i].collider is CharacterController))return;
            var screen=camera.WorldToScreenPoint(labelPoint);if(screen.z<=0||screen.x<40||screen.x>Screen.width-40||screen.y<30||screen.y>Screen.height-30)return;
            string label=LeadsToBoat?"[Chuột phải] Chọn đảo đích":FollowingMission?"[F] Tương tác nhiệm vụ":"Đã tới điểm đã chọn";
            if(FollowingMission&&day.HasTrackedCareerMission)
                label=day.careers.ActiveJob==IslandResidentSocial.Job.Farm&&day.careers.Step<3?"[H] Chăm ruộng":day.careers.ActiveJob==IslandResidentSocial.Job.Fishing&&day.careers.Step<2?"[H] Thả câu / kéo câu":"[T] Nói chuyện và giao việc";
            else
            {var contracts=day.GetComponent<IslandExpeditionContracts>();if(FollowingMission&&day.HasLocalIslandMission&&contracts!=null)label=contracts.HasActiveContract?(contracts.CurrentStep==null?"[U] Nhận thưởng":"Giữ [U] Làm việc"):"[U] Nhận hợp đồng";}
            if(promptStyle==null){promptStyle=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,fontSize=14};promptStyle.normal.textColor=new Color(1,.88f,.57f);}
            GUI.Label(new Rect(screen.x-150,Screen.height-screen.y-16,300,32),label,promptStyle);
        }
        static Mesh Arrow()
        {
            var v=new List<Vector3>();var t=new List<int>();
            AddStrip(v,t,new Vector3(-.10f,0,-.055f),new Vector3(0,0,.085f),.027f);AddStrip(v,t,new Vector3(0,0,.085f),new Vector3(.10f,0,-.055f),.027f);return MeshOf("Ground direction chevron",v,t);
        }
        static void AddStrip(List<Vector3> vertices,List<int> triangles,Vector3 a,Vector3 b,float width)
        {var side=Vector3.Cross((b-a).normalized,Vector3.up)*width*.5f;int i=vertices.Count;vertices.AddRange(new[]{a-side,b-side,b+side,a+side});triangles.AddRange(new[]{i,i+2,i+1,i,i+3,i+2});}
        static Mesh Ring()
        {var v=new List<Vector3>();var t=new List<int>();for(int i=0;i<32;i++){float a=i*Mathf.PI/16,b=(i+1)*Mathf.PI/16;int n=v.Count;v.AddRange(new[]{new Vector3(Mathf.Cos(a)*.17f,0,Mathf.Sin(a)*.17f),new Vector3(Mathf.Cos(b)*.17f,0,Mathf.Sin(b)*.17f),new Vector3(Mathf.Cos(b)*.185f,0,Mathf.Sin(b)*.185f),new Vector3(Mathf.Cos(a)*.185f,0,Mathf.Sin(a)*.185f)});t.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});}return MeshOf("Target ground ring",v,t);}
        static Mesh Diamond()
        {var v=new List<Vector3>();var t=new List<int>();for(int i=0;i<4;i++){float a=i*Mathf.PI/2,b=(i+1)*Mathf.PI/2;var p=new Vector3(Mathf.Cos(a)*.045f,0,Mathf.Sin(a)*.045f);var q=new Vector3(Mathf.Cos(b)*.045f,0,Mathf.Sin(b)*.045f);int n=v.Count;v.AddRange(new[]{Vector3.up*.075f,q,p,-Vector3.up*.075f,p,q});t.AddRange(new[]{n,n+1,n+2,n+3,n+4,n+5});}return MeshOf("Target floating diamond",v,t);}
        static Mesh MeshOf(string name,List<Vector3> vertices,List<int> triangles){var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;}
        void OnDestroy(){if(poolRoot!=null)Destroy(poolRoot.gameObject);if(arrowMesh!=null)Destroy(arrowMesh);if(ringMesh!=null)Destroy(ringMesh);if(diamondMesh!=null)Destroy(diamondMesh);if(missionMaterial!=null)Destroy(missionMaterial);if(manualMaterial!=null)Destroy(manualMaterial);}
    }
}
