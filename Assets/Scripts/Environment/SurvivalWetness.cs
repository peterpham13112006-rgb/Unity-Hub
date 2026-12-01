using UnityEngine;
namespace IslandLife
{
 // Thời tiết gốc quyết định độ ướt; không sửa chu kỳ ngày đêm hoặc mưa trong nhà.
 public sealed class SurvivalWetness:MonoBehaviour
 {
  public CoastalAtmosphere atmosphere;
  public Vector3[] puddles;
  public Vector2[] radii;
  public float wetness=.35f;
  public float RainActive{get;private set;}
  void Update(){RainActive=atmosphere!=null&&atmosphere.Weather=="Mưa"?1:0;wetness=Mathf.MoveTowards(wetness,RainActive>0?1:.12f,Time.deltaTime/(RainActive>0?12:85));Shader.SetGlobalFloat("_IslandRainWet",wetness);Shader.SetGlobalFloat("_IslandRainActive",RainActive);}
  void OnEnable(){Shader.SetGlobalFloat("_IslandRainWet",wetness);}
  void OnDisable(){Shader.SetGlobalFloat("_IslandRainWet",0);Shader.SetGlobalFloat("_IslandRainActive",0);}
 }
}
