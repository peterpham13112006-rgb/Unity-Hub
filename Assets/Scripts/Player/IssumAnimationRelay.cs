using UnityEngine;

namespace IslandSurvival.Player
{
    public sealed class IssumAnimationRelay : MonoBehaviour
    {
        public PlayerController player;
        public void OnAnimationFootstep(int footIndex)
        {
            if (player != null) player.OnAnimationFootstep(footIndex);
        }
    }
}
