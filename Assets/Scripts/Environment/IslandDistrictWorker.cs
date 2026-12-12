using UnityEngine;
using UnityEngine.AI;
using IslandSurvival.Player;

namespace IslandLife
{
    // Additive annex residents. Existing Issum/Slum schedules, identities and save data are untouched.
    [DisallowMultipleComponent, DefaultExecutionOrder(105)]
    public sealed class IslandDistrictWorker : MonoBehaviour
    {
        public string identity, displayName, occupation;
        public int districtIndex, seed, workStyle;
        public NavMeshAgent agent;
        public IslandBlenderAvatar avatar;
        public Transform[] stations;
        public Transform viewer;
        public int WalkingFrames { get; private set; }
        public int WorkingFrames { get; private set; }
        public int CompletedVisits { get; private set; }
        public int RejectedPaths { get; private set; }
        public int StuckRecoveries { get; private set; }
        public string Activity { get; private set; } = "Chuẩn bị ca làm";

        NavMeshPath path;
        Transform chest, upperLeft, elbowLeft, handLeft, upperRight, elbowRight, handRight;
        AnimatorCullingMode originalCulling;
        int targetIndex = -1;
        float wait, retryAt, progressAt, lastRemaining = float.PositiveInfinity;
        bool waiting, atWork, forcedCulling;
        Vector3 targetPosition;

        void Start()
        {
            path = new NavMeshPath();
            if (avatar != null)
            {
                foreach (var bone in avatar.GetComponentsInChildren<Transform>())
                {
                    switch (bone.name)
                    {
                        case "Chest": chest = bone; break;
                        case "UpperArm_L": upperLeft = bone; break;
                        case "Forearm_L": elbowLeft = bone; break;
                        case "Hand_L": handLeft = bone; break;
                        case "UpperArm_R": upperRight = bone; break;
                        case "Forearm_R": elbowRight = bone; break;
                        case "Hand_R": handRight = bone; break;
                    }
                }
                if (avatar.animator != null) originalCulling = avatar.animator.cullingMode;
            }
            // Stagger the twelve agents rather than calculate every path in one frame.
            retryAt = Time.time + .12f * (seed % 7);
            wait = .5f + seed % 3 * .25f;
            waiting = true;
        }

        bool Bound()
        {
            if (agent == null || !agent.enabled) return false;
            if (agent.isOnNavMesh) return true;
            if (Time.time < retryAt) return false;
            retryAt = Time.time + 2f;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            return NavMesh.SamplePosition(transform.position, out var floor, .6f, filter) &&
                   Mathf.Abs(floor.position.y - transform.position.y) < .4f && agent.Warp(floor.position);
        }

        void Next()
        {
            if (stations == null || stations.Length == 0 || !agent.isOnNavMesh) return;
            atWork = false;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            for (int n = 0; n < stations.Length; n++)
            {
                int index = (targetIndex + 1 + n) % stations.Length;
                var station = stations[index];
                if (station == null) continue;
                // The two colleagues use opposite sides of the work position, keeping the middle free.
                var desired = station.position + transform.right * (seed % 2 == 0 ? .13f : -.13f);
                if (!NavMesh.SamplePosition(desired, out var goal, .3f, filter) ||
                    Mathf.Abs(goal.position.y - station.position.y) > .23f ||
                    !NavMesh.CalculatePath(transform.position, goal.position, filter, path) ||
                    path.status != NavMeshPathStatus.PathComplete)
                { RejectedPaths++; continue; }
                targetIndex = index;
                targetPosition = goal.position;
                agent.isStopped = false;
                if (!agent.SetPath(path)) { RejectedPaths++; continue; }
                waiting = false;
                progressAt = Time.time;
                lastRemaining = float.PositiveInfinity;
                Activity = "Đi tới " + station.name;
                return;
            }
            agent.ResetPath();
            agent.isStopped = true;
            waiting = true;
            wait = 2.5f;
            Activity = "Chờ lối đi tại xưởng";
        }

