using System;
using UnityEngine;
using UnityEngine.AI;

namespace FloatingIslandDefense.Residents
{
    public enum ResidentJob { Resident, Guard, Merchant, Farmer, Carrier }
    public enum ResidentState { Sleeping, Eating, Walking, Working, Resting, Socializing }

    [DisallowMultipleComponent]
    public sealed class IssumResident : MonoBehaviour
    {
        public string identity, displayName, sourceMesh, homeLabel, workLabel;
        public ResidentJob job;
        public Transform home, work, social, patrol;
        public Renderer original;
        public NavMeshAgent agent;
        public IssumResidentMotion motion;
        public int scheduleOffset;
        public bool nightShift;
        public ResidentState state;
        public float hunger = .2f, fatigue = .1f;
        public float distanceTravelled;
        public int workVisits, workCycles, meals, socialVisits, restVisits, sleepVisits, patrolStops;
        public int unsupportedSamples, rejectedPaths, detailedTicks, distantTicks;
        public Vector3 lastUnsupportedPosition;
        public int harvest, sales, delivered, stock = 8;
        public string activity;
        public bool planted, shopOpen;

        private Transform destination, previousArrival;
        private ResidentState previousState;
        private Vector3 safePosition;
        private bool hasSafePosition, hasArrival;
        private float retryAt, patrolAt, workMinute = float.NegativeInfinity;
        private float nextTick, lastTick;
        private NavMeshPath path;
        private float lastProgressAt, breakUntil;
        private float previousRemaining;
        public int stuckRepaths, neighborhoodBreaks;

        private void Awake()
        {
            path = new NavMeshPath();
        }

        public void Tick(IssumResidentSimulation simulation, float time, float minute, bool near)
        {
            if (time < nextTick) return;
            float elapsed = lastTick > 0 ? time - lastTick : 0f;
            lastTick = time;
            nextTick = time + (near ? .22f : 1.15f) + .012f * (scheduleOffset % 5);
            if (near) detailedTicks++; else distantTicks++;
            var goal = Goal(minute);
            var target = goal == ResidentState.Working ? work :
                goal == ResidentState.Socializing ? social : home;
            bool rounds = goal == ResidentState.Working && job == ResidentJob.Guard && patrol != null;
            if (rounds && patrolStops % 2 == 1) target = patrol;
            if (!rounds) patrolAt = 0f;

            if (!rounds && goal == ResidentState.Working && time < breakUntil)
            {
                goal = ResidentState.Socializing;
                target = social;
            }
            bool arrived = agent.isOnNavMesh && MoveTo(target, time);
            state = arrived ? goal : agent.isOnNavMesh && !agent.isStopped ? ResidentState.Walking : ResidentState.Resting;
            shopOpen = arrived && goal == ResidentState.Working && job == ResidentJob.Merchant;
            if (!arrived) activity = state == ResidentState.Walking ? "Đang di chuyển" : "Chờ đường đi";

            if (arrived)
            {
                if (!hasArrival || previousArrival != target || previousState != goal)
                {
                    if (goal == ResidentState.Working && target == work) workVisits++;
                    if (goal == ResidentState.Eating) meals++;
                    if (goal == ResidentState.Socializing) socialVisits++;
                    if (goal == ResidentState.Resting) restVisits++;
                    if (goal == ResidentState.Sleeping) sleepVisits++;
                }
                if (goal == ResidentState.Working && minute - workMinute >= 16f)
                {
                    workMinute = minute;
                    Work(simulation);
                    if (!rounds && workCycles % 3 == 0)
                    {
                        neighborhoodBreaks++;
                        breakUntil = time + 7f + scheduleOffset * .06f;
                    }
                }
                if (rounds)
                {
                    if (patrolAt <= 0f) patrolAt = time + 2.5f;
                    if (time >= patrolAt) { patrolStops++; patrolAt = 0f; }
                }
                if (goal != ResidentState.Working) activity = goal.ToString();
            }
            hasArrival = arrived;
            previousArrival = target;
            previousState = goal;
            float minutes = elapsed * simulation.minutesPerSecond;
            hunger = Mathf.Clamp01(hunger + minutes * (state == ResidentState.Eating ? -.022f : .00038f));
            fatigue = Mathf.Clamp01(fatigue + minutes * (state == ResidentState.Sleeping ? -.025f :
                state == ResidentState.Resting ? -.006f : .00049f));
        }

