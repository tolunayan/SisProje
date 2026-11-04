using System.IO;
using UnityEditor;
using UnityEngine;

namespace Sis.EditorTools
{
    /// <summary>
    /// Kodla üretilen geçici dokular (gerçek taranmış dokular gelene kadar).
    /// Hepsi gri tonlu ve kenarları birbirine bağlanır (tekrar ederken dikiş görünmez);
    /// renk malzemenin / zeminin kendi renginden gelir, doku sadece desen katar.
    /// </summary>
    public static class TextureGen
    {
        const string Folder = "Assets/_Sis/Textures";

        public enum Pattern { Zemin, Kabuk, Yaprak, Kaya, Asfalt }

        public static Texture2D Get(Pattern p, int size = 512)
        {
            string path = $"{Folder}/Doku_{p}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Sis", "Textures");

            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var px = new Color32[size * size];
            var rnd = new System.Random((int)p * 97 + 11);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float val = p switch
                    {
                        Pattern.Zemin => Ground(u, v, rnd),
                        Pattern.Kabuk => Bark(u, v, rnd),
                        Pattern.Yaprak => Needles(u, v, rnd),
                        Pattern.Kaya => RockPat(u, v, rnd),
                        _ => AsphaltPat(u, v, rnd),
                    };
                    byte b = (byte)(Mathf.Clamp01(val) * 255f);
                    px[y * size + x] = new Color32(b, b, b, 255);
                }
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.sRGBTexture = true;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 4;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Ot öbeği dokusu: şeffaf zemin üstünde sivri ot yaprakları (beyaz-gri; renk malzemeden).</summary>
        public static Texture2D Grass(int size = 256)
        {
            string path = $"{Folder}/Doku_Ot.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Sis", "Textures");

            var px = new Color32[size * size];
            var rnd = new System.Random(5);
            for (int b = 0; b < 46; b++)
            {
                float x0 = 0.08f + (float)rnd.NextDouble() * 0.84f;          // kök
                float h = 0.45f + (float)rnd.NextDouble() * 0.53f;            // boy
                float lean = ((float)rnd.NextDouble() - 0.5f) * 0.5f;         // eğim
                float w0 = 0.012f + (float)rnd.NextDouble() * 0.018f;         // kök genişliği
                float shade = 0.7f + (float)rnd.NextDouble() * 0.3f;
                for (int y = 0; y < size; y++)
                {
                    float t = y / (float)size;
                    if (t > h) break;
                    float k = t / h;
                    float cx = x0 + lean * k * k;                             // kavisli
                    float w = w0 * (1f - k);                                  // sivri uç
                    int xa = Mathf.FloorToInt((cx - w) * size), xb = Mathf.CeilToInt((cx + w) * size);
                    for (int x = xa; x <= xb; x++)
                    {
                        if (x < 0 || x >= size) continue;
                        float v = Mathf.Lerp(0.45f, 1f, k) * shade;           // dipte koyu, uçta açık
                        byte c = (byte)(Mathf.Clamp01(v) * 255f);
                        px[y * size + x] = new Color32(c, c, c, 255);
                    }
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Parçacık dokusu: yumuşak, kenarları gürültüyle bozulmuş yuvarlak leke (alev ve duman için).</summary>
        public static Texture2D Soft(int size = 128)
        {
            string path = $"{Folder}/Doku_Parcacik.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Sis", "Textures");
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float n = Mathf.PerlinNoise(x * 0.09f + 3f, y * 0.09f + 7f) * 0.35f + Mathf.PerlinNoise(x * 0.2f, y * 0.2f) * 0.15f;
                    float a = Mathf.Clamp01(1f - d * (1.05f + n));
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---- tekrar eden (dikişsiz) gürültü ----

        static float N(float u, float v, float freq, float ox, float oy)
        {
            // 4 kopyanın karışımı → u ve v'de 1 periyotla tekrar eder
            float a = Mathf.PerlinNoise(u * freq + ox, v * freq + oy);
            float b = Mathf.PerlinNoise((u - 1f) * freq + ox, v * freq + oy);
            float c = Mathf.PerlinNoise(u * freq + ox, (v - 1f) * freq + oy);
            float d = Mathf.PerlinNoise((u - 1f) * freq + ox, (v - 1f) * freq + oy);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        static float Fbm(float u, float v, float freq, int oct, float seed)
        {
            float s = 0f, amp = 0.5f, f = freq;
            for (int i = 0; i < oct; i++) { s += amp * N(u, v, f, seed + i * 13.1f, seed * 0.7f + i * 7.3f); amp *= 0.5f; f *= 2f; }
            return s;
        }

        static float Grain(System.Random r, float amt) => ((float)r.NextDouble() - 0.5f) * amt;

        static float Ground(float u, float v, System.Random r)
        {
            float big = Fbm(u, v, 4f, 4, 3f);           // toprak lekeleri
            float small = Fbm(u, v, 24f, 2, 9f);        // ince doku
            float pebble = N(u, v, 40f, 21f, 4f) > 0.68f ? -0.12f : 0f; // çakıl / topak gölgeleri
            return 0.62f + big * 0.36f + small * 0.14f + pebble + Grain(r, 0.06f);
        }

        static float Bark(float u, float v, System.Random r)
        {
            // dikey çatlaklar
            float streak = N(u, v * 0.15f, 18f, 5f, 2f);
            float crack = Mathf.Abs(streak - 0.5f) < 0.05f ? -0.25f : 0f;
            return 0.62f + Fbm(u, v, 6f, 3, 1f) * 0.3f + crack + Grain(r, 0.05f);
        }

        static float Needles(float u, float v, System.Random r)
        {
            float clumps = Fbm(u, v, 8f, 3, 4f);
            float dots = N(u, v, 60f, 3f, 8f) > 0.6f ? 0.12f : 0f;
            return 0.55f + clumps * 0.4f + dots + Grain(r, 0.08f);
        }

        static float RockPat(float u, float v, System.Random r)
        {
            float f = Fbm(u, v, 5f, 5, 7f);
            float vein = Mathf.Abs(N(u, v, 9f, 2f, 15f) - 0.5f) < 0.03f ? -0.18f : 0f;
            return 0.58f + f * 0.4f + vein + Grain(r, 0.07f);
        }

        static float AsphaltPat(float u, float v, System.Random r)
        {
            return 0.7f + Fbm(u, v, 6f, 3, 12f) * 0.15f + Grain(r, 0.18f);
        }
    }
}
