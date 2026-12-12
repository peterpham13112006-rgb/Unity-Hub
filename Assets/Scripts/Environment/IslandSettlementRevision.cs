using System;
using UnityEngine;
using Unity.AI.Navigation;

namespace IslandLife
{
    // Registers the real dwellings and their street network for map/QA and future editing.
    public sealed class IslandSettlementRevision : MonoBehaviour
    {
        [Serializable] public sealed class District
        {
            public int index;
            public string name;
            public Transform root;
            public Transform[] homes = Array.Empty<Transform>();
            public Transform landmark;
            public Transform[] entrances = Array.Empty<Transform>();
            public MeshCollider[] ground = Array.Empty<MeshCollider>();
            public NavMeshSurface navigation;
            public NavMeshLink link;
            public Vector3 arrival, center;
            public Vector3[] street = Array.Empty<Vector3>();
            public Transform[] workshops = Array.Empty<Transform>();
        }
        public District[] districts = Array.Empty<District>();
        public int addedDoorCount, layoutVersion = 1;
        public string backup;
    }
}
