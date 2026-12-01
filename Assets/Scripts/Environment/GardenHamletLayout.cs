using FloatingIslandDefense;
using UnityEngine;

namespace IslandLife
{
    // Lưu thông số quy hoạch để công cụ tạo lại đúng cụm và giữ vùng cần đi thoáng.
    [DisallowMultipleComponent]
    public sealed class GardenHamletLayout : MonoBehaviour
    {
        public int seed = 191126;
        public Vector2 minimum = new Vector2(38f, -18f);
        public Vector2 maximum = new Vector2(48f, -7f);
        [Min(.6f)] public float connectingWidth = 1f;
        [Min(.8f)] public float villageWidth = 1.4f;
        public Vector2[] approach = {
            new Vector2(-21.82f, -.98322237f), new Vector2(-21.82f, -20f),
            new Vector2(35f, -20f), new Vector2(35f, -12.8f), new Vector2(38f, -12.8f),
            new Vector2(48f, -12.8f)
        };
        public string generatedAssetFolder;
        public Mesh originalGroundMesh;
        public Transform[] houses, gardens, trees, bushes, grasses;
        public IssumDoor[] doors;
        public Transform[] outside, porchStarts;
    }
}
