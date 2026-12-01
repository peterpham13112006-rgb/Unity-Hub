using UnityEngine;
using UnityEngine.AI;

namespace FloatingIslandDefense
{
    public sealed class IssumAnimal : MonoBehaviour
    {
        public string species, sourceMesh;
        public Renderer original;
        public NavMeshAgent agent;
        public FloatingIslandDefense.Residents.IssumResidentSimulation support;
        public Transform[] legs;
        public Transform head;
        public Vector3[] grazingPoints;
        public Vector3 spawn;
        public float stride;
        public float distance;
        public int trips, poseSamples;
        private float next, phase, blend, graze;
        private Vector3 safe;
        private int destination;
        private bool walking;
        private NavMeshPath path;

        private void Awake()
        {
            safe = spawn;
            next = Time.time + (Mathf.Abs(spawn.x) % 2.7f);
            path = new NavMeshPath();
        }

        private void Update()
        {
            if (!agent.isOnNavMesh) return;
            if (Time.time >= next) ChooseAction();
            Vector3 current = agent.nextPosition;
            Vector3 delta = current - safe;
            float movement = new Vector2(delta.x, delta.z).magnitude;
            if (movement > .0004f && !support.HasGround(current, Mathf.Max(.28f, agent.height)))
            {
                agent.Warp(safe);
                agent.ResetPath();
                walking = false;
                next = Time.time + 2f;
                return;
            }
            distance += movement;
            safe = current;
            phase += movement / stride * Mathf.PI * 2f;
            blend = Mathf.MoveTowards(blend, movement > .0004f ? 1f : 0f, 5f * Time.deltaTime);
            float amplitude = Mathf.Sin(phase) * 22f * blend;
            for (int i = 0; i < legs.Length; i++)
                legs[i].localRotation = Quaternion.Euler((i == 0 || i == 3 ? amplitude : -amplitude), 0f, 0f);
            if (head != null)
            {
                float target = walking ? 0f : 15f + Mathf.Sin(Time.time * 3f + destination) * 7f;
                graze = Mathf.MoveTowards(graze, target, 29f * Time.deltaTime);
                head.localRotation = Quaternion.Euler(graze, 0f, 0f);
            }
            if (blend > .25f && movement > .0004f) poseSamples++;
        }

        private void ChooseAction()
        {
            if (walking && (agent.pathPending || agent.remainingDistance > agent.stoppingDistance + .03f) && agent.hasPath &&
                agent.velocity.sqrMagnitude > .0006f)
            {
                next = Time.time + .5f;
                return;
            }
            if (walking)
            {
                if ((agent.nextPosition - grazingPoints[(destination - 1) % grazingPoints.Length]).sqrMagnitude < .025f) trips++;
                agent.ResetPath();
                walking = false;
                next = Time.time + 2.5f + destination % 4;
                return;
            }
            Vector3 target = grazingPoints[destination++ % grazingPoints.Length];
            walking = agent.CalculatePath(target, path) && path.status == NavMeshPathStatus.PathComplete && agent.SetPath(path);
            next = Time.time + (walking ? 1.6f : 2.3f);
        }
    }
}
