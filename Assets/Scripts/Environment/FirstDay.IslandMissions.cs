using UnityEngine;

namespace IslandLife
{
    public sealed partial class FirstDay
    {
        IslandExpeditionContracts islandMissionContracts;
        IslandExpeditionContracts LocalContracts => islandMissionContracts != null ? islandMissionContracts : islandMissionContracts = GetComponent<IslandExpeditionContracts>();
        public int LocalMissionRegion => IslandRegionContext.Resolve(notes);
        public bool HasTrackedPotteryMission => potteryTrade != null && potteryTrade.Tracked && potteryTrade.Saved.active;
        public bool HasLocalIslandMission => LocalContracts != null && LocalContracts.ShowsLocalMission && (!HasTrackedPotteryMission || LocalContracts.HasActiveContract);
        public bool HasTrackedCareerMission => careers != null && careers.ActiveJob != IslandResidentSocial.Job.None && (LocalContracts == null || !LocalContracts.HasActiveContract);
        public string LocalMissionTitle => HasTrackedCareerMission ? careers.ActiveJob == IslandResidentSocial.Job.Farm ? "GIÚP LÀM RUỘNG" : careers.ActiveJob == IslandResidentSocial.Job.Delivery ? "GIAO HÀNG" : "NGHỀ ĐÁNH CÁ" : HasLocalIslandMission ? LocalContracts.LocalMissionTitle :
            potteryTrade != null && potteryTrade.Tracked ? "ĐƠN GỐM ISSUM" : mysteryTrail != null && mysteryTrail.Tracked ? "HỒ SƠ VỌNG TRIỀU" : trackingFish && SideJobsOpen && !soldFish ? "NGHỀ CÁ" : "NHIỆM VỤ ISSUM";
        public string LocalMissionText => HasTrackedCareerMission ? careers.Instruction : HasLocalIslandMission ? LocalContracts.LocalMissionText : FinalInstruction();
        public Transform LocalMissionObjective => FinalObjective();
        public void RefreshIslandMission() { LocalContracts?.RefreshRegion(); }
    }
}
