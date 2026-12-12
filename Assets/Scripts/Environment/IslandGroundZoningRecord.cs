using System;
using UnityEngine;

namespace IslandLife
{
    // One shared soil/grass control field; no ground geometry, collider or navigation changes.
    public sealed class IslandGroundZoningRecord : MonoBehaviour
    {
        [Serializable] public sealed class Binding { public Renderer renderer;public Material[] before,after; }
        public Binding[] bindings=Array.Empty<Binding>();
        public Texture2D control;
        public Vector4 world;
        public string backup,navigationFingerprint;
    }
}
