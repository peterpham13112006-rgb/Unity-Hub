using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FloatingIslandDefense.EditorTools
{
    internal static class IssumMinimapBuilder
    {
        internal static IssumMinimap Build(GameObject town, Transform player, GameObject features, string folder)
        {
            var map = features.AddComponent<IssumMinimap>();
            map.player = player;
            var renderers = town.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.GetComponent<MeshFilter>()?.sharedMesh != null).ToArray();
            var large = renderers.Single(r => MeshName(r) == "mff_island_large_0");
            var small = renderers.Single(r => MeshName(r) == "mff_island_small_0");
            Bounds bounds = large.bounds;
            bounds.Encapsulate(small.bounds);
            map.mapCenter = new Vector2(bounds.center.x, bounds.center.z);
            map.mapWidth = new Vector2(bounds.size.x, bounds.size.z).magnitude * 1.07f;
            map.island = Render(map, bounds, renderers, folder);
            map.icons = new[] { Icon("Player", folder), Icon("Home", folder), Icon("Market", folder), Icon("Work", folder), Icon("Gate", folder) };
            map.points = Points(renderers).ToArray();
            return map;
        }

        private static IEnumerable<IssumMinimap.Point> Points(MeshRenderer[] renderers)
        {
            foreach (var r in renderers)
            {
                string name = MeshName(r);
                string kind = name.StartsWith("House_", StringComparison.Ordinal) ? "Home" :
                    name.StartsWith("stall2.", StringComparison.Ordinal) ? "Market" :
                    name.StartsWith("Mill-wind", StringComparison.Ordinal) ? "Work" :
                    name.StartsWith("Castle-gate-closed", StringComparison.Ordinal) ? "Gate" : null;
                if (kind != null) yield return new IssumMinimap.Point { kind = kind, world = r.bounds.center };
            }
        }

        private static string MeshName(Renderer r) => r.GetComponent<MeshFilter>().sharedMesh.name;

        private static Texture2D Render(IssumMinimap map, Bounds bounds, MeshRenderer[] renderers, string folder)
        {
            const int size = 512;
            var target = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
            var node = new GameObject("Temporary Issum Minimap Camera") { hideFlags = HideFlags.HideAndDontSave };
            var old = RenderTexture.active;
            var hidden = new List<Renderer>();
            Texture2D pixels = null;
            var clear = new Color(.075f, .13f, .17f, 1f);
            try
            {
                foreach (var renderer in renderers)
                    if (renderer.enabled && (MeshName(renderer).StartsWith("Plane.004") || MeshName(renderer).StartsWith("Sun") ||
                        MeshName(renderer).StartsWith("Moon")))
                    { renderer.enabled = false; hidden.Add(renderer); }
                var camera = node.AddComponent<Camera>();
                camera.enabled = false;
                camera.transform.SetPositionAndRotation(new Vector3(map.mapCenter.x, bounds.max.y + 32f, map.mapCenter.y), Quaternion.Euler(90f, 0f, 0f));
                camera.orthographic = true;
                camera.orthographicSize = map.mapWidth * .5f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = clear;
                camera.cullingMask = renderers.Aggregate(0, (mask, r) => mask | (1 << r.gameObject.layer)) & ~(1 << 2);
                camera.farClipPlane = bounds.size.y + 70f;
                camera.nearClipPlane = .05f;
                camera.targetTexture = target;
                camera.allowHDR = false;
                camera.useOcclusionCulling = false;
                var request = new RenderPipeline.StandardRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(camera, request)) throw new InvalidOperationException("Cannot capture the map using the active render pipeline.");
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                pixels = new Texture2D(size, size, TextureFormat.RGBA32, false);
                pixels.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                Color32[] data = pixels.GetPixels32();
                var background = data[0];
                int foreground = 0;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int i = y * size + x;
                        float distance = Vector2.Distance(new Vector2(x, y), Vector2.one * (size - 1) * .5f);
                        var c = data[i];
                        if (distance < 245 && Mathf.Abs(c.r - background.r) + Mathf.Abs(c.g - background.g) + Mathf.Abs(c.b - background.b) > 36)
                            foreground++;
                        if (distance >= 253) c.a = 0;
                        else if (distance >= 246) c = new Color32(155, 169, 164, (byte)Mathf.Clamp((253 - distance) * 98, 0, 255));
                        data[i] = c;
                    }
                if (foreground < 2200) throw new InvalidOperationException("Rendered minimap had too little terrain contrast.");
                pixels.SetPixels32(data);
                pixels.Apply();
                pixels.name = "Issum Capital Isle Minimap";
                AssetDatabase.CreateAsset(pixels, folder + "/IssumMinimap.asset");
                return pixels;
            }
            finally
            {
                foreach (var renderer in hidden) renderer.enabled = true;
                RenderTexture.active = old;
                Object.DestroyImmediate(node);
                RenderTexture.ReleaseTemporary(target);
                if (pixels != null && !AssetDatabase.Contains(pixels)) Object.DestroyImmediate(pixels);
            }
        }

        private static Texture2D Icon(string kind, string folder)
        {
            const int size = 40;
            var pixels = new Color32[size * size];
            Color32 ink = new Color32(239, 236, 217, 255), shadow = new Color32(17, 27, 31, 235);
            if (kind == "Player") ink = new Color32(111, 244, 255, 255);
            if (kind == "Market") ink = new Color32(255, 198, 103, 255);
            if (kind == "Work") ink = new Color32(194, 235, 124, 255);
            if (kind == "Gate") ink = new Color32(209, 185, 255, 255);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = (x - 19.5f) / 19.5f, b = (y - 19.5f) / 19.5f;
                    bool filled = kind switch
                    {
                        "Player" => b > -.63f && b < .81f && Mathf.Abs(a) < (.84f - b) * .48f && b > -.62f + (.55f - Mathf.Abs(a)) * .57f,
                        "Home" => (b > -.54f && b <= .12f && Mathf.Abs(a) < .49f && (Mathf.Abs(a) > .13f || b > -.21f)) ||
                                  (b > .07f && Mathf.Abs(a) < .73f - b),
                        "Market" => (b > .06f && b < .55f && Mathf.Abs(a) < .68f - b * .26f) ||
                                    (b > -.54f && b < .09f && Mathf.Abs(a) < .52f && (Mathf.Abs(a) > .34f || b < -.39f)),
                        "Work" => (Mathf.Abs(a - b) < .12f && b > -.56f && b < .39f) ||
                                  (Mathf.Abs(a + b - .32f) < .15f && b > -.02f && b < .58f),
                        _ => (b > -.56f && b < .53f && Mathf.Abs(a) < .51f && (Mathf.Abs(a) > .24f || b > .07f))
                    };
                    if (filled) pixels[y * size + x] = ink;
                    else if (a * a + b * b <= .82f) pixels[y * size + x] = shadow;
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = kind + " Minimap Icon", filterMode = FilterMode.Bilinear };
            texture.SetPixels32(pixels);
            texture.Apply();
            AssetDatabase.CreateAsset(texture, folder + "/Icon_" + kind + ".asset");
            return texture;
        }
    }
}
