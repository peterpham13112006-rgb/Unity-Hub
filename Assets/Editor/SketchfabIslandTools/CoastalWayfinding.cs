using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IslandLife;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static class CoastalWayfinding
    {
        private const string Group = "Coastal Wayfinding";
        private const string ReportFolder = "SketchfabReports/IslandLifePhase2";
        private static readonly Vector3 FarmAnchor = new Vector3(-35.80f, 5.84f, -12.40f);

        [MenuItem("Tools/Island Life/Phase 2/1 - Install Coastal Wayfinding")]
        internal static void Install()
        {
            SketchfabIslandFiles.RequireEditorIdle();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != CoastalPhase.ScenePath || scene.isDirty || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open the saved IslandLifeCoastal scene alone.");
            var notes = Object.FindObjectsByType<CoastalFieldNotes>().Single();
            if (notes.transform.Find(Group) != null) return;
            if (!FindRoute(notes, out Vector3 board, out Vector3 farm, out Vector3[] route))
                throw new InvalidOperationException("No supported pedestrian route from Issum harbor to the farm.");

            string backup = SketchfabIslandFiles.FullPath(ReportFolder + "/IslandLifeCoastal.before-wayfinding-" +
                DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".unity.bak");
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            File.Copy(SketchfabIslandFiles.FullPath(scene.path), backup);

            string buildReport = SketchfabIslandFiles.FullPath(CoastalPhase.ReportPath + "/BuildLast.json");
            var report = JsonUtility.FromJson<CoastalPhase.Checks>(File.ReadAllText(buildReport));
            var timber = AssetDatabase.LoadAssetAtPath<Material>(report.assets + "/Salt oak.mat");
            var dark = AssetDatabase.LoadAssetAtPath<Material>(report.assets + "/Dark oak.mat");
            if (timber == null || dark == null) throw new InvalidOperationException("Coastal timber materials are missing.");

            var root = CoastalLand.Node(notes.transform, Group);
            try
            {
                var surveyBoard = Sign(root, board, route[0]-board, "Bảng việc", timber, dark, true);
                if (surveyBoard == null) throw new InvalidOperationException("Could not place the coastal survey board.");
                notes.surveyBoard = CoastalLand.Node(root, "Điểm tương tác bảng việc", board);
                EditorUtility.SetDirty(notes);

                int markers = 0;
                foreach (var target in RoutePoints(route, 5.5f))
                {
                    if (Vector3.Distance(target.point, farm) < 3.0f || markers >= 10) break;
                    if (Sign(root, target.point, target.direction, "", timber, dark, false) != null)
                        markers++;
                }
                Sign(root, farm, board-farm, "Nông trại", timber, dark, true);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save coastal wayfinding.");
                Debug.Log("Coastal wayfinding saved. Trail markers: " + markers + ". Backup: " + backup);
            }
            catch
            {
                EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
                throw;
            }
        }

        internal static bool TryGetSites(CoastalFieldNotes notes, out Vector3 board, out Vector3 farm) =>
            FindRoute(notes, out board, out farm, out _);

        private static bool FindRoute(CoastalFieldNotes notes, out Vector3 board, out Vector3 farm, out Vector3[] route)
        {
            board = farm = default;
            route = Array.Empty<Vector3>();
            if (notes == null || notes.landingPoints == null || notes.landingPoints.Length == 0 ||
                notes.landingPoints[0] == null) return false;
            var surface = Object.FindObjectsByType<NavMeshSurface>().Single();
            var filter = new NavMeshQueryFilter { agentTypeID = surface.agentTypeID, areaMask = 1 };
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(notes.landingPoints[0].position, out var dock, .45f, filter) ||
                !NavMesh.SamplePosition(FarmAnchor, out var field, .45f, filter) ||
                !NavMesh.CalculatePath(dock.position, field.position, filter, path) ||
                path.status != NavMeshPathStatus.PathComplete || !Ground(field.position, out farm))
                return false;

            route = path.corners;
            foreach (var sample in RoutePoints(route, 3.1f))
            {
                if (Vector3.Distance(sample.point, dock.position) < 2.6f) continue;
                if (Ground(sample.point, out board) && CoastalPhase.Route(board, farm, filter) &&
                    CoastalPhase.Route(farm, board, filter)) return true;
            }
            return false;
        }

        private static IEnumerable<(Vector3 point, Vector3 direction)> RoutePoints(Vector3[] route, float spacing)
        {
            float distanceToNext = spacing;
            for (int i = 1; i < route.Length; i++)
            {
                var span = route[i] - route[i-1];
                float length = span.magnitude;
                if (length < .001f) continue;
                Vector3 direction = span / length;
                while (distanceToNext <= length)
                {
                    yield return (route[i-1]+direction*distanceToNext, direction);
                    distanceToNext += spacing;
                }
                distanceToNext -= length;
            }
        }

        private static bool Ground(Vector3 point, out Vector3 feet)
        {
            feet = default;
            if (!Physics.Raycast(point + Vector3.up*.30f, Vector3.down, out var hit, .62f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.normal.y < .65f ||
                hit.point.y <= CoastalLand.SeaLevel+.11f) return false;
            feet = hit.point + Vector3.up*.02f;
            return true;
        }

        private static Transform Sign(Transform parent, Vector3 routePoint, Vector3 facing, string title,
            Material timber, Material frame, bool large)
        {
            facing.y = 0;
            if (facing.sqrMagnitude < .001f) return null;
            facing.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, facing);
            if (!Ground(routePoint+side*.55f, out var position) && !Ground(routePoint-side*.55f, out position))
            {
                if (!large) return null;
                position = routePoint;
            }
            var sign = CoastalLand.Node(parent, large ? title : "Cọc chỉ đường", position);
            // A TextMesh faces local -Z, so orient that face toward walkers.
            sign.rotation = Quaternion.LookRotation(-facing, Vector3.up);
            float height = large ? .74f : .44f;
            CoastalLand.Shape(sign, "Wood post", PrimitiveType.Cube,
                Vector3.up*(height*.5f), new Vector3(.085f,height,.085f), frame);
            CoastalLand.Shape(sign, "Wood sign", PrimitiveType.Cube,
                Vector3.up*(height-.09f), new Vector3(large?.60f:.31f,large?.24f:.12f,.06f), timber);
            if (!large)
            {
                Vector3 arrow = new Vector3(0,height-.09f,-.037f);
                CoastalLand.Shape(sign, "Arrow stem", PrimitiveType.Cube, arrow + Vector3.left*.04f,
                    new Vector3(.12f,.017f,.007f), frame);
                foreach (float angle in new[]{-45f,45f})
                {
                    Transform head = CoastalLand.Shape(sign, "Arrow head", PrimitiveType.Cube,
                        arrow + new Vector3(.048f,Mathf.Sign(angle)*.025f,0), new Vector3(.073f,.017f,.007f), frame);
                    head.localRotation = Quaternion.Euler(0,0,-angle);
                }
            }
            if (large)
            {
                var label = CoastalLand.Node(sign, "Sign text", new Vector3(0,height-.09f,-.034f));
                var lettering = label.gameObject.AddComponent<TextMesh>();
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                lettering.font = font;
                label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                lettering.anchor = TextAnchor.MiddleCenter;
                lettering.alignment = TextAlignment.Center;
                lettering.color = new Color(.98f,.90f,.70f);
                lettering.fontSize = 42;
                lettering.characterSize = .040f;
                lettering.text = title;
            }
            return sign;
        }
    }
}


