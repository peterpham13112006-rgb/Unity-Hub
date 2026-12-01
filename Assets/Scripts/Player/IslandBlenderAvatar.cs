using UnityEngine;
using UnityEngine.AI;
namespace IslandSurvival.Player
{
 // Chỉ điều khiển phần hiển thị mới, không thay collider, lịch NPC hoặc vận động gốc.
 [DisallowMultipleComponent]
 public sealed class IslandBlenderAvatar:MonoBehaviour
 {
  public Animator animator;
  public PlayerController player;
  public NavMeshAgent agent;
  private string current;
  private CharacterController capsule;
  private Vector3 previous;
  private void Awake(){capsule=player!=null?player.GetComponent<CharacterController>():null;previous=transform.position;}
  private void LateUpdate(){
   if(animator==null)return;
   float speed=player!=null?player.CurrentPlanarSpeed:agent!=null&&agent.enabled&&agent.isOnNavMesh?agent.velocity.magnitude:0;
   // Cư dân đang ở trên thuyền giữ tư thế đứng, không suy ra chạy từ chuyển động cả thuyền.
   string next=player!=null&&player.IsSwimming?"Swim":player!=null&&capsule!=null&&!capsule.isGrounded?"Jump":speed>.025f?(player!=null&&player.IsRunning?"Run":"Walk"):"Idle";
   if(next!=current){animator.CrossFadeInFixedTime(next,.16f);current=next;}
   animator.speed=next=="Walk"?Mathf.Clamp(speed/(player!=null?.7f:.35f),.6f,1.6f):1f;
   previous=transform.position;
  }
 }
}
