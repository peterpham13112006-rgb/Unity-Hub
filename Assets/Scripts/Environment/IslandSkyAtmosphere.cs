using UnityEngine;
using System.Linq;

namespace IslandLife
{
    // Lớp hình ảnh riêng cho đảo: dùng đồng hồ và thời tiết thật, không thay luật ngày đêm.
    [DisallowMultipleComponent]
    public sealed class IslandSkyAtmosphere : MonoBehaviour
    {
        public CoastalAtmosphere atmosphere;
        [Tooltip("Màu trời cao khi nắng, không dùng màu tán xạ của skybox cũ.")]
        public Color clearZenith = new Color(.09f, .34f, .69f);
        public Color clearHorizon = new Color(.57f, .78f, .94f);
        private float cover;
        private Renderer[] clouds;
        private MaterialPropertyBlock cloudBlock;
        private Color[] cloudBase,cloudLegacy,cloudFactor;
        public float CurrentDaylight { get; private set; }
        public int appliedFrames { get; private set; }

        private void Awake()
        {
            // Mây cũ có cả vật liệu unlit; nhuộm theo giờ để chúng không phát trắng giữa đêm.
            clouds=Object.FindObjectsByType<Renderer>().Where(r=>{
                for(var t=r.transform;t!=null;t=t.parent)
                    if(t.name.ToLowerInvariant().Contains("cloud")||t.name.Contains("Mây"))return true;
                return false;
            }).ToArray();
            cloudBlock=new MaterialPropertyBlock();cloudBase=new Color[clouds.Length];cloudLegacy=new Color[clouds.Length];cloudFactor=new Color[clouds.Length];
            for(int i=0;i<clouds.Length;i++){
                var material=clouds[i].sharedMaterial;
                cloudBase[i]=material!=null&&material.HasProperty("_BaseColor")?material.GetColor("_BaseColor"):Color.white;
                cloudLegacy[i]=material!=null&&material.HasProperty("_Color")?material.GetColor("_Color"):Color.white;
                cloudFactor[i]=material!=null&&material.HasProperty("_BaseColorFactor")?material.GetColor("_BaseColorFactor"):Color.white;
            }
        }

        private void LateUpdate()
        {
            if (atmosphere == null) return;
            float target = atmosphere.Weather == "Mưa" ? 1f : atmosphere.Weather == "Nhiều mây" ? .6f : 0f;
            cover = Mathf.MoveTowards(cover, target, Time.deltaTime * .13f);
            Apply(atmosphere.Minutes / 60f, cover);
        }

