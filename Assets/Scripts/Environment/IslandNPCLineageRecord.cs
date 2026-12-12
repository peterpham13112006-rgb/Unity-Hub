using System;
using UnityEngine;
using IslandSurvival.Player;

public sealed class IslandNPCLineageRecord:MonoBehaviour
{
 [Serializable] public sealed class Entry{public IslandBlenderAvatar avatar;public string identity;public bool female;public int family,tone;public SkinnedMeshRenderer[] heads;public Mesh originalBody,originalLowBody,originalWardrobe;public Material[] originalBodyMaterials,originalLowMaterials,originalWardrobeMaterials;public bool wardrobeWasEnabled;}
 public Entry[] entries;public string residentFingerprint,heroFingerprint;public int residents,doors,colliders;
}
