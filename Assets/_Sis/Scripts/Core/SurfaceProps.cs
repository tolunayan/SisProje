using UnityEngine;

namespace Sis.Core
{
    /// <summary>
    /// Zemin türü başına fizik ve iz değerleri. Tarayıcı demosundaki SP tablosunun aynısı.
    /// </summary>
    public readonly struct SurfaceProps
    {
        public readonly float grip;      // tutuş μ
        public readonly float rolling;   // yuvarlanma direnci
        public readonly float maxDepth;  // en derin iz (m)
        public readonly float baseDepth; // yük olmadan bile kalan iz
        public readonly float load;      // yükle artan derinlik
        public readonly float dig;       // patinajla kazma hızı
        public readonly float berm;      // kenarlara kabaran miktar
        public readonly Color color;     // zeminin ana rengi

        public SurfaceProps(float grip, float rolling, float maxDepth, float baseDepth, float load, float dig, float berm, Color color)
        {
            this.grip = grip; this.rolling = rolling; this.maxDepth = maxDepth; this.baseDepth = baseDepth;
            this.load = load; this.dig = dig; this.berm = berm; this.color = color;
        }

        static readonly SurfaceProps[] table =
        {
            new SurfaceProps(1.00f, 0.013f, 0.00f, 0.000f, 0.00f, 0.00f, 0.00f, new Color(0.29f, 0.31f, 0.33f)), // Asfalt
            new SurfaceProps(0.42f, 0.070f, 0.42f, 0.070f, 0.15f, 0.13f, 0.50f, new Color(0.25f, 0.175f, 0.11f)), // Çamur
            new SurfaceProps(0.38f, 0.040f, 0.30f, 0.050f, 0.13f, 0.08f, 0.18f, new Color(0.86f, 0.89f, 0.94f)), // Kar
            new SurfaceProps(0.60f, 0.110f, 0.26f, 0.030f, 0.07f, 0.22f, 0.65f, new Color(0.79f, 0.64f, 0.43f)), // Kum
            new SurfaceProps(0.72f, 0.028f, 0.05f, 0.008f, 0.02f, 0.03f, 0.00f, new Color(0.33f, 0.31f, 0.21f)), // Orman
        };

        public static SurfaceProps Get(SurfaceKind k) => table[(int)k];
    }
}
