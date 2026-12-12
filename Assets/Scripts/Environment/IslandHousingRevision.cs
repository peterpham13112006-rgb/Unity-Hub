using UnityEngine;
using FloatingIslandDefense;

// Records exactly the replacement objects; the supplied source stays inactive for rollback.
public sealed class IslandHousingRevision : MonoBehaviour
{
    public GameObject previousVillage;
    public Transform[] houses;
    public IssumDoor[] doors;
    public int supportedOldHouses;
    public string originalResidentFingerprint;
}
