using UnityEngine;
using UnityEngine.AI;

namespace IslandSurvival.Environment
{
    // Keep serialized enum values and public scene fields compatible.
    public enum AnimalType { Rabbit, WildBoar, BeachCrab, CoastalSeagull, TropicalFish }
    public enum AnimalState { Roaming, Feeding, Alert, Fleeing, Burrowing, Perching }

    public class AnimalAI : MonoBehaviour
    {
        public AnimalType animalType = AnimalType.Rabbit;
        public float roamSpeed = 1.6f;
        public float fleeSpeed = 4.8f;
        public float roamRadius = 12f;
        public float detectionRadius = 5f;
        public SpeciesData species;
        [Tooltip("Use the original scene speed/detection fields instead of SpeciesData.")]
        public bool useLegacySpeeds;
        public AnimalState State => _state;
        public SpeciesData EffectiveSpecies => species!=null ? species : SpeciesData.Get((SpeciesKind)animalType);
        public bool UsesNavMesh => _agent!=null && _agent.enabled && _agent.isOnNavMesh;
        private AnimalState _state;
        private Vector3 _homeOrigin, _targetPos, _baseScale;
        private float _stateTimer, _nextAgentCheck, _replanAt, _animationSpeed;
        private Transform _playerTransform;
        private HabitatBody _body;
        private NavMeshAgent _agent;
        private NavMeshPath _path;
        private Animator _animator;
        private bool _hasSpeedParameter;
        private float _lastYaw, _motionPhase;
        private static readonly int SpeedHash=Animator.StringToHash("Speed");

        private void Start()
        {
            _motionPhase=Random.Range(0f,Mathf.PI*2f);
            species=EffectiveSpecies;
            _baseScale=transform.localScale;
            _body=GetComponent<HabitatBody>();if(_body==null) _body=gameObject.AddComponent<HabitatBody>();
            _body.Configure(species,transform.position);
            if(animalType==AnimalType.TropicalFish && GetComponent<WildlifeFishMotion>()==null) gameObject.AddComponent<WildlifeFishMotion>();
            _homeOrigin=transform.position;
            var player=GameObject.FindWithTag("Player");if(player!=null) _playerTransform=player.transform;
            _path=new NavMeshPath();
            _animator=GetComponentInChildren<Animator>();
            if(_animator!=null)
            {
                _animator.applyRootMotion=false;
                foreach(var parameter in _animator.parameters) if(parameter.nameHash==SpeedHash && parameter.type==AnimatorControllerParameterType.Float) _hasSpeedParameter=true;
            }
            if(species.habitat==Habitat.Land || species.habitat==Habitat.Shore)
            {
                IslandLandNavigation.EnsureLoaded();TryAttachAgent();
            }
            SetState(AnimalState.Roaming,Random.Range(4f,8f));PickNewTarget(false);
        }

