using UnityEngine;
using UnityEngine.AI;
using IslandSurvival.Player;

// Separate from the original residents: source jobs, quests and save data remain intact.
public sealed class IslandSlumVillage:MonoBehaviour
{
 public Transform[] stations;public Transform landing;public int OriginalResidents=100;
 void Start(){var fixedObjects=new System.Collections.Generic.List<GameObject>();foreach(var r in GetComponentsInChildren<MeshRenderer>())if(r.gameObject.isStatic&&r.GetComponentInParent<IslandSlumWorker>()==null&&r.GetComponent<MeshFilter>()!=null&&r.GetComponent<MeshFilter>().sharedMesh.isReadable)fixedObjects.Add(r.gameObject);if(fixedObjects.Count>0)StaticBatchingUtility.Combine(fixedObjects.ToArray(),gameObject);}
}
