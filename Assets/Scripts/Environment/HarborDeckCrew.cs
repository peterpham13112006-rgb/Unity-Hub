using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace IslandLife
{
    // Visual-only ship workers. Their routes are authored in hull space, never on the island NavMesh.
    [DefaultExecutionOrder(160)]
    [DisallowMultipleComponent]
    public sealed class HarborDeckCrew : MonoBehaviour
    {
        public enum Role { Deckhand, CargoHandler, Captain }

        [Serializable]
        public sealed class Actor
        {
            public string name = "Deck worker";
            public Transform hull;
            public GameObject prefab;
            public Vector3[] path = Array.Empty<Vector3>();
            public Vector3 workPoint;
            public Vector3 workFacing = Vector3.forward;
            [Range(0f, 1f)] public float phase;
            public Role role;
            [Min(.02f)] public float walkSpeed = .12f;
            [Min(0f)] public float pauseSeconds = 1.8f;
            [Min(.1f)] public float workSeconds = 5.5f;
            [Min(.1f)] public float bodyHeight = .46f;
        }

        public sealed class CrewStatus
        {
            public string Name { get; internal set; }
            public Transform Hull { get; internal set; }
            public Transform Root { get; internal set; }
            public Animator Animator { get; internal set; }
            public Vector3 LocalPosition { get; internal set; }
            public float Phase { get; internal set; }
            public float DistanceWalked { get; internal set; }
            public bool Walking { get; internal set; }
            public bool Working { get; internal set; }
            public int WalkFrames { get; internal set; }
            public int WorkFrames { get; internal set; }
            public int WalkBoneFrames { get; internal set; }
            public int WorkBoneFrames { get; internal set; }
        }

        private sealed class Worker
        {
            public Actor actor;
            public CrewStatus status;
            public Transform follower, root;
            public Animator animator;
            public Transform chest, leftUpper, rightUpper, leftElbow, rightElbow, leftHand, rightHand, shin;
            public Vector3[] route;
            public float duration, routeLength, blend;
            public Quaternion lastShin, lastElbow;
            public bool observedBones;
            public int stateHash;
        }

        public Actor[] actors = Array.Empty<Actor>();
        public IReadOnlyList<CrewStatus> Crew => status;
        public int SpawnedActors => workers.Count;
        public int ActiveActors { get; private set; }
        public int WalkingActors { get; private set; }
        public int WorkingActors { get; private set; }
        public int WalkFrames { get; private set; }
        public int WorkFrames { get; private set; }
        public int WalkBoneFrames { get; private set; }
        public int WorkBoneFrames { get; private set; }

        private static readonly int Idle = Animator.StringToHash("Idle");
        private static readonly int Walk = Animator.StringToHash("Walk");
        private readonly List<Worker> workers = new();
        private readonly List<CrewStatus> status = new();
        private float startedAt;
        private bool started;

        private void Start()
        {
            if (!Application.isPlaying || started) return;
            started = true;
            startedAt = Time.time;
            if (actors == null) return;
            for (int i = 0; i < actors.Length; i++) Spawn(actors[i], i);
        }

        private void Spawn(Actor actor, int index)
        {
            if (actor == null || actor.hull == null || actor.prefab == null) return;
            // Inspect before instantiation: no resident/controller Awake can run on a mistaken gameplay prefab.
            if (actor.prefab.GetComponentsInChildren<MonoBehaviour>(true).Length != 0 ||
                actor.prefab.GetComponentsInChildren<Collider>(true).Length != 0 ||
                actor.prefab.GetComponentsInChildren<Rigidbody>(true).Length != 0 ||
                actor.prefab.GetComponentsInChildren<NavMeshAgent>(true).Length != 0)
            {
                Debug.LogWarning("Harbor crew requires a pure visual prefab: " + actor.prefab.name, this);
                return;
            }

            var follower = new GameObject("Hull follower • " + index).transform;
            follower.SetParent(transform, false);
            var root = new GameObject(string.IsNullOrEmpty(actor.name) ? "Deck worker " + index : actor.name).transform;
            root.SetParent(follower, false);
            var visual = Instantiate(actor.prefab, root, false);
            visual.name = actor.prefab.name;
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            var animator = visual.GetComponentInChildren<Animator>(true);
            if (animator == null || animator.runtimeAnimatorController == null ||
                !animator.HasState(0, Idle) || !animator.HasState(0, Walk))
            {
                Debug.LogWarning("Harbor crew prefab needs bound Idle and Walk states: " + actor.prefab.name, this);
                Destroy(follower.gameObject);
                return;
            }
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;

            var item = new CrewStatus { Name = root.name, Hull = actor.hull, Root = root, Animator = animator };
            var worker = new Worker { actor = actor, status = item, follower = follower, root = root, animator = animator };
            foreach (var bone in visual.GetComponentsInChildren<Transform>(true))
            {
                switch (bone.name)
                {
                    case "Chest": worker.chest = bone; break;
                    case "UpperArm_L": worker.leftUpper = bone; break;
                    case "UpperArm_R": worker.rightUpper = bone; break;
                    case "Forearm_L": worker.leftElbow = bone; break;
                    case "Forearm_R": worker.rightElbow = bone; break;
                    case "Hand_L": worker.leftHand = bone; break;
                    case "Hand_R": worker.rightHand = bone; break;
                    case "Shin_L": worker.shin = bone; break;
                }
            }
            worker.route = BuildRoute(actor, out worker.routeLength);
            float speed = Mathf.Max(.02f, actor.walkSpeed);
            worker.duration = Mathf.Max(.1f, actor.workSeconds) + worker.routeLength / speed +
                Mathf.Max(0, worker.route.Length - 2) * Mathf.Max(0, actor.pauseSeconds);
            FollowHull(worker);
            Evaluate(worker, Time.time - startedAt, out var position, out var direction, out _, out _, out _);
            root.localPosition = position;
            root.localRotation = Facing(direction, Quaternion.identity);
            item.LocalPosition = position;
            workers.Add(worker);
            status.Add(item);
        }

        private static Vector3[] BuildRoute(Actor actor, out float length)
        {
            var points = new List<Vector3> { actor.workPoint };
            if (actor.path != null)
                foreach (var point in actor.path)
                    if ((point - points[points.Count - 1]).sqrMagnitude > .000001f) points.Add(point);
            if ((points[points.Count - 1] - actor.workPoint).sqrMagnitude > .000001f) points.Add(actor.workPoint);
            length = 0;
            for (int i = 1; i < points.Count; i++) length += Vector3.Distance(points[i - 1], points[i]);
            return points.ToArray();
        }

        private static Quaternion Facing(Vector3 direction, Quaternion fallback)
        {
            direction.y = 0;
            return direction.sqrMagnitude > .000001f ? Quaternion.LookRotation(direction) : fallback;
        }

        private static void FollowHull(Worker worker)
        {
            worker.follower.SetPositionAndRotation(worker.actor.hull.position, worker.actor.hull.rotation);
            var scale = worker.actor.hull.lossyScale;
            var parent = worker.follower.parent.lossyScale;
            worker.follower.localScale = new Vector3(scale.x / Mathf.Max(.0001f, Mathf.Abs(parent.x)),
                scale.y / Mathf.Max(.0001f, Mathf.Abs(parent.y)), scale.z / Mathf.Max(.0001f, Mathf.Abs(parent.z)));
        }

        private static void Evaluate(Worker worker, float elapsed, out Vector3 position, out Vector3 direction,
            out bool walking, out bool working, out float cycle)
        {
            var actor = worker.actor;
            float time = Mathf.Repeat(elapsed + Mathf.Repeat(actor.phase, 1f) * worker.duration, worker.duration);
            cycle = time / worker.duration;
            position = actor.workPoint;
            direction = actor.workFacing;
            walking = false;
            working = true;
            float rest = Mathf.Max(.1f, actor.workSeconds);
            if (time < rest || worker.route.Length < 2) return;
            time -= rest;
            working = false;
            float speed = Mathf.Max(.02f, actor.walkSpeed);
            for (int i = 1; i < worker.route.Length; i++)
            {
                Vector3 delta = worker.route[i] - worker.route[i - 1];
                float travel = delta.magnitude / speed;
                direction = delta;
                if (time < travel)
                {
                    position = Vector3.Lerp(worker.route[i - 1], worker.route[i], time / Mathf.Max(.0001f, travel));
                    walking = true;
                    return;
                }
                time -= travel;
                position = worker.route[i];
                if (i == worker.route.Length - 1) break;
                float pause = Mathf.Max(0, actor.pauseSeconds);
                if (time < pause) return;
                time -= pause;
            }
            position = actor.workPoint;
            direction = actor.workFacing;
            working = true;
        }

        private void LateUpdate()
        {
            ActiveActors = WalkingActors = WorkingActors = 0;
            if (!Application.isPlaying || !started) return;
            foreach (var worker in workers)
            {
                if (worker.actor.hull == null || worker.follower == null) continue;
                bool visible = worker.actor.hull.gameObject.activeInHierarchy;
                if (worker.follower.gameObject.activeSelf != visible) worker.follower.gameObject.SetActive(visible);
                worker.status.Walking = worker.status.Working = false;
                if (!visible) continue;
                ActiveActors++;
                // HarborLife has finished its hull movement in Update. A separate follower avoids source cloning.
                FollowHull(worker);
                if (Time.deltaTime <= 0) continue;
                Evaluate(worker, Time.time - startedAt, out var position, out var heading,
                    out bool walking, out bool working, out float phase);
                var previous = worker.root.localPosition;
                worker.root.localPosition = position;
                worker.root.localRotation = Quaternion.RotateTowards(worker.root.localRotation,
                    Facing(heading, worker.root.localRotation), Time.deltaTime * 150f);
                var info = worker.status;
                info.LocalPosition = position;
                info.Phase = phase;
                info.Walking = walking;
                info.Working = working;
                int state = walking ? Walk : Idle;
                if (worker.stateHash != state)
                {
                    worker.animator.CrossFadeInFixedTime(state, .16f, 0);
                    worker.stateHash = state;
                }
                worker.animator.speed = walking ? Mathf.Clamp(worker.actor.walkSpeed / .35f, .6f, 1.6f) : 1f;
                if (walking)
                {
                    WalkingActors++;
                    WalkFrames++;
                    info.WalkFrames++;
                    info.DistanceWalked += Vector3.Distance(previous, position);
                }
                if (working) { WorkingActors++; WorkFrames++; info.WorkFrames++; }
                float targetBlend = working ? 1f : walking && worker.actor.role == Role.CargoHandler ? .72f : 0f;
                worker.blend = Mathf.MoveTowards(worker.blend, targetBlend, Time.deltaTime * 3.5f);
                PoseWork(worker);
                ObserveBones(worker, walking, working);
            }
        }

        private void PoseWork(Worker worker)
        {
            if (worker.blend <= 0 || worker.chest == null || worker.leftUpper == null || worker.rightUpper == null ||
                worker.leftElbow == null || worker.rightElbow == null || worker.leftHand == null || worker.rightHand == null) return;
            float h = Mathf.Max(.1f, worker.actor.bodyHeight);
            float t = Time.time * (worker.actor.role == Role.Deckhand ? 2.0f : 1.3f) + worker.actor.phase * 6.283185f;
            float wave = Mathf.Sin(t);
            Vector3 left, right;
            float bend;
            switch (worker.actor.role)
            {
                case Role.Captain:
                    left = new Vector3(-.12f, .78f + wave * .01f, .27f);
                    right = new Vector3(.12f, .78f - wave * .01f, .27f);
                    bend = 3f + wave * 1.5f;
                    break;
                case Role.CargoHandler:
                    left = new Vector3(-.14f, .60f + wave * .025f, .20f);
                    right = new Vector3(.14f, .60f + wave * .025f, .20f);
                    bend = 7f + wave * 2f;
                    break;
                default:
                    left = new Vector3(-.11f, .62f + wave * .025f, .20f - wave * .035f);
                    right = new Vector3(.11f, .62f + wave * .025f, .22f - wave * .04f);
                    bend = 10f + wave * 5f;
                    break;
            }
            worker.chest.localRotation *= Quaternion.Euler(bend * worker.blend, 0, wave * worker.blend);
            var root = worker.root;
            AimArm(worker.rightUpper, worker.rightElbow, worker.rightHand, root.TransformPoint(right * h),
                root.TransformDirection(Vector3.right + Vector3.forward * .3f), worker.blend);
            AimArm(worker.leftUpper, worker.leftElbow, worker.leftHand, root.TransformPoint(left * h),
                root.TransformDirection(Vector3.left + Vector3.forward * .3f), worker.blend);
        }

        private static void AimArm(Transform upper, Transform elbow, Transform hand, Vector3 target, Vector3 pole, float blend)
        {
            float a = Vector3.Distance(upper.position, elbow.position), b = Vector3.Distance(elbow.position, hand.position);
            if (a < .00001f || b < .00001f) return;
            Vector3 d = target - upper.position;
            if (d.sqrMagnitude < .0000001f) return;
            float length = Mathf.Clamp(d.magnitude, Mathf.Abs(a - b) + .00001f,
                Mathf.Max(Mathf.Abs(a - b) + .00001f, (a + b) * .96f));
            Vector3 dir = d.normalized, side = Vector3.ProjectOnPlane(pole, dir).normalized;
            target = upper.position + dir * length;
            if (side.sqrMagnitude < .00001f) side = Vector3.Cross(dir, Vector3.up).normalized;
            float along = (a * a + length * length - b * b) / (2 * length);
            Vector3 bend = upper.position + dir * along + side * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
            upper.rotation = Quaternion.Slerp(upper.rotation,
                Quaternion.FromToRotation(elbow.position - upper.position, bend - upper.position) * upper.rotation, blend);
            elbow.rotation = Quaternion.Slerp(elbow.rotation,
                Quaternion.FromToRotation(hand.position - elbow.position, target - elbow.position) * elbow.rotation, blend);
        }

        private void ObserveBones(Worker worker, bool walking, bool working)
        {
            if (worker.observedBones)
            {
                if (walking && worker.shin != null && Quaternion.Angle(worker.shin.localRotation, worker.lastShin) > .025f)
                { worker.status.WalkBoneFrames++; WalkBoneFrames++; }
                if (working && worker.rightElbow != null && Quaternion.Angle(worker.rightElbow.localRotation, worker.lastElbow) > .025f)
                { worker.status.WorkBoneFrames++; WorkBoneFrames++; }
            }
            if (worker.shin != null) worker.lastShin = worker.shin.localRotation;
            if (worker.rightElbow != null) worker.lastElbow = worker.rightElbow.localRotation;
            worker.observedBones = true;
        }

        private void OnDisable()
        {
            // The followers belong to this service, so toggling it must also hide its visual actors.
            foreach (var worker in workers)
                if (worker.follower != null) worker.follower.gameObject.SetActive(false);
        }
    }
}
