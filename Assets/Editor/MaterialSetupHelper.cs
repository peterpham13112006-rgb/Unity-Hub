using System.IO;
using UnityEditor;
using UnityEngine;

namespace IslandSurvival.EditorTools
{
    public static class MaterialSetupHelper
    {
        private const string MatDir = "Assets/Art/Materials";
        private const string TexDir = "Assets/Art/Textures";

        public static void CreateAllStylizedMaterials()
        {
            if (!Directory.Exists(MatDir))
            {
                Directory.CreateDirectory(MatDir);
            }

            var litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (litShader == null) litShader = Shader.Find("Standard");

            // 1. Palm Fronds (Vibrant tropical stylized green matching Reference Images 1 & 2!)
            CreateMat("M_Palm_Fronds", litShader,
                albedoPath: $"{TexDir}/Vegetation/PalmTree_Leaves.png",
                color: new Color(0.92f, 1.05f, 0.92f, 1f),
                smoothness: 0.15f,
                alphaClip: true);

            // 1b. Hero Lagoon Palm Procedural Fronds & Trunk (Solid pure stylized tropical colors matching Ref Image 1 & 2!)
            CreateMat("M_HeroPalm_FrondLush", litShader,
                color: new Color(0.28f, 0.74f, 0.20f, 1f),
                smoothness: 0.15f);
            CreateMat("M_HeroPalm_FrondGold", litShader,
                color: new Color(0.68f, 0.78f, 0.24f, 1f),
                smoothness: 0.15f);
            CreateMat("M_HeroPalm_Trunk", litShader,
                color: new Color(0.58f, 0.42f, 0.30f, 1f),
                smoothness: 0.15f);
            CreateMat("M_HeroPalm_Ring", litShader,
                color: new Color(0.44f, 0.30f, 0.20f, 1f),
                smoothness: 0.15f);

            // 2. Palm Trunk (Warm coconut carved wood with normal relief)
            CreateMat("M_Palm_Trunk", litShader,
                albedoPath: $"{TexDir}/Vegetation/PalmTree_Trunk.png",
                normalPath: $"{TexDir}/Vegetation/PalmTree_Trunk_Normal.png",
                color: new Color(0.95f, 0.92f, 0.88f, 1f),
                smoothness: 0.15f);

            // 3. Normal Tree Leaves
            CreateMat("M_Tree_Leaves", litShader,
                albedoPath: $"{TexDir}/Vegetation/NormalTree_Leaves.png",
                color: new Color(0.90f, 1.0f, 0.90f, 1f),
                smoothness: 0.15f,
                alphaClip: true);

            // 4. Normal Tree Bark
            CreateMat("M_Tree_Bark", litShader,
                albedoPath: $"{TexDir}/Vegetation/NormalTree_Bark.png",
                normalPath: $"{TexDir}/Vegetation/NormalTree_Bark_Normal.png",
                color: new Color(0.95f, 0.92f, 0.88f, 1f),
                smoothness: 0.15f);

            // 5. Bush & Foliage (Lush tropical bush green matching Reference Image 1!)
            CreateMat("M_Bush_Foliage", litShader,
                color: new Color(0.26f, 0.68f, 0.18f, 1f),
                smoothness: 0.15f);

            // 6. Flowers (White daisy petals matching Reference Image 1!)
            CreateMat("M_Flowers", litShader,
                color: new Color(0.98f, 0.98f, 0.94f, 1f),
                smoothness: 0.2f);

            // 7. Rocks & River Boulders (Smooth warm slate grey river stone matching Reference Image 1!)
            CreateMat("M_Rock_Stylized", litShader,
                color: new Color(0.48f, 0.54f, 0.58f, 1f),
                smoothness: 0.15f);

            // 8. Wood Planks (Weathered pier, crates, shipwreck, barrels)
            CreateMat("M_Wood_Weathered", litShader,
                albedoPath: $"{TexDir}/Props/WoodPlanks_Stylized_Albedo.png",
                normalPath: $"{TexDir}/Props/WoodPlanks_Stylized_Normal.png",
                color: new Color(0.72f, 0.56f, 0.42f, 1f),
                smoothness: 0.20f);

            // 9. Cabin Wood (Rustic seaside cabin wood)
            CreateMat("M_Wood_StiltCabin", litShader,
                albedoPath: $"{TexDir}/Props/WoodPlanks_Stylized_Albedo.png",
                normalPath: $"{TexDir}/Props/WoodPlanks_Stylized_Normal.png",
                color: new Color(0.62f, 0.44f, 0.32f, 1f),
                smoothness: 0.22f);

            // 10. Cabin Blue Door (Cobalt seaside blue matching Ref Image 4 & 5!)
            CreateMat("M_Cabin_BlueDoor", litShader,
                albedoPath: $"{TexDir}/Props/WoodPlanks_Stylized_Albedo.png",
                color: new Color(0.12f, 0.48f, 0.75f, 1f),
                smoothness: 0.35f);

            // 11. Crystal Shrine (Glowing cyan sapphire crystals matching Ref Image 1 & 2!)
            var crystalMat = CreateMat("M_Crystal_Glowing", litShader,
                color: new Color(0.18f, 0.82f, 1.0f, 0.95f),
                smoothness: 0.95f);
            crystalMat.EnableKeyword("_EMISSION");
            crystalMat.SetColor("_EmissionColor", new Color(0.0f, 0.85f, 1.0f) * 2.8f);

            // 12. Stone Altar Pedestal (Light ancient stone altar)
            CreateMat("M_Stone_Altar", litShader,
                color: new Color(0.70f, 0.76f, 0.82f, 1f),
                smoothness: 0.25f);

            // 13. Corals (Purple, Yellow, Cyan, Pink under the turquoise lagoon water)
            CreateMat("M_Coral_Purple", litShader, color: new Color(0.72f, 0.32f, 0.95f, 1f), smoothness: 0.30f);
            CreateMat("M_Coral_Yellow", litShader, color: new Color(0.96f, 0.78f, 0.15f, 1f), smoothness: 0.30f);
            CreateMat("M_Coral_Cyan", litShader, color: new Color(0.12f, 0.82f, 0.85f, 1f), smoothness: 0.35f);
            CreateMat("M_Coral_Pink", litShader, color: new Color(0.95f, 0.35f, 0.55f, 1f), smoothness: 0.30f);

            // 14. Seaweed
            CreateMat("M_Seaweed", litShader, color: new Color(0.18f, 0.72f, 0.38f, 1f), smoothness: 0.25f);

            // 15. Animals
            CreateMat("M_Animal_Crab", litShader, color: new Color(0.92f, 0.32f, 0.25f, 1f), smoothness: 0.45f);
            CreateMat("M_Animal_Rabbit", litShader, color: new Color(0.85f, 0.70f, 0.55f, 1f), smoothness: 0.15f);
            CreateMat("M_Animal_Boar", litShader, color: new Color(0.35f, 0.25f, 0.18f, 1f), smoothness: 0.20f);
            CreateMat("M_Animal_Fish", litShader, color: new Color(0.20f, 0.75f, 0.95f, 1f), smoothness: 0.60f);
            CreateMat("M_Animal_Seagull", litShader, color: new Color(0.96f, 0.96f, 0.96f, 1f), smoothness: 0.20f);

            // 16. Props (Coconuts, Straw Hat, Campfire, Ores)
            CreateMat("M_Coconut", litShader, color: new Color(0.44f, 0.30f, 0.18f, 1f), smoothness: 0.15f);
            CreateMat("M_StrawHat", litShader, color: new Color(0.88f, 0.78f, 0.52f, 1f), smoothness: 0.10f);
            CreateMat("M_Campfire_Ash", litShader, color: new Color(0.25f, 0.24f, 0.23f, 1f), smoothness: 0.10f);
            CreateMat("M_Ore_Iron", litShader, color: new Color(0.65f, 0.38f, 0.28f, 1f), smoothness: 0.50f);
            CreateMat("M_Ore_Sunstone", litShader, color: new Color(1.0f, 0.72f, 0.15f, 1f), smoothness: 0.85f);

            // 17. Bioluminescent Night Mushrooms (Ref Image 5)
            var mCyan = CreateMat("M_Mushroom_Cyan", litShader, color: new Color(0.15f, 0.95f, 1.0f, 1f), smoothness: 0.40f);
            mCyan.EnableKeyword("_EMISSION");
            mCyan.SetColor("_EmissionColor", new Color(0.15f, 0.95f, 1.0f) * 2.5f);

            var mPurp = CreateMat("M_Mushroom_Purple", litShader, color: new Color(0.85f, 0.25f, 1.0f, 1f), smoothness: 0.40f);
            mPurp.EnableKeyword("_EMISSION");
            mPurp.SetColor("_EmissionColor", new Color(0.85f, 0.25f, 1.0f) * 2.2f);

            var mYell = CreateMat("M_Mushroom_Yellow", litShader, color: new Color(1.0f, 0.95f, 0.40f, 1f), smoothness: 0.40f);
            mYell.EnableKeyword("_EMISSION");
            mYell.SetColor("_EmissionColor", new Color(1.0f, 0.95f, 0.40f) * 2.0f);

            CreateMat("M_Mushroom_Stalk", litShader, color: new Color(0.92f, 0.90f, 0.85f, 1f), smoothness: 0.15f);

            // 18. Lighthouse, Ruins & Campsite (Ref Images 2, 3, 4)
            CreateMat("M_Lighthouse_Stone", litShader, color: new Color(0.82f, 0.78f, 0.72f, 1f), smoothness: 0.15f);
            CreateMat("M_Lighthouse_Copper", litShader, color: new Color(0.28f, 0.55f, 0.45f, 1f), smoothness: 0.35f);
            CreateMat("M_Ruined_Stone", litShader, color: new Color(0.60f, 0.64f, 0.58f, 1f), smoothness: 0.15f);
            CreateMat("M_Camp_Wood", litShader, color: new Color(0.44f, 0.32f, 0.20f, 1f), smoothness: 0.10f);
            CreateMat("M_Camp_Fish", litShader, color: new Color(0.40f, 0.60f, 0.70f, 1f), smoothness: 0.30f);
            CreateMat("M_Camp_Pelt", litShader, color: new Color(0.68f, 0.44f, 0.28f, 1f), smoothness: 0.10f);
            CreateMat("M_Clay_Pot", litShader, color: new Color(0.78f, 0.40f, 0.22f, 1f), smoothness: 0.15f);

            // 19. Character Accessories (Wicker Fish Basket, Chin Ribbon, Leather Straps)
            CreateMat("M_WickerBasket", litShader, color: new Color(0.83f, 0.66f, 0.42f, 1f), smoothness: 0.12f);
            CreateMat("M_BasketLeather", litShader, color: new Color(0.36f, 0.21f, 0.13f, 1f), smoothness: 0.20f);
            CreateMat("M_BasketMetal", litShader, color: new Color(0.72f, 0.53f, 0.23f, 1f), smoothness: 0.60f);
            CreateMat("M_RedClothRibbon", litShader, color: new Color(0.72f, 0.14f, 0.16f, 1f), smoothness: 0.10f);

            AssetDatabase.SaveAssets();
            Debug.Log("[MaterialSetupHelper] All stylized URP materials successfully generated!");
        }

