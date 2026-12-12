using UnityEngine;
using UnityEngine.AI;
using IslandSurvival.Player;

[DefaultExecutionOrder(95)] public sealed class IslandSlumWorker:MonoBehaviour
{
 public IslandSlumVillage village;public IslandBlenderAvatar avatar;public NavMeshAgent agent;
 public string displayName,occupation;public int seed;public Transform carriedCrate;
 public string Activity {get;private set;}public int WalkingFrames {get;private set;}public int WorkingFrames {get;private set;}
 Transform arm;float wait,nextStep;int visit;Quaternion rest;IslandOccupationEffects effects;Transform viewer;IslandLife.SurvivalWetness wet;
 Transform left,chest;Quaternion leftRest,chestRest;
 void Start(){foreach(var t in avatar.GetComponentsInChildren<Transform>())if(t.name=="UpperArm_R")arm=t;if(arm!=null)rest=arm.localRotation;effects=FindAnyObjectByType<IslandOccupationEffects>();var player=FindAnyObjectByType<PlayerController>();viewer=player!=null?player.transform:null;wet=FindAnyObjectByType<IslandLife.SurvivalWetness>();wait=seed*.7f;Next();}
 void Next(){if(agent==null||!agent.isOnNavMesh||village.stations.Length==0)return;int count=village.stations.Length;visit=(visit+1)%3;int destination=seed==5?(seed*3+visit*5)%count:(seed*3+visit)%count;agent.SetDestination(village.stations[destination].position);wait=4+seed%5;}
 void Update(){if(agent==null||!agent.enabled||!agent.isOnNavMesh)return;bool moving=agent.pathPending||agent.remainingDistance>agent.stoppingDistance+.035f;
  if(moving){WalkingFrames++;Activity="Đi đến nơi làm việc";if(carriedCrate!=null)carriedCrate.gameObject.SetActive(seed%2==0);if(Time.time>nextStep&&viewer!=null&&(viewer.position-transform.position).sqrMagnitude<16&&agent.velocity.sqrMagnitude>.002f){nextStep=Time.time+.52f;effects?.Burst(transform.position,wet!=null&&wet.RainActive>.5f,3);}return;}
  WorkingFrames++;Activity=occupation;if(carriedCrate!=null)carriedCrate.gameObject.SetActive(seed%2==0);wait-=Time.deltaTime;if(wait<=0)Next();}
 void LateUpdate(){if(agent==null||!agent.isOnNavMesh||arm==null)return;
  if(left==null)foreach(var t in avatar.GetComponentsInChildren<Transform>()){if(t.name=="UpperArm_L"){left=t;leftRest=t.localRotation;}if(t.name=="Chest"){chest=t;chestRest=t.localRotation;}}
  if(agent.velocity.sqrMagnitude<.0005f){float wave=Mathf.Sin(Time.time*(seed==1?3.2f:1.6f)+seed);float bend=seed==2?25:seed==1?12:3;arm.localRotation=rest;arm.rotation=Quaternion.AngleAxis(-(seed==2?44:28)-wave*(seed==1?18:8),transform.right)*arm.rotation;if(left!=null){left.localRotation=leftRest;left.rotation=Quaternion.AngleAxis(seed==3?-30+wave*9:seed==4?-42:-16,transform.right)*left.rotation;}if(chest!=null)chest.localRotation=chestRest*Quaternion.Euler(bend+wave*2,0,0);}
  if(carriedCrate!=null&&carriedCrate.gameObject.activeSelf)carriedCrate.position=transform.position+transform.forward*.12f+Vector3.up*.24f;
 }
}

