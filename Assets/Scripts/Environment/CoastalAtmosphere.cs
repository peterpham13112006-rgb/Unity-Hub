using UnityEngine;
using UnityEngine.Rendering;
using FloatingIslandDefense.Residents;

namespace IslandLife
{
    [DisallowMultipleComponent]
    public sealed class CoastalAtmosphere : MonoBehaviour
    {
        public Light sun;
        public Camera playerView;
        public IssumResidentSimulation townClock;
        public ParticleSystem rain;
        public RainShelter[] rainShelters;
        public AudioSource ambient;
        public AudioClip shoreWaves, forestLoop;
        public Transform millRotor;
        public Transform[] birds;
        public Transform[] woodlandCrowns;
        public Transform[] discoveryClouds;
        public bool warmCoastalLighting;
        public bool nightwatchMood;
        public Material sea, sky;
        public string Weather { get; private set; }
        public float Hour { get; private set; }
        public float Minutes => townClock != null ? townClock.currentMinute : 610f + Time.time * 2f;

        private Material oceanInstance, skyInstance;
        private float cloudCover;
        private Vector3[] birdOrigins;
        private Vector3[] cloudOrigins;
        private float nextWeather;
        private AudioSource waves, ridge;
        private float surf, nextSoundSurvey;
        private ParticleSystem.Particle[] rainBuffer;
        private static readonly int Exposure = Shader.PropertyToID("_Exposure");
        private static readonly int Tint = Shader.PropertyToID("_SkyTint");
        private static readonly int Shallow = Shader.PropertyToID("_ShallowColor");
        private static readonly int Deep = Shader.PropertyToID("_DeepColor");

        [System.Serializable]
        public struct RainShelter
        {
            public Transform origin;
            public float halfWidth;
            public Vector2 frontEave, ridge, rearEave;

            public bool Covers(Vector3 localPoint)
            {
                // Hệ hạt kéo giọt dài theo hướng rơi. Chừa một biên nhỏ theo phương ngang ở mép mái.
                const float edgeMargin = .075f;
                if (Mathf.Abs(localPoint.x) > halfWidth + edgeMargin ||
                    localPoint.z < frontEave.x - edgeMargin || localPoint.z > rearEave.x + edgeMargin)
                    return false;

                Vector2 edge = localPoint.z < ridge.x ? frontEave : rearEave;
                float height = Mathf.Lerp(ridge.y, edge.y, Mathf.InverseLerp(ridge.x, edge.x, localPoint.z));
                return localPoint.y <= height + .12f;
            }
        }

        private void Awake()
        {
            if (sea != null)
            {
                oceanInstance = new Material(sea);
                GetComponentInChildren<MeshRenderer>().sharedMaterial = oceanInstance;
            }
            if (sky != null)
            {
                skyInstance = new Material(sky);
                RenderSettings.skybox = skyInstance;
            }
            birdOrigins = new Vector3[birds.Length];
            for (int i = 0; i < birds.Length; i++) birdOrigins[i] = birds[i].localPosition;
            cloudOrigins = new Vector3[discoveryClouds?.Length ?? 0];
            for (int i = 0; i < cloudOrigins.Length; i++)
                if (discoveryClouds[i] != null) cloudOrigins[i] = discoveryClouds[i].localPosition;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            if(shoreWaves!=null && forestLoop!=null)
            {
                if(ambient==null) ambient=Loop("Chim và rừng",forestLoop);
                waves=Loop("Sóng ven bờ",shoreWaves);
                ridge=Loop("Gió trên thành",forestLoop);
                ridge.pitch=.77f;
                ridge.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency=750f;
            }
        }

        private AudioSource Loop(string name,AudioClip clip)
        {
            var item=new GameObject(name);
            item.transform.SetParent(transform,false);
            var source=item.AddComponent<AudioSource>();
            source.clip=clip;
            source.loop=true;
            source.volume=0;
            source.spatialBlend=0;
            source.Play();
            return source;
        }

