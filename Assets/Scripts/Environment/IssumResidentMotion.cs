using UnityEngine;

namespace FloatingIslandDefense.Residents
{
    public sealed class IssumResidentMotion : MonoBehaviour
    {
        public Transform body, leftHip, rightHip, leftKnee, rightKnee, leftFoot, rightFoot;
        public SkinnedMeshRenderer skin;
        public float bodyHeight;
        public int animatedFrames;
        private float phase, amplitude;
        private float nextDistantPose;

        public void Step(bool near, float travelled, float speed, ResidentState state)
        {
            phase = Mathf.Repeat(phase + travelled / (bodyHeight * .52f), 1f);
            if (!near && Time.time < nextDistantPose) return;
            float poseDelta = near ? Time.deltaTime : .085f;
            nextDistantPose = Time.time + .085f;
            amplitude = Mathf.MoveTowards(amplitude, speed > .025f ? 1f : 0f, poseDelta * 8f);
            Pose(phase, amplitude, state);
            if (amplitude > .5f && travelled > .0001f) animatedFrames++;
        }

        public void Pose(float cycle, float strength, ResidentState state)
        {
            PlaceFoot(leftHip, leftKnee, leftFoot, Mathf.Repeat(cycle, 1f), strength);
            PlaceFoot(rightHip, rightKnee, rightFoot, Mathf.Repeat(cycle + .5f, 1f), strength);
            float swing = Mathf.Sin(cycle * Mathf.PI * 2f);
            float breath = Mathf.Sin(Time.time * 2.2f);
            float active = state == ResidentState.Working ? 4f : state == ResidentState.Socializing ? 2f : .6f;
            body.localRotation = Quaternion.Euler(active * breath, -4f * swing * strength, 1.5f * swing * strength);
        }

        private void PlaceFoot(Transform hip, Transform knee, Transform foot, float step, float strength)
        {
            const float stance = .58f;
            float shift = step < stance ? stance * .5f - step :
                Mathf.Lerp(-stance * .5f, stance * .5f, Mathf.SmoothStep(0f, 1f, (step - stance) / (1f - stance)));
            float lift = step < stance ? 0f : Mathf.Sin((step - stance) / (1f - stance) * Mathf.PI) * .09f;
            Vector3 thigh = knee.localPosition, shin = foot.localPosition;
            var upper = new Vector2(-thigh.y, thigh.z);
            var lower = new Vector2(-shin.y, shin.z);
            var target = upper + lower + new Vector2(-lift, shift * .52f) * (bodyHeight * strength);
            float a = upper.magnitude, b = lower.magnitude;
            float length = Mathf.Clamp(target.magnitude, Mathf.Abs(a - b) + .0001f, a + b - .0001f);
            float upperRest = Mathf.Atan2(upper.y, upper.x);
            float lowerRest = Mathf.Atan2(lower.y, lower.x);
            float bend = Mathf.Atan2(target.y, target.x);
            float upperAngle = bend + Mathf.Acos(Mathf.Clamp((a * a + length * length - b * b) / (2f * a * length), -1f, 1f));
            float lowerAngle = bend - Mathf.Acos(Mathf.Clamp((b * b + length * length - a * a) / (2f * b * length), -1f, 1f));
            float hipRotation = (upperRest - upperAngle) * Mathf.Rad2Deg * strength;
            float shinRotation = (lowerRest - lowerAngle) * Mathf.Rad2Deg * strength;
            hip.localRotation = Quaternion.Euler(hipRotation, 0f, 0f);
            knee.localRotation = Quaternion.Euler(shinRotation - hipRotation, 0f, 0f);
            foot.localRotation = Quaternion.Euler(-shinRotation, 0f, 0f);
        }
    }
}



