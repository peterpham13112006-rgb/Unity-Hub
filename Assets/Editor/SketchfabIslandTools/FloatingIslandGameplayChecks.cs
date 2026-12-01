using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FloatingIslandDefense.EditorTools
{
    internal static class FloatingIslandGameplayChecks
    {
        internal const float Radius = .35f, Height = 1.8f, FootOffset = .08f, EdgeMargin = 1f;

        [Serializable] internal sealed class SpawnReport
        {
            public bool actualUnityInspection, found, groundSupported, clearance, onNavigation, edgeMarginPassed, passed;
            public Vector3 position, forward, groundPoint;
            public float nearestEdgeDistance;
            public string groundMesh, error;
        }

        [Serializable] internal sealed class EdgeReport
        {
            public int boundarySegments;
            public List<Vector3> samplePositions = new List<Vector3>();
            public string explanation = "NavMesh boundaries include island rims, obstacles and disconnected surfaces. These samples are review locations, not proof of a fall. No barriers or links were added.";
        }

        [Serializable] internal sealed class SupportReport
        {
            public int testedNavMeshTriangles, unsupportedSamples;
            public List<Vector3> unsupportedPositions = new List<Vector3>();
        }

        internal static SupportReport InspectNavigationSupport(GameObject root, string[] names)
        {
            Physics.SyncTransforms();
            var grounds = Grounds(root, names);var dimensions=IssumCalibrationTools.ForMap(root);
            var tri = NavMesh.CalculateTriangulation();
            var report = new SupportReport();
            int count = tri.indices.Length / 3;
            int stride = Math.Max(1, (int)Math.Ceiling(count / 512f));
            for (int triangle = 0; triangle < count; triangle += stride)
            {
                int i = triangle * 3;
                var point = (tri.vertices[tri.indices[i]] + tri.vertices[tri.indices[i + 1]] + tri.vertices[tri.indices[i + 2]]) / 3f;
                report.testedNavMeshTriangles++;
                if (!GroundHit(grounds, point, out var hit, out _) || Mathf.Abs(hit.point.y - point.y) > Mathf.Max(.05f,dimensions.voxel*3f))
                {
                    report.unsupportedSamples++;
                    if (report.unsupportedPositions.Count < 64) report.unsupportedPositions.Add(point);
                }
            }
            return report;
        }

        internal static Transform CreateSpawn(Scene scene, GameObject root, string[] walkableNames, int agentType)
        {
            var existingMarker=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="PlayerSpawn");
            Physics.SyncTransforms();
            var grounds = Grounds(root, walkableNames);
            var main = grounds.FirstOrDefault(c => c.sharedMesh.name == "mff_island_large_0");
            if (main == null) throw new InvalidOperationException("The main-island ground collider is missing.");
            var tri = NavMesh.CalculateTriangulation();
            var candidates = new List<Vector3>();
            for (int i = 0; i < tri.indices.Length; i += 3)
                candidates.Add((tri.vertices[tri.indices[i]] + tri.vertices[tri.indices[i + 1]] + tri.vertices[tri.indices[i + 2]]) / 3f);
            var dimensions=IssumCalibrationTools.ForMap(root);
            foreach (var candidate in candidates.OrderBy(p => HorizontalDistance(p, main.bounds.center)))
            {
                var check = InspectPoint(scene, candidate, grounds, agentType,dimensions);
                if (!check.passed || check.groundMesh != "mff_island_large_0") continue;
                var marker = existingMarker!=null ? existingMarker : new GameObject("PlayerSpawn");
                if(marker.scene!=scene)SceneManager.MoveGameObjectToScene(marker, scene);
                marker.transform.position = check.groundPoint + Vector3.up * dimensions.foot;
                var path = grounds.FirstOrDefault(c => c.sharedMesh.name == "mff_stone_path_0.001_0");
                var forward = (path != null ? path.bounds.center : main.bounds.center) - marker.transform.position;
                forward.y = 0;
                marker.transform.rotation = forward.sqrMagnitude > .01f ? Quaternion.LookRotation(forward) : Quaternion.identity;
                return marker.transform;
            }
            throw new InvalidOperationException("No spawn passed main-island support, capsule clearance, NavMesh and edge-margin checks. No unsafe fallback spawn was created.");
        }

        internal static SpawnReport ValidateSpawn(Scene scene, GameObject root, string[] walkableNames, int agentType)
        {
            Physics.SyncTransforms();
            var markers = scene.GetRootGameObjects().Where(g => g.name == "PlayerSpawn").ToArray();
            if (markers.Length != 1) return new SpawnReport { actualUnityInspection = true, error = "Expected exactly one root PlayerSpawn." };
            var marker = markers[0].transform;
            var dimensions=IssumCalibrationTools.ForMap(root);
            var check = InspectPoint(scene, marker.position - Vector3.up * dimensions.foot, Grounds(root, walkableNames), agentType,dimensions);
            check.found = true;
            check.position = marker.position;
            check.forward = marker.forward;
            if (check.groundSupported && Mathf.Abs(marker.position.y - check.groundPoint.y - dimensions.foot) > dimensions.skin*2f)
            {
                check.passed = false;
                check.error = "PlayerSpawn foot height differs from ground clearance.";
            }
            return check;
        }

        private static MeshCollider[] Grounds(GameObject root, string[] names)
        {
            var allowed = new HashSet<string>(names);
            return root.GetComponentsInChildren<MeshCollider>(true)
                .Where(c => c.enabled && !c.isTrigger && c.sharedMesh != null && allowed.Contains(c.sharedMesh.name)).ToArray();
        }

        private static SpawnReport InspectPoint(Scene scene, Vector3 point, MeshCollider[] grounds, int agentType,IssumCalibrationTools.Dimensions dimensions)
        {
            var report = new SpawnReport { actualUnityInspection = true, position = point };
            var filter = new NavMeshQueryFilter { agentTypeID = agentType, areaMask = NavMesh.AllAreas };
            report.onNavigation = NavMesh.SamplePosition(point, out var nav,Mathf.Max(.05f,dimensions.height*.25f), filter);
            if (!report.onNavigation) { report.error = "No nearby walkable NavMesh."; return report; }
            if (!GroundHit(grounds, nav.position, out var hit, out var ground) || hit.normal.y < .94f || Mathf.Abs(hit.point.y - nav.position.y) > .25f)
            { report.error = "No sufficiently level ground at the NavMesh point."; return report; }
            report.groundPoint = hit.point;
            report.groundMesh = ground.sharedMesh.name;
            report.groundSupported = true;
            foreach (var offset in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                if (!GroundHit(grounds, hit.point + offset * (dimensions.radius + dimensions.skin), out var support, out _) || Mathf.Abs(support.point.y - hit.point.y) > dimensions.step)
                    report.groundSupported = false;
            }
            report.edgeMarginPassed = NavMesh.FindClosestEdge(nav.position, out var edge, filter) && edge.distance >= dimensions.edge;
            report.nearestEdgeDistance = edge.distance;
            var bottom = hit.point + Vector3.up * (dimensions.radius + dimensions.foot);
            var top = hit.point + Vector3.up * (dimensions.height - dimensions.radius + dimensions.foot);
            report.clearance = !Physics.OverlapCapsule(bottom, top, dimensions.radius, ~0, QueryTriggerInteraction.Ignore).Any(c => c.gameObject.scene == scene && c.GetComponentInParent<IslandSurvival.Player.PlayerController>() == null);
            report.passed = report.groundSupported && report.edgeMarginPassed && report.clearance && report.onNavigation;
            if (!report.passed) report.error = "Support, capsule clearance or navigation-edge margin failed.";
            return report;
        }

        private static bool GroundHit(MeshCollider[] grounds, Vector3 point, out RaycastHit nearest, out MeshCollider collider)
        {
            nearest = default; collider = null; float distance = float.PositiveInfinity;
            foreach (var ground in grounds)
            {
                if (ground.Raycast(new Ray(point + Vector3.up * .6f, Vector3.down), out var hit, 1.2f) && Mathf.Abs(hit.point.y-point.y) < distance)
                { nearest = hit; collider = ground; distance = Mathf.Abs(hit.point.y-point.y); }
            }
            return collider != null;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0;
            return (a - b).sqrMagnitude;
        }

        internal static EdgeReport InspectBoundaries()
        {
            var report = new EdgeReport();
            var tri = NavMesh.CalculateTriangulation();
            var edges = new Dictionary<ulong, int>();
            for (int i = 0; i < tri.indices.Length; i += 3)
                for (int j = 0; j < 3; j++)
                {
                    uint a = (uint)tri.indices[i + j], b = (uint)tri.indices[i + (j + 1) % 3];
                    ulong key = ((ulong)Math.Min(a, b) << 32) | Math.Max(a, b);
                    edges.TryGetValue(key, out var count); edges[key] = count + 1;
                }
            var boundary = edges.Where(e => e.Value == 1).Select(e => e.Key).ToArray();
            report.boundarySegments = boundary.Length;
            int stride = Math.Max(1, (int)Math.Ceiling(boundary.Length / 64f));
            for (int i = 0; i < boundary.Length; i += stride)
            {
                var key = boundary[i];
                report.samplePositions.Add((tri.vertices[(int)(key >> 32)] + tri.vertices[(int)(key & uint.MaxValue)]) * .5f);
            }
            return report;
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void DrawSpawn(Transform marker, GizmoType type)
        {
            if (marker.name != "PlayerSpawn") return;
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(marker.position + Vector3.up * Radius, Radius);
            Gizmos.DrawWireSphere(marker.position + Vector3.up * (Height - Radius), Radius);
            Gizmos.DrawLine(marker.position, marker.position + marker.forward);
        }
    }
}
