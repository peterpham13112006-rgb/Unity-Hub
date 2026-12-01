using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using IslandSurvival.Camera;
using IslandSurvival.Core;
using IslandSurvival.Environment;
using IslandSurvival.Fishing;
using IslandSurvival.Interaction;
using IslandSurvival.Inventory;
using IslandSurvival.Player;
using IslandSurvival.Resource;
using IslandSurvival.Survival;
using IslandSurvival.UI;
using IslandSurvival.Building;

namespace IslandSurvival.EditorTools
{
    public static class IslandWorldGenerator
    {
        public const float SeaLevel = 14.0f;
        public const float IslandExtent = 400.0f; // 800m x 800m landmass bounds

        [MenuItem("Island Survival/Build Complete 800m Island World")]
        public static void GenerateCompleteIslandWorld()
        {
            Debug.Log("[WorldBuilder] Generating Enhanced 800m Open World Island Survival Scene...");

            // 0. Pre-generate all Stylized URP Materials and Runtime Prefabs
            ModelAssetGenerator.GenerateAllModels();
            MaterialSetupHelper.CreateAllStylizedMaterials();
            ResourceSetupHelper.EnsureAllResources();

            // 1. Create fresh clean scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 2. Setup Lighting & Atmosphere
            SetupLightingAndAtmosphere();

            // 3. Build 800m x 800m Sculpted Terrain with 5 Biome Splatmaps
            Terrain terrain = BuildIslandTerrain();

            // 4. Build Ocean & Freshwater Lake
            BuildOceanAndLakes();

            // 5. Populate the 6 Interconnected Biomes & Architecture
            PopulateBiomes(terrain);

            // 6. Spawn Properly Configured 3D Player & Isometric Camera
            SetupPlayerAndCamera(terrain);

            // 7. Save Scene & Set as Main Build Scene
            string scenePath = "Assets/Scenes/IslandSurvivalMain.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"[WorldBuilder] SUCCESS! Complete island world saved to: {scenePath}");

            // 8. Also overwrite SampleScene.unity so whichever scene the user has open in Editor updates immediately!
            string sampleScenePath = "Assets/Scenes/SampleScene.unity";
            try
            {
                File.Copy(scenePath, sampleScenePath, true);
                AssetDatabase.ImportAsset(sampleScenePath);
                Debug.Log($"[WorldBuilder] Mirrored world to: {sampleScenePath}");
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[WorldBuilder] Could not mirror to SampleScene: {ex.Message}");
            }

            EditorBuildSettings.scenes = new EditorBuildSettingsScene[]
            {
                new EditorBuildSettingsScene(scenePath, true),
                new EditorBuildSettingsScene(sampleScenePath, true)
            };
        }

        private static void SetupLightingAndAtmosphere()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.92f, 0.94f, 0.90f);    // Clear tropical daylight
            RenderSettings.ambientEquatorColor = new Color(0.88f, 0.84f, 0.74f);// Warm golden sand bounce
            RenderSettings.ambientGroundColor = new Color(0.48f, 0.60f, 0.42f); // Fresh tropical foliage bounce

