using System;
using System.Collections.Generic;
using FloatingIslandDefense;
using IslandSurvival.Player;
using UnityEngine;
using UnityEngine.AI;

namespace IslandLife
{
    // An additive pack built from the supplied, rigged WolfNew actor. Health/save/death remain Nightwatch's responsibility.
    [DisallowMultipleComponent]
    public sealed class IslandNightPack : MonoBehaviour
    {
        [Range(4,12)] public int maximumHunters = 12;
        public float chaseSpeed = 1.06f, spawnNear = 4.2f, spawnFar = 8.5f;
        public IssumNightwatch watch;
        public int ActiveCount { get { int n=0;foreach(var a in actors)if(a.root!=null&&a.root.gameObject.activeSelf)n++;return n; } }
        public int CurrentIsland { get; private set; } = -1;
        public int Bites { get; private set; }
        public int BlockedBites { get; private set; }
        public int BlockedMoves { get; private set; }
        public int SpawnedTotal { get; private set; }
        public int DeathsObserved { get; private set; }
        public float Travelled { get; private set; }
        public bool PlayerSheltered => watch!=null&&watch.day!=null&&IsSheltered(watch.day.notes.player.position);
        public IReadOnlyList<NavMeshAgent> Agents => agents;

        sealed class Hunter
        {
            public Transform root;
            public NavMeshAgent agent;
            public IssumWolfVisual visual;
            public NavMeshPath path = new NavMeshPath();
            public Vector3 den;
            public float routeAt, biteAt, strikeAt;
            public bool striking;
            public int seed;
        }
        struct Room { public Transform home; public IssumDoor door; public Bounds local; }
        readonly List<Hunter> actors = new List<Hunter>();
        readonly List<NavMeshAgent> agents = new List<NavMeshAgent>();
        readonly List<Room> rooms = new List<Room>();
        readonly RaycastHit[] rayHits = new RaycastHit[32];
        readonly Collider[] overlaps = new Collider[24];
        Func<float,Vector3,IssumNightwatch.Outcome> receiveBite;
        CharacterController playerCapsule;
        PlayerController playerMotion;
        NavMeshQueryFilter query;
        float populateAt, sharedBiteAt;
        bool initialized, wasDark, roomsCached;
        int nightSeed;

        public void Bind(IssumNightwatch owner,Func<float,Vector3,IssumNightwatch.Outcome> bite)
        {
            watch=owner;receiveBite=bite;
            if(owner!=null&&owner.day!=null&&owner.day.notes!=null&&owner.day.notes.player!=null)
            {playerCapsule=owner.day.notes.player.GetComponent<CharacterController>();playerMotion=owner.day.notes.player.GetComponent<PlayerController>();}
        }
        void OnDisable(){Clear();}
        void OnDestroy(){Clear();}
        // FirstDay can skip its Tick while a dialog is open; native NavMesh simulation must still be stopped.
        void Update(){if(initialized&&!CanTick(Time.deltaTime))StopAgents();}
        bool CanTick(float dt)=>dt>0&&Time.timeScale>0&&watch!=null&&watch.day!=null&&watch.day.CareerPlaying&&
            playerCapsule!=null&&playerCapsule.enabled&&!FirstDay.StoryScreenActive&&!IslandPlayModes.MenuOpen&&
            !IslandResidentSocial.BlocksGameplayInput&&!CoastalFieldNotes.BlocksGameplayInput&&!UI.IslandWorldMap.BlocksGameplayInput;

