using System;
using UnityEngine;

namespace IslandLife
{
    // Một đơn tại một thời điểm. Nguyên liệu, mẻ nung và khoản thưởng dùng chung mốc lưu với Ngày Một.
    [DisallowMultipleComponent]
    public sealed class IssumPotteryTrade : MonoBehaviour
    {
        public Transform board, clayBank, kiln, harbor, market, toolBench;
        public GameObject kilnGlow, unfiredPots, readyPots;
        public ParticleSystem clayDust;
        public AudioSource effects;
        public AudioClip gatherSound, kilnSound, upgradeSound;
        public IslandClayJourney clayJourney;

        public const int UpgradePrice = 22;
        public const int SampleReward = 8;
        private const float BakeSeconds = 3f;
        private const float Range = .88f;

        [Serializable]
        public struct ProgressData
        {
            public int completed, clay, fired, baking;
            public float bakeRemaining;
            public bool active, upgraded, samplePaid, tracked, watchNoteRead;
        }

        private ProgressData progress;
        private float nextGather;
        public ProgressData Saved => progress;
        public bool Tracked => progress.tracked;
        public int Needed => progress.completed == 0 ? 2 : 4;
        public bool MarketOrder => (progress.completed & 1) != 0;
        public int Pay => progress.completed == 0 ? 24 : MarketOrder ? 32 : 36;
        private Transform Delivery => MarketOrder ? market : harbor;
        private string Destination => MarketOrder ? "Sạp Gốm ở chợ" : "Kho Gốm ở bến";
        private int Stock => progress.fired + progress.clay + progress.baking;

        public void SetTracking(bool tracked) => progress.tracked = tracked;

        public Transform Objective(int coins)
        {
            if (!progress.active)
                return progress.completed > 0 && !progress.upgraded && coins >= UpgradePrice ? toolBench : board;
            if (progress.fired >= Needed) return Delivery;
            if (progress.baking > 0 || Stock >= Needed) return kiln;
            return clayBank;
        }

        public string Instruction(int coins)
        {
            var goal = Objective(coins);
            if (goal == toolBench) return $"Mua xẻng nhỏ tại Xóm Thợ Gốm · {UpgradePrice} xu";
            if (goal == board) return $"Nhận đơn {Needed} hũ tại Bảng Đơn Gốm.";
            if (goal == Delivery) return $"Mang {Needed} hũ đến {Destination} · +{Pay} xu";
            if (progress.baking > 0) return $"Lò đang nung · {Mathf.CeilToInt(progress.bakeRemaining)} giây";
            if (goal == clayBank) return clayJourney != null ? $"Vỉa sét Bến Đông · {Stock}/{Needed}\nLối bờ biển ngắn, xem cọc nước và đá bước; đường đồi qua chòi luôn khô. F8 bật/tắt mũi tên." : $"Lấy đất sét cạnh xưởng · {Stock}/{Needed}";
            return $"Nung {progress.clay} hũ ở Lò Gốm.";
        }

        public float Progress => !progress.active ? 0f : Mathf.Clamp01(
            .15f + progress.clay * .25f / Needed + progress.baking * .42f / Needed + progress.fired * .68f / Needed);
        public string Ledger => $"Đất sét {progress.clay}  ·  Hũ {progress.fired}  ·  Đơn xong {progress.completed}\n" +
            (progress.upgraded ? "Xẻng nhỏ · 2 đất mỗi lần xúc" : $"Xẻng nhỏ · {UpgradePrice} xu · 2 đất mỗi lần xúc");

        public bool FindTarget(Vector3 feet, int coins, out Transform target, out string label)
        {
            target = null;
            label = string.Empty;
            // Các trạm nhỏ được đặt ngoài phạm vi cửa, bến lên thuyền và nhiệm vụ Ngày Một.
            if (Near(feet, board) && !progress.active) { target = board; label = $"Nhận đơn {Needed} hũ"; }
            else if (Near(feet, clayBank) && progress.active && Stock < Needed) { target = clayBank; label = "Xúc đất sét"; }
            else if (Near(feet, kiln) && progress.active && progress.baking == 0 && progress.clay > 0)
            { target = kiln; label = $"Nung {progress.clay} hũ"; }
            else if (Near(feet, Delivery) && progress.active && progress.fired == Needed)
            { target = Delivery; label = MarketOrder ? $"Bán hũ · {Pay} xu" : $"Giao hũ · {Pay} xu"; }
            else if (Near(feet, toolBench) && !progress.upgraded && progress.completed > 0)
            { target = toolBench; label = coins >= UpgradePrice ? $"Mua xẻng · {UpgradePrice} xu" : $"Xẻng · cần {UpgradePrice} xu"; }
            else if (clayJourney != null && clayJourney.CanReadNote(feet))
            { target = clayJourney.notePoint; label = progress.watchNoteRead ? "Đọc lại ghi chép về lối tắt ven bờ" : "Đọc ghi chép cũ trong chòi gác"; }
            return target != null;
        }