        private static Material CreateMat(string matName, Shader shader, string albedoPath = null, string normalPath = null, Color? color = null, float smoothness = 0.2f, bool alphaClip = false)
        {
            string path = $"{MatDir}/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (color.HasValue)
            {
                mat.color = color.Value;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color.Value);
            }

            if (!string.IsNullOrEmpty(albedoPath))
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
                if (tex != null)
                {
                    mat.mainTexture = tex;
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                }
            }
            else
            {
                mat.mainTexture = null;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", null);
            }

            if (!string.IsNullOrEmpty(normalPath))
            {
                var norm = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (norm != null)
                {
                    mat.EnableKeyword("_NORMALMAP");
                    if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", norm);
                }
            }
            else
            {
                mat.DisableKeyword("_NORMALMAP");
                if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", null);
            }

            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }

            // Ensure Two-Sided rendering so foliage, gear, and stylized props are visible from all angles
            if (mat.HasProperty("_Cull"))
            {
                mat.SetFloat("_Cull", 0f);
            }

            if (alphaClip)
            {
                mat.EnableKeyword("_ALPHATEST_ON");
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
                if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.45f);
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.renderQueue = 2450;
            }
            else
            {
                mat.DisableKeyword("_ALPHATEST_ON");
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material GetMat(string matName)
        {
            string path = $"{MatDir}/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                CreateAllStylizedMaterials();
                mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            }
            return mat;
        }

        public static void ApplyStylizedMaterials(GameObject go, string assetRelPath)
        {
            if (go == null) return;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            string assetLower = assetRelPath.ToLowerInvariant();

            var trunkMat = GetMat("M_Palm_Trunk");
            var frondMat = GetMat("M_Palm_Fronds");
            var barkMat = GetMat("M_Tree_Bark");
            var treeLeafMat = GetMat("M_Tree_Leaves");
            var bushMat = GetMat("M_Bush_Foliage");
            var flowerMat = GetMat("M_Flowers");
            var rockMat = GetMat("M_Rock_Stylized");
            var woodMat = GetMat("M_Wood_Weathered");
            var cabinMat = GetMat("M_Wood_StiltCabin");
            var blueDoorMat = GetMat("M_Cabin_BlueDoor");
            var altarMat = GetMat("M_Stone_Altar");
            var crystalMat = GetMat("M_Crystal_Glowing");
            var cocoMat = GetMat("M_Coconut");
            var crabMat = GetMat("M_Animal_Crab");
            var rabMat = GetMat("M_Animal_Rabbit");
            var boarMat = GetMat("M_Animal_Boar");
            var fishMat = GetMat("M_Animal_Fish");
            var gullMat = GetMat("M_Animal_Seagull");
            var hatMat = GetMat("M_StrawHat");
            var wickerMat = GetMat("M_WickerBasket");
            var basketLeatherMat = GetMat("M_BasketLeather");
            var basketMetalMat = GetMat("M_BasketMetal");
            var redRibbonMat = GetMat("M_RedClothRibbon");
            var ironMat = GetMat("M_Ore_Iron");
            var sunMat = GetMat("M_Ore_Sunstone");
            var seaMat = GetMat("M_Seaweed");

            foreach (var r in renderers)
            {
                int count = Mathf.Max(1, r.sharedMaterials.Length);
                var mats = new Material[count];
                string rName = r.gameObject.name.ToLowerInvariant();

                for (int i = 0; i < count; i++)
                {
                    string mName = (r.sharedMaterials != null && i < r.sharedMaterials.Length && r.sharedMaterials[i] != null)
                        ? r.sharedMaterials[i].name.ToLowerInvariant()
                        : "";

                    if (assetLower.Contains("herolagoonpalm"))
                    {
                        if (i == 0 || rName.Contains("trunk") || mName.Contains("trunk"))
                            mats[i] = GetMat("M_HeroPalm_Trunk");
                        else if (i == 1 || rName.Contains("ring") || mName.Contains("ring"))
                            mats[i] = GetMat("M_HeroPalm_Ring");
                        else if (i == 2 || rName.Contains("coco") || mName.Contains("coco") || rName.Contains("nut") || mName.Contains("nut"))
                            mats[i] = cocoMat;
                        else if (i == 3 || rName.Contains("lush") || mName.Contains("lush"))
                            mats[i] = GetMat("M_HeroPalm_FrondLush");
                        else if (i == 4 || rName.Contains("gold") || mName.Contains("gold"))
                            mats[i] = GetMat("M_HeroPalm_FrondGold");
                        else
                            mats[i] = GetMat("M_HeroPalm_FrondLush");
                    }
                    else if (assetLower.Contains("palmtree"))
                    {
                        if (mName.Contains("trunk") || rName.Contains("trunk") || i == 0)
                            mats[i] = trunkMat;
                        else
                            mats[i] = frondMat;
                    }
                    else if (assetLower.Contains("normaltree"))
                    {
                        if (mName.Contains("bark") || rName.Contains("bark") || rName.Contains("trunk") || i == 0)
                            mats[i] = barkMat;
                        else
                            mats[i] = treeLeafMat;
                    }
                    else if (assetLower.Contains("bush"))
                    {
                        if (i >= 1 || mName.Contains("flower") || mName.Contains("petal"))
                            mats[i] = flowerMat;
                        else
                            mats[i] = bushMat;
                    }
                    else if (assetLower.Contains("coral"))
                    {
                        if (i == 0) mats[i] = rockMat;
                        else if (i == 1) mats[i] = GetMat("M_Coral_Yellow");
                        else if (i == 2) mats[i] = GetMat("M_Coral_Pink");
                        else if (i == 3) mats[i] = GetMat("M_Coral_Purple");
                        else mats[i] = GetMat("M_Coral_Cyan");
                    }
                    else if (assetLower.Contains("rock") || assetLower.Contains("stone") || assetLower.Contains("stalagmite") || mName.Contains("rock") || mName.Contains("stone"))
                    {
                        mats[i] = rockMat;
                    }
                    else if (assetLower.Contains("shrine"))
                    {
                        if (i == 2 || mName.Contains("crystal") || rName.Contains("crystal"))
                            mats[i] = crystalMat;
                        else
                            mats[i] = altarMat;
                    }
                    else if (assetLower.Contains("cabin"))
                    {
                        if (i == 6 || rName.Contains("door") || mName.Contains("door"))
                            mats[i] = blueDoorMat;
                        else if (i == 8 || rName.Contains("lantern") || mName.Contains("lantern"))
                            mats[i] = crystalMat;
                        else
                            mats[i] = cabinMat;
                    }
                    else if (assetLower.Contains("crab") || mName.Contains("crab"))
                    {
                        mats[i] = crabMat;
                    }
                    else if (assetLower.Contains("rabbit") || mName.Contains("rabbit"))
                    {
                        mats[i] = rabMat;
                    }
                    else if (assetLower.Contains("boar") || mName.Contains("boar"))
                    {
                        mats[i] = boarMat;
                    }
                    else if (assetLower.Contains("fish") || mName.Contains("fish"))
                    {
                        mats[i] = fishMat;
                    }
                    else if (assetLower.Contains("seagull") || mName.Contains("seagull"))
                    {
                        if (i == 1) mats[i] = fishMat;
                        else mats[i] = gullMat;
                    }
                    else if (assetLower.Contains("straw") || assetLower.Contains("hat") || rName.Contains("hat") || mName.Contains("hat"))
                    {
                        if (mName.Contains("ribbon") || rName.Contains("ribbon") || i == 1)
                            mats[i] = redRibbonMat;
                        else
                            mats[i] = hatMat;
                    }
                    else if (assetLower.Contains("basket") || assetLower.Contains("wicker") || rName.Contains("basket") || mName.Contains("basket"))
                    {
                        if (mName.Contains("leather") || mName.Contains("strap"))
                            mats[i] = basketLeatherMat;
                        else if (mName.Contains("metal") || mName.Contains("clasp"))
                            mats[i] = basketMetalMat;
                        else if (mName.Contains("red") || mName.Contains("ribbon"))
                            mats[i] = redRibbonMat;
                        else
                            mats[i] = wickerMat;
                    }
                    else if (assetLower.Contains("coconut") || rName.Contains("coco") || mName.Contains("coco"))
                    {
                        mats[i] = cocoMat;
                    }
                    else if (assetLower.Contains("coral") || mName.Contains("coral"))
                    {
                        mats[i] = assetLower.Contains("b") ? GetMat("M_Coral_Yellow") : (assetLower.Contains("c") ? GetMat("M_Coral_Cyan") : GetMat("M_Coral_Purple"));
                    }
                    else if (assetLower.Contains("seaweed") || mName.Contains("seaweed"))
                    {
                        mats[i] = seaMat;
                    }
                    else if (assetLower.Contains("mushroom"))
                    {
                        if (mName.Contains("cyan")) mats[i] = GetMat("M_Mushroom_Cyan");
                        else if (mName.Contains("purple")) mats[i] = GetMat("M_Mushroom_Purple");
                        else if (mName.Contains("yellow")) mats[i] = GetMat("M_Mushroom_Yellow");
                        else mats[i] = GetMat("M_Mushroom_Stalk");
                    }
                    else if (assetLower.Contains("lighthouse"))
                    {
                        if (mName.Contains("copper")) mats[i] = GetMat("M_Lighthouse_Copper");
                        else if (mName.Contains("glass")) mats[i] = GetMat("M_Crystal_Glowing");
                        else mats[i] = GetMat("M_Lighthouse_Stone");
                    }
                    else if (assetLower.Contains("ruin") || assetLower.Contains("column") || assetLower.Contains("tablet"))
                    {
                        mats[i] = GetMat("M_Ruined_Stone");
                    }
                    else if (assetLower.Contains("dryingrack") || assetLower.Contains("weaponrack") || assetLower.Contains("logseat") || assetLower.Contains("pelt"))
                    {
                        if (mName.Contains("fish")) mats[i] = GetMat("M_Camp_Fish");
                        else if (mName.Contains("pelt")) mats[i] = GetMat("M_Camp_Pelt");
                        else mats[i] = GetMat("M_Camp_Wood");
                    }
                    else if (assetLower.Contains("claypot") || assetLower.Contains("pot"))
                    {
                        mats[i] = GetMat("M_Clay_Pot");
                    }
                    else if (assetLower.Contains("iron"))
                    {
                        mats[i] = ironMat;
                    }
                    else if (assetLower.Contains("sunstone"))
                    {
                        mats[i] = sunMat;
                    }
                    else
                    {
                        mats[i] = woodMat;
                    }

                    if (assetLower.Contains("palm") || assetLower.Contains("rock") || assetLower.Contains("bush") || assetLower.Contains("player"))
                    {
                        Debug.Log($"[MatDebug] asset={assetLower}, go={r.gameObject.name}, slot={i}, mName='{mName}' => ASSIGNED: {mats[i]?.name}");
                    }
                }

                r.sharedMaterials = mats;
            }
        }
    }
}
