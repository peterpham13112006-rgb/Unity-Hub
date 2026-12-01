using UnityEngine;
using UnityEngine.SceneManagement;

namespace IslandLife
{
    public sealed class CoastalResource : MonoBehaviour
    {
        public string resourceName;
        public int sampleYield = 1;
        public Transform visual;
        public bool Available { get; private set; } = true;

        public int Gather()
        {
            if (!Available) return 0;
            Available = false;
            if (visual != null) visual.gameObject.SetActive(false);
            return sampleYield;
        }
    }
}