            var sunObj = new GameObject("Directional_Sun");
            var sun = sunObj.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.88f); // Warm golden tropical sunlight
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowNormalBias = 0.4f;
            sun.shadowBias = 0.05f;
            sunObj.transform.rotation = Quaternion.Euler(48.0f, -22.0f, 0f);

            var dayNight = sunObj.AddComponent<DayNightCycle>();
            dayNight.directionalSun = sun;
            dayNight.dayDurationInSeconds = 480f; // 8 min full cycle
            dayNight.timeOfDay = 10.5f; // Morning start

            var bioObj = new GameObject("Bioluminescence_Manager");
            bioObj.AddComponent<BioluminescenceManager>();

            var weatherObj = new GameObject("Weather_System");
            var weather = weatherObj.AddComponent<WeatherSystem>();
            weather.mainSun = sun;
        }

        private static Terrain BuildIslandTerrain()
        {
            int heightmapRes = 513;
            int alphaRes = 512;
            float terrainW = 1000f;
            float terrainL = 1000f;
            float terrainH = 90f;

            TerrainData tData = new TerrainData
            {
                heightmapResolution = heightmapRes,
                alphamapResolution = alphaRes,
                size = new Vector3(terrainW, terrainH, terrainL)
            };

            tData.terrainLayers = CreateTerrainLayers();

            float[,] heights = new float[heightmapRes, heightmapRes];
            float[,,] alphas = new float[alphaRes, alphaRes, 5];

            for (int z = 0; z < heightmapRes; z++)
            {
                float normZ = (z / (float)(heightmapRes - 1)) * 2f - 1f; // -1 to +1
                float worldZ = normZ * 500f;

                for (int x = 0; x < heightmapRes; x++)
                {
                    float normX = (x / (float)(heightmapRes - 1)) * 2f - 1f;
                    float worldX = normX * 500f;

                    float dist = Mathf.Sqrt(normX * normX + normZ * normZ);
                    float angle = Mathf.Atan2(normZ, normX);

                    float islandRadius = 0.74f 
                        + 0.12f * Mathf.Sin(angle * 3f + 0.4f) 
                        + 0.08f * Mathf.Cos(angle * 5f - 0.2f)
                        + 0.04f * Mathf.Sin(angle * 7f);

                    float islandH = 0f;
                    if (dist > islandRadius)
                    {
                        float drop = Mathf.Clamp01((dist - islandRadius) / 0.18f);
                        islandH = Mathf.Lerp(SeaLevel - 1.5f, 5.0f, drop);
                    }
                    else
                    {
                        float t = (islandRadius - dist) / islandRadius;
                        float baseElev = SeaLevel + 0.35f + Mathf.SmoothStep(0f, 1f, t) * 12.0f;

                        // Soft rolling hills inland
                        float hills = Mathf.PerlinNoise(worldX * 0.008f, worldZ * 0.008f) * 3.0f;
                        baseElev += hills;

                        // Region 1: Specially calibrated Starting Beach Lagoon Cove (matching Ref Images 1 & 2)
                        // A coastal lagoon bay opening south to open sea and curving north around the shrine
                        if (worldZ >= -315f && worldZ <= -215f && worldX >= -95f && worldX <= 30f)
                        {
                            float bayFactorZ = 1f;
                            if (worldZ > -238f)
                            {
                                bayFactorZ = Mathf.Clamp01((-215f - worldZ) / 23f);
                                bayFactorZ = Mathf.SmoothStep(0f, 1f, bayFactorZ);
                            }

                            float targetProfile;
                            if (worldX < -21.5f)
                            {
                                // Turquoise water lagoon: slopes from 13.85m down to 10.5m
                                float depthT = Mathf.Clamp01((-21.5f - worldX) / 30f);
                                targetProfile = Mathf.Lerp(13.85f, 10.5f, depthT);
                            }
                            else if (worldX <= -13.0f)
                            {
                                // Warm golden sand beach path: slopes gently from 14.0m up to 14.85m
                                float sandT = (worldX - (-21.5f)) / 8.5f;
                                targetProfile = Mathf.Lerp(14.0f, 14.85f, sandT);
                            }
                            else if (worldX <= -5.0f)
                            {
                                // Grassy bank terrace slope: rises from 14.85m up to 16.8f
                                float slopeT = (worldX - (-13.0f)) / 8.0f;
                                targetProfile = Mathf.Lerp(14.85f, 16.8f, Mathf.SmoothStep(0f, 1f, slopeT));
                            }
                            else
                            {
                                targetProfile = 16.8f + Mathf.Min(3.0f, (worldX - (-5.0f)) * 0.05f);
                            }

                            // Shrine promontory terrace at (-24, -232)
                            float shrineDist = Vector2.Distance(new Vector2(worldX, worldZ), new Vector2(-24f, -232f));
                            if (shrineDist < 9.0f)
                            {
                                float sT = Mathf.Cos(Mathf.Clamp01(shrineDist / 9.0f) * Mathf.PI * 0.5f);
                                targetProfile = Mathf.Lerp(targetProfile, 15.5f, sT * sT);
                            }

                            float blendEast = Mathf.Clamp01((30f - worldX) / 15f);
                            float blendWest = Mathf.Clamp01((worldX - (-95f)) / 15f);
                            float blendTotal = Mathf.Min(blendEast, blendWest) * (0.25f + 0.75f * bayFactorZ);
                            blendTotal = Mathf.Clamp01(blendTotal);

                            baseElev = Mathf.Lerp(baseElev, targetProfile, blendTotal);
                        }

                        // Region 3: Northern Mountain Peak (X=-20, Z=235, Y=72m)
                        float mtnDist = Vector2.Distance(new Vector2(worldX, worldZ), new Vector2(-20f, 235f));
                        if (mtnDist < 190f)
                        {
                            float mtnFactor = Mathf.Cos(Mathf.Clamp01(mtnDist / 190f) * Mathf.PI * 0.5f);
                            baseElev += (mtnFactor * mtnFactor) * 44.0f;
                        }

                        // Region 4: Freshwater Lake Basin (X=115, Z=85, Y=21.8m)
                        float lakeDist = Vector2.Distance(new Vector2(worldX, worldZ), new Vector2(115f, 85f));
                        if (lakeDist < 58f)
                        {
                            float lakeFactor = Mathf.Cos(Mathf.Clamp01(lakeDist / 58f) * Mathf.PI * 0.5f);
                            baseElev = Mathf.Lerp(baseElev, 20.8f, lakeFactor);
                        }

                        // Region 5: Mysterious Cave Gorge (X=-185, Z=115)
                        float caveDist = Vector2.Distance(new Vector2(worldX, worldZ), new Vector2(-185f, 115f));
                        if (caveDist < 75f)
                        {
                            float caveFactor = Mathf.Cos(Mathf.Clamp01(caveDist / 75f) * Mathf.PI * 0.5f);
                            baseElev += (caveFactor * caveFactor) * 18.0f;
                        }

                        islandH = baseElev;
                    }

                    heights[z, x] = Mathf.Clamp01(islandH / terrainH);
                }
            }
            tData.SetHeights(0, 0, heights);

            // 5 Splatmap Layers
            for (int z = 0; z < alphaRes; z++)
            {
                float normZ = (z / (float)(alphaRes - 1)) * 2f - 1f;
                float worldZ = normZ * 500f;

                for (int x = 0; x < alphaRes; x++)
                {
                    float normX = (x / (float)(alphaRes - 1)) * 2f - 1f;
                    float worldX = normX * 500f;

                    float h = tData.GetInterpolatedHeight((normX + 1f) * 0.5f, (normZ + 1f) * 0.5f);
                    float steepness = tData.GetSteepness((normX + 1f) * 0.5f, (normZ + 1f) * 0.5f);

                    float wWetSand = 0f;
                    float wWarmSand = 0f;
                    float wGrass = 0f;
                    float wSoil = 0f;
                    float wRock = 0f;

                    // Calibrate starting beach cove texture blending (smooth natural circular falloff)
                    if (worldZ >= -315f && worldZ <= -215f && worldX >= -95f && worldX <= 30f)
                    {
                        if (h < SeaLevel - 0.5f)
                        {
                            wWetSand = 0.70f;
                            wRock = 0.30f;
                        }
                        else if (h <= SeaLevel + 0.15f)
                        {
                            wWetSand = 0.90f;
                            wWarmSand = 0.10f;
                        }
                        else if (worldX <= -13.0f)
                        {
                            wWarmSand = 1.0f;
                        }
                        else if (worldX <= -8.0f)
                        {
                            float tG = (worldX - (-13.0f)) / 5.0f;
                            wWarmSand = 1f - tG;
                            wGrass = tG;
                        }
                        else
                        {
                            wGrass = 0.90f;
                            wSoil = 0.10f;
                        }

                        float sDist = Vector2.Distance(new Vector2(worldX, worldZ), new Vector2(-24f, -232f));
                        if (sDist < 8.0f)
                        {
                            float sW = Mathf.Clamp01((8.0f - sDist) / 8.0f);
                            wRock = Mathf.Max(wRock, sW * 0.65f);
                            wGrass = Mathf.Max(wGrass, sW * 0.35f);
                        }
                    }
                    else if (steepness > 32f || h > 42f)
                    {
                        wRock = 1f;
                    }
                    else if (h <= SeaLevel + 0.35f)
                    {
                        // Wet sand right at the water's edge
                        wWetSand = 1f;
                    }
                    else if (h < 17.2f)
                    {
                        // Warm beach sand
                        float blend = Mathf.Clamp01((h - (SeaLevel + 0.35f)) / 2.8f);
                        wWarmSand = 1f - blend * 0.25f;
                        wGrass = blend * 0.25f;
                    }
                    else
                    {
                        // Inland lush tropical grass and jungle soil trails
                        float noise = Mathf.PerlinNoise(worldX * 0.04f, worldZ * 0.04f);
                        if (noise > 0.62f)
                        {
                            wSoil = 0.85f;
                            wGrass = 0.15f;
                        }
                        else
                        {
                            wGrass = 0.85f;
                            wWarmSand = 0.15f;
                        }
                    }

                    float sum = wWetSand + wWarmSand + wGrass + wSoil + wRock;
                    if (sum > 0f)
                    {
                        alphas[z, x, 0] = wWarmSand / sum;
                        alphas[z, x, 1] = wWetSand / sum;
                        alphas[z, x, 2] = wGrass / sum;
                        alphas[z, x, 3] = wSoil / sum;
                        alphas[z, x, 4] = wRock / sum;
                    }
                }
            }
            tData.SetAlphamaps(0, 0, alphas);

            var terrainObj = Terrain.CreateTerrainGameObject(tData);
            terrainObj.name = "Island_Terrain_800m";
            terrainObj.transform.position = new Vector3(-terrainW * 0.5f, 0f, -terrainL * 0.5f);
            var terrainComp = terrainObj.GetComponent<Terrain>();
            terrainComp.materialTemplate = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit"));

            return terrainComp;
        }

        private static TerrainLayer[] CreateTerrainLayers()
        {
            return new TerrainLayer[]
            {
                CreateLayer("WarmSand", "Art/Textures/Terrain/Terrain_WarmSand_Albedo.png", "Art/Textures/Terrain/Terrain_WarmSand_Normal.png", 6f),
                CreateLayer("WetSand", "Art/Textures/Terrain/Terrain_WetSand_Albedo.png", "Art/Textures/Terrain/Terrain_WetSand_Normal.png", 5f),
                CreateLayer("TropicalGrass", "Art/Textures/Terrain/Terrain_TropicalGrass_Albedo.png", "Art/Textures/Terrain/Terrain_TropicalGrass_Normal.png", 6f),
                CreateLayer("JungleSoil", "Art/Textures/Terrain/Terrain_JungleSoil_Albedo.png", "Art/Textures/Terrain/Terrain_JungleSoil_Normal.png", 6f),
                CreateLayer("CliffRock", "Art/Textures/Terrain/Terrain_CliffRock_Albedo.png", "Art/Textures/Terrain/Terrain_CliffRock_Normal.png", 10f)
            };
        }

        private static TerrainLayer CreateLayer(string name, string albedoPath, string normalPath, float tileSize)
        {
            return new TerrainLayer
            {
                name = name,
                diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/" + albedoPath),
                normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/" + normalPath),
                tileSize = new Vector2(tileSize, tileSize)
            };
        }

        private static void BuildOceanAndLakes()
        {
            var oceanObj = GameObject.CreatePrimitive(PrimitiveType.Plane);
            oceanObj.name = "Tropical_Ocean_Water";
            oceanObj.transform.position = new Vector3(0f, SeaLevel, 0f);
            oceanObj.transform.localScale = new Vector3(120f, 1f, 120f); // 1200m x 1200m ocean
            oceanObj.layer = 4; // Water layer
            try { oceanObj.tag = "Water"; } catch { }

            var waterMat = new Material(Shader.Find("IslandSurvival/StylizedTropicalWater"));
            waterMat.SetColor("_ShallowColor", new Color(0.24f, 0.78f, 0.72f, 0.65f)); // Crystal Turquoise
            waterMat.SetColor("_DeepColor", new Color(0.06f, 0.38f, 0.48f, 0.94f));    // Deep Ocean Blue
            waterMat.SetFloat("_FoamDistance", 0.22f);
            waterMat.SetFloat("_DepthDistance", 3.2f);
            waterMat.SetTexture("_FoamTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Environment/WaterFoamCellular.png"));
            waterMat.SetTexture("_WaveNormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Environment/WaterNormalWaves.png"));
            oceanObj.GetComponent<Renderer>().material = waterMat;

            // Freshwater Inland Lake Plane
            var lakeObj = GameObject.CreatePrimitive(PrimitiveType.Plane);
            lakeObj.name = "Freshwater_Lake_Water";
            lakeObj.transform.position = new Vector3(115f, 21.8f, 85f);
            lakeObj.transform.localScale = new Vector3(11f, 1f, 11f);
            lakeObj.layer = 4;
            try { lakeObj.tag = "Water"; } catch { }

            var lakeMat = new Material(Shader.Find("IslandSurvival/StylizedTropicalWater"));
            lakeMat.SetColor("_ShallowColor", new Color(0.42f, 0.90f, 0.76f, 0.70f));
            lakeMat.SetColor("_DeepColor", new Color(0.08f, 0.45f, 0.42f, 0.92f));
            lakeMat.SetFloat("_FoamDistance", 0.25f);
            lakeMat.SetFloat("_DepthDistance", 3.0f);
            lakeMat.SetTexture("_FoamTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Environment/WaterFoamCellular.png"));
            lakeMat.SetTexture("_WaveNormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Environment/WaterNormalWaves.png"));
            lakeObj.GetComponent<Renderer>().material = lakeMat;
        }

        private static void PopulateBiomes(Terrain terrain)
        {
            var root = new GameObject("Environment_Biomes");

            PopulateStartingBeach(root.transform, terrain);
            PopulateTropicalJungle(root.transform, terrain);
            PopulateMountainAndWaterfall(root.transform, terrain);
            PopulateFreshwaterLake(root.transform, terrain);
            PopulateMysteriousCave(root.transform, terrain);
            PopulateFishingVillage(root.transform, terrain);
            PopulateCoastalCliffAndLighthouse(root.transform, terrain);
        }

        private static void PopulateStartingBeach(Transform parent, Terrain terrain)
        {
            var g = new GameObject("Biome_1_StartingBeach");
            g.transform.SetParent(parent);

            // 1. Hero Coconut Palms arching over the path from the elevated grassy bank (Ref Image 1 & 2!)
            SpawnObj("Art/Vegetation/Palms/PalmTree_1.fbx", g.transform, GetGroundPos(terrain, -11.0f, -246.0f), Quaternion.Euler(0f, 25f, 0f), 1.20f);
            SpawnObj("Art/Vegetation/Palms/PalmTree_2.fbx", g.transform, GetGroundPos(terrain, -10.0f, -238.0f), Quaternion.Euler(0f, -45f, 0f), 1.15f);
            SpawnObj("Art/Vegetation/Palms/PalmTree_4.fbx", g.transform, GetGroundPos(terrain, -13.0f, -254.0f), Quaternion.Euler(0f, 75f, 0f), 1.10f);
            SpawnObj("Art/Vegetation/Palms/PalmTree_1.fbx", g.transform, GetGroundPos(terrain, -9.0f, -244.0f), Quaternion.Euler(0f, 120f, 0f), 1.15f);
            SpawnObj("Art/Vegetation/Palms/PalmTree_3.fbx", g.transform, GetGroundPos(terrain, -10.5f, -234.0f), Quaternion.Euler(0f, -80f, 0f), 1.10f);
            SpawnObj("Art/Vegetation/Palms/PalmTree_5.fbx", g.transform, GetGroundPos(terrain, -12.5f, -260.0f), Quaternion.Euler(0f, 40f, 0f), 1.05f);

            // 2. Grassy Bank Layered Foliage & River Boulders
            SpawnObj("Art/Environment/Rocks/Rock_1.fbx", g.transform, GetGroundPos(terrain, -13.5f, -250.0f), Quaternion.Euler(0f, 25f, 0f), 2.0f);
            SpawnObj("Art/Environment/Rocks/Rock_2.fbx", g.transform, GetGroundPos(terrain, -12.5f, -242.0f), Quaternion.Euler(0f, 110f, 0f), 2.2f);
            SpawnObj("Art/Environment/Rocks/Rock_3.fbx", g.transform, GetGroundPos(terrain, -11.5f, -236.0f), Quaternion.Euler(0f, -40f, 0f), 1.8f);

            SpawnObj("Art/Vegetation/Bushes/Bush_Large_Flowers.fbx", g.transform, GetGroundPos(terrain, -13.5f, -248.0f), Quaternion.identity, 1.0f);
            SpawnObj("Art/Vegetation/Bushes/Bush_Large_Flowers.fbx", g.transform, GetGroundPos(terrain, -11.5f, -244.0f), Quaternion.Euler(0f, 60f, 0f), 1.1f);
            SpawnObj("Art/Vegetation/Bushes/Bush_Large_Flowers.fbx", g.transform, GetGroundPos(terrain, -12.5f, -238.0f), Quaternion.Euler(0f, 140f, 0f), 1.0f);
            SpawnObj("Art/Vegetation/Bushes/Bush_Large_Flowers.fbx", g.transform, GetGroundPos(terrain, -14.0f, -254.0f), Quaternion.Euler(0f, 30f, 0f), 0.95f);

            SpawnForage("Art/Props/DriftwoodLog_A.obj", g.transform, GetGroundPos(terrain, -14.5f, -244.0f), "wood", 3);
            SpawnForage("Art/Props/DriftwoodLog_A.obj", g.transform, GetGroundPos(terrain, -15.0f, -252.0f), "wood", 3);

            // 3. Ancient Glowing Crystal Shrine at the bend of the beach path (-24, 15.5, -232)
            var shrineObj = SpawnObj("Art/Buildings/AncientCrystalShrine.obj", g.transform, GetGroundPos(terrain, -24f, -232f), Quaternion.Euler(0f, 20f, 0f), 1.05f);
            var lightObj = new GameObject("Shrine_CrystalGlow");
            lightObj.transform.SetParent(shrineObj.transform);
            lightObj.transform.localPosition = new Vector3(0f, 3.2f, 0f);
            var pLight = lightObj.AddComponent<Light>();
            pLight.type = LightType.Point;
            pLight.color = new Color(0.25f, 0.85f, 1.0f);
            pLight.intensity = 2.5f;
            pLight.range = 8.0f;

            // 4. Shipwreck Cove (Ref Images 1 & 2): Wooden Shipwreck Hull resting in the shallow turquoise water
            SpawnObj("Art/Props/ShipwreckHull.obj", g.transform, new Vector3(-32f, 12.8f, -250f), Quaternion.Euler(-5f, 28f, 6f), 1.2f);

            // 5. Washed-up Cargo Crates & Drifted Barrel with starter supplies
            var crate1 = SpawnObj("Art/Props/WoodenCrate.obj", g.transform, GetGroundPos(terrain, -25.5f, -250f), Quaternion.Euler(0f, 18f, 0f), 1.0f);
            var sc1 = crate1.AddComponent<Interaction.ScavengeContainer>();
            sc1.containerName = "Washed-up Cargo Crate";

            var crate2 = SpawnObj("Art/Props/WoodenCrate.obj", g.transform, GetGroundPos(terrain, -27.0f, -248f), Quaternion.Euler(0f, -32f, 0f), 0.95f);
            var sc2 = crate2.AddComponent<Interaction.ScavengeContainer>();
            sc2.containerName = "Castaway Supply Crate";

            var barrel = SpawnObj("Art/Props/WoodenBarrel.obj", g.transform, GetGroundPos(terrain, -26.0f, -251f), Quaternion.Euler(85f, 12f, 0f), 0.95f);
            var sb = barrel.AddComponent<Interaction.ScavengeContainer>();
            sb.containerName = "Drifted Supply Barrel";

            // 6. Starter Campfire Site
            SpawnObj("Art/Props/CampfireCookingPit.obj", g.transform, GetGroundPos(terrain, -17f, -243f), Quaternion.identity, 1.0f);

            // 7. Coconuts & Seashells
            SpawnForage("Art/Props/CoconutDrop.obj", g.transform, GetGroundPos(terrain, -19.5f, -250f), "coconut", 1);
            SpawnForage("Art/Props/CoconutDrop.obj", g.transform, GetGroundPos(terrain, -17.5f, -241f), "coconut", 1);
            SpawnForage("Art/Props/Seashell_Scallop.obj", g.transform, GetGroundPos(terrain, -21.0f, -246f), "seashell", 1);
            SpawnForage("Art/Props/Seashell_Scallop.obj", g.transform, GetGroundPos(terrain, -21.5f, -252f), "seashell", 1);

            // 8. Beach Crabs
            for (int i = 0; i < 4; i++)
            {
                Vector3 crabP = GetGroundPos(terrain, -19.5f + (i - 1.5f) * 3f, -249f + Random.Range(-2f, 2f));
                var crab = SpawnObj("Art/Characters/Creatures/BeachCrab.obj", g.transform, crabP, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), 1.0f);
                var ai = crab.AddComponent<AnimalAI>();
                ai.animalType = AnimalType.BeachCrab;
                ai.roamRadius = 4.0f;
            }

            // 9. Underwater Corals & Swimming Fish in the Turquoise Water
            for (int i = 0; i < 6; i++)
            {
                Vector3 cp = new Vector3(-28f - (i % 3) * 5f, 12.6f, -244f - (i / 3) * 10f);
                string coral = (i % 2 == 0) ? "Art/Environment/Underwater/CoralReef_ClusterA.obj" : "Art/Environment/Underwater/CoralReef_ClusterB.obj";
                SpawnObj(coral, g.transform, cp, Quaternion.Euler(0f, i * 55f, 0f), 1.1f);
                SpawnObj("Art/Environment/Underwater/SeaweedTuft_A.obj", g.transform, cp + new Vector3(1.5f, 0f, 1f), Quaternion.identity, 1.2f);

                var fish = SpawnObj("Art/Characters/Creatures/TropicalFish_A.obj", g.transform, cp + Vector3.up * 0.9f, Quaternion.identity, 1.0f);
                var ai = fish.AddComponent<AnimalAI>();
                ai.animalType = AnimalType.TropicalFish;
                ai.roamRadius = 5.0f;
            }

            // 10. Bioluminescent Night Mushrooms along Beach Path (Ref Image 5!)
            SpawnObj("Art/Props/BioluminescentMushroom_Cluster.obj", g.transform, GetGroundPos(terrain, -15.5f, -244f), Quaternion.Euler(0f, 15f, 0f), 1.0f);
            SpawnObj("Art/Props/BioluminescentMushroom_Cluster.obj", g.transform, GetGroundPos(terrain, -14.0f, -238f), Quaternion.Euler(0f, -40f, 0f), 0.85f);
            SpawnObj("Art/Props/BioluminescentMushroom_Cluster.obj", g.transform, GetGroundPos(terrain, -16.5f, -252f), Quaternion.Euler(0f, 65f, 0f), 1.15f);

            // 11. Golden Fireflies Particle System (Ref Image 5!)
            var ffObj = new GameObject("Fireflies_ParticleSystem");
            ffObj.transform.SetParent(g.transform);
            ffObj.transform.position = new Vector3(-17f, 16.5f, -246f);
            var psFF = ffObj.AddComponent<ParticleSystem>();
            var mFF = psFF.main;
            mFF.loop = true;
            mFF.startSpeed = 0.35f;
            mFF.startSize = 0.16f;
            mFF.startLifetime = 3.5f;
            mFF.maxParticles = 80;
            mFF.simulationSpace = ParticleSystemSimulationSpace.World;
            mFF.startColor = new Color(1.0f, 0.92f, 0.35f, 0.85f);
            var emFF = psFF.emission;
            emFF.rateOverTime = 25f;
            var shFF = psFF.shape;
            shFF.shapeType = ParticleSystemShapeType.Box;
            shFF.scale = new Vector3(18f, 3.5f, 22f);
            var rendFF = psFF.GetComponent<ParticleSystemRenderer>();
            rendFF.material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            rendFF.material.color = new Color(1.0f, 0.95f, 0.4f, 0.9f);

            // 12. Shoreline Bioluminescent Plankton Sparkles on Wet Sand (Ref Image 5!)
            var spObj = new GameObject("ShorelineSparkles_ParticleSystem");
            spObj.transform.SetParent(g.transform);
            spObj.transform.position = new Vector3(-21f, 14.15f, -248f);
            var psSP = spObj.AddComponent<ParticleSystem>();
            var mSP = psSP.main;
            mSP.loop = true;
            mSP.startSpeed = 0.08f;
            mSP.startSize = 0.09f;
            mSP.startLifetime = 2.2f;
            mSP.maxParticles = 120;
            mSP.simulationSpace = ParticleSystemSimulationSpace.World;
            mSP.startColor = new Color(0.2f, 0.95f, 1.0f, 0.8f);
            var emSP = psSP.emission;
            emSP.rateOverTime = 35f;
            var shSP = psSP.shape;
            shSP.shapeType = ParticleSystemShapeType.Box;
            shSP.scale = new Vector3(6f, 0.2f, 24f);
            var rendSP = psSP.GetComponent<ParticleSystemRenderer>();
            rendSP.material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            rendSP.material.color = new Color(0.2f, 0.95f, 1.0f, 0.85f);

            var bioMgr = Object.FindAnyObjectByType<BioluminescenceManager>();
            if (bioMgr != null)
            {
                bioMgr.firefliesParticles = psFF;
                bioMgr.shorelineSparkleParticles = psSP;
            }
        }

        private static void PopulateTropicalJungle(Transform parent, Terrain terrain)
        {
            var g = new GameObject("Biome_2_TropicalJungle");
            g.transform.SetParent(parent);

            Vector3 jungleCenter = new Vector3(-75f, 22.0f, -25f);
            int treeCount = 90;

            for (int i = 0; i < treeCount; i++)
            {
                float rad = Random.Range(18f, 175f);
                float ang = Random.Range(0f, Mathf.PI * 2f);
                Vector3 pos = GetGroundPos(terrain, jungleCenter.x + Mathf.Cos(ang) * rad, jungleCenter.z + Mathf.Sin(ang) * rad);

                if (pos.y >= 17.5f && pos.y < 35f)
                {
                    int type = Random.Range(1, 6);
                    string path = (Random.value > 0.4f)
                        ? $"Art/Vegetation/Trees/NormalTree_{type}.fbx"
                        : $"Art/Vegetation/Palms/PalmTree_{type}.fbx";

                    SpawnObj(path, g.transform, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), Random.Range(0.85f, 1.35f), true);

                    if (Random.value > 0.35f)
                    {
                        Vector3 bushP = GetGroundPos(terrain, pos.x + Random.Range(-3.5f, 3.5f), pos.z + Random.Range(-3.5f, 3.5f));
                        SpawnObj("Art/Vegetation/Bushes/Bush_Large_Flowers.fbx", g.transform, bushP, Quaternion.identity, Random.Range(0.7f, 1.1f), true);
                    }
                }
            }

            // Hopping Rabbits on jungle grassland borders
            for (int i = 0; i < 5; i++)
            {
                Vector3 rp = GetGroundPos(terrain, jungleCenter.x + Random.Range(-35f, 35f), jungleCenter.z + Random.Range(-35f, 35f));
                var rabbit = SpawnObj("Art/Characters/Creatures/IslandRabbit.obj", g.transform, rp, Quaternion.identity, 1.0f);
                var ai = rabbit.AddComponent<AnimalAI>();
                ai.animalType = AnimalType.Rabbit;
                ai.roamRadius = 8.0f;
            }

            // Wild Boars in deeper jungle
            for (int i = 0; i < 3; i++)
            {
                Vector3 bp = GetGroundPos(terrain, jungleCenter.x + Random.Range(-55f, 55f), jungleCenter.z + Random.Range(-55f, 55f));
                var boar = SpawnObj("Art/Characters/Creatures/WildBoar.obj", g.transform, bp, Quaternion.identity, 1.0f);
                var ai = boar.AddComponent<AnimalAI>();
                ai.animalType = AnimalType.WildBoar;
                ai.roamRadius = 14.0f;
            }

            // Tribal Campsite in lush jungle clearing (matching Ref Image 2!)
            Vector3 campCenter = GetGroundPos(terrain, -64f, -35f);

            // Central Campfire Pit
            SpawnObj("Art/Props/CampfireCookingPit.obj", g.transform, campCenter, Quaternion.identity, 1.15f);

            // Thatched huts facing campfire
            SpawnObj("Art/Buildings/BuildShelter_TropicalHut.obj", g.transform, GetGroundPos(terrain, -69f, -32f), Quaternion.Euler(0f, 35f, 0f), 1.0f);
            SpawnObj("Art/Buildings/BuildShelter_TropicalHut.obj", g.transform, GetGroundPos(terrain, -59f, -38f), Quaternion.Euler(0f, -45f, 0f), 1.0f);

            // Circle of log seats around campfire
            for (int i = 0; i < 6; i++)
            {
                float ang = (i / 6.0f) * Mathf.PI * 2f;
                Vector3 logPos = GetGroundPos(terrain, campCenter.x + Mathf.Cos(ang) * 2.3f, campCenter.z + Mathf.Sin(ang) * 2.3f);
                SpawnObj("Art/Props/CampLogSeat.obj", g.transform, logPos, Quaternion.Euler(0f, ang * Mathf.Rad2Deg + 90f, 0f), 1.0f);
            }

            // Fish drying rack with hanging fish
            SpawnObj("Art/Props/FishDryingRack_Full.obj", g.transform, GetGroundPos(terrain, -61f, -31f), Quaternion.Euler(0f, 20f, 0f), 1.0f);

            // Weapon rack with upright spears
            SpawnObj("Art/Props/WeaponRack_Spears.obj", g.transform, GetGroundPos(terrain, -67f, -38f), Quaternion.Euler(0f, -25f, 0f), 1.0f);

            // Pelt drying frames
            SpawnObj("Art/Props/PeltDryingFrame.obj", g.transform, GetGroundPos(terrain, -57.5f, -33f), Quaternion.Euler(0f, -15f, 0f), 1.0f);
            SpawnObj("Art/Props/PeltDryingFrame.obj", g.transform, GetGroundPos(terrain, -56.5f, -36f), Quaternion.Euler(0f, 15f, 0f), 0.95f);

            // Clay pots & storage near huts
            SpawnObj("Art/Props/ClayPot.obj", g.transform, GetGroundPos(terrain, -66.5f, -32.5f), Quaternion.identity, 1.0f);
            SpawnObj("Art/Props/ClayPot.obj", g.transform, GetGroundPos(terrain, -67.2f, -33.2f), Quaternion.identity, 0.85f);
            SpawnObj("Art/Props/ClayPot.obj", g.transform, GetGroundPos(terrain, -60.5f, -36.5f), Quaternion.identity, 1.1f);
        }

        private static void PopulateMountainAndWaterfall(Transform parent, Terrain terrain)
        {
            var g = new GameObject("Biome_3_MountainAndWaterfall");
            g.transform.SetParent(parent);

            Vector3 mtnCenter = new Vector3(-20f, 52.0f, 235f);

            for (int i = 0; i < 35; i++)
            {
                float ang = i * 0.45f;
                float r = Random.Range(25f, 130f);
                Vector3 p = GetGroundPos(terrain, mtnCenter.x + Mathf.Cos(ang) * r, mtnCenter.z + Mathf.Sin(ang) * r);
                int rIdx = (i % 5) + 1;
                SpawnObj($"Art/Environment/Rocks/Rock_{rIdx}.fbx", g.transform, p, Quaternion.Euler(Random.Range(-15f, 15f), Random.Range(0f, 360f), 0f), Random.Range(2.5f, 5.5f));
            }

            // Waterfall Cascade Mesh pouring from Mountain down toward Lake
            Vector3 wfPos = new Vector3(45f, 22f, 185f);
            var wf = SpawnObj("Art/Environment/Cave/WaterfallCascadeMesh.obj", g.transform, wfPos, Quaternion.Euler(0f, -25f, 0f), 1.0f);
            var wfMat = new Material(Shader.Find("IslandSurvival/WaterfallCascade"));
            wfMat.SetTexture("_FoamTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Environment/WaterFoamCellular.png"));
            var wfRend = wf.GetComponentInChildren<Renderer>();
            if (wfRend != null) wfRend.material = wfMat;

            // Stepping stones across the crystal pool (matching Ref Image 3!)
            Vector3[] steppingStones = new Vector3[]
            {
                new Vector3(40f, 18.2f, 172f),
                new Vector3(41.5f, 18.3f, 174.5f),
                new Vector3(43f, 18.35f, 177f),
                new Vector3(44.5f, 18.4f, 179.5f)
            };
            for (int i = 0; i < steppingStones.Length; i++)
            {
                var stone = SpawnObj("Art/Environment/Rocks/Rock_1.fbx", g.transform, steppingStones[i], Quaternion.Euler(0f, i * 45f, 0f), 0.65f);
                stone.transform.localScale = new Vector3(1.1f, 0.35f, 1.1f); // Flatten into stepping stone
            }

            // Ancient Ruined Stone Columns (Ref Image 3!)
            SpawnObj("Art/Buildings/RuinedStoneColumn.obj", g.transform, GetGroundPos(terrain, 37f, 172f), Quaternion.Euler(0f, 15f, 0f), 1.1f);
            SpawnObj("Art/Buildings/RuinedStoneColumn.obj", g.transform, GetGroundPos(terrain, 48f, 171f), Quaternion.Euler(0f, -35f, 0f), 1.0f);
            SpawnObj("Art/Buildings/RuinedStoneColumn.obj", g.transform, GetGroundPos(terrain, 51f, 178f), Quaternion.Euler(0f, 65f, 0f), 1.2f);

            // Carved Ancient Stone Tablets (Ref Image 3!)
            SpawnObj("Art/Buildings/AncientStoneTablet.obj", g.transform, GetGroundPos(terrain, 34.5f, 176f), Quaternion.Euler(0f, 30f, 0f), 1.0f);
            SpawnObj("Art/Buildings/AncientStoneTablet.obj", g.transform, GetGroundPos(terrain, 47f, 181f), Quaternion.Euler(0f, -60f, 0f), 0.95f);

            // Cavern Grotto Archway behind waterfall pool (Ref Image 3!)
            SpawnObj("Art/Environment/Cave/CaveArchEntrance.obj", g.transform, new Vector3(45f, 20.5f, 188f), Quaternion.Euler(0f, 160f, 0f), 1.15f);

            // Iron & Sunstone Ore Veins
            for (int i = 0; i < 8; i++)
            {
                Vector3 op = GetGroundPos(terrain, mtnCenter.x + Random.Range(-45f, 45f), mtnCenter.z + Random.Range(-45f, 45f));
                string oreType = (i % 2 == 0) ? "Art/Environment/Cave/OreVein_Iron.obj" : "Art/Environment/Cave/OreVein_Sunstone.obj";
                string drop = (i % 2 == 0) ? "iron_ore" : "sunstone";
                SpawnHarvestable(oreType, g.transform, op, ToolType.Pickaxe, drop, 3);
            }
        }

        private static void PopulateFreshwaterLake(Transform parent, Terrain terrain)
        {
            var g = new GameObject("Biome_4_FreshwaterLake");
            g.transform.SetParent(parent);

            Vector3 lakeCenter = new Vector3(115f, 21.8f, 85f);

            // Wooden Lake Fishing Dock
            SpawnObj("Art/Buildings/WoodenPier_Section.obj", g.transform, lakeCenter + new Vector3(0f, 0f, -42f), Quaternion.Euler(0f, 0f, 0f), 1.0f);
            SpawnObj("Art/Buildings/WoodenPier_Ramp.obj", g.transform, lakeCenter + new Vector3(0f, -0.6f, -48f), Quaternion.Euler(0f, 0f, 0f), 1.0f);

            // Freshwater Fish swimming in Lake
            for (int i = 0; i < 5; i++)
            {
                Vector3 fp = lakeCenter + new Vector3(Random.Range(-25f, 25f), -0.6f, Random.Range(-25f, 25f));
                var fish = SpawnObj("Art/Characters/Creatures/TropicalFish_B.obj", g.transform, fp, Quaternion.identity, 1.1f);
                var ai = fish.AddComponent<AnimalAI>();
                ai.animalType = AnimalType.TropicalFish;
                ai.roamRadius = 8.0f;
            }
        }

        private static void PopulateMysteriousCave(Transform parent, Terrain terrain)
        {
            var g = new GameObject("Biome_5_MysteriousCave");
            g.transform.SetParent(parent);

            Vector3 caveCenter = new Vector3(-185f, 25.0f, 115f);

            // Cave Arch Entrance
            SpawnObj("Art/Environment/Cave/CaveArchEntrance.obj", g.transform, caveCenter, Quaternion.Euler(0f, 45f, 0f), 1.2f);

            // Stalagmites and Boulders around cave interior
            for (int i = 0; i < 6; i++)
            {
                Vector3 sp = caveCenter + new Vector3(Random.Range(-12f, 12f), 0f, Random.Range(-12f, 12f));
                sp.y = terrain.SampleHeight(sp);
                SpawnObj("Art/Environment/Cave/Stalagmite_Spire.obj", g.transform, sp, Quaternion.identity, Random.Range(1.0f, 1.8f));
            }

            // Subterranean Iron Ore & Cyan Crystal Deposits
            SpawnHarvestable("Art/Environment/Rocks/MineralRock_Iron.obj", g.transform, caveCenter + new Vector3(4f, 0f, 3f), ToolType.Pickaxe, "iron_ore", 4);
            SpawnHarvestable("Art/Environment/Rocks/MineralRock_Crystal.obj", g.transform, caveCenter + new Vector3(-5f, 0f, -2f), ToolType.Pickaxe, "crystal", 3);

            // Sunken Pirate Treasure Chest inside Cave Grotto
            var caveChest = SpawnObj("Art/Props/StorageChest_Base.obj", g.transform, caveCenter + new Vector3(0f, 0f, 5f), Quaternion.Euler(0f, 30f, 0f), 1.1f);
            var scCave = caveChest.AddComponent<Interaction.ScavengeContainer>();
            scCave.containerName = "Hidden Grotto Pirate Chest";
            scCave.isTreasureChest = true;

            // Radio Signal Tower on the cliff overlooking the ocean (Final rescue objective!)
            Vector3 towerPos = GetGroundPos(terrain, -195f, 140f);
            var tower = SpawnObj("Art/Buildings/RadioSignalTower.obj", g.transform, towerPos, Quaternion.identity, 1.0f);
            tower.name = "RadioBeaconTower";
        }

        private static void PopulateFishingVillage(Transform parent, Terrain terrain)
        {
            var g = new GameObject("Biome_6_AbandonedFishingVillage");
            g.transform.SetParent(parent);

            // Stilt Cabin over Turquoise Water (Ref Images 4 & 5!)
            Vector3 cabinPos = new Vector3(230f, SeaLevel + 1.2f, -210f);
            var cabin = SpawnObj("Art/Buildings/TropicalWoodenCabin_Main.obj", g.transform, cabinPos, Quaternion.Euler(0f, -15f, 0f), 1.0f);
            cabin.name = "TropicalWoodenCabin_Main";

            // Pier Sections connecting shore to cabin and stretching over turquoise ocean
            Vector3 pierStart = new Vector3(230f, SeaLevel + 1.2f, -225f);
            for (int i = 0; i < 4; i++)
            {
                SpawnObj("Art/Buildings/WoodenPier_Section.obj", g.transform, pierStart + new Vector3(0f, 0f, i * 6f), Quaternion.Euler(0f, 0f, 0f), 1.0f);
            }
            SpawnObj("Art/Buildings/WoodenPier_Ramp.obj", g.transform, pierStart + new Vector3(0f, -0.6f, -6f), Quaternion.Euler(0f, 0f, 0f), 1.0f);

            // Fisherman's Supply Chest on the Pier Deck
            var pierChest = SpawnObj("Art/Props/StorageChest_Base.obj", g.transform, new Vector3(232f, SeaLevel + 1.25f, -208f), Quaternion.Euler(0f, 45f, 0f), 1.0f);
            pierChest.name = "VillagePierChest";
            var scPier = pierChest.AddComponent<Interaction.ScavengeContainer>();
            scPier.containerName = "Fisherman's Supply Chest";

            // Wooden Rowboat tied to the pier with rope (Boardable vehicle!)
            Vector3 boatPos = new Vector3(236f, SeaLevel - 0.2f, -200f);
            var boat = SpawnObj("Art/Vehicles/WoodenRowboat.obj", g.transform, boatPos, Quaternion.Euler(0f, -45f, 0f), 1.0f);
            boat.name = "WoodenRowboat_Interactable";
            boat.AddComponent<BoatController>();

            // Schools of Fish & Corals under the pier
            for (int i = 0; i < 8; i++)
            {
                Vector3 cp = new Vector3(225f + Random.Range(-15f, 15f), 12.0f, -210f + Random.Range(-15f, 15f));
                SpawnObj("Art/Environment/Underwater/CoralReef_ClusterA.obj", g.transform, cp, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), 1.0f);
                SpawnObj("Art/Environment/Underwater/SeaweedTuft_A.obj", g.transform, cp + Vector3.right * 1.2f, Quaternion.identity, 1.0f);

                var fish = SpawnObj("Art/Characters/Creatures/TropicalFish_A.obj", g.transform, cp + Vector3.up * 1.2f, Quaternion.identity, 1.0f);
                var ai = fish.AddComponent<AnimalAI>();
                ai.animalType = AnimalType.TropicalFish;
                ai.roamRadius = 7.0f;
            }

            // Seagulls perching and flying near the fishing docks
            for (int i = 0; i < 4; i++)
            {
                Vector3 gp = new Vector3(230f + Random.Range(-12f, 12f), SeaLevel + 4.5f + i * 1.5f, -210f + Random.Range(-12f, 12f));
                var gull = SpawnObj("Art/Characters/Creatures/Seagull.obj", g.transform, gp, Quaternion.identity, 1.0f);
                var ai = gull.AddComponent<AnimalAI>();
                ai.animalType = AnimalType.CoastalSeagull;
                ai.roamRadius = 15.0f;
            }
        }

        private static void PopulateCoastalCliffAndLighthouse(Transform parent, Terrain terrain)
        {
            var g = new GameObject("Biome_7_CoastalCliffAndLighthouse");
            g.transform.SetParent(parent);

            Vector3 cliffPos = GetGroundPos(terrain, 245f, 95f);

            // Stone Lighthouse on the cliff promontory overlooking the ocean (Ref Image 4!)
            SpawnObj("Art/Buildings/StoneLighthouse.obj", g.transform, cliffPos, Quaternion.Euler(0f, -25f, 0f), 1.0f);

            // Post-and-rail wooden fences along cliff edge
            for (int i = 0; i < 5; i++)
            {
                Vector3 fPos = GetGroundPos(terrain, 238f + i * 3.5f, 106f);
                SpawnObj("Art/Buildings/Modular_Fence_Wood.obj", g.transform, fPos, Quaternion.Euler(0f, 90f, 0f), 1.0f);
            }

            // Supply crates & barrels outside lighthouse
            SpawnObj("Art/Props/WoodenBarrel.obj", g.transform, GetGroundPos(terrain, 241f, 91f), Quaternion.identity, 1.0f);
            SpawnObj("Art/Props/WoodenBarrel.obj", g.transform, GetGroundPos(terrain, 241.8f, 91.6f), Quaternion.identity, 0.9f);
            SpawnObj("Art/Props/WoodenCrate.obj", g.transform, GetGroundPos(terrain, 242.5f, 89.5f), Quaternion.identity, 1.0f);

            // Sunken Pirate Shipwreck against the rocky cliff with breaking waves (Ref Image 4!)
            Vector3 wreckPos = new Vector3(258f, SeaLevel - 0.5f, 115f);
            SpawnObj("Art/Props/ShipwreckHull.obj", g.transform, wreckPos, Quaternion.Euler(-14f, 115f, 12f), 1.35f);
        }

        private static void SetupPlayerAndCamera(Terrain terrain)
        {
            // Spawn directly on the warm golden sand of Starting Beach right beside lagoon water!
            Vector3 spawnPos = new Vector3(-18f, 14.5f, -248f);
            spawnPos.y = terrain.SampleHeight(spawnPos);

            // Use our dedicated CharacterSetupHelper to configure rigged mesh, materials, mounts, CC
            var playerObj = CharacterSetupHelper.CreateConfiguredPlayer(spawnPos);

            // Core Survival Gameplay Components
            var playerController = playerObj.AddComponent<PlayerController>();
            Transform rHand = CharacterSetupHelper.FindBone(playerObj.transform, "handslot.r") ?? CharacterSetupHelper.FindBone(playerObj.transform, "hand.r");
            if (playerController != null && rHand != null)
            {
                playerController.rightHandMount = rHand;
            }

            playerObj.AddComponent<ItemDatabase>();
            playerObj.AddComponent<InventorySystem>();
            playerObj.AddComponent<SurvivalStats>();
            playerObj.AddComponent<InteractionSystem>();
            playerObj.AddComponent<FishingSystem>();
            playerObj.AddComponent<BuildingSystem>();
            playerObj.AddComponent<CraftingSystem>();
            playerObj.AddComponent<QuestManager>();
            playerObj.AddComponent<SurvivalHUD>();

            // Main Camera with IsometricSurvivalCamera
            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<UnityEngine.Camera>();
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 1200f;
            camObj.AddComponent<AudioListener>();

            var uCam = camObj.AddComponent<UniversalAdditionalCameraData>();
            uCam.renderPostProcessing = true;

            var isoCam = camObj.AddComponent<IsometricSurvivalCamera>();
            isoCam.target = playerObj.transform;
            isoCam.pitchAngle = 46.0f;
            isoCam.yawAngle = -12.0f;
            isoCam.defaultDistance = 28.0f;
            isoCam.targetOffset = new Vector3(-3.0f, 1.0f, 0f);
            isoCam.SnapToTarget();
        }

        private static Vector3 GetGroundPos(Terrain t, float x, float z)
        {
            Vector3 p = new Vector3(x, 0f, z);
            p.y = t.SampleHeight(p);
            return p;
        }

        private static GameObject SpawnObj(string assetRelPath, Transform parent, Vector3 pos, Quaternion rot, float scale, bool hasFoliageWind = false)
        {
            string fullPath = "Assets/" + assetRelPath;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fullPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[WorldBuilder] Asset not found at {fullPath}");
                return new GameObject("Missing_" + Path.GetFileNameWithoutExtension(assetRelPath));
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.position = pos;
            instance.transform.rotation = rot;
            instance.transform.localScale = Vector3.one * scale;

            // Completely unpack prefab so material overrides and custom scripts are serialized into the scene asset!
            try
            {
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }
            catch { }

            // Apply dedicated Stylized URP Materials
            MaterialSetupHelper.ApplyStylizedMaterials(instance, assetRelPath);

            foreach (var mf in instance.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh != null && assetRelPath.EndsWith(".obj"))
                {
                    mf.sharedMesh.RecalculateNormals();
                }
            }

            if (instance.GetComponentInChildren<Collider>() == null)
            {
                var mf = instance.GetComponentInChildren<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.convex = false;
                }
            }

            return instance;
        }

        private static void SpawnHarvestable(string assetRelPath, Transform parent, Vector3 pos, ToolType requiredTool, string dropId, int hits)
        {
            var obj = SpawnObj(assetRelPath, parent, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), 1.0f);
            var res = obj.AddComponent<ResourceSource>();
            res.harvestType = requiredTool == ToolType.Axe ? HarvestType.Tree : HarvestType.RockOrOre;
            res.requiredTool = requiredTool;
            res.dropItemId = dropId;
            res.maxHits = hits;
        }

        private static void SpawnForage(string assetRelPath, Transform parent, Vector3 pos, string dropId, int count)
        {
            var obj = SpawnObj(assetRelPath, parent, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), 1.0f);
            var res = obj.AddComponent<ResourceSource>();
            res.harvestType = HarvestType.GroundForage;
            res.requiredTool = ToolType.None;
            res.dropItemId = dropId;
            res.dropMinAmount = count;
            res.dropMaxAmount = count;
            res.maxHits = 1;
        }
    }
}
