using UnityEngine;
using FloatingIslandDefense;

// This pass keeps the original houses inactive/hidden for a reversible scene change.
public sealed class JapaneseIslandRevision : MonoBehaviour
{
 public Transform[] houses;
 public IssumDoor[] newIslandDoors;
 public IssumDoor[] convertedDoors;
 public string originalResidentFingerprint;
 public int fallbackPortals;
 public Transform mainlandVisuals;
 static JapaneseIslandRevision current;
 struct Room {public Transform t;public float width,depth,height;}
 readonly System.Collections.Generic.List<Room> rooms=new();
 void Awake(){current=this;var all=new System.Collections.Generic.List<Transform>(houses);if(mainlandVisuals!=null)for(int i=0;i<convertedDoors.Length;i++)all.Add(mainlandVisuals.GetChild(i));foreach(var house in all){float width=0,depth=0,height=2.6f;foreach(var collider in house.GetComponentsInChildren<MeshCollider>()){if(collider.name.StartsWith("COL_UpperFloor"))height=4.7f;if(collider.name!="COL_Floor"||collider.sharedMesh==null)continue;foreach(var vertex in collider.sharedMesh.vertices){var p=house.InverseTransformPoint(collider.transform.TransformPoint(vertex));width=Mathf.Max(width,Mathf.Abs(p.x)-.14f);depth=Mathf.Max(depth,p.z);}}rooms.Add(new Room{t=house,width=width>0?width:2,depth=depth>0?depth:4.3f,height=height});}}
 public static bool InsideHome(Vector3 point){if(current==null)return false;foreach(var room in current.rooms){if((point-room.t.position).sqrMagnitude>9)continue;var p=room.t.InverseTransformPoint(point);if(Mathf.Abs(p.x)<room.width&&p.z>.03f&&p.z<room.depth-.05f&&p.y>-.09f&&p.y<room.height)return true;}return false;}
 void OnDestroy(){if(current==this)current=null;}
 void Start(){if(mainlandVisuals==null)return;var objects=new System.Collections.Generic.List<GameObject>();foreach(var r in mainlandVisuals.GetComponentsInChildren<MeshRenderer>()){var f=r.GetComponent<MeshFilter>();if(r.enabled&&r.gameObject.isStatic&&f!=null&&f.sharedMesh!=null&&f.sharedMesh.isReadable)objects.Add(r.gameObject);}if(objects.Count>0)StaticBatchingUtility.Combine(objects.ToArray(),mainlandVisuals.gameObject);}
}
