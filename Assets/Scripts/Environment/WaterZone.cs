using UnityEngine;

namespace IslandSurvival.Environment
{
    // Optional rectangular water habitat. Existing ocean/lake renderers work
    // without adding this component; use zones for additional ponds or rivers.
    public sealed class WaterZone : MonoBehaviour
    {
        public Vector2 size = new Vector2(30,30);
        public float surfaceOffset;
        public bool ocean;
        public float SurfaceHeight => transform.position.y + surfaceOffset;
        public bool Contains(Vector3 position)
        {
            var local = transform.InverseTransformPoint(position);
            return Mathf.Abs(local.x)<=Mathf.Abs(size.x)*.5f && Mathf.Abs(local.z)<=Mathf.Abs(size.y)*.5f;
        }
        private void OnEnable() { WildlifeHabitat.Invalidate(); }
        private void OnDisable() { WildlifeHabitat.Invalidate(); }
        private void OnValidate() { WildlifeHabitat.Invalidate(); }
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.up*surfaceOffset,new Vector3(size.x,.1f,size.y));
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
