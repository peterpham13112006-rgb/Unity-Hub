using UnityEngine;
public sealed class IslandSMGRecord:MonoBehaviour
{
 [System.Serializable] public struct Entry { public GameObject previous,current;public string identity,model; }
 public Entry[] entries;public string residentFingerprint;public int doors,agents;
}
