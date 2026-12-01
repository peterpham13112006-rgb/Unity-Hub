using System.IO;
using UnityEditor;
using UnityEngine;
using IslandSurvival.Survival;
using IslandSurvival.Building;

namespace IslandSurvival.EditorTools
{
    public static class ResourceSetupHelper
    {
        private static readonly string[] RequiredResourcePaths = new string[]
        {
            "Art/Buildings/Modular_Foundation_Wood",
            "Art/Buildings/Modular_Wall_Wood",
            "Art/Buildings/Modular_Doorway_Wood",
            "Art/Buildings/Modular_Roof_Wood",
            "Art/Buildings/Modular_Stairs_Wood",
            "Art/Buildings/Modular_Fence_Wood",
            "Art/Buildings/BuildShelter_TropicalHut",
            "Art/Props/CampfireCookingPit",
            "Art/Props/StorageChest_Base",
            "Art/Props/RainwaterCollector",
            "Art/Props/FarmingPlot_Base",
            "Art/Props/CraftingWorkbench",
            "Art/Characters/Gear/SurvivalAxe_CC0",
            "Art/Characters/Gear/MinerPickaxe",
            "Art/Characters/Gear/BambooFishingRod"
        };

        public static void EnsureAllResources()
        {
            MaterialSetupHelper.CreateAllStylizedMaterials();

            foreach (var relPath in RequiredResourcePaths)
            {
                string targetPrefabPath = $"Assets/Resources/{relPath}.prefab";
                string targetDir = Path.GetDirectoryName(targetPrefabPath);
                if (!Directory.Exists(targetDir))
                {
                    Directory.CreateDirectory(targetDir);
                }

                // Check source OBJ / FBX
                string sourceModelPath = $"Assets/{relPath}.obj";
                if (!File.Exists(sourceModelPath))
                {
                    sourceModelPath = $"Assets/{relPath}.fbx";
                }

                if (!File.Exists(sourceModelPath))
                {
                    Debug.LogWarning($"[ResourceSetup] Source model not found: {sourceModelPath}");
                    continue;
                }

                var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(sourceModelPath);
                if (modelAsset == null) continue;

                var temp = Object.Instantiate(modelAsset);
                temp.name = Path.GetFileNameWithoutExtension(relPath);

                // Apply dedicated stylized materials
                MaterialSetupHelper.ApplyStylizedMaterials(temp, relPath);

                // Ensure Collider
                if (temp.GetComponentInChildren<Collider>() == null)
                {
                    var mf = temp.GetComponentInChildren<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        var mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.convex = false;
                    }
                }

                // Specialized gameplay scripts
                if (relPath.Contains("StorageChest"))
                {
                    if (temp.GetComponent<StorageChest>() == null)
                    {
                        temp.AddComponent<StorageChest>();
                    }
                }
                else if (relPath.Contains("FarmingPlot"))
                {
                    if (temp.GetComponent<CropPlot>() == null)
                    {
                        temp.AddComponent<CropPlot>();
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(temp, targetPrefabPath);
                Object.DestroyImmediate(temp);
                Debug.Log($"[ResourceSetup] Created resource prefab: {targetPrefabPath}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }
}
