using System.IO;
using UnityEditor;
using UnityEngine;

namespace IslandSurvival.EditorTools
{
    public static class CharacterSetupHelper
    {
        public static GameObject CreateConfiguredPlayer(Vector3 spawnPos)
        {
            var charPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/IslandSurvivor_Rigged.fbx");
            if (charPrefab == null)
            {
                Debug.LogError("FBX not found: IslandSurvivor_Rigged.fbx");
                return null;
            }

            var player = (GameObject)PrefabUtility.InstantiatePrefab(charPrefab);
            player.name = "Player_IslandSurvivor";
            player.tag = "Player";
            player.transform.position = spawnPos;
            player.transform.rotation = Quaternion.Euler(0f, 25f, 0f);

            // 1. Hide default dungeon assassin weapons inside the rig
            string[] hideList = new string[] {
                "Rogue_Cape", "Knife_Offhand", "1H_Crossbow", "2H_Crossbow", "Knife", "Throwable"
            };
            foreach (var r in player.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var h in hideList)
                {
                    if (r.gameObject.name.Contains(h))
                    {
                        r.gameObject.SetActive(false);
                    }
                }
            }

            // 2. Setup Dedicated Islander Survivor Material
            var survivorTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Characters/island_survivor_texture.png");
            if (survivorTex == null) survivorTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Characters/rogue_base_texture.png");

            string matPath = "Assets/Art/Materials/M_IslandSurvivor.mat";
            var survivorMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (survivorMat == null)
            {
                survivorMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                survivorMat.name = "M_IslandSurvivor";
                if (survivorTex != null)
                {
                    survivorMat.mainTexture = survivorTex;
                    if (survivorMat.HasProperty("_BaseMap")) survivorMat.SetTexture("_BaseMap", survivorTex);
                }
                if (survivorMat.HasProperty("_BaseColor")) survivorMat.SetColor("_BaseColor", Color.white);
                survivorMat.SetFloat("_Smoothness", 0.08f);
                survivorMat.SetFloat("_SpecularHighlights", 0f);
                survivorMat.SetFloat("_EnvironmentReflections", 0f);
                Directory.CreateDirectory("Assets/Art/Materials");
                AssetDatabase.CreateAsset(survivorMat, matPath);
            }
            else
            {
                if (survivorTex != null)
                {
                    survivorMat.mainTexture = survivorTex;
                    if (survivorMat.HasProperty("_BaseMap")) survivorMat.SetTexture("_BaseMap", survivorTex);
                }
                if (survivorMat.HasProperty("_BaseColor")) survivorMat.SetColor("_BaseColor", Color.white);
                survivorMat.SetFloat("_Smoothness", 0.08f);
                survivorMat.SetFloat("_SpecularHighlights", 0f);
                survivorMat.SetFloat("_EnvironmentReflections", 0f);
                EditorUtility.SetDirty(survivorMat);
            }

            var faceMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Characters/SurvivorHead.mat");
            foreach (var smr in player.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr.sharedMaterial = faceMaterial != null && smr.name.Contains("Head") ? faceMaterial : survivorMat;
            }

            // Unpack player instance completely so materials and attachments are fully persisted
            try
            {
                PrefabUtility.UnpackPrefabInstance(player, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }
            catch { }

            // 3. Setup CharacterController (properly sized for 1.8m human)
            var cc = player.GetComponent<CharacterController>();
            if (cc == null) cc = player.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.90f, 0f);
            cc.radius = 0.35f;
            cc.height = 1.80f;
            cc.minMoveDistance = 0.001f;
            cc.stepOffset = 0.4f;

            // 4. Setup Skeletal Animator & Locomotion Controller
            var anim = player.GetComponent<Animator>();
            if (anim == null) anim = player.AddComponent<Animator>();
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/SurvivorAnimatorController.controller");
            if (controller != null)
            {
                anim.runtimeAnimatorController = controller;
            }
            anim.applyRootMotion = false;

