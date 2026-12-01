using System;
using System.IO;
using System.Linq;
using FloatingIslandDefense.Residents;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static class IssumResidentRig
    {
        public static IssumResidentMotion Create(Renderer original, GameObject actor, string assetFolder)
        {
            var source = SketchfabIslandFiles.MeshOf(original);
            if (!(original is MeshRenderer) || source == null || !source.isReadable || source.subMeshCount != 1 ||
                original.sharedMaterials.Length != 1 || original.sharedMaterial == null)
                throw new InvalidDataException("Source mesh and material are not suitable for deriving the standing rig.");
            var points = source.vertices;
            if (points.Length < 120 || Vector3.Dot(original.transform.TransformVector(Vector3.up).normalized, Vector3.up) < .96f)
                throw new InvalidDataException("The pose is not an upright, verified source mesh.");
            Vector3 forward = Vector3.ProjectOnPlane(original.transform.TransformVector(Vector3.forward), Vector3.up);
            if (forward.sqrMagnitude < .00001f) throw new InvalidDataException("The body's forward axis is degenerate.");
            actor.transform.rotation = Quaternion.LookRotation(forward);
            var world = original.localToWorldMatrix;
            var rotation = Matrix4x4.Rotate(Quaternion.Inverse(actor.transform.rotation));
            var transformed = rotation * world;
            var vertices = points.Select(p => transformed.MultiplyPoint3x4(p)).ToArray();
            if (vertices.Any(p => !SketchfabIslandFiles.Finite(p))) throw new InvalidDataException("Non-finite geometry.");
            float minY = vertices.Min(p => p.y), height = vertices.Max(p => p.y) - minY;
            if (height < .25f || height > .7f) throw new InvalidDataException("The measured body size is outside the Issum standing references.");
            var soles = vertices.Where(p => p.y < minY + height * .07f).Distinct().ToArray();
            if (soles.Length < 12) throw new InvalidDataException("Could not identify two sets of sole vertices.");
            float centerX = (soles.Min(p => p.x) + soles.Max(p => p.x)) * .5f;
            float centerZ = soles.Average(p => p.z);
            var offset = new Vector3(centerX, minY, centerZ);
            for (int i = 0; i < vertices.Length; i++) vertices[i] -= offset;
            for (int i = 0; i < soles.Length; i++) soles[i] -= offset;
            Vector3 left = Sole(soles.Where(p => p.x < 0).ToArray());
            Vector3 right = Sole(soles.Where(p => p.x >= 0).ToArray());
            float separation = right.x - left.x;
            if (separation < height * .085f || separation > height * .29f)
                throw new InvalidDataException("The foot sets could not be separated safely.");
            float divide = (left.x + right.x) * .5f;
            var motion = actor.AddComponent<IssumResidentMotion>();
            motion.bodyHeight = height;
            motion.body = Bone(actor.transform, "Torso", Vector3.zero);
            motion.leftHip = Bone(actor.transform, "Hip_L", new Vector3(left.x * .72f, height * .412f, left.z - height * .017f));
            motion.rightHip = Bone(actor.transform, "Hip_R", new Vector3(right.x * .72f, height * .412f, right.z - height * .017f));
            motion.leftKnee = Knee(actor, motion.leftHip, left, height);
            motion.rightKnee = Knee(actor, motion.rightHip, right, height);
            motion.leftFoot = Foot(actor, motion.leftKnee, left, height);
            motion.rightFoot = Foot(actor, motion.rightKnee, right, height);
            var bones = new[] { motion.body, motion.leftHip, motion.leftKnee, motion.leftFoot,
                motion.rightHip, motion.rightKnee, motion.rightFoot };
            var weights = new BoneWeight[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                float y = vertices[i].y / height;
                int hip = vertices[i].x < divide ? 1 : 4;
                if (y >= .46f) weights[i] = Weight(0, 0, 1f);
                else if (y >= .345f) weights[i] = Weight(hip, 0, 1f - Smooth(y, .345f, .46f));
                else if (y >= .235f) weights[i] = Weight(hip, hip, 1f);
                else if (y >= .145f) weights[i] = Weight(hip + 1, hip, 1f - Smooth(y, .145f, .235f));
                else if (y >= .063f) weights[i] = Weight(hip + 1, hip + 2, Smooth(y, .063f, .145f));
                else weights[i] = Weight(hip + 2, hip + 2, 1f);
            }
            var copy = Object.Instantiate(source);
            try
            {
                copy.name = source.name + "_ResidentSkin";
                copy.vertices = vertices;
                var normals = source.normals;
                if (normals.Length == vertices.Length)
                    copy.normals = normals.Select(n => transformed.inverse.transpose.MultiplyVector(n).normalized).ToArray();
                var tangents = source.tangents;
                if (tangents.Length == vertices.Length)
                    copy.tangents = tangents.Select(t =>
                    {
                        var d = transformed.MultiplyVector(new Vector3(t.x, t.y, t.z)).normalized;
                        return new Vector4(d.x, d.y, d.z, t.w * Mathf.Sign(transformed.determinant));
                    }).ToArray();
                if (transformed.determinant < 0f)
                {
                    int[] triangles = copy.GetTriangles(0);
                    for (int i = 0; i < triangles.Length; i += 3)
                        (triangles[i], triangles[i + 1]) = (triangles[i + 1], triangles[i]);
                    copy.SetTriangles(triangles, 0);
                }
                copy.boneWeights = weights;
                copy.bindposes = bones.Select(b => b.worldToLocalMatrix * actor.transform.localToWorldMatrix).ToArray();
                copy.RecalculateBounds();
                var skin = actor.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh = copy;
                skin.sharedMaterials = original.sharedMaterials;
                skin.bones = bones;
                skin.rootBone = actor.transform;
                var bounds = copy.bounds;
                bounds.Expand(height * .4f);
                skin.localBounds = bounds;
                skin.shadowCastingMode = original.shadowCastingMode;
                skin.receiveShadows = original.receiveShadows;
                motion.skin = skin;
                ValidatePose(motion, vertices, divide);
                AssetDatabase.CreateAsset(copy, assetFolder + "/" + copy.name + ".asset");
                return motion;
            }
            finally
            {
                if (!AssetDatabase.Contains(copy)) Object.DestroyImmediate(copy);
            }
        }

        private static Transform Bone(Transform parent, string name, Vector3 position)
        {
            var bone = new GameObject(name).transform;
            bone.SetParent(parent, false);
            bone.localPosition = position;
            return bone;
        }

        private static Transform Knee(GameObject actor, Transform hip, Vector3 sole, float height)
        {
            var target = new Vector3(sole.x * .91f, height * .195f, sole.z + height * .028f);
            return Bone(hip, hip.name.EndsWith("_L", StringComparison.Ordinal) ? "Knee_L" : "Knee_R",
                hip.InverseTransformPoint(actor.transform.TransformPoint(target)));
        }

        private static Transform Foot(GameObject actor, Transform knee, Vector3 sole, float height)
        {
            var target = new Vector3(sole.x, height * .067f, sole.z - height * .025f);
            return Bone(knee, knee.name.EndsWith("_L", StringComparison.Ordinal) ? "Foot_L" : "Foot_R",
                knee.InverseTransformPoint(actor.transform.TransformPoint(target)));
        }

        private static Vector3 Sole(Vector3[] points)
        {
            if (points.Length < 5) throw new InvalidDataException("A foot has too few source vertices.");
            return new Vector3(points.Average(p => p.x), points.Average(p => p.y), points.Average(p => p.z));
        }

        private static float Smooth(float v, float min, float max) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(min, max, v));

        private static BoneWeight Weight(int first, int second, float ratio)
        {
            return new BoneWeight { boneIndex0 = first, boneIndex1 = second, weight0 = ratio, weight1 = 1f - ratio };
        }

        private static void ValidatePose(IssumResidentMotion motion, Vector3[] reference, float center)
        {
            var bake = new Mesh();
            try
            {
                motion.skin.BakeMesh(bake);
                var rest = bake.vertices;
                if (rest.Length != reference.Length || rest.Where((p, i) => (p - reference[i]).sqrMagnitude > .000001f).Any())
                    throw new InvalidDataException("The bind pose did not preserve the original shape.");
                motion.Pose(.22f, 1f, ResidentState.Walking);
                motion.skin.BakeMesh(bake);
                var stride = bake.vertices;
                float left = 0f, right = 0f;
                for (int i = 0; i < stride.Length; i++)
                {
                    float travel = (stride[i] - rest[i]).magnitude;
                    if (!SketchfabIslandFiles.Finite(stride[i]) || travel > motion.bodyHeight * .34f)
                        throw new InvalidDataException("The procedural stride produced unsafe deformation.");
                    if (rest[i].y > motion.bodyHeight * .06f) continue;
                    if (rest[i].x < center) left = Mathf.Max(left, travel);
                    else right = Mathf.Max(right, travel);
                }
                if (Mathf.Min(left, right) < motion.bodyHeight * .025f)
                    throw new InvalidDataException("Both feet must articulate in the stride.");
            }
            finally
            {
                motion.Pose(0f, 0f, ResidentState.Resting);
                Object.DestroyImmediate(bake);
            }
        }
    }
}
