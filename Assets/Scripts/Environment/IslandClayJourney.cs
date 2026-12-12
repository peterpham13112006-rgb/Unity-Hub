using System;
using UnityEngine;
using FloatingIslandDefense;

namespace IslandLife
{
    // Authored scene record. It never creates scenery, changes navigation, or controls the global ocean.
    [DisallowMultipleComponent, DefaultExecutionOrder(-25)]
    public sealed class IslandClayJourney : MonoBehaviour
    {
        public FirstDay day;
        public IssumPotteryTrade pottery;
        public MeshCollider[] ground = Array.Empty<MeshCollider>();
        public Vector3 fork, rejoin;
        public Vector3[] coastRoute = Array.Empty<Vector3>(), hillRoute = Array.Empty<Vector3>();
        public Vector3[] tidalCenterline = Array.Empty<Vector3>();
        public float tidalHalfWidth = .62f, minimumBed = 5.15f;
        public float lowWater = 5.08f, highWater = 5.43f, periodMinutes = 360;
        public Transform waterSurface, notePoint, hut;
        public Transform bridge;
        public Transform[] steppingStones = Array.Empty<Transform>(), levelPosts = Array.Empty<Transform>();
        public Transform[] levelFloats = Array.Empty<Transform>();
        public string originalClayGlobalId, originalClayParent;
        public Vector3 originalClayPosition;
        public Quaternion originalClayRotation;
        public static IslandClayJourney Active { get; private set; }
        public float WaterLevel => WaterLevelAt(day != null && day.atmosphere != null ? day.atmosphere.Minutes : 610);
        public bool NoteRead => pottery != null && pottery.Saved.watchNoteRead;
        public string NoteText => "Ghi chép của người gác bờ: Khi nước dưới vạch nhạt, men theo bãi cát để đến vỉa sét. Khi nước chạm vạch sẫm, đi qua cầu gỗ và những mặt đá phẳng. Đường vòng qua chòi luôn khô. Lối bờ biển vẫn ở đó; lần sau hãy nhìn hai cọc nước trước khi chọn đường.";

        void OnEnable() { Active = this; }
        void OnDisable() { if (Active == this) Active = null; }
        void LateUpdate() { UpdateWaterVisuals(); }
        public float WaterLevelAt(float minute)
        {
            float phase = Mathf.Sin((minute - 360) / Mathf.Max(60, periodMinutes) * Mathf.PI * 2);
            return Mathf.Lerp(Mathf.Min(lowWater, highWater), Mathf.Max(lowWater, highWater), phase * .5f + .5f);
        }
        public void UpdateWaterVisuals()
        {
            float level = WaterLevel;
            if (waterSurface != null) { var p = waterSurface.position; p.y = level; waterSurface.position = p; }
            if (levelFloats != null) foreach (var marker in levelFloats) if (marker != null) { var p = marker.position; p.y = level; marker.position = p; }
        }
        public bool GroundAt(Vector3 point, out RaycastHit hit)
        {
            hit = default; float highest = float.NegativeInfinity;
            if (ground == null) return false;
            var ray = new Ray(new Vector3(point.x, 70, point.z), Vector3.down);
            foreach (var floor in ground)
                if (floor != null && floor.enabled && floor.gameObject.activeInHierarchy && floor.bounds.Contains(new Vector3(point.x, floor.bounds.center.y, point.z)) &&
                    floor.Raycast(ray, out var next, 95) && next.point.y > highest)
                { highest = next.point.y; hit = next; }
            return highest > float.NegativeInfinity;
        }
        public bool InTidalCorridor(Vector3 point)
        {
            if (tidalCenterline == null || tidalCenterline.Length < 2) return false;
            for (int i = 1; i < tidalCenterline.Length; i++)
                if (SegmentDistance(point, tidalCenterline[i - 1], tidalCenterline[i]) <= tidalHalfWidth) return true;
            return false;
        }
        // True means this bounded zone owns the water query, including when its shoal is dry.
        public bool TrySample(Vector3 feet, out float surface, out float depth)
        {
            surface = WaterLevel; depth = 0;
            if (!isActiveAndEnabled || !InTidalCorridor(feet) || !GroundAt(feet, out var bed) || bed.point.y < minimumBed || bed.point.y > highWater + .10f) return false;
            depth = Mathf.Max(0, surface - bed.point.y);
            return true;
        }
        public bool CanReadNote(Vector3 feet)
        {
            if (notePoint == null || !notePoint.gameObject.activeInHierarchy || IssumRoomEntrance.Active != null || (feet - notePoint.position).sqrMagnitude > .88f * .88f) return false;
            var from = feet + Vector3.up * .26f; var to = notePoint.position + Vector3.up * .03f;
            if (!Physics.Linecast(from, to, out var hit, ~(1 << 2), QueryTriggerInteraction.Ignore)) return true;
            return hit.transform == notePoint || hit.transform.IsChildOf(notePoint) || day != null && day.notes != null && hit.transform.IsChildOf(day.notes.player) || hit.distance + .035f >= Vector3.Distance(from, to);
        }
        static float SegmentDistance(Vector3 point, Vector3 a, Vector3 b)
        {
            var p = new Vector2(point.x, point.z); var start = new Vector2(a.x, a.z); var axis = new Vector2(b.x - a.x, b.z - a.z);
            return Vector2.Distance(p, start + axis * Mathf.Clamp01(Vector2.Dot(p - start, axis) / Mathf.Max(.000001f, axis.sqrMagnitude)));
        }
    }
}
