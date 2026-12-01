using System;
using UnityEngine;

namespace IslandLife
{
    [DisallowMultipleComponent]
    public sealed class IssumVillageRestoration : MonoBehaviour
    {
        [Serializable]
        public struct ProgressData
        {
            public bool elder, potter;
            public int lastKilnDawn;
        }

        public const int DailyKilnCoins = 6;
        public CoastalAtmosphere atmosphere;
        public GameObject elderLanterns, potterLanterns;
        private ProgressData progress;
        private float nextLighting;
        public ProgressData Saved => progress;
        public int Recruited => (progress.elder?1:0)+(progress.potter?1:0);
        public string Roster => $"Tái lập làng · {Recruited}/4 cư dân\n\n" +
            (progress.elder ? "Trưởng làng · Đã trở về" : "Trưởng làng · Gặp ở bảng tuyển") + "\n" +
            (progress.potter ? $"Thợ gốm · Đã trở về · Lò +{DailyKilnCoins} xu mỗi sáng" :
                "Thợ gốm · Nhận đơn [V], xúc đất và nhóm lò") +
            "\n\nNgư dân và thợ mộc · Chưa trở về";

        public bool RecruitElder()
        {
            if (progress.elder) return false;
            progress.elder = true;
            RefreshLights();
            return true;
        }

        public bool RecruitPotter()
        {
            if (progress.potter) return false;
            progress.potter = true;
            progress.lastKilnDawn = DayIndex;
            RefreshLights();
            return true;
        }

        public int CollectAtDawn()
        {
            int dawn = DayIndex;
            if (!progress.potter || dawn <= progress.lastKilnDawn) return 0;
            progress.lastKilnDawn = dawn;
            return DailyKilnCoins;
        }

        public void Restore(ProgressData saved)
        {
            progress = saved;
            RefreshLights();
        }

        private int DayIndex => atmosphere != null ? Mathf.Max(0,Mathf.FloorToInt((atmosphere.Minutes-360f)/1440f)) : 0;
        private void Awake() => RefreshLights();
        private void Update()
        {
            if (Time.unscaledTime < nextLighting) return;
            nextLighting = Time.unscaledTime+.25f;
            RefreshLights();
        }

        public void RefreshLights()
        {
            float hour = atmosphere != null ? Mathf.Repeat(atmosphere.Minutes/60f,24f) : 12f;
            bool night = hour >= 18.25f || hour < 6.1f;
            SetLightGroup(elderLanterns, night && progress.elder);
            SetLightGroup(potterLanterns, night && progress.potter);
        }

        private static void SetLightGroup(GameObject group, bool enabled)
        {
            if (group != null && group.activeSelf != enabled) group.SetActive(enabled);
        }
    }
}
