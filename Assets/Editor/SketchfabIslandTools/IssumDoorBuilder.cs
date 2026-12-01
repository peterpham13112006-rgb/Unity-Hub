using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static class IssumDoorBuilder
    {
        [Serializable] private sealed class Leaves { public Leaf[] entries; }
        [Serializable] private sealed class Leaf { public string mesh; public int vertexCount; public int[] triangles; }
        [Serializable] private sealed class Geometry { public Definition[] doors; }
        [Serializable] private sealed class Definition
        {
            public string mesh;
            public int vertexCount, axis, outward, hinge;
            public int[] first, second;
        }

        [Serializable] internal sealed class Audit
        {
            public string mesh, status;
            public bool gate, installed, exteriorGround, interiorGround, apertureClear, usablePassage;
            public Vector3 testEye;
        }

        internal static IssumDoor[] Build(GameObject town, Transform root, string folder, CharacterController capsule, List<Audit> report, bool housesOnly = false, ISet<string> only = null, bool roomThreshold = false)
        {
            string source = SketchfabIslandFiles.ToolFolder + "/IssumDoorGeometry.json";
            var data = JsonUtility.FromJson<Geometry>(File.ReadAllText(SketchfabIslandFiles.FullPath(source)));
            var definitions = data.doors.ToDictionary(d => d.mesh);
            string masks = SketchfabIslandFiles.ToolFolder + "/IssumHouseLeafMasks.json";
            var leaves = JsonUtility.FromJson<Leaves>(File.ReadAllText(SketchfabIslandFiles.FullPath(masks))).entries.ToDictionary(e => e.mesh);
            var doors = new List<IssumDoor>();
            foreach (var filter in town.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null || !definitions.TryGetValue(filter.sharedMesh.name, out var definition)) continue;
                if (only != null && !only.Contains(definition.mesh)) continue;
                var row = new Audit { mesh = definition.mesh, gate = definition.second.Length > 0 };
                if (housesOnly && row.gate) continue;
                report.Add(row);
                if (filter.sharedMesh.vertexCount != definition.vertexCount)
                {
                    row.status = "Imported vertex count differs from the audited original";
                    continue;
                }
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null || !renderer.enabled || filter.sharedMesh.subMeshCount != 1)
                {
                    row.status = "Renderer unavailable or material layout differs";
                    continue;
                }
                var first = new HashSet<int>(definition.first);
                var second = new HashSet<int>(definition.second);
                var mesh = filter.sharedMesh;
                var mask = row.gate ? null : leaves[definition.mesh];
                var faces = mask == null ? null : FaceSet(mask.triangles);
                var vertices = mesh.vertices;
                Vector3 normal = definition.axis == 0 ? Vector3.right : definition.axis == 1 ? Vector3.up : Vector3.forward;
                if (definition.axis == 0) normal.x = -normal.x;
                normal = Vector3.ProjectOnPlane(filter.transform.TransformVector(normal * definition.outward), Vector3.up).normalized;
                if (normal.sqrMagnitude < .9f) { row.status = "Cannot measure a vertical door plane"; continue; }
                var rotation = Quaternion.LookRotation(normal);
                var flatten = Matrix4x4.Rotate(Quaternion.Inverse(rotation));
                var world = flatten * filter.transform.localToWorldMatrix;
                Vector3[] plane = vertices.Select(v => world.MultiplyPoint3x4(v)).ToArray();
                Bounds opening = BoundsFrom(first.Concat(second).Select(i => plane[i]));
                if (!roomThreshold && (opening.size.x < capsule.radius * 2.1f || opening.size.y < capsule.height * .92f || opening.size.z > opening.size.x * .87f))
                {
                    row.status = "Door mask does not meet measured width, height or thickness";
                    continue;
                }

                int[] indices = mesh.GetTriangles(0);
                var a = new List<int>();
                var b = new List<int>();
                var rest = new List<int>();
                for (int i = 0; i < indices.Length; i += 3)
                {
                    bool moving = row.gate ? AllIn(first, indices, i) : faces.Contains(Face(indices[i], indices[i + 1], indices[i + 2]));
                    var destination = moving ? a : AllIn(second, indices, i) ? b : rest;
                    destination.Add(indices[i]); destination.Add(indices[i + 1]); destination.Add(indices[i + 2]);
                }
                if (a.Count == 0 || (row.gate && b.Count == 0) || (!row.gate && a.Count != mask.triangles.Length) || rest.Count == 0)
                {
                    row.status = "Leaf triangle data unavailable";
                    continue;
                }
                var instance = new GameObject(definition.mesh);
                instance.transform.SetParent(root, false);
                instance.transform.rotation = rotation;
                instance.transform.position = rotation * new Vector3(opening.center.x, opening.min.y, opening.center.z);
                var door = instance.AddComponent<IssumDoor>();
                door.outward = normal;
                door.threshold = instance.transform.position;

                var left = BoundsFrom((row.gate ? (IEnumerable<int>)first : a.Distinct()).Select(i => plane[i]));
                var right = row.gate ? BoundsFrom(second.Select(i => plane[i])) : default;
                bool leftLeaf = row.gate ? left.center.x < right.center.x : (definition.axis == 0 ? definition.outward : definition.axis == 2 ? -definition.outward : 1) * definition.hinge < 0;
                door.first = MakeLeaf(filter, instance.transform, folder, "A", a, left, rotation, leftLeaf, out var colliderA);
                if (!row.gate)
                {
                    var back = new GameObject("Reverse face");
                    back.transform.SetParent(door.first, false);
                    var forwardMesh = door.first.GetComponent<MeshFilter>().sharedMesh;
                    var reverse = Object.Instantiate(forwardMesh);
                    reverse.name = definition.mesh + "_LeafBack";
                    var backwards = reverse.GetTriangles(0);
                    for (int i = 0; i < backwards.Length; i += 3)
                        (backwards[i], backwards[i + 1]) = (backwards[i + 1], backwards[i]);
                    reverse.SetTriangles(backwards, 0, false);
                    reverse.normals = reverse.normals.Select(n => -n).ToArray();
                    AssetDatabase.CreateAsset(reverse, folder + "/" + reverse.name + ".asset");
                    back.AddComponent<MeshFilter>().sharedMesh = reverse;
                    back.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
                }
                door.firstBlocker = colliderA;
                door.firstAngle = leftLeaf ? -98f : 98f;
                if (row.gate)
                {
                    door.second = MakeLeaf(filter, instance.transform, folder, "B", b, right, rotation, !leftLeaf, out var colliderB);
                    door.secondBlocker = colliderB;
                    door.secondAngle = -door.firstAngle;
                }

                var fixedMesh = CloneMesh(mesh, rest, filter.transform.localToWorldMatrix, definition.mesh + "_Shell", folder);
                var shell = new GameObject("Fixed original geometry " + definition.mesh);
                shell.transform.SetParent(root, false);
                shell.AddComponent<MeshFilter>().sharedMesh = fixedMesh;
                shell.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
                renderer.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);

                var existing = filter.GetComponents<BoxCollider>().Where(c => c.enabled).ToArray();
                door.originalBlockers = existing;
                foreach (var collider in existing) collider.enabled = false;
                var shellCollider = shell.AddComponent<MeshCollider>();
                shellCollider.sharedMesh = fixedMesh;
                colliderA.enabled = false;
                if (door.secondBlocker != null) door.secondBlocker.enabled = false;
                Physics.SyncTransforms();
                TestPassage(door, capsule, opening.size.z, row);
                if (!row.usablePassage)
                {
                    shellCollider.enabled = false;
                    foreach (var collider in existing) collider.enabled = true;
                }
                foreach (var collider in existing) PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
                colliderA.enabled = true;
                if (door.secondBlocker != null) door.secondBlocker.enabled = true;

                var target = instance.AddComponent<BoxCollider>();
                door.targetZone = target;
                target.isTrigger = true;
                target.center = Vector3.up * opening.size.y * .5f;
                target.size = new Vector3(roomThreshold ? Mathf.Max(.32f, opening.size.x * .89f) : opening.size.x * .89f, opening.size.y, .026f);
                door.throughPassage = row.usablePassage;
                row.installed = true;
                row.status = row.usablePassage ? "Capsule clearance and floor verified through the opening" :
                    "Interactive leaf; interior access unverified or obstructed; original building collision retained";
                doors.Add(door);
            }
            return doors.ToArray();
        }

        private static void TestPassage(IssumDoor door, CharacterController capsule, float depth, Audit result)
        {
            var edge = door.threshold;
            Vector3 normal = door.outward;
            float reach = Mathf.Clamp(depth + capsule.radius * 2.8f, .29f, .64f);
            float radius = capsule.radius * .93f;
            float height = capsule.height;
            Vector3 outside = edge + normal * reach;
            Vector3 inside = edge - normal * reach;
            result.testEye = outside + Vector3.up * height * .86f;
            result.exteriorGround = Floor(outside, height, out float yOutside);
            result.interiorGround = Floor(inside, height, out float yInside);
            if (!result.exteriorGround || !result.interiorGround || Mathf.Abs(yInside - yOutside) > height * .35f) return;
            Vector3 start = outside; start.y = yOutside;
            Vector3 finish = inside; finish.y = yInside;
            for (int i = 0; i <= 10; i++)
            {
                var position = Vector3.Lerp(start, finish, i / 10f);
                if (Physics.CheckCapsule(position + Vector3.up * (radius + .027f), position + Vector3.up * (height - radius + .015f),
                    radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    return;
                if (!Floor(position, height, out float floor) || Mathf.Abs(floor - position.y) > height * .32f)
                    return;
            }
            result.apertureClear = true;
            result.usablePassage = true;
        }

        private static bool Floor(Vector3 point, float height, out float y)
        {
            var ray = new Ray(point + Vector3.up * height * .39f, Vector3.down);
            if (Physics.Raycast(ray, out RaycastHit hit, height * .77f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > .57f)
            {
                y = hit.point.y;
                return true;
            }
            y = 0f;
            return false;
        }

        private static Transform MakeLeaf(MeshFilter original, Transform root, string folder, string label, List<int> triangles,
            Bounds bounds, Quaternion rotation, bool leftEdge, out BoxCollider blocker)
        {
            var hinge = new GameObject("Hinge " + label).transform;
            hinge.SetParent(root, false);
            float x = leftEdge ? bounds.min.x : bounds.max.x;
            hinge.position = rotation * new Vector3(x, bounds.min.y, bounds.center.z);
            Matrix4x4 local = hinge.worldToLocalMatrix * original.transform.localToWorldMatrix;
            var leaf = CloneMesh(original.sharedMesh, triangles, local, original.sharedMesh.name + "_Leaf" + label, folder);
            hinge.gameObject.AddComponent<MeshFilter>().sharedMesh = leaf;
            hinge.gameObject.AddComponent<MeshRenderer>().sharedMaterials = original.GetComponent<MeshRenderer>().sharedMaterials;
            blocker = hinge.gameObject.AddComponent<BoxCollider>();
            blocker.center = leaf.bounds.center;
            blocker.size = new Vector3(leaf.bounds.size.x, leaf.bounds.size.y, Mathf.Clamp(leaf.bounds.size.z, .034f, .16f));
            return hinge;
        }

        private static Mesh CloneMesh(Mesh original, List<int> triangles, Matrix4x4? change, string name, string folder)
        {
            var mesh = Object.Instantiate(original);
            mesh.name = name;
            if (change.HasValue)
            {
                var matrix = change.Value;
                var normals = matrix.inverse.transpose;
                mesh.vertices = original.vertices.Select(v => matrix.MultiplyPoint3x4(v)).ToArray();
                mesh.normals = original.normals.Select(n => normals.MultiplyVector(n).normalized).ToArray();
                var tangents = original.tangents;
                if (tangents.Length == mesh.vertexCount)
                    mesh.tangents = tangents.Select(t =>
                    {
                        var d = matrix.MultiplyVector(new Vector3(t.x, t.y, t.z)).normalized;
                        return new Vector4(d.x, d.y, d.z, t.w * Mathf.Sign(matrix.determinant));
                    }).ToArray();
                if (matrix.determinant < 0f)
                    for (int i = 0; i < triangles.Count; i += 3)
                        (triangles[i], triangles[i + 1]) = (triangles[i + 1], triangles[i]);
            }
            mesh.SetTriangles(triangles, 0);
            var vertices = mesh.vertices;
            mesh.bounds = BoundsFrom(triangles.Select(i => vertices[i]));
            AssetDatabase.CreateAsset(mesh, folder + "/" + name + ".asset");
            return mesh;
        }

        private static Bounds BoundsFrom(IEnumerable<Vector3> points)
        {
            using var cursor = points.GetEnumerator();
            if (!cursor.MoveNext()) return default;
            var bounds = new Bounds(cursor.Current, Vector3.zero);
            while (cursor.MoveNext()) bounds.Encapsulate(cursor.Current);
            return bounds;
        }

        private static HashSet<(int, int, int)> FaceSet(int[] triangles)
        {
            var set = new HashSet<(int, int, int)>();
            for (int i = 0; i < triangles.Length; i += 3) set.Add(Face(triangles[i], triangles[i + 1], triangles[i + 2]));
            return set;
        }

        private static (int, int, int) Face(int a, int b, int c)
        {
            if (a > b) (a, b) = (b, a);
            if (b > c) (b, c) = (c, b);
            if (a > b) (a, b) = (b, a);
            return (a, b, c);
        }

        private static bool AllIn(HashSet<int> members, int[] triangles, int offset) =>
            members.Contains(triangles[offset]) && members.Contains(triangles[offset + 1]) && members.Contains(triangles[offset + 2]);
    }
}





