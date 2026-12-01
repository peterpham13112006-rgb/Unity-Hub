using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace IslandSurvival.EditorTools
{
    public static class AnimationSetupHelper
    {
        private const string FbxPath = "Assets/Art/Characters/IslandSurvivor_Rigged.fbx";
        private const string AnimDir = "Assets/Animations";
        private const string ControllerPath = "Assets/Animations/SurvivorAnimatorController.controller";

        [MenuItem("Island Survival/Setup Character Animations")]
        public static AnimatorController SetupSurvivorAnimations()
        {
            Directory.CreateDirectory(AnimDir);

            // 1. Extract and save standalone looped AnimationClips
            var idleClip = ExtractAndSaveClip("Idle", "Survivor_Idle.anim", true);
            var walkClip = ExtractAndSaveClip("Walking_A", "Survivor_Walk.anim", true);
            var runClip = ExtractAndSaveClip("Running_A", "Survivor_Run.anim", true);
            var sitClip = ExtractAndSaveClip("Sit_Floor_Idle", "Survivor_Sit.anim", true);
            if (sitClip == null) sitClip = ExtractAndSaveClip("Sit_Floor_Pose", "Survivor_Sit.anim", true);
            var chopClip = ExtractAndSaveClip("1H_Melee_Attack_Chop", "Survivor_Chop.anim", false);
            var pickClip = ExtractAndSaveClip("PickUp", "Survivor_PickUp.anim", false);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 2. Create or recreate AnimatorController
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.name = "SurvivorAnimatorController";

            // Add parameters matching PlayerController.cs
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("PlaybackRate", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsRunning", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsSitting", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Chop", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("PickUp", AnimatorControllerParameterType.Trigger);

            var rootStateMachine = controller.layers[0].stateMachine;

            // 3. Create 1D Locomotion BlendTree State (Speed: 0 = Idle, 1 = Walk, 2 = Run)
            var locomotionState = rootStateMachine.AddState("Locomotion");
            var blendTree = new BlendTree
            {
                name = "LocomotionBlend",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false
            };

            if (idleClip != null) blendTree.AddChild(idleClip, 0.0f);
            if (walkClip != null) blendTree.AddChild(walkClip, 1.0f);
            if (runClip != null) blendTree.AddChild(runClip, 2.0f);

            AssetDatabase.AddObjectToAsset(blendTree, controller);
            locomotionState.motion = blendTree;
            locomotionState.speedParameterActive = true;
            locomotionState.speedParameter = "PlaybackRate";
            var parameters = controller.parameters;
            for (int i = 0; i < parameters.Length; i++)
                if (parameters[i].name == "PlaybackRate") parameters[i].defaultFloat = 1f;
            controller.parameters = parameters;
            rootStateMachine.defaultState = locomotionState;

            // 4. Create Sitting State
            if (sitClip != null)
            {
                var sitState = rootStateMachine.AddState("Sit");
                sitState.motion = sitClip;

                var toSit = locomotionState.AddTransition(sitState);
                toSit.AddCondition(AnimatorConditionMode.If, 0, "IsSitting");
                toSit.hasExitTime = false;
                toSit.duration = 0.20f;

                var fromSit = sitState.AddTransition(locomotionState);
                fromSit.AddCondition(AnimatorConditionMode.IfNot, 0, "IsSitting");
                fromSit.hasExitTime = false;
                fromSit.duration = 0.20f;
            }

            // 5. Create Chop Action State
            if (chopClip != null)
            {
                var chopState = rootStateMachine.AddState("Chop");
                chopState.motion = chopClip;

                var toChop = rootStateMachine.AddAnyStateTransition(chopState);
                toChop.AddCondition(AnimatorConditionMode.If, 0, "Chop");
                toChop.hasExitTime = false;
                toChop.duration = 0.10f;

                var fromChop = chopState.AddTransition(locomotionState);
                fromChop.hasExitTime = true;
                fromChop.exitTime = 0.85f;
                fromChop.duration = 0.15f;
            }

            // 6. Create PickUp Action State
            if (pickClip != null)
            {
                var pickState = rootStateMachine.AddState("PickUp");
                pickState.motion = pickClip;

                var toPick = rootStateMachine.AddAnyStateTransition(pickState);
                toPick.AddCondition(AnimatorConditionMode.If, 0, "PickUp");
                toPick.hasExitTime = false;
                toPick.duration = 0.10f;

                var fromPick = pickState.AddTransition(locomotionState);
                fromPick.hasExitTime = true;
                fromPick.exitTime = 0.85f;
                fromPick.duration = 0.15f;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[AnimationSetupHelper] Survivor AnimatorController created successfully at {ControllerPath} with BlendTree and action states!");
            return controller;
        }

        private static AnimationClip ExtractAndSaveClip(string originalName, string targetFileName, bool loop)
        {
            var allAssets = AssetDatabase.LoadAllAssetsAtPath(FbxPath);
            AnimationClip sourceClip = null;

            foreach (var a in allAssets)
            {
                if (a is AnimationClip c && c.name == originalName)
                {
                    sourceClip = c;
                    break;
                }
            }

            if (sourceClip == null)
            {
                Debug.LogWarning($"[AnimationSetupHelper] Source clip '{originalName}' not found in {FbxPath}!");
                return null;
            }

            string savePath = $"{AnimDir}/{targetFileName}";
            var newClip = Object.Instantiate(sourceClip);
            newClip.name = Path.GetFileNameWithoutExtension(targetFileName);

            if (loop)
            {
                var settings = AnimationUtility.GetAnimationClipSettings(newClip);
                settings.loopTime = true;
                settings.loopBlend = true;
                settings.loopBlendOrientation = true;
                settings.loopBlendPositionY = true;
                settings.loopBlendPositionXZ = true;
                AnimationUtility.SetAnimationClipSettings(newClip, settings);
            }

            if (targetFileName == "Survivor_Walk.anim" || targetFileName == "Survivor_Run.anim")
            {
                float firstContact = targetFileName == "Survivor_Walk.anim" ? 0.12f : 0.08f;
                AnimationUtility.SetAnimationEvents(newClip, new[]
                {
                    new AnimationEvent { time = firstContact, functionName = "OnAnimationFootstep", intParameter = 0, messageOptions = SendMessageOptions.DontRequireReceiver },
                    new AnimationEvent { time = firstContact + newClip.length * 0.5f, functionName = "OnAnimationFootstep", intParameter = 1, messageOptions = SendMessageOptions.DontRequireReceiver }
                });
            }

            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(savePath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(newClip, existing);
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(newClip);
                return existing;
            }
            else
            {
                AssetDatabase.CreateAsset(newClip, savePath);
                return newClip;
            }
        }
    }
}
