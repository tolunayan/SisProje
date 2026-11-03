using UnityEngine;

namespace Sis.Core
{
    /// <summary>Zemin türleri. Değerler tarayıcı demosundaki (Zemin Laboratuvarı) başlangıç değerleri.</summary>
    public enum SurfaceKind { Asfalt, Camur, Kar, Kum, Orman }

    /// <summary>
    /// Bir collider'a takılır; tekerlek o collider'a değdiğinde tutuş ve yuvarlanma direncini buradan okur.
    /// Collider'da bu bileşen yoksa zemin asfalt sayılır.
    /// </summary>
    [DisallowMultipleComponent]
    public class SurfaceTag : MonoBehaviour
    {
        public SurfaceKind kind = SurfaceKind.Asfalt;

        [Tooltip("Tutuş katsayısı (μ). Asfalt 1.0, çamur 0.42.")]
        public float grip = 1f;

        [Tooltip("Yuvarlanma direnci katsayısı. Asfalt 0.013, kum 0.11.")]
        public float rolling = 0.013f;

        public static void Preset(SurfaceKind k, out float grip, out float rolling)
        {
            switch (k)
            {
                case SurfaceKind.Camur: grip = 0.42f; rolling = 0.07f; break;
                case SurfaceKind.Kar:   grip = 0.38f; rolling = 0.04f; break;
                case SurfaceKind.Kum:   grip = 0.60f; rolling = 0.11f; break;
                case SurfaceKind.Orman: grip = 0.72f; rolling = 0.028f; break;
                default:                grip = 1.00f; rolling = 0.013f; break;
            }
        }

        /// <summary>Inspector'da tür değişince değerleri hazır ayara çeker.</summary>
        public void ApplyPreset()
        {
            Preset(kind, out grip, out rolling);
        }

        void Reset() => ApplyPreset();
    }
}