        internal bool Use(Transform at, CoastalFieldNotes wallet, out int reward, out string message)
        {
            reward = 0;
            message = string.Empty;
            if (clayJourney != null && at == clayJourney.notePoint)
            {
                if (wallet == null || wallet.player == null || !clayJourney.CanReadNote(wallet.player.position)) return false;
                progress.watchNoteRead = true;
                message = "Đã ghi lối tắt vào nhật ký · J để đọc lại.";
                return true;
            }
            if (at == board)
            {
                progress.active = true;
                progress.tracked = true;
                message = clayJourney != null ? $"Đơn mới · Làm {Needed} hũ cho {Destination}. Vỉa sét ở Bến Đông: lối bờ ngắn có cọc nước, đường đồi qua chòi gác luôn khô." : $"Đơn mới · Làm {Needed} hũ cho {Destination}. Lấy đất sét cạnh Lò Gốm.";
            }
            else if (at == clayBank)
            {
                if (Time.time < nextGather) return false;
                nextGather = Time.time + .45f;
                int amount = Mathf.Min(progress.upgraded ? 2 : 1, Needed - Stock);
                progress.clay += amount;
                if(clayDust != null) clayDust.Emit(progress.upgraded ? 10 : 6);
                Play(gatherSound, .45f);
                message = $"+{amount} đất sét · {Stock}/{Needed}";
            }
            else if (at == kiln)
            {
                progress.baking = progress.clay;
                progress.clay = 0;
                progress.bakeRemaining = BakeSeconds;
                Play(kilnSound, .3f);
                message = "Đã nhóm lò. Hũ sẽ ra lò sau 3 giây.";
            }
            else if (at == Delivery)
            {
                reward = Pay;
                message = $"{(MarketOrder ? "Chợ đã mua" : "Bến đã nhận")} {Needed} hũ · +{reward} xu";
                progress.fired = 0;
                progress.active = false;
                progress.completed = Mathf.Min(progress.completed + 1, 9999);
                if (progress.completed == 1 && !progress.upgraded) message += " · Xẻng nhỏ đã mở.";
            }
            else if (at == toolBench)
            {
                if (!wallet.TrySpendCoins(UpgradePrice))
                { message = $"Cần {UpgradePrice} xu để mua xẻng."; return false; }
                progress.upgraded = true;
                Play(upgradeSound, .4f);
                message = "Đã mua xẻng nhỏ · Mỗi lần xúc lấy 2 đất sét.";
            }
            else return false;
            RefreshProps();
            return true;
        }

        internal bool Tick(float elapsed, out int reward, out string message)
        {
            reward = 0;
            message = string.Empty;
            if (progress.baking <= 0 || elapsed <= 0f) return false;
            progress.bakeRemaining = Mathf.Max(0f,progress.bakeRemaining-elapsed);
            if (progress.bakeRemaining > 0f) return false;
            progress.fired += progress.baking;
            message = $"Ra lò {progress.baking} hũ · {progress.fired}/{Needed}";
            progress.baking = 0;
            if (!progress.samplePaid)
            {
                progress.samplePaid = true;
                reward = SampleReward;
                message += $" · Thưởng mẻ đầu +{reward} xu";
            }
            else Play(upgradeSound, .27f);
            RefreshProps();
            return true;
        }

        internal void Restore(ProgressData saved)
        {
            progress = saved;
            progress.completed = Mathf.Clamp(progress.completed,0,9999);
            progress.fired = progress.active ? Mathf.Clamp(progress.fired,0,Needed) : 0;
            progress.baking = progress.active ? Mathf.Clamp(progress.baking,0,Needed-progress.fired) : 0;
            progress.clay = progress.active ? Mathf.Clamp(progress.clay,0,Needed-progress.fired-progress.baking) : 0;
            progress.bakeRemaining = progress.baking == 0 ? 0f : float.IsFinite(saved.bakeRemaining) ?
                Mathf.Clamp(saved.bakeRemaining,.02f,BakeSeconds) : BakeSeconds;
            RefreshProps();
        }

        private void Awake() => RefreshProps();
        private void Play(AudioClip clip, float volume)
        {
            if (effects != null && clip != null) effects.PlayOneShot(clip,volume);
        }
        private static bool Near(Vector3 point,Transform at) => at != null && (point - at.position).sqrMagnitude <= Range*Range;

        private void RefreshProps()
        {
            if(kilnGlow!=null) kilnGlow.SetActive(progress.baking>0);
            if(unfiredPots!=null) unfiredPots.SetActive(progress.baking>0 || progress.clay>0);
            if(readyPots!=null) readyPots.SetActive(progress.fired>0);
        }
    }
}
