using UnityEngine;
using IslandSurvival.Player;
using FloatingIslandDefense.Residents;

// Visual variation only: never changes destinations, schedules or NavMesh settings.
[DefaultExecutionOrder(40)]
public sealed class IslandResidentPersonality : MonoBehaviour
{
 public IssumResident resident;
 public IslandBlenderAvatar avatar;
 public int appearanceId, wardrobe;
 public float gaitRate=1, phase, faceWidth=1;
 Quaternion headRest,chestRest;Transform head,chest;float playback=1;bool initialized;
 public int MovingFrames {get;private set;}
 public int IdleFrames {get;private set;}
 void Start(){foreach(var t in avatar.GetComponentsInChildren<Transform>()){if(t.name=="Head")head=t;if(t.name=="Chest")chest=t;}if(head!=null)headRest=head.localRotation;if(chest!=null)chestRest=chest.localRotation;if(head!=null)head.localScale=new Vector3(faceWidth,1,2-faceWidth);}
 void LateUpdate(){
  if(avatar==null||avatar.animator==null||Time.deltaTime<=0)return;
  var a=avatar.animator;
  if(!initialized&&!a.IsInTransition(0)){var state=a.GetCurrentAnimatorStateInfo(0);a.Play(state.fullPathHash,0,Mathf.Repeat(phase,1));initialized=true;}
  float speed=resident.agent!=null&&resident.agent.enabled&&resident.agent.isOnNavMesh?resident.agent.velocity.magnitude:0;
  float target=speed>.025f?Mathf.Clamp(speed/.35f,.55f,1.65f)*gaitRate:gaitRate;
  playback=Mathf.Lerp(playback,target,1-Mathf.Exp(-Time.deltaTime*5));a.speed=playback;
  if(speed>.025f){if(head!=null)head.localRotation=headRest;MovingFrames++;return;}
  IdleFrames++;
  // Gentle glances and nods, layered on the keyed pose; feet stay on their original support.
  float t=Time.time*(.55f+gaitRate*.18f)+phase*6.283f;
  float social=resident.state==ResidentState.Socializing?1f:.5f;
  if(head!=null)head.localRotation=headRest*Quaternion.Euler(Mathf.Sin(t*1.3f)*2,Mathf.Sin(t*.7f)*9*social,0);
  if(chest!=null&&resident.state==ResidentState.Working)chest.localRotation=chestRest*Quaternion.Euler(Mathf.Sin(t)*1.5f,0,0);
 }
}