        private void Update()
        {
            float minute = Minutes;
            Hour = Mathf.Repeat(minute / 60f, 24f);
            int cycle = Mathf.FloorToInt((minute - 420f) / 155f);
            int weather = ((cycle % 6) + 6) % 6;
            float target = weather == 2 || weather == 3 ? 1f : weather == 1 || weather == 4 ? .63f : 0f;
            cloudCover = Mathf.MoveTowards(cloudCover, target, Time.deltaTime * .13f);
            Weather = target > .9f ? "Mưa" : target > .4f ? "Nhiều mây" : "Trời quang";
            bool indoors = FloatingIslandDefense.IssumRoomEntrance.Active != null;
            if (Time.unscaledTime >= nextWeather)
            {
                nextWeather = Time.unscaledTime + .15f;
                ApplyLighting(indoors);
            }
            if (rain != null && playerView != null)
            {
                rain.transform.position = playerView.transform.position + Vector3.up * 3.6f;
                var emission = rain.emission;
                emission.rateOverTime = indoors || target < .9f ? 0 : Mathf.Lerp(0, 210, cloudCover);
            }
            if (ambient!=null && waves!=null && ridge!=null && playerView!=null)
            {
                var sea=CoastalSeafaring.Active;
                var eye=playerView.transform.position;
                if(Time.unscaledTime>=nextSoundSurvey)
                {
                    nextSoundSurvey=Time.unscaledTime+.5f;
                    surf=sea!=null ? sea.SurfWeight(eye) : 0;
                }
                float high=Mathf.SmoothStep(0,1,Mathf.InverseLerp(9f,15f,eye.y));
                float scale=indoors ? .07f : Time.timeScale<=0 ? .28f : 1f;
                float move=Time.unscaledDeltaTime*.24f;
                waves.volume=Mathf.MoveTowards(waves.volume,.33f*surf*scale,move);
                ridge.volume=Mathf.MoveTowards(ridge.volume,.25f*high*scale,move);
                ambient.volume=Mathf.MoveTowards(ambient.volume,.23f*(1-surf*.86f)*(1-high*.8f)*scale,move);
            }
            else if (ambient!=null)
                ambient.volume=Mathf.MoveTowards(ambient.volume,indoors?.028f:.20f,Time.deltaTime*.2f);
            if (millRotor != null) millRotor.Rotate(Vector3.forward, (19 + cloudCover * 21) * Time.deltaTime, Space.Self);
            for (int i = 0; i < birds.Length; i++)
            {
                float t = Time.time * (.24f + i * .035f) + i * 1.86f;
                birds[i].localPosition = birdOrigins[i] + new Vector3(Mathf.Sin(t) * 8, Mathf.Sin(t * 2.2f) * .8f, Mathf.Cos(t) * 5.4f);
                birds[i].localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(t)*8,0,-Mathf.Sin(t)*5.4f)) *
                    Quaternion.Euler(0, 0, Mathf.Sin(t * 1.1f) * 19f);
            }
            for (int i = 0; i < woodlandCrowns.Length; i++)
                woodlandCrowns[i].localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.45f + i * 1.7f) * (2 + 3 * cloudCover), 0,
                    Mathf.Cos(Time.time * 1.29f + i) * 2.3f);
            for (int i = 0; i < cloudOrigins.Length; i++)
                if (discoveryClouds[i] != null)
                    discoveryClouds[i].localPosition = cloudOrigins[i] +
                        new Vector3(Mathf.Sin(Time.time * .026f + i) * 9f, 0, Mathf.Sin(Time.time*.018f+i*.71f)*14f);
        }

        private void LateUpdate()
        {
            if (rain == null || rainShelters == null || rainShelters.Length == 0 || rain.particleCount == 0)
                return;

            var main = rain.main;
            if (rainBuffer == null || rainBuffer.Length < main.maxParticles)
                rainBuffer = new ParticleSystem.Particle[main.maxParticles];

            // Chỉ lọc mái gần tầm camera. Đường phố ngoài cửa sổ vẫn nhận mưa.
            int count = 0;
            bool changed = false;
            foreach (var shelter in rainShelters)
            {
                if (shelter.origin == null) continue;
                var origin = shelter.origin.position;
                if (playerView != null && (origin - playerView.transform.position).sqrMagnitude > 24f * 24f)
                    continue;
                if (count == 0) count = rain.GetParticles(rainBuffer);
                Matrix4x4 toLocal = shelter.origin.worldToLocalMatrix;
                for (int i = 0; i < count; i++)
                {
                    if (rainBuffer[i].remainingLifetime <= 0f ||
                        !shelter.Covers(toLocal.MultiplyPoint3x4(rainBuffer[i].position))) continue;
                    rainBuffer[i].remainingLifetime = -1f;
                    changed = true;
                }
            }
            if (changed) rain.SetParticles(rainBuffer, count);
        }

        private void ApplyLighting(bool indoors)
        {
            float altitude = Mathf.Sin((Hour - 6) * Mathf.PI / 12f);
            float daylight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.19f, .22f, altitude));
            float horizon = 1f - Mathf.Clamp01(Mathf.Abs(altitude) * 4f);
            var dusk = new Color(1f,.64f,.39f);
            var sunlight = warmCoastalLighting ? new Color(1f,.86f,.67f) : Color.white;
            var day = new Color(.80f,.91f,1f);
            var night = new Color(.095f,.14f,.24f);
            float duskBand = nightwatchMood ?
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(15.7f,18.3f,Hour)) *
                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(18.3f,19.4f,Hour))) : 0f;
            var fog = Color.Lerp(night, Color.Lerp(new Color(.51f,.70f,.76f), new Color(.64f,.67f,.69f), cloudCover*.72f), daylight);
            if(nightwatchMood)
            {
                float morning = Mathf.Clamp01(1f-Mathf.Abs(Hour-6.05f)/1.2f);
                fog = Color.Lerp(new Color(.235f,.192f,.345f),fog,daylight);
                fog = Color.Lerp(fog,new Color(.72f,.43f,.26f),morning*.32f);
                fog = Color.Lerp(fog,new Color(.75f,.43f,.32f),duskBand*.24f);
            }
            RenderSettings.fogColor = fog;
            RenderSettings.fog = !indoors;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = (warmCoastalLighting ? .0056f : .007f) + cloudCover * .004f+
                (nightwatchMood?(1-daylight)*.0031f:0f);
            RenderSettings.ambientSkyColor = Color.Lerp(night, day, daylight) * (1f - cloudCover * .2f);
            RenderSettings.ambientEquatorColor = Color.Lerp(night * .8f, new Color(.60f,.70f,.68f), daylight);
            RenderSettings.ambientGroundColor = Color.Lerp(night * .65f, new Color(.36f,.41f,.34f), daylight);
            if (sun != null)
            {
                float noon=shoreWaves!=null ? 53f : 63f;
                sun.transform.rotation = Quaternion.Euler(Mathf.Max(8, altitude * noon), 148 + Hour * 4f, 0);
                sun.color = Color.Lerp(new Color(.50f,.64f,1f), Color.Lerp(sunlight,dusk,Mathf.Max(horizon,duskBand*.73f)), daylight);
                sun.intensity = Mathf.Lerp(.22f,1.58f,daylight) * (1f - .52f*cloudCover);
            }
            if (skyInstance != null)
            {
                skyInstance.SetFloat(Exposure, Mathf.Lerp(.24f,1.2f,daylight));
                var skyDay=Color.Lerp(day,Color.gray,cloudCover*.67f);
                skyDay=Color.Lerp(skyDay,new Color(1f,.61f,.32f),duskBand*.42f);
                skyInstance.SetColor(Tint,Color.Lerp(new Color(.29f,.36f,.58f),skyDay,daylight));
            }
            if (oceanInstance != null)
            {
                bool final = gameObject.scene.name == "IslandLifeFinal";
                var shallow = final ? new Color(.19f,.65f,.64f,.62f) : new Color(.22f,.67f,.62f,.67f);
                var deep = final ? new Color(.037f,.225f,.37f,1) : new Color(.055f,.30f,.43f,1);
                oceanInstance.SetColor(Shallow, Color.Lerp(new Color(.035f,.14f,.21f,.76f),shallow,daylight));
                oceanInstance.SetColor(Deep, Color.Lerp(new Color(.032f,.075f,.14f,1),deep,daylight));
                if (final)
                {
                    oceanInstance.SetFloat("_FoamDistance",.52f);
                    oceanInstance.SetFloat("_FoamFeatherCap",.14f);
                    oceanInstance.SetFloat("_DepthDistance",2.5f);
                }
            }
        }

        private void OnDestroy()
        {
            if (oceanInstance != null) Destroy(oceanInstance);
            if (skyInstance != null) Destroy(skyInstance);
        }
    }
}
