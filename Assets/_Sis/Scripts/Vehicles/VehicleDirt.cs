using System.Collections.Generic;
using UnityEngine;
using Sis.Core;

namespace Sis.Vehicles
{
    /// <summary>
    /// Araç kirlenmesi: çamurda, kumda sürdükçe gövde çamur / toz rengine döner (alt parçalar daha çok).
    /// Patinaj kirlenmeyi hızlandırır. Asfaltta çok yavaş temizlenir, karda biraz yıkanır.
    /// Şimdilik malzeme rengini karartarak yapılıyor; ileride shader'da alttan yukarı çamur maskesi olacak.
    /// </summary>
    [RequireComponent(typeof(RaycastVehicle))]
    public class VehicleDirt : MonoBehaviour
    {
        [Range(0f, 1f)] public float dirt;
        public Color mudColor = new Color(0.27f, 0.2f, 0.13f);
        public Color dustColor = new Color(0.62f, 0.52f, 0.38f);
        [Tooltip("Tamamen kirlenince rengin ne kadarı çamur rengine döner.")]
        public float maxTint = 0.72f;

        RaycastVehicle vehicle;
        readonly List<(Renderer r, Color baseC, float low, float smooth)> parts = new List<(Renderer, Color, float, float)>();
        MaterialPropertyBlock mpb;
        Color tintColor;
        float applyT, lastApplied = -1f;

        void Start()
        {
            vehicle = GetComponent<RaycastVehicle>();
            mpb = new MaterialPropertyBlock();
            tintColor = mudColor;
            var all = GetComponentsInChildren<Renderer>(true);
            if (all.Length == 0) return;
            Bounds b = all[0].bounds;
            foreach (var r in all) b.Encapsulate(r.bounds);
            foreach (var r in all)
            {
                var m = r.sharedMaterial;
                if (m == null) continue;
                string n = m.name.ToLower();
                bool skip = n.Contains("glass") || n.Contains("cam") || n.Contains("light") || n.Contains("far");
                foreach (var sm in r.sharedMaterials)
                    if (sm != null && sm.renderQueue >= 3000) skip = true; // şeffaf
                if (skip) continue;
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                // alttaki parçalar (tekerler, tampon) daha çok kirlenir
                float low = 1f - Mathf.Clamp01((r.bounds.center.y - b.min.y) / Mathf.Max(0.1f, b.size.y));
                float sm0 = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0.5f;
                parts.Add((r, c, Mathf.Lerp(0.55f, 1f, low), sm0));
            }
        }

        void Update()
        {
            if (vehicle == null || vehicle.Wheels == null) return;
            float dt = Time.deltaTime;
            float speed = vehicle.SpeedKmh / 3.6f;
            float gain = 0f, wash = 0f;
            Color target = tintColor;
            foreach (var w in vehicle.Wheels)
            {
                if (!w.grounded) continue;
                float move = Mathf.Min(1f, Mathf.Abs(w.vLong) / 6f) + w.spin * 2f;
                switch (w.surface)
                {
                    case SurfaceKind.Camur: gain += (0.012f + w.depth * 0.08f) * move; target = mudColor; break;
                    case SurfaceKind.Kum: gain += 0.005f * move; target = Color.Lerp(target, dustColor, dt); break;
                    case SurfaceKind.Orman: gain += 0.0015f * move; break;
                    case SurfaceKind.Kar: wash += 0.004f * move; break;
                    default: wash += 0.0006f * Mathf.Min(1f, speed / 10f); break;
                }
            }
            tintColor = Color.Lerp(tintColor, target, dt * 0.3f);
            dirt = Mathf.Clamp01(dirt + (gain - wash) * dt * 4f);
            vehicle.Dirt = dirt;

            applyT -= dt;
            if (applyT <= 0f && Mathf.Abs(dirt - lastApplied) > 0.004f)
            {
                applyT = 0.25f;
                lastApplied = dirt;
                foreach (var p in parts)
                {
                    if (p.r == null) continue;
                    float k = dirt * maxTint * p.low;
                    Color c = Color.Lerp(p.baseC, tintColor, k);
                    c.a = p.baseC.a;
                    p.r.GetPropertyBlock(mpb);
                    mpb.SetColor("_BaseColor", c);
                    // çamurlu yüzey parlamaz
                    mpb.SetFloat("_Smoothness", Mathf.Lerp(p.smooth, 0.1f, k));
                    p.r.SetPropertyBlock(mpb);
                }
            }
        }
    }
}
