using System.IO;
using UnityEditor;
using UnityEngine;

namespace IslandSurvival.EditorTools
{
    public static class TexturePaletteAnalyzer
    {
        public static void GenerateUVMap()
        {
            string fbxPath = "Assets/Art/Characters/IslandSurvivor_Rigged.fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (prefab == null) return;

            int size = 1024;
            var mapTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] clear = new Color[size * size];
            for (int i = 0; i < clear.Length; i++) clear[i] = new Color(0.1f, 0.1f, 0.1f, 1f);
            mapTex.SetPixels(clear);

            // Colors for each body part
            // Head: Red, Body: Blue, Arms: Green, Legs: Yellow
            Color colHead = new Color(1f, 0.2f, 0.2f);
            Color colBody = new Color(0.2f, 0.4f, 1f);
            Color colArms = new Color(0.2f, 1f, 0.3f);
            Color colLegs = new Color(1f, 0.85f, 0.1f);

            foreach (var smr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null) continue;
                var mesh = smr.sharedMesh;
                var uvs = mesh.uv;
                var tris = mesh.triangles;

                Vector2 minUV = new Vector2(1, 1);
                Vector2 maxUV = new Vector2(0, 0);
                for (int i = 0; i < uvs.Length; i++)
                {
                    minUV = Vector2.Min(minUV, uvs[i]);
                    maxUV = Vector2.Max(maxUV, uvs[i]);
                }
                Debug.Log($"[MeshUV] {smr.name}: UV Min=({minUV.x:F3}, {minUV.y:F3}), Max=({maxUV.x:F3}, {maxUV.y:F3})");

                Color partCol = Color.white;
                if (smr.name.Contains("Head")) partCol = colHead;
                else if (smr.name.Contains("Body")) partCol = colBody;
                else if (smr.name.Contains("Arm")) partCol = colArms;
                else if (smr.name.Contains("Leg")) partCol = colLegs;
                else continue;

                for (int t = 0; t < tris.Length; t += 3)
                {
                    Vector2 uv0 = uvs[tris[t]];
                    Vector2 uv1 = uvs[tris[t + 1]];
                    Vector2 uv2 = uvs[tris[t + 2]];

                    DrawTriangle(mapTex, uv0 * size, uv1 * size, uv2 * size, partCol);
                }
            }

            mapTex.Apply();
            string savePath = "D:/SQL/DUANLON/IslandSurvival3D/Screenshots/UV_Layout_Map.png";
            File.WriteAllBytes(savePath, mapTex.EncodeToPNG());
            Object.DestroyImmediate(mapTex);
            Debug.Log($"[UV Map Saved] {savePath}");
        }

        private static void DrawTriangle(Texture2D tex, Vector2 p0, Vector2 p1, Vector2 p2, Color col)
        {
            int minX = Mathf.Clamp((int)Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x)), 0, tex.width - 1);
            int maxX = Mathf.Clamp((int)Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x)), 0, tex.width - 1);
            int minY = Mathf.Clamp((int)Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y)), 0, tex.height - 1);
            int maxY = Mathf.Clamp((int)Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y)), 0, tex.height - 1);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    if (PointInTriangle(p, p0, p1, p2))
                    {
                        tex.SetPixel(x, y, col);
                    }
                }
            }
        }

        private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Sign(p, a, b);
            float d2 = Sign(p, b, c);
            float d3 = Sign(p, c, a);
            bool hasNeg = (d1 < 0) || (d2 < 0) || (d3 < 0);
            bool hasPos = (d1 > 0) || (d2 > 0) || (d3 > 0);
            return !(hasNeg && hasPos);
        }

        private static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
        {
            return (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
        }
    }
}
