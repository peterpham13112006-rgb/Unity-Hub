using UnityEngine;
using UnityEngine.AI;

namespace IslandSurvival.Environment
{
    // Loads only a previously baked asset. Never bakes or opens scenes at startup.
    public sealed class IslandLandNavigation : MonoBehaviour
    {
        private NavMeshDataInstance _instance;
        public static void EnsureLoaded()
        {
            if(FindAnyObjectByType<IslandLandNavigation>()==null) new GameObject("Island_Land_Navigation").AddComponent<IslandLandNavigation>();
        }
        private void Awake()
        {
            var data=Resources.Load<NavMeshData>("Wildlife/IslandLandNavMesh");
            if(data!=null) _instance=NavMesh.AddNavMeshData(data);
        }
        private void OnDestroy() { if(_instance.valid) _instance.Remove(); }
    }
}
