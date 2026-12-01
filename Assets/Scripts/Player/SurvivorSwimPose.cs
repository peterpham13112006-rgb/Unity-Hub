using UnityEngine;

namespace IslandSurvival.Player
{
    // Uses the existing skeleton without requiring an unavailable swim clip.
    // Applied after Animator so walking remains unchanged when the player leaves water.
    [DefaultExecutionOrder(80)]
    public sealed class SurvivorSwimPose : MonoBehaviour
    {
        private PlayerController _player;
        private Transform _rig, _leftArm, _rightArm, _leftElbow, _rightElbow, _leftLeg, _rightLeg, _leftKnee, _rightKnee;
        private Quaternion _rigRest;
        private float _blend;
        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            foreach (var bone in GetComponentsInChildren<Transform>(true))
            {
                switch (bone.name)
                {
                    case "Rig": _rig = bone; break;
                    case "upperarm.l": _leftArm = bone; break;
                    case "upperarm.r": _rightArm = bone; break;
                    case "lowerarm.l": _leftElbow = bone; break;
                    case "lowerarm.r": _rightElbow = bone; break;
                    case "upperleg.l": _leftLeg = bone; break;
                    case "upperleg.r": _rightLeg = bone; break;
                    case "lowerleg.l": _leftKnee = bone; break;
                    case "lowerleg.r": _rightKnee = bone; break;
                }
            }
            if (_rig != null) _rigRest = _rig.localRotation;
        }
        private void LateUpdate()
        {
            if (_player == null || _rig == null) return;
            _blend = Mathf.MoveTowards(_blend,_player.IsSwimming ? 1f : 0f,Time.deltaTime * 3.5f);
            if (_blend <= .001f) { _rig.localRotation = _rigRest; return; }
            _rig.localRotation = Quaternion.Slerp(_rigRest,_rigRest * Quaternion.Euler(75f,0,0),_blend);
            float phase = Time.time * (_player.IsMoving ? 4.8f : 2.1f);
            Stroke(_leftArm,_leftElbow,-1,phase);
            Stroke(_rightArm,_rightElbow,1,phase + Mathf.PI);
            Kick(_leftLeg,_leftKnee,phase);
            Kick(_rightLeg,_rightKnee,phase + Mathf.PI);
        }
        private void Stroke(Transform arm, Transform elbow, float side, float phase)
        {
            if (arm == null || elbow == null) return;
            Vector3 local = new Vector3(side * .7f,.12f + Mathf.Cos(phase) * .65f,Mathf.Sin(phase) * .4f);
            Aim(arm,elbow,_rig.TransformDirection(local.normalized),_blend * .9f);
            elbow.localRotation *= Quaternion.Euler((25f + Mathf.Sin(phase) * 18f) * _blend,0,0);
        }
        private void Kick(Transform leg, Transform knee, float phase)
        {
            if (leg == null || knee == null) return;
            Aim(leg,knee,_rig.TransformDirection(new Vector3(0,-1,Mathf.Sin(phase) * .25f)),_blend);
            knee.localRotation *= Quaternion.Euler(Mathf.Max(0,Mathf.Sin(phase)) * 25f * _blend,0,0);
        }
        private static void Aim(Transform bone, Transform child, Vector3 direction, float weight)
        {
            Vector3 current = child.position - bone.position;
            if (current.sqrMagnitude < .0001f || direction.sqrMagnitude < .0001f) return;
            Quaternion aimed = Quaternion.FromToRotation(current.normalized,direction.normalized) * bone.rotation;
            bone.rotation = Quaternion.Slerp(bone.rotation,aimed,weight);
        }
    }
}