        public void Apply(float hour, float cloudCover)
        {
            var sky = RenderSettings.skybox;
            if (sky == null || sky.shader.name != "IslandLife/Coastal Living Sky") return;
            float altitude = Mathf.Sin((hour - 6f) * Mathf.PI / 12f);
            float day = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.15f, .24f, altitude));
            float twilight = (1f - Mathf.Clamp01(Mathf.Abs(altitude) * 5f)) * day;
            float cloud = Mathf.Clamp01(cloudCover);
            CurrentDaylight = day;
            Color nightTop = new Color(.009f, .017f, .045f);
            Color nightHorizon = new Color(.035f, .052f, .095f);
            var top = Color.Lerp(nightTop, Color.Lerp(clearZenith, new Color(.35f,.43f,.53f), cloud * .68f), day);
            var horizon = Color.Lerp(nightHorizon, Color.Lerp(clearHorizon, new Color(.58f,.64f,.69f), cloud * .7f), day);
            horizon = Color.Lerp(horizon, new Color(.94f,.52f,.31f), twilight * .6f);
            sky.SetColor("_Zenith", top);
            sky.SetColor("_Horizon", horizon);
            sky.SetColor("_Ground", Color.Lerp(nightHorizon, new Color(.48f,.57f,.60f), day));
            sky.SetColor("_CloudColor", Color.Lerp(new Color(.055f,.068f,.11f), Color.Lerp(Color.white,new Color(.52f,.57f,.63f),cloud),day));
            sky.SetFloat("_CloudCover", cloud);
            sky.SetFloat("_Exposure", Mathf.Lerp(.62f,1.05f,day));
            sky.SetFloat("_Stars", 1-day);
            sky.SetFloat("_SunStrength", day * (1-cloud*.85f));
            sky.SetColor("_SunColor", Color.Lerp(new Color(1,.57f,.3f),new Color(1,.96f,.85f),Mathf.Clamp01(altitude*3f)));
            if (atmosphere.sun != null)
            {
                sky.SetVector("_SunDirection", -atmosphere.sun.transform.forward);
                atmosphere.sun.color = Color.Lerp(new Color(.49f,.61f,.91f),Color.Lerp(new Color(1,.96f,.86f),new Color(1,.64f,.40f),twilight*.7f),day);
                atmosphere.sun.intensity = Mathf.Lerp(.14f,1.72f,day)*(1-cloud*.46f);
            }
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(.045f,.065f,.12f),new Color(.61f,.76f,.94f),day)*(1-cloud*.17f);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(.035f,.045f,.08f),new Color(.45f,.53f,.60f),day);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(.025f,.032f,.05f),new Color(.30f,.35f,.27f),day);
            RenderSettings.fogColor = Color.Lerp(nightHorizon,horizon,day);
            if (day < 1f) ApplyNightVisibility(sky, hour, altitude, day, cloud);
            if(clouds!=null){var tint=Color.Lerp(new Color(.045f,.07f,.12f),Color.white,day);for(int i=0;i<clouds.Length;i++){var r=clouds[i];if(r==null)continue;r.GetPropertyBlock(cloudBlock);var material=r.sharedMaterial;if(material==null)continue;if(material.HasProperty("_BaseColor"))cloudBlock.SetColor("_BaseColor",cloudBase[i]*tint);if(material.HasProperty("_Color"))cloudBlock.SetColor("_Color",cloudLegacy[i]*tint);if(material.HasProperty("_BaseColorFactor"))cloudBlock.SetColor("_BaseColorFactor",cloudFactor[i]*tint);r.SetPropertyBlock(cloudBlock);}}
            appliedFrames++;
        }

        private void ApplyNightVisibility(Material sky, float hour, float altitude, float daylight, float cloud)
        {
            // LateUpdate owns the final night profile. Preserve the existing full-day equations above.
            float night = 1f - daylight;
            RenderSettings.ambientSkyColor += new Color(.095f,.115f,.14f,0f) * night * (1f-cloud*.17f);
            RenderSettings.ambientEquatorColor += new Color(.065f,.08f,.10f,0f) * night;
            RenderSettings.ambientGroundColor += new Color(.05f,.058f,.07f,0f) * night;

            if (atmosphere.sun != null)
            {
                // Reuse the existing directional light as a soft moon, above the long horizon shadows.
                float dayAngle = Mathf.Max(8f, altitude * (atmosphere.shoreWaves != null ? 53f : 63f));
                float azimuth = 148f + Mathf.Repeat(hour,24f) * 4f;
                var dayRotation = Quaternion.Euler(dayAngle,azimuth,0f);
                // The visible sunset keeps its original path even while moonlight lifts the street surfaces.
                sky.SetVector("_SunDirection", -(dayRotation * Vector3.forward));
                atmosphere.sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(38f,dayAngle,daylight),azimuth,0f);
                atmosphere.sun.color += new Color(.19f,.15f,.03f,0f) * night;
                atmosphere.sun.intensity += .18f * night * (1f-cloud*.46f);
            }

            // Keep the indoor fog switch and daytime density under CoastalAtmosphere's control.
            float dayFog = (atmosphere.warmCoastalLighting ? .0056f : .007f) + cloud*.004f;
            RenderSettings.fogDensity = Mathf.Lerp(.0055f+cloud*.0025f,dayFog,daylight);
        }
    }
}
