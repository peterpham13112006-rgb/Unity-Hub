using System;
using UnityEngine;
// Keeps original scene references together for a targeted material/mesh rollback.
public sealed class IslandAgedWorldRecord:MonoBehaviour
{
    [Serializable] public sealed class Surface {public Renderer renderer;public Material[] original;}
    [Serializable] public sealed class Board {public MeshFilter filter;public Mesh original;}
    public Surface[] surfaces;public Board[] boards;
    public int reusedMaterials,mainIsland,northWest,northEast,southWest,southEast;
}
