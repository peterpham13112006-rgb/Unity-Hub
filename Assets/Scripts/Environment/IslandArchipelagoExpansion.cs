using System;
using UnityEngine;
using Unity.AI.Navigation;

namespace IslandLife
{
 // Independent annexes: original terrain, homes, jobs and navigation assets remain intact.
 public sealed class IslandArchipelagoExpansion:MonoBehaviour
 {
  [Serializable]public sealed class District{public string name;public Vector3 center;public MeshCollider terrain;public Transform[] buildings;public Transform[] stations;public NavMeshSurface navigation;public NavMeshLink connection;public Vector3 originalLanding;}
  public District[] districts=Array.Empty<District>();
  [Serializable]public sealed class Shelter{public Transform frame;public Bounds localBounds;}
  public Shelter[] shelters=Array.Empty<Shelter>();
  static IslandArchipelagoExpansion active;
  void Awake(){active=this;}
  void OnDestroy(){if(active==this)active=null;}
  public static bool InsideShelter(Vector3 point){if(active==null)return false;foreach(var s in active.shelters)if(s.frame!=null&&s.localBounds.Contains(s.frame.InverseTransformPoint(point)))return true;return false;}
  public int newTrees,newShrubs,newStructures;
 }
}
