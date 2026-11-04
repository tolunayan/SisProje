using UnityEngine;
using UnityEngine.InputSystem;
using Sis.Vehicles;

namespace Sis.World
{
    /// <summary>
    /// Test için gece / gündüz geçişi (N). Gece: ay ışığı, koyu mavi sis, karanlık gökyüzü, araç farları yanar.
    /// İleride gerçek zaman döngüsüne dönüşecek; şimdilik iki hazır ayar arasında yumuşak geçiş.
    /// </summary>
    public class DayNight : MonoBehaviour
    {
        public Light sun;
        [Range(0f, 1f)] public float night;

        [Header("Gece ayarı")]
        public Color moonColor = new Color(0.55f, 0.66f, 0.9f);
        public float moonIntensity = 0.16f;
        public Color nightFog = new Color(0.045f, 0.055f, 0.075f);
        public float nightFogDensity = 0.03f;
        public float nightAmbient = 0.12f;

        float target;
        Quaternion daySunRot;
        Color daySunColor, dayFog, daySky, dayEq, dayGround;
        float daySunInt, dayFogDensity, dayExposure;
        Material sky;

        void Start()
        {
            if (sun != null) { daySunRot = sun.transform.rotation; daySunColor = sun.color; daySunInt = sun.intensity; }
            dayFog = RenderSettings.fogColor;
            dayFogDensity = RenderSettings.fogDensity;
            daySky = RenderSettings.ambientSkyColor;
            dayEq = RenderSettings.ambientEquatorColor;
            dayGround = RenderSettings.ambientGroundColor;
            if (RenderSettings.skybox != null)
            {
                // malzeme dosyası değişmesin diye kopyası
                sky = new Material(RenderSettings.skybox);
                RenderSettings.skybox = sky;
                dayExposure = sky.HasProperty("_Exposure") ? sky.GetFloat("_Exposure") : 1f;
            }
            target = night;
            Apply(night);
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k != null && k.nKey.wasPressedThisFrame) target = target > 0.5f ? 0f : 1f;
            if (!Mathf.Approximately(night, target))
            {
                night = Mathf.MoveTowards(night, target, Time.deltaTime * 0.6f);
                Apply(night);
            }
        }

        void Apply(float t)
        {
            if (sun != null)
            {
                sun.color = Color.Lerp(daySunColor, moonColor, t);
                sun.intensity = Mathf.Lerp(daySunInt, moonIntensity, t);
                sun.transform.rotation = Quaternion.Slerp(daySunRot, Quaternion.Euler(38f, 150f, 0f), t);
            }
            RenderSettings.fogColor = Color.Lerp(dayFog, nightFog, t);
            RenderSettings.fogDensity = Mathf.Lerp(dayFogDensity, nightFogDensity, t);
            float a = Mathf.Lerp(1f, nightAmbient, t);
            RenderSettings.ambientSkyColor = Color.Lerp(daySky, new Color(0.3f, 0.38f, 0.55f), t) * a;
            RenderSettings.ambientEquatorColor = Color.Lerp(dayEq, new Color(0.2f, 0.25f, 0.35f), t) * a;
            RenderSettings.ambientGroundColor = dayGround * a;
            if (sky != null && sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", Mathf.Lerp(dayExposure, 0.06f, t));

            bool lights = t > 0.4f;
            foreach (var v in RaycastVehicle.All)
                foreach (var l in v.GetComponentsInChildren<Light>(true))
                    if (l.type == LightType.Spot) l.enabled = lights;
        }
    }
}
