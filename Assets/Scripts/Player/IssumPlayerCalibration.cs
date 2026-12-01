using UnityEngine;

namespace IslandSurvival.Player
{
    [DisallowMultipleComponent]
    public sealed class IssumPlayerCalibration : MonoBehaviour
    {
        public bool calibrated;
        public Transform visualModel;
        public Renderer npcReference;
        public float npcBodyHeight, originalBodyHeight, appliedVisualFactor = 1f;
        public Vector3 originalVisualScale = Vector3.one;
        public float originalWalk, originalRun, originalGravity, originalJump;
        public float originalAcceleration, originalDeceleration, originalWalkAnimation, originalRunAnimation, originalInteraction;
        public float originalCapsuleHeight, originalCapsuleRadius;
        public Vector3 originalCapsuleCenter;
    }
}
