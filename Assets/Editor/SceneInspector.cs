using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IslandSurvival.EditorTools
{
    public static class SceneInspector
    {
        public static void InspectAnimationClips()
        {
            string fbxPath = "Assets/Art/Characters/IslandSurvivor_Rigged.fbx";
            var allAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            int clipCount = 0;
            foreach (var a in allAssets)
            {
                if (a is AnimationClip clip)
                {
                    clipCount++;
                    Debug.Log($"[ClipFound] '{clip.name}': length={clip.length:F2}s, frameRate={clip.frameRate}, isLooping={clip.isLooping}");
                }
            }
            Debug.Log($"[ClipInspect] Total AnimationClips found: {clipCount}");
        }

        public static void RenderPlayerPortrait()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/IslandSurvivalMain.unity", OpenSceneMode.Single);
            var player = GameObject.FindWithTag("Player");
            if (player == null)
            {
                Debug.LogError("No Player found!");
                return;
            }

            var cam = UnityEngine.Camera.main;
            if (cam == null)
            {
                var camObj = new GameObject("TempCam");
                cam = camObj.AddComponent<UnityEngine.Camera>();
            }

            // Position camera in front of player at chest height looking at face & body
            Vector3 playerHead = player.transform.position + Vector3.up * 1.0f;
            cam.transform.position = player.transform.position + player.transform.forward * 2.2f + Vector3.up * 1.15f;
            cam.transform.LookAt(playerHead);

            var rt = new RenderTexture(1024, 1024, 24);
            var prevRT = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;

            var tex = new Texture2D(1024, 1024, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0);
            tex.Apply();

            cam.targetTexture = prevRT;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);

            string path = "D:/SQL/DUANLON/IslandSurvival3D/Screenshots/Player_Portrait_Current.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Debug.Log($"[Portrait Saved] {path}");
        }

        public static void InspectCharacterFBX()
        {
            string fbxPath = "Assets/Art/Characters/IslandSurvivor_Rigged.fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (prefab == null) return;

            var sb = new StringBuilder();
            sb.AppendLine("=== MESH UV DETAILS ===");

            foreach (var smr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null) continue;
                var mesh = smr.sharedMesh;
                var uvs = mesh.uv;
                var tris = mesh.triangles;
                sb.AppendLine($"Mesh: {smr.name}, Submeshes={mesh.subMeshCount}, Tris={tris.Length / 3}");

                // Find center of UV clusters
                Vector2 sum = Vector2.zero;
                for (int i = 0; i < uvs.Length; i++) sum += uvs[i];
                Vector2 avg = sum / Mathf.Max(1, uvs.Length);
                sb.AppendLine($"  Avg UV: ({avg.x:F3}, {avg.y:F3})");
            }
            Debug.Log(sb.ToString());
        }

        public static void InspectMainScene()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/IslandSurvivalMain.unity", OpenSceneMode.Single);
            var sb = new StringBuilder();
            sb.AppendLine("=== SCENE INSPECTOR REPORT ===");

            // 1. Terrain Inspection
            var terrain = Object.FindAnyObjectByType<Terrain>();
            if (terrain != null)
            {
                var td = terrain.terrainData;
                sb.AppendLine($"Terrain: pos={terrain.transform.position}, size={td.size}, heightmapRes={td.heightmapResolution}");
                float hAtOrigin = terrain.SampleHeight(Vector3.zero);
                float hAtPlayer = terrain.SampleHeight(new Vector3(-40f, 0f, -255f));
                sb.AppendLine($"Terrain Height at (0,0): {hAtOrigin:F2}m");
                sb.AppendLine($"Terrain Height at (-40, -255): {hAtPlayer:F2}m");
            }
            else
            {
                sb.AppendLine("NO TERRAIN FOUND!");
            }

            // 2. Player Inspection
            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                sb.AppendLine($"Player GameObject: name='{player.name}', active={player.activeInHierarchy}, pos={player.transform.position}, rot={player.transform.eulerAngles}, scale={player.transform.localScale}");
                var cc = player.GetComponent<CharacterController>();
                if (cc != null)
                {
                    sb.AppendLine($"CharacterController: center={cc.center}, radius={cc.radius}, height={cc.height}, enabled={cc.enabled}");
                }

                var renderers = player.GetComponentsInChildren<Renderer>();
                sb.AppendLine($"Player Renderers count: {renderers.Length}");
                foreach (var r in renderers)
                {
                    sb.AppendLine($"  - Renderer: '{r.gameObject.name}', type={r.GetType().Name}, enabled={r.enabled}, bounds={r.bounds}, mat={r.sharedMaterial?.name}, shader={r.sharedMaterial?.shader?.name}");
                }

                sb.AppendLine("Player Child Hierarchy:");
                PrintHierarchy(player.transform, "  ", sb);
            }
            else
            {
                sb.AppendLine("NO PLAYER WITH TAG 'Player' FOUND!");
            }

            // 3. Camera Inspection
            var cam = UnityEngine.Camera.main;
            if (cam != null)
            {
                sb.AppendLine($"Camera: pos={cam.transform.position}, rot={cam.transform.eulerAngles}, fov={cam.fieldOfView}, near={cam.nearClipPlane}, far={cam.farClipPlane}");
                var iso = cam.GetComponent<IslandSurvival.Camera.IsometricSurvivalCamera>();
                if (iso != null)
                {
                    sb.AppendLine($"IsometricSurvivalCamera: target={iso.target?.name}, pitch={iso.pitchAngle}, yaw={iso.yawAngle}, dist={iso.defaultDistance}");
                }
            }

            // 4. Biome 1 Starting Beach Inspection
            var b1 = GameObject.Find("Biome_1_StartingBeach");
            if (b1 != null)
            {
                sb.AppendLine($"Biome_1_StartingBeach: pos={b1.transform.position}, children count={b1.transform.childCount}");
                for (int i = 0; i < Mathf.Min(15, b1.transform.childCount); i++)
                {
                    var child = b1.transform.GetChild(i);
                    var rend = child.GetComponentInChildren<Renderer>();
                    sb.AppendLine($"  - Child: '{child.name}', pos={child.position}, active={child.gameObject.activeSelf}, rendBounds={rend?.bounds}");
                }
            }

            // 5. Ocean Water Inspection
            var ocean = GameObject.Find("Tropical_Ocean_Water");
            if (ocean != null)
            {
                var r = ocean.GetComponent<Renderer>();
                sb.AppendLine($"Ocean Water: pos={ocean.transform.position}, scale={ocean.transform.localScale}, mat={r?.sharedMaterial?.name}, shader={r?.sharedMaterial?.shader?.name}");
            }

            Debug.Log(sb.ToString());
        }

        private static void PrintHierarchy(Transform t, string indent, StringBuilder sb)
        {
            sb.AppendLine($"{indent}- {t.name} (localPos={t.localPosition}, scale={t.localScale})");
            for (int i = 0; i < t.childCount; i++)
            {
                PrintHierarchy(t.GetChild(i), indent + "  ", sb);
            }
        }
    }
}