        void Update()
        {
            if (Time.deltaTime <= 0 || Time.time < retryAt || !Bound()) return;
            if (waiting)
            {
                if (atWork) { WorkingFrames++; Activity = occupation; }
                wait -= Time.deltaTime;
                if (wait <= 0) Next();
                return;
            }
            if (agent.pathPending) return;
            float distance = Vector3.ProjectOnPlane(targetPosition - transform.position, Vector3.up).magnitude;
            if (distance <= agent.stoppingDistance + .055f)
            {
                agent.ResetPath();
                agent.isStopped = true;
                waiting = true;
                atWork = true;
                wait = 4f + seed % 3;
                CompletedVisits++;
                Activity = occupation;
                return;
            }
            if (agent.velocity.sqrMagnitude > .0004f) WalkingFrames++;
            float remaining = agent.remainingDistance;
            if (float.IsFinite(remaining) && remaining + .025f < lastRemaining)
            { lastRemaining = remaining; progressAt = Time.time; }
            if (agent.pathStatus == NavMeshPathStatus.PathInvalid || Time.time - progressAt > 9f)
            {
                StuckRecoveries++;
                agent.ResetPath();
                agent.isStopped = true;
                waiting = true;
                atWork = false;
                wait = 1.5f;
                Activity = "Đổi lối trong khu làm việc";
            }
        }

        void LateUpdate()
        {
            bool near = viewer == null || (viewer.position - transform.position).sqrMagnitude < 24 * 24;
            bool working = Time.deltaTime > 0 && waiting && atWork && near &&
                           agent != null && agent.enabled && agent.isOnNavMesh &&
                           chest != null && upperLeft != null && elbowLeft != null && handLeft != null &&
                           upperRight != null && elbowRight != null && handRight != null;
            if (avatar != null && avatar.animator != null && forcedCulling != working)
            {
                avatar.animator.cullingMode = working ? AnimatorCullingMode.AlwaysAnimate : originalCulling;
                forcedCulling = working;
            }
            if (!working) return;
            float wave = Mathf.Sin(Time.time * (workStyle == 1 ? 3.4f : 1.6f) + seed);
            float bend = workStyle == 2 ? 23 : workStyle == 4 ? 4 : 10;
            // Native idle supplies the base pose. The geometric arm solution does not accumulate rotations.
            chest.localRotation *= Quaternion.Euler(bend + wave * 2, 0, 0);
            var right = transform.right;
            var forward = transform.forward;
            float height = agent.height;
            var target = transform.position + Vector3.up * height * (workStyle == 2 ? .40f : .62f) +
                         forward * height * (.27f + wave * .035f);
            var rightTarget = target + right * height * .13f;
            if (workStyle == 1) rightTarget += Vector3.up * height * (.10f + Mathf.Max(0, wave) * .16f);
            AimArm(upperRight, elbowRight, handRight, rightTarget, right + forward * .3f);
            AimArm(upperLeft, elbowLeft, handLeft, target - right * height * .12f, -right + forward * .3f);
        }

        static void AimArm(Transform upper, Transform elbow, Transform hand, Vector3 target, Vector3 pole)
        {
            Vector3 shoulder = upper.position;
            float a = Vector3.Distance(shoulder, elbow.position), b = Vector3.Distance(elbow.position, hand.position);
            if (a < .001f || b < .001f) return;
            var direction = target - shoulder;
            float distance = Mathf.Clamp(direction.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
            direction.Normalize();
            if (direction.sqrMagnitude < .1f) return;
            var side = Vector3.ProjectOnPlane(pole, direction).normalized;
            if (side.sqrMagnitude < .1f) side = Vector3.Cross(direction, Vector3.up).normalized;
            float along = (a * a + distance * distance - b * b) / (2 * distance);
            var middle = shoulder + direction * along + side * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
            upper.rotation = Quaternion.FromToRotation(elbow.position - shoulder, middle - shoulder) * upper.rotation;
            elbow.rotation = Quaternion.FromToRotation(hand.position - elbow.position,
                shoulder + direction * distance - elbow.position) * elbow.rotation;
        }

        void OnDisable()
        {
            if (forcedCulling && avatar != null && avatar.animator != null)
                avatar.animator.cullingMode = originalCulling;
            forcedCulling = false;
        }
    }
}
