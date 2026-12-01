using System.Collections.Generic;
using UnityEngine;

namespace IslandSurvival.Environment
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(150)]
    public sealed class HabitatBody : MonoBehaviour
    {
        public SpeciesData species;
        public bool drawHabitatGizmos;
        public Vector3 Waypoint { get; set; }
        public Vector3 LookAhead { get; private set; }
        public Vector3 LastSafePosition { get; private set; }
        public bool IsRecovering { get; private set; }
        public Vector3 Velocity { get; private set; }
        private bool _hasSafe, _hidden, _breaching;
        private Vector3 _recoveryTarget;
        private float _retryAt;
        private bool _hasRecoveryTarget;
        private int _recoveryFrame=-1;
        private Renderer[] _renderers;
        private bool[] _rendererStates;
        private readonly RaycastHit[] _hits = new RaycastHit[20];
        private static readonly HashSet<HabitatBody> Bodies = new HashSet<HabitatBody>();
        public static IEnumerable<HabitatBody> ActiveBodies => Bodies;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() { Bodies.Clear(); }
        private void OnEnable() { Bodies.Add(this); }
        private void OnDisable() { Bodies.Remove(this); }

        public bool Configure(SpeciesData profile,Vector3 spawn)
        {
            SetHidden(false);
            species=profile;_hasSafe=false;IsRecovering=false;_retryAt=0;_breaching=false;Velocity=Vector3.zero;_hasRecoveryTarget=false;_recoveryFrame=-1;
            _renderers=GetComponentsInChildren<Renderer>(true);_rendererStates=new bool[_renderers.Length];
            for(int i=0;i<_renderers.Length;i++) _rendererStates[i]=_renderers[i].enabled;
            if(species==null) return false;
            if(species.habitat==Habitat.Water || species.habitat==Habitat.Air)
                foreach(var body in GetComponentsInChildren<Rigidbody>()) { body.useGravity=false;body.isKinematic=true; }
            if(species.habitat==Habitat.Water && WildlifeHabitat.SurfaceAt(spawn,out float level,out _)) spawn.y=level-species.swimDepth;
            if(!WildlifeHabitat.FindNearby(species,spawn,64f,out var safe)) {transform.position=spawn;IsRecovering=true;SetHidden(true);return false;}
            transform.position=safe;LastSafePosition=safe;Waypoint=safe;LookAhead=safe;_hasSafe=true;return true;
        }

        public bool IsValidNow()
        {
            if(species==null || !WildlifeHabitat.IsPlanarValid(species,transform.position)) return false;
            if(species.habitat==Habitat.Air)
            {
                bool hasBed=WildlifeHabitat.TerrainHeight(transform.position,out float ground);
                if(WildlifeHabitat.SurfaceAt(transform.position,out float water,out _)) ground=Mathf.Max(ground,water);
                return (hasBed || WildlifeHabitat.SurfaceAt(transform.position,out _,out _)) && transform.position.y>=ground+.04f;
            }
            if(species.habitat!=Habitat.Water) return true;
            if(!WildlifeHabitat.WaterAt(transform.position,out float level,out float bed,out _)) return false;
            return transform.position.y>=bed+species.halfHeight+.04f && transform.position.y<=(_breaching && species.canBreach ? level+2.05f : level-species.halfHeight+.02f);
        }

        public bool TryMove(Vector3 candidate,float speed,float dt,bool breach=false,bool checkObstacles=true)
        {
            if(species==null || dt<=0) return false;
            _breaching=breach && species.canBreach;
            if(!IsValidNow()) { Recover(dt);return false; }
            Vector3 from=transform.position;
            Vector3 direction=candidate-from;
            if(species.habitat!=Habitat.Air) direction.y=0;
            LookAhead=from+direction.normalized*(Mathf.Max(0,speed)*.5f+species.bodyRadius);
            if(!WildlifeHabitat.SegmentValid(species,from,candidate) || !WildlifeHabitat.SegmentValid(species,from,LookAhead)) return false;
            if(checkObstacles && species.habitat!=Habitat.Water && species.habitat!=Habitat.Air && Blocked(from,direction)) return false;
            if(!WildlifeHabitat.Project(species,candidate,out var projected,_breaching)) return false;
            if(species.habitat==Habitat.Air) projected.y=candidate.y;
            transform.position=projected;
            Velocity=(projected-from)/dt;
            LastSafePosition=projected;_hasSafe=true;IsRecovering=false;SetHidden(false);return true;
        }
        public void Stop() { Velocity=Vector3.zero; }
        private bool Blocked(Vector3 from,Vector3 direction)
        {
            if(direction.sqrMagnitude<.00001f) return false;
            float radius=Mathf.Max(.06f,species.bodyRadius*.7f);
            int count=Physics.SphereCastNonAlloc(from+Vector3.up*Mathf.Max(.35f,species.halfHeight+.15f),radius,direction.normalized,_hits,Mathf.Max(direction.magnitude,.3f),~(1<<4),QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var hit=_hits[i];
                if(hit.collider==null || hit.collider is TerrainCollider || hit.transform==transform || hit.transform.IsChildOf(transform)) continue;
                if(hit.collider.GetComponentInParent<HabitatBody>()!=null) continue;
                return true;
            }
            return false;
        }
        private void LateUpdate()
        {
            if(species!=null && !IsValidNow()) Recover(Time.deltaTime);
        }
        public void Recover(float dt)
        {
            if(species==null || _recoveryFrame==Time.frameCount) return;
            _recoveryFrame=Time.frameCount;
            IsRecovering=true;Velocity=Vector3.zero;SetHidden(true);
            if(!WildlifeHabitat.Finite(transform.position)) transform.position=_hasSafe ? LastSafePosition : Vector3.zero;
            if(Time.unscaledTime>=_retryAt)
            {
                _retryAt=Time.unscaledTime+1f;
                _hasRecoveryTarget=WildlifeHabitat.FindNearby(species,transform.position,64f,out _recoveryTarget);
                if(!_hasRecoveryTarget)
                {
                    _hasRecoveryTarget=_hasSafe && WildlifeHabitat.Project(species,LastSafePosition,out _recoveryTarget);
                }
            }
            if(!_hasRecoveryTarget || !WildlifeHabitat.IsPlanarValid(species,_recoveryTarget)) return;
            var next=Vector3.MoveTowards(transform.position,_recoveryTarget,Mathf.Max(2f,species.fleeSpeed)*dt);
            transform.position=next;
            if(!WildlifeHabitat.Project(species,next,out var safe)) return;
            transform.position=safe;LastSafePosition=safe;_hasSafe=true;IsRecovering=false;_breaching=false;SetHidden(false);
        }
        private void SetHidden(bool hidden)
        {
            if(_hidden==hidden) return;
            _hidden=hidden;
            if(_renderers==null) return;
            for(int i=0;i<_renderers.Length;i++) if(_renderers[i]!=null) _renderers[i].enabled=!hidden && _rendererStates[i];
        }
        private void OnDrawGizmosSelected()
        {
            if(species==null) return;
            Gizmos.color=Application.isPlaying && !IsValidNow() ? Color.red : Color.cyan;
            Gizmos.DrawWireSphere(transform.position,species.bodyRadius);
            Gizmos.DrawLine(transform.position,Waypoint);Gizmos.DrawWireSphere(Waypoint,.18f);
            Gizmos.color=Color.yellow;Gizmos.DrawLine(transform.position,LookAhead);
            if(!drawHabitatGizmos) return;
            for(int z=-6;z<=6;z++) for(int x=-6;x<=6;x++)
            {
                var p=transform.position+new Vector3(x,0,z);
                bool valid=WildlifeHabitat.Project(species,p,out var projected);
                Gizmos.color=valid ? new Color(.1f,1f,.4f,.5f) : new Color(1f,.2f,.1f,.35f);
                Gizmos.DrawCube(valid ? projected : p,Vector3.one*.12f);
            }
        }
    }
}
