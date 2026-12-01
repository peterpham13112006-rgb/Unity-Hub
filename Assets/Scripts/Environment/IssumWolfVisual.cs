using UnityEngine;
using UnityEngine.AI;
namespace IslandLife
{
    // Hoạt ảnh chỉ điều khiển hình ảnh, AI và vị trí vẫn do bộ đêm quản lý.
    public sealed class IssumWolfVisual : MonoBehaviour
    {
        public NavMeshAgent agent;
        public Animator animator;
        private float attackUntil;
        public void Attack() { attackUntil=Time.time+.65f; if(animator!=null) animator.SetTrigger("Attack"); }
        private void Update()
        {
            if(animator==null||agent==null)return;
            animator.SetFloat("Speed",Time.time<attackUntil?0f:agent.velocity.magnitude,.12f,Time.deltaTime);
        }
    }
}
