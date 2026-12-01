using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace FloatingIslandDefense.EditorTools
{
    internal sealed class ResidentPlanner
    {
        internal sealed class Plan
        {
            public Vector3 spawn, home, work, social;
            public string homeLabel, workLabel;
            public bool specialist;
        }

        private readonly MeshCollider[] ground;
        private readonly HashSet<Collider> blockers;
        private readonly NavMeshBuildSettings settings;
        private readonly NavMeshQueryFilter query;
        private readonly Vector3[] samples;
        private readonly List<Vector3> reserved = new List<Vector3>();
        private readonly Collider[] overlaps = new Collider[32];

        public ResidentPlanner(MeshCollider[] ground, HashSet<Collider> blockers, NavMeshBuildSettings settings, IEnumerable<Vector3> occupied)
        {
            this.ground = ground;
            this.blockers = blockers;
            this.settings = settings;
            reserved.AddRange(occupied);
            query = new NavMeshQueryFilter { agentTypeID = settings.agentTypeID, areaMask = NavMesh.AllAreas };
            var nav = NavMesh.CalculateTriangulation();
            var points = new List<Vector3>();
            for (int i = 0; i + 2 < nav.indices.Length; i += 3)
            {
                Vector3 a = nav.vertices[nav.indices[i]], b = nav.vertices[nav.indices[i + 1]], c = nav.vertices[nav.indices[i + 2]];
                Vector3 middle = (a + b + c) / 3f;
                points.Add(middle);
                points.Add(Vector3.Lerp(a, middle, .32f));
                points.Add(Vector3.Lerp(b, middle, .32f));
                points.Add(Vector3.Lerp(c, middle, .32f));
            }
            samples = points.Distinct().Where(p => Clear(p) && Supported(p)).ToArray();
        }

        public Plan Create(Renderer original, string landmark, Renderer[] map, out string diagnosis)
        {
            Vector3 anchor = original.bounds.center - Vector3.up * original.bounds.extents.y;
            float spacing = settings.agentRadius * 2.7f;
            var spawns = samples.Where(p => Near(p, anchor, 3f, .75f) &&
                reserved.All(q => (q - p).sqrMagnitude > spacing * spacing))
                .OrderBy(p => WeightedDistance(p, anchor)).Take(32).ToArray();
            bool rawFound = NavMesh.SamplePosition(anchor, out NavMeshHit nearest, 12f, query);
            diagnosis = $"Original feet at {anchor:F2}; distinct clear and supported points within 3 m: {spawns.Length}.";
            if (rawFound) diagnosis += $" Closest NavMesh at {nearest.position:F2}, distance {Vector3.Distance(anchor, nearest.position):F2} m.";
            if (NavMesh.SamplePosition(anchor, out NavMeshHit hit, .23f, query) && Clear(hit.position) && Supported(hit.position) &&
                reserved.All(q => (q - hit.position).sqrMagnitude > spacing * spacing))
                spawns = new[] { hit.position }.Concat(spawns).ToArray();

            var houses = map.Where(r => MeshName(r).StartsWith("House_", StringComparison.Ordinal)).ToArray();
            var businesses = landmark == null ? Array.Empty<Renderer>() :
                map.Where(r => MeshName(r).StartsWith(landmark, StringComparison.Ordinal)).ToArray();
            foreach (Vector3 spawn in spawns)
            {
                var district = samples.Where(p => Near(p, spawn, 7.5f, 2.6f) && (p - spawn).sqrMagnitude > spacing * spacing)
                    .OrderBy(p => WeightedDistance(p, spawn)).Take(420).ToArray();
                var homeSite = FindSite(spawn, district, houses, 1.5f);
                Vector3 home = homeSite.label != null ? homeSite.point : spawn;
                var work = FindSite(home, samples, businesses, 1.65f, .58f, 13f);
                bool specialist = work.label != null;
                if (!specialist)
                    work = FindLocal(home, district, .7f, 3.2f, "Khu phố gần nhà");
                if (work.label == null) continue;
                var social = FindLocal(home, district.Where(p => (p - work.point).sqrMagnitude >= .24f).ToArray(), .55f, 3.4f, "Lối đi chung");
                if (social.label == null || !Reachable(work.point, social.point)) continue;
                if (!Reachable(spawn, home) || !Reachable(spawn, work.point) || !Reachable(work.point, home) ||
                    !Reachable(social.point, home) || !Reachable(social.point, work.point)) continue;
                reserved.Add(spawn);
                diagnosis += $" Used a supported point {Vector3.Distance(anchor, spawn):F2} m from the original feet.";
                return new Plan
                {
                    spawn = spawn, home = home, work = work.point, social = social.point,
                    homeLabel = homeSite.label ?? "Điểm nghỉ gần vị trí gốc", workLabel = work.label, specialist = specialist
                };
            }
            return null;
        }

        public bool Reachable(Vector3 from, Vector3 to)
        {
            if ((from - to).sqrMagnitude < .0001f) return Supported(from);
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(from, to, query, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            Vector3[] corners = path.corners;
            if (corners.Length < 2 || (corners[corners.Length - 1] - to).sqrMagnitude > .035f) return false;
            for (int i = 1; i < corners.Length; i++)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(corners[i - 1], corners[i]) / .11f));
                for (int step = 0; step <= steps; step++)
                    if (!Supported(Vector3.Lerp(corners[i - 1], corners[i], (float)step / steps))) return false;
            }
            return true;
        }

        private (Vector3 point, string label) FindSite(Vector3 from, Vector3[] district, Renderer[] sites, float range, float minWalk = 0f, float maxSiteDistance = 8f)
        {
            float rangeSquared = range * range;
            foreach (var site in sites.OrderBy(r => r.bounds.SqrDistance(from)).Take(10))
            {
                var bounds = site.bounds;
                if (bounds.SqrDistance(from) > maxSiteDistance * maxSiteDistance) continue;
                foreach (Vector3 point in district.Where(p => bounds.SqrDistance(p) < rangeSquared &&
                    Mathf.Abs(p.y - bounds.min.y) < 1.2f && (p - from).sqrMagnitude >= minWalk * minWalk)
                    .OrderBy(p => bounds.SqrDistance(p) + .15f * WeightedDistance(p, from)).Take(22))
                    if (Reachable(from, point)) return (point, MeshName(site));
            }
            return default;
        }

        private (Vector3 point, string label) FindLocal(Vector3 from, Vector3[] district, float min, float max, string label)
        {
            foreach (var point in district.Where(p => Near(p, from, max, .75f) && (p - from).sqrMagnitude > min * min)
                .OrderBy(p => Mathf.Abs(Vector3.Distance(p, from) - 1.35f)).Take(50))
                if (Reachable(from, point)) return (point, label);
            return default;
        }

        private bool Supported(Vector3 point)
        {
            var ray = new Ray(point + Vector3.up * .17f, Vector3.down);
            foreach (var collider in ground)
                if (collider.bounds.SqrDistance(point) < .16f &&
                    collider.Raycast(ray, out RaycastHit hit, .31f) && hit.normal.y > .45f)
                    return true;
            return false;
        }

        private bool Clear(Vector3 point)
        {
            float radius = settings.agentRadius * .82f;
            int count = Physics.OverlapCapsuleNonAlloc(point + Vector3.up * (radius + .025f),
                point + Vector3.up * (settings.agentHeight - radius), radius, overlaps, ~0, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (blockers.Contains(overlaps[i])) return false;
            return true;
        }

        private static string MeshName(Renderer r) => SketchfabIslandFiles.MeshOf(r).name;
        private static bool Near(Vector3 a, Vector3 b, float horizontal, float vertical) =>
            Mathf.Abs(a.y - b.y) <= vertical && new Vector2(a.x - b.x, a.z - b.z).sqrMagnitude <= horizontal * horizontal;
        private static float WeightedDistance(Vector3 a, Vector3 b) => (a - b).sqrMagnitude + (a.y - b.y) * (a.y - b.y) * 3f;
    }
}


