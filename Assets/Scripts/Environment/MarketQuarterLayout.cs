using FloatingIslandDefense;
using UnityEngine;

namespace IslandLife
{
    // Lưu thông số quy hoạch để công cụ tạo lại đúng cụm và giữ vùng cần đi thoáng.
    [DisallowMultipleComponent]
    public sealed class MarketQuarterLayout : MonoBehaviour
    {
        public int seed = 20261120;
        [Min(0)] public int bushCount=20, grassCount=32;
        [Min(.2f)] public float minimumPlantSpacing=.38f;
        [Range(0,45)] public float maximumPlantSlope=25f;
        public Vector2 minimum = new Vector2(-27f, 1.8f);
        public Vector2 maximum = new Vector2(-8f, 14.5f);
        [Min(.6f)] public float connectingWidth = 1.8f;
        [Min(.8f)] public float villageWidth = 1.8f;
        public Vector2[] approach = { new Vector2(-21.82f,-.983f),new Vector2(-17.25f,-.983f),new Vector2(-17.25f,7),new Vector2(-24.5f,7),new Vector2(-11.5f,7),new Vector2(-17.25f,7),new Vector2(-17.25f,14) };
        public string generatedAssetFolder;
        public Mesh originalGroundMesh;
        public Transform[] houses, gardens, trees, bushes, grasses;
        public IssumDoor[] doors;
        public Transform[] outside, porchStarts;
    }
}
