using UnityEngine;

namespace IslandSurvival.Player
{
    [DisallowMultipleComponent]
    public sealed class SurvivorAppearance : MonoBehaviour
    {
        private void Awake()
        {
            var faceMaterial = Resources.Load<Material>("Characters/SurvivorHead");
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (faceMaterial != null && renderer.name.Contains("Head")) renderer.sharedMaterial = faceMaterial;
                renderer.updateWhenOffscreen = true;
            }
            foreach (var item in GetComponentsInChildren<Transform>(true))
            {
                if (item.name == "StrawSunHat")
                {
                    item.localPosition = new Vector3(0f, .72f, .02f);
                    item.localRotation = Quaternion.Euler(-4f, 0f, 0f);
                    item.localScale = Vector3.one * 1.4f;
                }
                else if (item.name == "WickerFishBasket_Side")
                {
                    item.localPosition = new Vector3(.40f, .02f, -.08f);
                    item.localRotation = Quaternion.Euler(5f, -8f, 6f);
                    item.localScale = Vector3.one * .9f;
                }
            }
        }
    }
}
