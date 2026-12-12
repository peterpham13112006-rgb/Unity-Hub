using System;
using UnityEngine;
using IslandLife;

// Originals stay available alongside the scene checkpoint for a targeted rollback.
public sealed class IslandNaturalLandscapeRecord:MonoBehaviour
{
 [Serializable] public sealed class Surface{public Renderer renderer;public Material[] original;}
 [Serializable] public sealed class Area{public string name;public int grass,gravel,puddles,paths;public Vector3 photo,lookAt;}
 public Surface[] surfaces;public Area[] areas;
 public SurvivalWetness weather;public Vector3[] originalPuddles;public Vector2[] originalRadii;
 public Vector3[] newPuddles;public Vector2[] newRadii;public Vector3[] grassPoints,gravelPoints;
 public int originalColliderCount,residents,doors;public string npcFingerprint;
}
