using UnityEngine;
namespace IslandLife {
    // Giữ thông số và các mốc để kiểm tra, chỉnh lại đoạn nối mà không sửa đất nguồn.
    public sealed class NorthPassageLayout:MonoBehaviour {
        public float centerX=-17.25f,startZ=19f,endZ=25.5f,width=1.8f;
        [Range(10,30)] public float maximumSlope=22f;
        public Mesh originalTerrain,deck;
        public Transform entry,exit;
        public Vector3[] centerline;
        public string generatedFolder;
    }
}