        public void ObserveMotion(IssumResidentSimulation simulation, bool near)
        {
            if (!agent.isOnNavMesh) return;
            var position = agent.nextPosition;
            float travelled = hasSafePosition ? Vector3.ProjectOnPlane(position - safePosition, Vector3.up).magnitude : 0f;
            if (!hasSafePosition || travelled > .0005f)
            {
                if (!simulation.HasGround(position, agent.height))
                {
                    unsupportedSamples++;
                    lastUnsupportedPosition = position;
                    if (hasSafePosition) agent.Warp(safePosition);
                    agent.ResetPath();
                    agent.isStopped = true;
                    retryAt = Time.time + 2f;
                    return;
                }
                safePosition = position;
                hasSafePosition = true;
                distanceTravelled += travelled;
            }
            motion.Step(near, travelled, agent.velocity.magnitude, state);
        }

        public bool TrySell()
        {
            if (!shopOpen || stock <= 0) return false;
            stock--;
            sales++;
            return true;
        }

        private ResidentState Goal(float minute)
        {
            float hour = Mathf.Repeat(minute - scheduleOffset, 1440f);
            if (nightShift)
            {
                if (hour >= 1200 || hour < 330 || hour >= 485 && hour < 570) return ResidentState.Working;
                if (hour < 435) return ResidentState.Eating;
                if (hour < 930) return ResidentState.Sleeping;
                if (hour < 1080) return ResidentState.Socializing;
                return ResidentState.Resting;
            }
            if (hour < 355 || hour >= 1290) return ResidentState.Sleeping;
            if (hour < 430 || hour >= 690 && hour < 765 || hunger > .88f) return ResidentState.Eating;
            if (hour >= 1070 && hour < 1190) return ResidentState.Socializing;
            if (hour >= 1190 || fatigue > .88f) return ResidentState.Resting;
            return ResidentState.Working;
        }

        private void Work(IssumResidentSimulation simulation)
        {
            workCycles++;
            switch (job)
            {
                case ResidentJob.Farmer:
                    planted = !planted;
                    if (!planted) { harvest += 2; simulation.millGoods += 2; }
                    activity = planted ? "Chuẩn bị mẻ ngũ cốc" : "Sản xuất ngũ cốc";
                    break;
                case ResidentJob.Merchant:
                    activity = stock > 0 ? "Mở quầy bán hàng" : "Đợi tiếp tế";
                    break;
                case ResidentJob.Carrier:
                    activity = simulation.Deliver(this) ? "Chuyển hàng cho quầy" : "Kiểm kê kho";
                    break;
                case ResidentJob.Guard:
                    activity = "Canh gác";
                    break;
                default:
                    activity = "Sinh hoạt trong khu phố";
                    break;
            }
        }

        private bool MoveTo(Transform target, float now)
        {
            if (target == null) return false;
            if (destination != target)
            {
                destination = target;
                agent.ResetPath();
                retryAt = 0f;
                previousRemaining = float.PositiveInfinity;
                lastProgressAt = now;
            }
            float tolerance = agent.stoppingDistance + .045f;
            if ((agent.nextPosition - target.position).sqrMagnitude <= tolerance * tolerance)
            {
                agent.isStopped = true;
                return true;
            }
            if (agent.pathPending) return false;
            if (agent.hasPath && !agent.isStopped && agent.pathStatus == NavMeshPathStatus.PathComplete)
            {
                if (agent.remainingDistance + .04f < previousRemaining)
                {
                    previousRemaining = agent.remainingDistance;
                    lastProgressAt = now;
                }
                if (now - lastProgressAt < 4f) return false;
                stuckRepaths++;
                agent.ResetPath();
                previousRemaining = float.PositiveInfinity;
                lastProgressAt = now;
            }
            if (now < retryAt) return false;
            retryAt = now + 2f;
            if (agent.CalculatePath(target.position, path) && path.status == NavMeshPathStatus.PathComplete && agent.SetPath(path))
                agent.isStopped = false;
            else { rejectedPaths++; agent.isStopped = true; }
            return false;
        }
    }
}



