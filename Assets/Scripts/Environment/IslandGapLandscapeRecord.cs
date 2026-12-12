using System;
using UnityEngine;
using UnityEngine.AI;

namespace IslandLife
{
    // Additive scenery only. Original homes, doors, work/quest points and baked navigation stay in place.
    public sealed class IslandGapLandscapeRecord:MonoBehaviour
    {
        [Serializable] public sealed class Area { public string name;public int region,patches,trees,grass,flowers,bushes,stones,borders;public int surveyCells,coveredCells,originalSurveyCells,originalCoveredCells; }
        [Serializable] public sealed class Anchor { public Vector3 point,normal;public int region;public bool annex;public string kind;public float radius,height; }
        public Area[] areas=Array.Empty<Area>();
        public Anchor[] anchors=Array.Empty<Anchor>();
        public Vector3[] originalSurveyPoints=Array.Empty<Vector3>();
        public int[] originalSurveyRegions=Array.Empty<int>();
        public bool[] originalSurveyAnnex=Array.Empty<bool>();
        public CapsuleCollider[] treeColliders=Array.Empty<CapsuleCollider>();
        public NavMeshObstacle[] treeCarvers=Array.Empty<NavMeshObstacle>();
        public Bounds[] treeBounds=Array.Empty<Bounds>();
        public int originalColliderCount,originalDoorCount,originalResidents,originalWorkers,batches;
        public string backup,navigationFingerprint;
    }
}