        private void Update()
        {
            if(_body==null || species==null) return;
            if(!_body.IsValidNow()) {_body.Recover(Time.deltaTime);UpdateAnimator(0);return;}
            if(_playerTransform==null)
            {
                var player=GameObject.FindWithTag("Player");if(player!=null) _playerTransform=player.transform;
            }
            if((species.habitat==Habitat.Land || species.habitat==Habitat.Shore) && Time.time>_nextAgentCheck)
            {
                _nextAgentCheck=Time.time+2f;TryAttachAgent();
            }
            float playerDistance=_playerTransform!=null ? PlanarDistance(transform.position,_playerTransform.position) : float.MaxValue;
            float detection=useLegacySpeeds ? detectionRadius : species.fleeDistance;
            if(playerDistance<detection && _state!=AnimalState.Fleeing && _state!=AnimalState.Burrowing)
            {
                if(animalType==AnimalType.BeachCrab && playerDistance<2f) SetState(AnimalState.Burrowing,Random.Range(2.5f,4f));
                else {SetState(AnimalState.Fleeing,Random.Range(3f,5f));PickNewTarget(true);}
            }
            _stateTimer-=Time.deltaTime;
            if(_stateTimer<=0)
            {
                if(_state==AnimalState.Burrowing && playerDistance<detection) _stateTimer=1f;
                else if(_state==AnimalState.Roaming && species.habitat!=Habitat.Water)
                {
                    SetState(species.habitat==Habitat.Air ? AnimalState.Perching : AnimalState.Feeding,Random.Range(2.5f,5f));
                    if(_state==AnimalState.Perching) PickPerch();
                }
                else {SetState(AnimalState.Roaming,Random.Range(4f,8f));PickNewTarget(false);}
            }
            Vector3 before=transform.position;
            _body.Stop();
            if(_state==AnimalState.Roaming || _state==AnimalState.Fleeing)
            {
                if(PlanarDistance(transform.position,_targetPos)<.6f || Time.time>_replanAt) PickNewTarget(_state==AnimalState.Fleeing);
                MoveTowards(_targetPos,_state==AnimalState.Fleeing ? FleeSpeed : RoamSpeed);
            }
            else if(_state==AnimalState.Perching)
            {
                Vector3 next=Vector3.MoveTowards(transform.position,_targetPos,RoamSpeed*Time.deltaTime);
                _body.TryMove(next,RoamSpeed,Time.deltaTime,false,false);
            }
            else if(UsesNavMesh) {_agent.isStopped=true;_agent.nextPosition=transform.position;}
            float squash=_state==AnimalState.Burrowing ? .12f : 1f;
            Vector3 scale=transform.localScale;scale.y=Mathf.MoveTowards(scale.y,_baseScale.y*squash,Time.deltaTime*2f);transform.localScale=scale;
            Vector3 movement=transform.position-before;movement.y=0;
            UpdateAnimator(movement.magnitude/Mathf.Max(.001f,Time.deltaTime));
        }
        private float RoamSpeed => useLegacySpeeds ? roamSpeed : species.speed;
        private float FleeSpeed => useLegacySpeeds ? fleeSpeed : species.fleeSpeed;
        private void SetState(AnimalState state,float duration)
        {
            _state=state;_stateTimer=duration;
            if(UsesNavMesh) _agent.isStopped=state!=AnimalState.Roaming && state!=AnimalState.Fleeing;
        }
        private void TryAttachAgent()
        {
            if(UsesNavMesh || !NavMesh.SamplePosition(transform.position,out var hit,1.5f,LandAreaMask)) return;
            if(!WildlifeHabitat.IsPlanarValid(species,hit.position) || Mathf.Abs(hit.position.y-transform.position.y)>1.5f) return;
            _agent=GetComponent<NavMeshAgent>();if(_agent==null) _agent=gameObject.AddComponent<NavMeshAgent>();
            _agent.enabled=true;_agent.updatePosition=false;_agent.updateRotation=false;_agent.baseOffset=0;
            _agent.radius=species.bodyRadius;_agent.height=Mathf.Max(.6f,species.halfHeight*2f);
            _agent.areaMask=LandAreaMask;_agent.speed=RoamSpeed;_agent.acceleration=10f;_agent.angularSpeed=360f;
            _agent.autoBraking=false;_agent.stoppingDistance=.25f;
            if(!_agent.Warp(hit.position)) {_agent.enabled=false;return;}
            _agent.nextPosition=transform.position;
        }
        private static int LandAreaMask
        {
            get {int area=NavMesh.GetAreaFromName("Water");return area>=0 ? NavMesh.AllAreas & ~(1<<area) : NavMesh.AllAreas;}
        }
        private bool AcceptTarget(Vector3 point)
        {
            if(!WildlifeHabitat.Project(species,point,out var projected)) return false;
            if(UsesNavMesh)
            {
                if(!NavMesh.SamplePosition(projected,out var hit,1.5f,_agent.areaMask) || !WildlifeHabitat.IsPlanarValid(species,hit.position)) return false;
                if(!_agent.CalculatePath(hit.position,_path) || _path.status!=NavMeshPathStatus.PathComplete) return false;
                var corners=_path.corners;
                for(int i=1;i<corners.Length;i++) if(!WildlifeHabitat.SegmentValid(species,corners[i-1],corners[i])) return false;
                if(!_agent.SetPath(_path)) return false;
                _agent.isStopped=false;projected=hit.position;
            }
            else if(!WildlifeHabitat.SegmentValid(species,transform.position,projected)) return false;
            _targetPos=projected;_body.Waypoint=projected;return true;
        }
        private void PickNewTarget(bool fleeing)
        {
            _replanAt=Time.time+Random.Range(3f,6f);
            Vector3 origin=fleeing ? transform.position : _homeOrigin;
            for(int attempt=0;attempt<32;attempt++)
            {
                Vector2 circle=Random.insideUnitCircle*Mathf.Max(2f,roamRadius);
                if(fleeing && _playerTransform!=null)
                {
                    Vector3 away=transform.position-_playerTransform.position;away.y=0;
                    if(away.sqrMagnitude<.01f) away=transform.forward;
                    circle+=new Vector2(away.x,away.z).normalized*roamRadius;
                }
                var point=origin+new Vector3(circle.x,0,circle.y);
                if(species.habitat==Habitat.Water && WildlifeHabitat.SurfaceAt(point,out float level,out _)) point.y=level-species.swimDepth;
                if(AcceptTarget(point)) return;
            }
            _targetPos=transform.position;_body.Waypoint=_targetPos;
            if(UsesNavMesh) _agent.ResetPath();
            _replanAt=Time.time+.7f;
        }
        private void PickPerch()
        {
            // Shore perches do not need a model-specific branch socket.
            var shore=SpeciesData.Get(SpeciesKind.BeachCrab);
            if(WildlifeHabitat.FindNearby(shore,transform.position,20f,out var point)) _targetPos=point+Vector3.up*.12f;
            else _targetPos=transform.position;
            _body.Waypoint=_targetPos;
        }
        private void MoveTowards(Vector3 destination,float speed)
        {
            Vector3 direction=destination-transform.position;direction.y=0;
            if(direction.sqrMagnitude<.001f) return;
            speed*=1f+Mathf.Sin(Time.time*.7f+_motionPhase)*.08f;
            Vector3 next;
            if(UsesNavMesh)
            {
                _agent.isStopped=false;_agent.speed=speed;
                next=_agent.nextPosition;
                direction=next-transform.position;direction.y=0;
                if(direction.sqrMagnitude<.000001f) return;
            }
            else
            {
                next=transform.position+direction.normalized*Mathf.Min(direction.magnitude,speed*Time.deltaTime);
                if(species.habitat==Habitat.Water && WildlifeHabitat.SurfaceAt(next,out float level,out _)) next.y=level-species.swimDepth+Mathf.Sin(Time.time*1.5f+_motionPhase)*.035f;
                if(species.habitat==Habitat.Air)
                {
                    WildlifeHabitat.TerrainHeight(next,out float ground);
                    if(WildlifeHabitat.SurfaceAt(next,out float water,out _)) ground=Mathf.Max(ground,water);
                    next.y=Mathf.Lerp(transform.position.y,ground+species.flightHeight+Mathf.Sin(Time.time)*.4f,Time.deltaTime*2);
                }
            }
            if(!_body.TryMove(next,speed,Time.deltaTime))
            {
                if(UsesNavMesh) {_agent.nextPosition=transform.position;_agent.ResetPath();}
                _replanAt=0;return;
            }
            Quaternion rotation=Quaternion.LookRotation(direction.normalized);
            if(animalType==AnimalType.BeachCrab) rotation=Quaternion.LookRotation(Vector3.Cross(direction.normalized,Vector3.up));
            float yaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
            float bank=species.habitat==Habitat.Water || species.habitat==Habitat.Air ? Mathf.Clamp(Mathf.DeltaAngle(_lastYaw,yaw)*-.5f,-12f,12f) : 0;
            _lastYaw=yaw;
            transform.rotation=Quaternion.Slerp(transform.rotation,rotation*Quaternion.Euler(0,0,bank),1f-Mathf.Exp(-species.turnSpeed*Time.deltaTime));
            if(species.kind==SpeciesKind.Rabbit && _animator==null) transform.position+=Vector3.up*Mathf.Abs(Mathf.Sin(Time.time*(speed>2.5f ? 14f : 8f)))*.12f;
        }
        private void UpdateAnimator(float speed)
        {
            _animationSpeed=Mathf.Lerp(_animationSpeed,speed,1f-Mathf.Exp(-Time.deltaTime*10));
            if(_animator!=null && _hasSpeedParameter) _animator.SetFloat(SpeedHash,_animationSpeed);
        }
        private void OnDisable() {if(_agent!=null && _agent.enabled && _agent.isOnNavMesh) _agent.ResetPath();}
        private static float PlanarDistance(Vector3 a,Vector3 b) => new Vector2(a.x-b.x,a.z-b.z).magnitude;
    }
}