            // 5. Attach Straw Sun Hat & Wicker Fish Basket with Cross Strap
            Transform head = FindBone(player.transform, "head");
            if (head != null)
            {
                var hatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Gear/StrawSunHat.obj");
                if (hatPrefab != null)
                {
                    var hat = (GameObject)PrefabUtility.InstantiatePrefab(hatPrefab, head);
                    hat.name = "StrawSunHat";
                    hat.transform.localPosition = new Vector3(0f, 0.72f, 0.02f);
                    hat.transform.localRotation = Quaternion.Euler(-4f, 0f, 0f);
                    hat.transform.localScale = Vector3.one * 1.4f;
                    foreach (var c in hat.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    MaterialSetupHelper.ApplyStylizedMaterials(hat, "StrawSunHat");
                }
            }

            Transform spine = FindBone(player.transform, "spine") ?? FindBone(player.transform, "chest");
            if (spine != null)
            {
                // Remove legacy backpack if present
                var oldPack = spine.Find("SurvivalBackpack");
                if (oldPack != null) Object.DestroyImmediate(oldPack.gameObject);

                var basketPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Gear/WickerFishBasket_Side.obj");
                if (basketPrefab != null)
                {
                    var basket = (GameObject)PrefabUtility.InstantiatePrefab(basketPrefab, spine);
                    basket.name = "WickerFishBasket_Side";
                    basket.transform.localPosition = new Vector3(0.40f, 0.02f, -0.08f);
                    basket.transform.localRotation = Quaternion.Euler(5f, -8f, 6f);
                    basket.transform.localScale = Vector3.one * 0.9f;
                    foreach (var c in basket.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    MaterialSetupHelper.ApplyStylizedMaterials(basket, "WickerFishBasket_Side");
                }
            }

            // 6. Gear mount setup:
            // Ensure rightHandMount is clean and has no statically baked duplicate tools!
            Transform rHand = FindBone(player.transform, "handslot.r") ?? FindBone(player.transform, "hand.r");
            if (rHand != null)
            {
                for (int i = rHand.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(rHand.GetChild(i).gameObject);
                }
            }

            // 7. Setup PlayerController references
            var pc = player.GetComponent<IslandSurvival.Player.PlayerController>();
            if (pc == null) pc = player.AddComponent<IslandSurvival.Player.PlayerController>();
            pc.headMount = head;
            pc.backMount = spine;
            pc.rightHandMount = rHand;

            return player;
        }

        [MenuItem("Island Survival/Rebuild Player Character")]
        public static void RebuildPlayerInScene()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/IslandSurvivalMain.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
            var existingPlayer = GameObject.FindWithTag("Player") ?? GameObject.Find("Player_IslandSurvivor");
            Vector3 spawnPos = new Vector3(-40f, 14.5f, -255f);
            Quaternion spawnRot = Quaternion.Euler(0f, 25f, 0f);

            if (existingPlayer != null)
            {
                spawnPos = existingPlayer.transform.position;
                spawnRot = existingPlayer.transform.rotation;
                Object.DestroyImmediate(existingPlayer);
            }

            var newPlayer = CreateConfiguredPlayer(spawnPos);
            newPlayer.transform.rotation = spawnRot;

            // Save Prefab
            Directory.CreateDirectory("Assets/Prefabs");
            string prefabPath = "Assets/Prefabs/Player_IslandSurvivor.prefab";
            PrefabUtility.SaveAsPrefabAssetAndConnect(newPlayer, prefabPath, InteractionMode.AutomatedAction);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            Debug.Log($"[CharacterSetupHelper] Player Character rebuilt and saved to scene & prefab '{prefabPath}'!");
        }

        public static Transform FindBone(Transform t, string name)
        {
            if (t.name.ToLowerInvariant() == name.ToLowerInvariant()) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var f = FindBone(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
