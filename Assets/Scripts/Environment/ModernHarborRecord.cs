using UnityEngine;

namespace IslandLife
{
    // References for the reversible art pass. Does not alter navigation, lighting, or mission state.
    public sealed class ModernHarborRecord : MonoBehaviour
    {
        public Transform[] hulls;
        public GameObject[] models;
        public Renderer[] previousRenderers;
        public bool[] previousRendererStates;
        public HarborDeckCrew crew;
        public string backup;
        public string navigationFingerprint;
        public Vector3 originalShippingLane;
        public FirstDay originalArrival;
    }
}
