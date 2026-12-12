using UnityEngine;
namespace IslandLife
{
 public sealed partial class FirstDay
 {
  public IslandResidentSocial careers;
  public bool CareerPlaying=>finalRoute&&finalStarted&&screenMode==ScreenMode.Playing;
  public int CareerDate=>nightwatch!=null?nightwatch.DayNumber:dayNumber;
  public void SaveCareerProgress()=>SaveFinal();
  public void CareerReward(int coins){RewardCoins(coins);SaveFinal();}
  internal bool TradeCareerFish(int delta){if(SeaCatch+delta<0||SeaCatch+delta>999)return false;SeaCatch+=delta;return true;}
 }
}
