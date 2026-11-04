using System.Collections.Generic;
using UnityEngine;
using Sis.Core;
using Sis.Ground;

namespace Sis.World
{
    /// <summary>
    /// Oyun başında araziye ot öbekleri dağıtır. Her öbek çapraz iki dörtgen (şeffaf ot dokusu).
    /// Performans için 16 m'lik bölgelerde tek mesh'e birleştirilir; gölge düşürmez.
    /// Orman ve çamurda yeşil, kumda kuru sarı ot; asfalt ve karda yok.
    /// </summary>
    public class GrassField : MonoBehaviour
    {
        public Material greenMat;
        public Material dryMat;
        [Header("Hazır ot modelleri (boşsa çapraz dörtgen otlar)")]
        public GameObject[] greenPrefabs;
        public GameObject[] dryPrefabs;
        [Tooltip("Bu yüksekliğin altına ot koyma (çamur suyu).")]
        public float waterLevel = -999f;
        [Tooltip("Hazır modellerde yoğunluk çarpanı.")]
        public float prefabDensityMul = 0.8f;
        public int seed = 3;
        [Tooltip("Orman toprağında 1 m² başına öbek.")]
        public float forestDensity = 0.55f;
        public float mudDensity = 0.3f;
        public float sandDensity = 0.12f;
        public float roadClearance = 5.2f;
        public float region = 16f;

        class Batch
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Color32> c = new List<Color32>();
            public readonly List<int> t = new List<int>();
        }

        void Start()
        {
            var ground = DeformableGround.Instance;
            if (ground == null) return;
            var rnd = new System.Random(seed);
            float size = ground.Size, org = ground.Origin;
            int nr = Mathf.CeilToInt(size / region);
            var green = new Dictionary<int, Batch>();
            var dry = new Dictionary<int, Batch>();
            bool usePrefabs = greenPrefabs != null && greenPrefabs.Length > 0;
            // hazır model modu: (model, bölge) başına birleştirilecek örnekler
            var parts = new Dictionary<(GameObject, int), List<CombineInstance>>();

            // yoğunluk noktaları: her 1 m²'ye bir deneme, zemin türüne göre olasılık
            for (float z = org + 1f; z < org + size - 1f; z += 1f)
                for (float x = org + 1f; x < org + size - 1f; x += 1f)
                {
                    float px = x + (float)rnd.NextDouble(), pz = z + (float)rnd.NextDouble();
                    if (Mathf.Min(Mathf.Abs(px), Mathf.Abs(pz)) < roadClearance) continue;
                    var s = ground.SurfaceAt(px, pz);
                    float dens = s switch
                    {
                        SurfaceKind.Orman => forestDensity,
                        SurfaceKind.Camur => mudDensity,
                        SurfaceKind.Kum => sandDensity,
                        _ => 0f,
                    };
                    // kümelenme: gürültüyle seyrek/yoğun lekeler
                    dens *= Mathf.Clamp01(Mathf.PerlinNoise(px * 0.08f + 40f, pz * 0.08f + 9f) * 1.8f - 0.25f);
                    if (usePrefabs) dens *= prefabDensityMul;
                    if (rnd.NextDouble() > dens) continue;
                    float gy = ground.Height(px, pz);
                    if (gy < waterLevel + 0.04f) continue;

                    if (usePrefabs)
                    {
                        var arr = s == SurfaceKind.Kum && dryPrefabs != null && dryPrefabs.Length > 0 ? dryPrefabs : greenPrefabs;
                        var pf = arr[rnd.Next(arr.Length)];
                        int rk = Mathf.FloorToInt((px - org) / region) + Mathf.FloorToInt((pz - org) / region) * nr;
                        if (!parts.TryGetValue((pf, rk), out var list)) parts[(pf, rk)] = list = new List<CombineInstance>();
                        float sc = 0.8f + (float)rnd.NextDouble() * 0.5f;
                        var m = Matrix4x4.TRS(new Vector3(px, gy - 0.02f, pz), Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f), Vector3.one * sc);
                        foreach (var mf in pf.GetComponentsInChildren<MeshFilter>())
                        {
                            if (mf.sharedMesh == null) continue;
                            var local = pf.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                            list.Add(new CombineInstance { mesh = mf.sharedMesh, transform = m * local });
                        }
                        continue;
                    }

                    int key = Mathf.FloorToInt((px - org) / region) + Mathf.FloorToInt((pz - org) / region) * nr;
                    var dict = s == SurfaceKind.Kum ? dry : green;
                    if (!dict.TryGetValue(key, out var b)) dict[key] = b = new Batch();
                    float h = (s == SurfaceKind.Kum ? 0.35f : 0.5f) + (float)rnd.NextDouble() * 0.45f;
                    float w = h * (1.1f + (float)rnd.NextDouble() * 0.5f);
                    float yaw = (float)rnd.NextDouble() * Mathf.PI;
                    byte tint = (byte)(200 + rnd.Next(55));
                    AddClump(b, new Vector3(px, ground.Height(px, pz) - 0.03f, pz), w, h, yaw, tint);
                }

            if (usePrefabs) { BuildPrefabs(parts); return; }
            Build(green, greenMat, "Ot");
            Build(dry, dryMat, "Kuru ot");
        }

        void BuildPrefabs(Dictionary<(GameObject, int), List<CombineInstance>> parts)
        {
            foreach (var kv in parts)
            {
                var pf = kv.Key.Item1;
                var src = pf.GetComponentInChildren<MeshRenderer>();
                if (src == null || kv.Value.Count == 0) continue;
                var mesh = new Mesh { name = pf.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                var go = new GameObject($"{pf.name} {kv.Key.Item2}");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = src.sharedMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static void AddClump(Batch b, Vector3 p, float w, float h, float yaw, byte tint)
        {
            for (int q = 0; q < 2; q++)
            {
                float a = yaw + q * Mathf.PI * 0.5f;
                Vector3 r = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (w * 0.5f);
                int i0 = b.v.Count;
                b.v.Add(p - r); b.v.Add(p + r); b.v.Add(p + r + Vector3.up * h); b.v.Add(p - r + Vector3.up * h);
                b.uv.Add(new Vector2(0, 0)); b.uv.Add(new Vector2(1, 0)); b.uv.Add(new Vector2(1, 1)); b.uv.Add(new Vector2(0, 1));
                for (int k = 0; k < 4; k++) { b.n.Add(Vector3.up); b.c.Add(new Color32(tint, tint, tint, 255)); }
                b.t.Add(i0); b.t.Add(i0 + 2); b.t.Add(i0 + 1);
                b.t.Add(i0); b.t.Add(i0 + 3); b.t.Add(i0 + 2);
            }
        }

        void Build(Dictionary<int, Batch> batches, Material mat, string name)
        {
            foreach (var kv in batches)
            {
                var b = kv.Value;
                var mesh = new Mesh { name = name };
                if (b.v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(b.v);
                mesh.SetNormals(b.n);
                mesh.SetUVs(0, b.uv);
                mesh.SetColors(b.c);
                mesh.SetTriangles(b.t, 0);
                mesh.RecalculateBounds();
                var go = new GameObject($"{name} {kv.Key}");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
