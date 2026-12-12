using System;
using IslandLife;
using UnityEngine;
using UnityEngine.Rendering;

namespace IslandSurvival.Player
{
    // Phản hồi bước chân cho rig không có AnimationEvent; không can thiệp vận động hay va chạm.
    [DisallowMultipleComponent]
    public sealed class IslandHeroStepEffects : MonoBehaviour
    {
        public PlayerController player;
        public SurvivalWetness wetlands;
        [Range(.2f, 1.5f)] public float intensity = .65f;

        public int DustBurstCount { get; private set; }
        public int SplashBurstCount { get; private set; }
        public int EmittedParticleCount { get; private set; }
        public int ActiveParticleCount => particles != null ? particles.particleCount : 0;
        public int PooledObjectCount => particles != null ? 1 : 0;

        private CharacterController capsule;
        private ParticleSystem particles;
        private Material material;
        private Texture2D softDot;
        private Vector3 previous;
        private float distance, nextContact;
        private bool leftFoot;
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private readonly System.Random random = new System.Random(120126);

        private void Awake()
        {
            if (player == null) player = GetComponentInParent<PlayerController>();
            if (player == null) { enabled = false; return; }
            capsule = player.GetComponent<CharacterController>();
            if (wetlands == null) wetlands = FindAnyObjectByType<SurvivalWetness>();
            previous = player.transform.position;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) { enabled = false; return; }

            material = new Material(shader) { name = "Bước chân đảo • dùng chung", renderQueue = 3000 };
            material.SetFloat("_Surface", 1);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0);
            material.SetFloat("_Cull", 0);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            softDot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { name = "Hạt bước chân mềm", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float r = new Vector2((x - 15.5f) / 15.5f, (y - 15.5f) / 15.5f).magnitude;
                    softDot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - r), 2)));
                }
            softDot.Apply(false, true);
            material.SetTexture("_BaseMap", softDot);

            // Một hệ hạt phục vụ cả bụi và nước, không tạo đối tượng mỗi bước.
            var go = new GameObject("Bước chân • bụi và nước dùng chung");
            go.transform.SetParent(transform, false);
            particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 96;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = .35f;
            main.startLifetime = .35f;
            var emission = particles.emission; emission.enabled = false;
            var shape = particles.shape; shape.enabled = false;
            var color = particles.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(.8f, 0), new GradientAlphaKey(0, 1) });
            color.color = fade;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            particles.Play();
        }

        private void Update()
        {
            if (player == null || particles == null) return;
            Vector3 now = player.transform.position;
            Vector3 delta = now - previous;
            previous = now;
            float height = capsule != null ? capsule.height * player.transform.lossyScale.y : .5f;
            float movement = new Vector2(delta.x, delta.z).magnitude;
            // Bỏ bước lúc dịch chuyển bằng công cụ, bơi, đứng yên hoặc đang mở menu.
            if (Time.timeScale <= 0 || !player.IsMoving || player.IsSwimming || player.IsWading || player.IsSitting ||
                capsule == null || !capsule.isGrounded || movement > Mathf.Max(.4f, height * 1.8f))
            { distance = 0; return; }
            distance += movement;
            float stride = Mathf.Max(.08f, height * (player.IsRunning ? .72f : .55f));
            if (distance < stride || Time.time < nextContact) return;
            distance %= stride;
            nextContact = Time.time + .12f;
            leftFoot = !leftFoot;
            Vector3 foot = now + player.transform.right * height * (leftFoot ? -.13f : .13f);
            TryEmitContact(foot, player.IsRunning);
        }

        // Dùng chung cho kiểm tra contact trong Play; điểm phải có nền thật ở ngay bên dưới.
        public bool TryEmitContact(Vector3 foot, bool running)
        {
            if (!isActiveAndEnabled || particles == null || player == null) return false;
            if (FloatingIslandDefense.IssumRoomEntrance.Active != null) return false;
            float height = capsule != null ? capsule.height * player.transform.lossyScale.y : .5f;
            float range = Mathf.Max(.25f, height * .8f);
            int count = Physics.RaycastNonAlloc(foot + Vector3.up * range, Vector3.down, hits, range * 2, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit ground = default;
            float closest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || hit.transform == player.transform || hit.transform.IsChildOf(player.transform) || hit.collider.gameObject.layer == 4) continue;
                if (hit.distance >= closest) continue;
                closest = hit.distance; ground = hit; found = true;
            }
            if (!found || ground.normal.y < .7f) return false;
            bool water = IsPuddle(ground.point, out float waterY);
            string name = ground.collider.name;
            bool land = ground.collider is TerrainCollider || name == "Plane" || name.IndexOf("Đảo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("ground", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("coast", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("đường", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!water && (!running || !land)) return false;
            // Bụi giảm khi đất ẩm; nước chỉ xuất hiện trong biên elip của vũng đã xác minh.
            float wet = wetlands != null ? Mathf.Clamp01(wetlands.wetness) : 0;
            int amount = water ? 6 : Mathf.RoundToInt(Mathf.Lerp(4, 1, wet));
            float unit = Mathf.Clamp(height, .25f, 2);
            var position = water ? new Vector3(ground.point.x, waterY + .012f, ground.point.z) : ground.point + ground.normal * .018f;
            var tint = water ? new Color(.70f, .84f, .86f, .5f) : new Color(.60f, .49f, .31f, Mathf.Lerp(.24f, .09f, wet));
            for (int i = 0; i < amount; i++)
            {
                var emit = new ParticleSystem.EmitParams
                {
                    position = position + new Vector3(Sample(-.025f, .025f), 0, Sample(-.025f, .025f)) * unit,
                    velocity = new Vector3(Sample(-.16f, .16f), water ? Sample(.24f, .47f) : Sample(.10f, .22f), Sample(-.16f, .16f)) * unit,
                    startSize = unit * intensity * (water ? Sample(.025f, .050f) : Sample(.07f, .13f)),
                    startLifetime = water ? Sample(.20f, .34f) : Sample(.25f, .46f),
                    startColor = tint
                };
                particles.Emit(emit, 1);
            }
            EmittedParticleCount += amount;
            if (water) SplashBurstCount++; else DustBurstCount++;
            return true;
        }

        private bool IsPuddle(Vector3 p, out float surface)
        {
            surface = 0;
            if (wetlands == null || wetlands.wetness < .2f || wetlands.puddles == null || wetlands.radii == null) return false;
            int count = Mathf.Min(wetlands.puddles.Length, wetlands.radii.Length);
            for (int i = 0; i < count; i++)
            {
                var center = wetlands.puddles[i];
                if (Mathf.Abs(center.y - p.y) > .13f) continue;
                Vector2 r = wetlands.radii[i];
                float x = (p.x - center.x) / Mathf.Max(.025f, r.x), z = (p.z - center.z) / Mathf.Max(.025f, r.y);
                if (x * x + z * z > 1) continue;
                surface = center.y; return true;
            }
            return false;
        }

        private float Sample(float a, float b) => a + (float)random.NextDouble() * (b - a);
        private void OnDisable()
        {
            distance = 0;
            if (particles != null) particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        private void OnEnable()
        {
            if (player != null) previous = player.transform.position;
            if (particles != null) particles.Play();
        }
        private void OnDestroy()
        {
            if (particles != null) Destroy(particles.gameObject);
            if (material != null) Destroy(material);
            if (softDot != null) Destroy(softDot);
        }
    }
}