        public IssumNightwatch.Outcome Tick(float dt)
        {
            if(!CanTick(dt)){StopAgents();return default;}
            if(!watch.IsDark||IslandPlayModes.IsPeaceful){wasDark=false;Clear();return default;}
            if(!Initialize())return default;
            Vector3 player=watch.day.notes.player.position;
            int island=IslandRegionContext.RegionFor(player);
            if(!wasDark||island!=CurrentIsland)
            {Clear();CurrentIsland=island;wasDark=true;populateAt=Time.time+1.6f;sharedBiteAt=Time.time+2.0f;nightSeed++;}
            bool water=playerMotion!=null&&playerMotion.IsSwimming||CoastalSeafaring.Active!=null&&CoastalSeafaring.Active.IsBoarded;
            bool shelter=IsSheltered(player);
            if(island<0||water){Clear();return default;}
            bool announced=false;
            if(!shelter&&Time.time>=populateAt)
            {
                int before=ActiveCount;Populate(player,island);populateAt=Time.time+3.0f;announced=before==0&&ActiveCount>0;
            }
            foreach(var actor in actors)
            {
                if(actor.root==null||!actor.root.gameObject.activeSelf)continue;
                if(!actor.agent.enabled||!actor.agent.isOnNavMesh){actor.root.gameObject.SetActive(false);continue;}
                var previous=actor.root.position;var candidate=actor.agent.nextPosition;
                bool flee=shelter||watch.SafeAt(previous);
                if(watch.SafeAt(candidate)||!MoveIsClear(actor,previous,candidate))
                {
                    actor.agent.nextPosition=previous;actor.agent.ResetPath();actor.routeAt=Time.time+.45f;BlockedMoves++;
                }
                else {actor.root.position=candidate;Travelled+=Vector3.Distance(previous,candidate);}
                actor.agent.isStopped=false;
                if(Time.time>=actor.routeAt)
                {
                    actor.routeAt=Time.time+.40f+(actor.seed%4)*.035f;
                    var target=flee?actor.den:player+new Vector3(Mathf.Sin(actor.seed*2.4f),0,Mathf.Cos(actor.seed*2.4f))*.12f;
                    if(NavMesh.SamplePosition(target,out var goal,.45f,query)&&Mathf.Abs(goal.position.y-target.y)<.6f&&
                        NavMesh.CalculatePath(actor.root.position,goal.position,query,actor.path)&&actor.path.status==NavMeshPathStatus.PathComplete)
                        actor.agent.SetPath(actor.path);
                    else {actor.agent.ResetPath();actor.routeAt=Time.time+1;}
                }
                if(flee){actor.striking=false;continue;}
                float distance=Vector3.ProjectOnPlane(actor.root.position-player,Vector3.up).magnitude;
                bool inReach=distance<.61f&&Mathf.Abs(actor.root.position.y-player.y)<.32f;
                if(actor.striking&&Time.time>=actor.strikeAt)
                {
                    actor.striking=false;
                    if(inReach&&!IsSheltered(player)&&ClearBite(actor,player)&&Time.time>=sharedBiteAt&&receiveBite!=null)
                    {
                        sharedBiteAt=Time.time+.68f;Bites++;
                        var outcome=receiveBite((actor.seed%4==0?10:7)+(watch.Nights>1?2:0),actor.root.position);
                        if(!watch.IsDark){DeathsObserved++;Clear();wasDark=false;}
                        return outcome;
                    }
                    BlockedBites++;
                }
                if(!actor.striking&&inReach&&Time.time>=actor.biteAt&&Time.time>=sharedBiteAt)
                {
                    if(!ClearBite(actor,player)){BlockedBites++;actor.biteAt=Time.time+.4f;continue;}
                    actor.biteAt=Time.time+1.55f;actor.strikeAt=Time.time+.19f;actor.striking=true;
                    actor.visual?.Attack();
                }
            }
            return announced?new IssumNightwatch.Outcome{notice="Tiếng sói hú trên "+IslandRegionContext.RegionName(island)+". Tìm nhà, vào trong và đóng cửa!"}:default;
        }
        bool Initialize()
        {
            if(initialized)return true;if(watch.wolf==null||watch.wolfVisual==null||watch.wolfVisual.animator==null)return false;
            query=new NavMeshQueryFilter{agentTypeID=watch.wolf.agentTypeID,areaMask=NavMesh.AllAreas};
            // The original actor remains the inactive template; the legacy single-wolf branch is not run with a pack installed.
            watch.wolf.gameObject.SetActive(false);
            var colors=new[]{new Color(.82f,.85f,.88f,1),new Color(.64f,.69f,.73f,1),new Color(.91f,.85f,.74f,1),new Color(.73f,.75f,.73f,1)};
            for(int i=0;i<Mathf.Clamp(maximumHunters,4,12);i++)
            {
                var go=Instantiate(watch.wolf.gameObject,transform);go.name=(i%4==0?"Sói đầu đàn • ":"Sói săn đêm • ")+(i+1);go.SetActive(false);
                var nav=go.GetComponent<NavMeshAgent>();nav.enabled=false;nav.updatePosition=false;nav.updateRotation=true;nav.autoTraverseOffMeshLink=true;
                nav.speed=chaseSpeed+(i%4==0?.05f:0);nav.acceleration=2.5f;nav.angularSpeed=330;nav.radius=.074f;nav.height=.31f;nav.baseOffset=0;nav.stoppingDistance=.34f;
                nav.obstacleAvoidanceType=ObstacleAvoidanceType.GoodQualityObstacleAvoidance;nav.avoidancePriority=20+i;
                var visual=go.GetComponentInChildren<IssumWolfVisual>(true);if(visual!=null){visual.agent=nav;if(visual.animator!=null){visual.animator.applyRootMotion=false;visual.animator.cullingMode=AnimatorCullingMode.CullUpdateTransforms;}}
                foreach(var renderer in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);block.SetColor("_BaseColor",colors[i%colors.Length]);block.SetColor("_Color",colors[i%colors.Length]);renderer.SetPropertyBlock(block);renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;renderer.receiveShadows=true;}
                if(visual!=null)visual.transform.localScale*=i%4==0?1.08f:.96f+(i%3)*.025f;
                actors.Add(new Hunter{root=go.transform,agent=nav,visual=visual,seed=i});agents.Add(nav);
            }
            if(!roomsCached)CacheRooms();initialized=true;return true;
        }
        void CacheRooms()
        {
            rooms.Clear();var settlement=FindAnyObjectByType<IslandSettlementRevision>();
            if(settlement!=null)foreach(var district in settlement.districts){foreach(var home in district.homes)if(home!=null)CacheRoom(home,home.GetComponentInChildren<IssumDoor>());if(district.landmark!=null)CacheRoom(district.landmark,district.landmark.GetComponentInChildren<IssumDoor>());}
            var japanese=FindAnyObjectByType<JapaneseIslandRevision>();
            if(japanese!=null)
            {
                if(japanese.houses!=null&&japanese.newIslandDoors!=null)for(int i=0;i<Mathf.Min(japanese.houses.Length,japanese.newIslandDoors.Length);i++)CacheRoom(japanese.houses[i],japanese.newIslandDoors[i]);
                if(japanese.mainlandVisuals!=null&&japanese.convertedDoors!=null)for(int i=0;i<Mathf.Min(japanese.mainlandVisuals.childCount,japanese.convertedDoors.Length);i++)CacheRoom(japanese.mainlandVisuals.GetChild(i),japanese.convertedDoors[i]);
            }
            roomsCached=true;
        }
        void CacheRoom(Transform home,IssumDoor door)
        {
            if(home==null||door==null)return;var points=new List<Vector3>();
            var box=home.Find("Structure collision • clear entrance/COL_0")?.GetComponent<BoxCollider>();
            if(box!=null)for(int k=0;k<8;k++)points.Add(home.InverseTransformPoint(box.transform.TransformPoint(box.center+Vector3.Scale(box.size*.5f,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1)))));
            else foreach(var floor in home.GetComponentsInChildren<MeshCollider>())if(floor.sharedMesh!=null&&floor.name=="COL_Floor")
            {var meshBounds=floor.sharedMesh.bounds;for(int k=0;k<8;k++)points.Add(home.InverseTransformPoint(floor.transform.TransformPoint(meshBounds.center+Vector3.Scale(meshBounds.extents,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1)))));}
            if(points.Count==0)return;var bounds=new Bounds(points[0],Vector3.zero);foreach(var p in points)bounds.Encapsulate(p);
            var min=bounds.min;var max=bounds.max;min.x+=.04f;max.x-=.04f;min.z+=.04f;max.z-=.04f;float top=max.y;
            min.y=top-.10f;max.y=top+Mathf.Max(.85f,2f/Mathf.Max(.1f,home.lossyScale.y));bounds.SetMinMax(min,max);rooms.Add(new Room{home=home,door=door,local=bounds});
        }
        bool InRoom(Room room,Vector3 position)=>room.home!=null&&room.home.gameObject.activeInHierarchy&&(room.home.position-position).sqrMagnitude<100&&room.local.Contains(room.home.InverseTransformPoint(position));
        public bool IsSheltered(Vector3 position)
        {
            if(watch==null)return false;if(IssumRoomEntrance.Active!=null||watch.SafeAt(position))return true;
            if(!roomsCached)CacheRooms();
            foreach(var room in rooms)if(InRoom(room,position)&&room.door!=null&&!room.door.IsOpen&&!room.door.IsMoving)
            {
                bool alreadyInside=false;foreach(var a in actors)if(a.root!=null&&a.root.gameObject.activeSelf&&InRoom(room,a.root.position)){alreadyInside=true;break;}
                if(!alreadyInside)return true;
            }
            return false;
        }
        bool InAnyRoom(Vector3 p){foreach(var room in rooms)if(InRoom(room,p))return true;return false;}
        bool OverlappingBody(Vector3 foot)
        {
            int count=Physics.OverlapCapsuleNonAlloc(foot+Vector3.up*.15f,foot+Vector3.up*.28f,.07f,overlaps,~(1<<2),QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++){var c=overlaps[i];if(c==null||c.transform.IsChildOf(transform)||c.GetComponentInParent<NavMeshAgent>()!=null)continue;return true;}return false;
        }
        void Populate(Vector3 player,int island)
        {
            if(!NavMesh.SamplePosition(player,out var goal,.7f,query))return;
            foreach(var actor in actors)
            {
                if(actor.root.gameObject.activeSelf)continue;
                for(int attempt=0;attempt<32;attempt++)
                {
                    float angle=(actor.seed*137.508f+attempt*43.7f+nightSeed*17)*Mathf.Deg2Rad;
                    float radius=Mathf.Lerp(spawnNear,spawnFar,((actor.seed*7+attempt*3)%19)/18f);var desired=player+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius;
                    if(!NavMesh.SamplePosition(desired,out var hit,.65f,query)||Mathf.Abs(hit.position.y-desired.y)>1.4f||hit.position.y<5.3f||IslandRegionContext.RegionFor(hit.position+Vector3.up*.02f)!=island||watch.SafeAt(hit.position)||InAnyRoom(hit.position)||OverlappingBody(hit.position))continue;
                    bool crowded=false;foreach(var other in actors)if(other.root.gameObject.activeSelf&&Vector3.ProjectOnPlane(other.root.position-hit.position,Vector3.up).sqrMagnitude<.45f){crowded=true;break;}if(crowded)continue;
                    if(!NavMesh.CalculatePath(hit.position,goal.position,query,actor.path)||actor.path.status!=NavMeshPathStatus.PathComplete)continue;
                    actor.root.position=hit.position;actor.root.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(player-hit.position,Vector3.up).normalized);actor.root.gameObject.SetActive(true);actor.agent.enabled=true;
                    if(!actor.agent.Warp(hit.position)){actor.agent.enabled=false;actor.root.gameObject.SetActive(false);continue;}
                    actor.agent.nextPosition=hit.position;actor.agent.isStopped=false;actor.agent.SetPath(actor.path);actor.den=hit.position;actor.routeAt=Time.time+.25f;actor.biteAt=Time.time+1.0f;actor.striking=false;SpawnedTotal++;break;
                }
            }
        }
        bool MoveIsClear(Hunter actor,Vector3 from,Vector3 to)
        {
            var shift=to-from;if(shift.sqrMagnitude<.00000001f)return true;if(shift.magnitude>.3f)return false;
            int count=Physics.CapsuleCastNonAlloc(from+Vector3.up*.15f,from+Vector3.up*.27f,.06f,shift.normalized,rayHits,shift.magnitude+.008f,~(1<<2),QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {var h=rayHits[i];if(h.collider==null||h.transform.IsChildOf(actor.root)||h.transform.IsChildOf(watch.day.notes.player)||h.collider.GetComponentInParent<NavMeshAgent>()!=null)continue;if(h.normal.y>.65f&&h.point.y<=to.y+.08f)continue;return false;}
            return true;
        }
        bool ClearBite(Hunter actor,Vector3 target)
        {
            var start=actor.root.position+Vector3.up*.21f;var shift=target+Vector3.up*.24f-start;float nearest=shift.magnitude+.001f;Transform hit=null;
            int count=Physics.RaycastNonAlloc(start,shift.normalized,rayHits,shift.magnitude,~(1<<2),QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)if(rayHits[i].collider!=null&&!rayHits[i].transform.IsChildOf(actor.root)&&rayHits[i].distance<nearest){nearest=rayHits[i].distance;hit=rayHits[i].transform;}
            return hit==null||hit.IsChildOf(watch.day.notes.player);
        }
        void StopAgents(){foreach(var a in actors){a.striking=false;if(a.agent!=null&&a.agent.enabled&&a.agent.isOnNavMesh){a.agent.isStopped=true;a.agent.nextPosition=a.root.position;}}sharedBiteAt=Time.time+.45f;}
        public void Clear()
        {
            foreach(var a in actors)if(a.root!=null){if(a.agent!=null){if(a.agent.enabled&&a.agent.isOnNavMesh){a.agent.ResetPath();a.agent.isStopped=true;}a.agent.enabled=false;}a.striking=false;a.root.gameObject.SetActive(false);}
        }
#if UNITY_EDITOR
        // Test hooks use exactly the production placement filters and movement/strike code.
        public bool PopulateForQA(){if(watch==null||!watch.IsDark||IslandPlayModes.IsPeaceful||!Initialize())return false;var p=watch.day.notes.player.position;CurrentIsland=IslandRegionContext.RegionFor(p);wasDark=true;Populate(p,CurrentIsland);return ActiveCount>0;}
#endif
    }
}
