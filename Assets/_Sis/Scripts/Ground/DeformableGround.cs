using System.Collections.Generic;
using UnityEngine;
using Sis.Core;

namespace Sis.Ground
{
    /// <summary>
    /// Şekli değişebilen arazi. Tarayıcı demosundaki ızgara zeminin Unity hali.
    ///
    /// - Arazi kare hücrelerden oluşan bir ızgara; her köşede taban yüksekliği (hb), iz/kabarma (d),
    ///   aşınma (wear) ve zemin türü (surf) tutulur.
    /// - Görüntü parçalara (chunk) bölünmüş mesh'lerden oluşur; sadece değişen parçalar yenilenir.
    /// - Araçlar zemini fizikte doğrudan bu ızgaradan okur (Height / BaseHeight / WheelNormal);
    ///   MeshCollider'lar sadece gövde çarpışması için, arada bir güncellenir.
    /// - Stamp(): tekerin bastığı yere iz açar, kenarlara toprak kabartır.
    /// </summary>
    public class DeformableGround : MonoBehaviour
    {
        public static DeformableGround Instance { get; private set; }

        [Header("Izgara")]
        [Tooltip("Bir kenardaki hücre sayısı.")]
        public int cells = 640;
        [Tooltip("Hücre boyu (m). 640 × 0.2 = 128 m.")]
        public float cellSize = 0.2f;
        [Tooltip("Bir parçanın (chunk) bir kenarındaki hücre sayısı.")]
        public int chunkCells = 64;
        public Material material;
        [Tooltip("Doku tekrarı: 1 / metre. 0.25 → doku her 4 m'de bir tekrar eder.")]
        public float uvScale = 0.25f;

        [Header("Şekil")]
        [Tooltip("Asfalt yolların yarı genişliği (m).")]
        public float roadHalfWidth = 4.5f;
        [Tooltip("Yol dışındaki engebe yüksekliği (m).")]
        public float bumpAmplitude = 0.35f;
        public float bumpScale = 0.045f;

        [Header("İz")]
        [Tooltip("İz derinliğini toptan ölçekler (demodaki 'yumuşaklık' ayarı).")]
        [Range(0.3f, 1.6f)] public float softness = 1f;
        [Tooltip("Gövde çarpışma mesh'inin en sık güncellenme aralığı (sn).")]
        public float colliderRefresh = 0.4f;

        public float Origin => org;
        public float Size => cells * cellSize;

        int nv;
        float org;
        float[] hb, d, wear;
        byte[] surf;
        Vector4[] blend; // köşe başına doku ağırlıkları (çamur, kar, kum, orman); kalan = yol
        Chunk[] chunks;
        int nChunk;
        readonly HashSet<Collider> chunkColliders = new HashSet<Collider>();

        class Chunk
        {
            public int i0, j0;
            public Mesh mesh;
            public MeshCollider col;
            public Vector3[] verts, normals;
            public Color32[] colors;
            public bool dirty, colDirty;
            public float lastCol;
        }

        // ---------------- Kurulum ----------------

        void Awake()
        {
            Instance = this;
            nv = cells + 1;
            org = -cells * cellSize * 0.5f;
            hb = new float[nv * nv];
            d = new float[nv * nv];
            wear = new float[nv * nv];
            surf = new byte[nv * nv];

            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nv; i++)
                {
                    float x = org + i * cellSize, z = org + j * cellSize;
                    int g = j * nv + i;
                    surf[g] = (byte)KindAt(x, z);
                    hb[g] = BaseShape(x, z, (SurfaceKind)surf[g]);
                }

            BuildBlend();
            BuildChunks();
        }

        /// <summary>Doku geçişleri: sınırları gürültüyle bük, sonra 5×5 komşulukta ortala (yumuşak, doğal kenar).</summary>
        void BuildBlend()
        {
            var kw = new byte[nv * nv];
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nv; i++)
                {
                    float x = org + i * cellSize, z = org + j * cellSize;
                    float wx = (Mathf.PerlinNoise(x * 0.35f + 3.1f, z * 0.35f + 8.4f) - 0.5f) * 1.8f;
                    float wz = (Mathf.PerlinNoise(x * 0.35f + 41.7f, z * 0.35f + 19.2f) - 0.5f) * 1.8f;
                    kw[j * nv + i] = (byte)KindAt(x + wx, z + wz);
                }
            blend = new Vector4[nv * nv];
            const int R = 2;
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nv; i++)
                {
                    Vector4 acc = Vector4.zero; int n = 0;
                    for (int dj = -R; dj <= R; dj++)
                    {
                        int J = Mathf.Clamp(j + dj, 0, nv - 1);
                        for (int di = -R; di <= R; di++)
                        {
                            int I = Mathf.Clamp(i + di, 0, nv - 1);
                            switch ((SurfaceKind)kw[J * nv + I])
                            {
                                case SurfaceKind.Camur: acc.x += 1f; break;
                                case SurfaceKind.Kar: acc.y += 1f; break;
                                case SurfaceKind.Kum: acc.z += 1f; break;
                                case SurfaceKind.Orman: acc.w += 1f; break;
                            }
                            n++;
                        }
                    }
                    blend[j * nv + i] = acc / n;
                }
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Test haritası: artı şeklinde asfalt yol, dört köşede dört zemin.</summary>
        SurfaceKind KindAt(float x, float z)
        {
            if (Mathf.Abs(x) < roadHalfWidth || Mathf.Abs(z) < roadHalfWidth) return SurfaceKind.Asfalt;
            if (x > 0 && z > 0) return SurfaceKind.Camur;
            if (x < 0 && z > 0) return SurfaceKind.Kar;
            if (x < 0 && z < 0) return SurfaceKind.Kum;
            return SurfaceKind.Orman;
        }

        float BaseShape(float x, float z, SurfaceKind k)
        {
            // Yoldan uzaklaştıkça engebe artar; harita kenarına doğru sıfıra iner (dış zeminle hizalı).
            float fromRoad = Mathf.Min(Mathf.Abs(x), Mathf.Abs(z)) - roadHalfWidth;
            float w = Smooth(0f, 8f, fromRoad);
            float half = cells * cellSize * 0.5f;
            float toEdge = half - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            w *= Smooth(0f, 10f, toEdge);
            float n = Mathf.PerlinNoise(x * bumpScale + 31.7f, z * bumpScale + 12.3f) - 0.5f;
            float n2 = Mathf.PerlinNoise(x * bumpScale * 3.1f + 5f, z * bumpScale * 3.1f + 77f) - 0.5f;
            float amp = k == SurfaceKind.Orman ? bumpAmplitude * 1.4f : k == SurfaceKind.Camur ? bumpAmplitude * 0.6f : bumpAmplitude;
            float dip = k == SurfaceKind.Camur ? -0.12f : 0f; // çamur hafif çukurda
            return w * (amp * (n * 1.6f + n2 * 0.5f) + dip);
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        void BuildChunks()
        {
            nChunk = Mathf.CeilToInt(cells / (float)chunkCells);
            chunks = new Chunk[nChunk * nChunk];
            for (int cy = 0; cy < nChunk; cy++)
                for (int cx = 0; cx < nChunk; cx++)
                {
                    var c = new Chunk { i0 = cx * chunkCells, j0 = cy * chunkCells };
                    int w = Mathf.Min(chunkCells, cells - c.i0) + 1;
                    int h = Mathf.Min(chunkCells, cells - c.j0) + 1;
                    c.verts = new Vector3[w * h];
                    c.normals = new Vector3[w * h];
                    c.colors = new Color32[w * h];
                    var tris = new int[(w - 1) * (h - 1) * 6];
                    int t = 0;
                    for (int j = 0; j < h - 1; j++)
                        for (int i = 0; i < w - 1; i++)
                        {
                            int a = j * w + i;
                            tris[t++] = a; tris[t++] = a + w; tris[t++] = a + 1;
                            tris[t++] = a + 1; tris[t++] = a + w; tris[t++] = a + w + 1;
                        }

                    var go = new GameObject($"Parça {cx},{cy}");
                    go.transform.SetParent(transform, false);
                    go.layer = gameObject.layer;
                    c.mesh = new Mesh { name = go.name };
                    c.mesh.MarkDynamic();
                    FillChunk(c, w, h);
                    var uv = new Vector2[w * h];
                    var uv1 = new Vector4[w * h];
                    for (int j = 0; j < h; j++)
                        for (int i = 0; i < w; i++)
                        {
                            uv[j * w + i] = new Vector2((c.i0 + i) * cellSize * uvScale, (c.j0 + j) * cellSize * uvScale);
                            uv1[j * w + i] = blend[(c.j0 + j) * nv + c.i0 + i];
                        }
                    c.mesh.vertices = c.verts;
                    c.mesh.uv = uv;
                    c.mesh.SetUVs(1, uv1);
                    c.mesh.triangles = tris;
                    c.mesh.normals = c.normals;
                    c.mesh.colors32 = c.colors;
                    c.mesh.RecalculateBounds();
                    go.AddComponent<MeshFilter>().sharedMesh = c.mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = material;
                    c.col = go.AddComponent<MeshCollider>();
                    c.col.sharedMesh = c.mesh;
                    chunkColliders.Add(c.col);
                    chunks[cy * nChunk + cx] = c;
                }
        }

        void FillChunk(Chunk c, int w, int h)
        {
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    int I = c.i0 + i, J = c.j0 + j;
                    int g = J * nv + I;
                    float y = hb[g] + d[g];
                    int k = j * w + i;
                    c.verts[k] = new Vector3(org + I * cellSize, y, org + J * cellSize);

                    float hl = H(Mathf.Max(I - 1, 0), J), hr = H(Mathf.Min(I + 1, cells), J);
                    float hd = H(I, Mathf.Max(J - 1, 0)), hu = H(I, Mathf.Min(J + 1, cells));
                    c.normals[k] = new Vector3(-(hr - hl) / (2f * cellSize), 1f, -(hu - hd) / (2f * cellSize)).normalized;

                    c.colors[k] = ColorAt(g);
                }
        }

        float H(int i, int j) { int g = j * nv + i; return hb[g] + d[g]; }

        /// <summary>
        /// Köşe rengi: rgb = doku üstüne çarpan (×0.5 kodlu; shader ×2 yapar), alfa = ıslaklık.
        /// Asıl renk artık dokulardan geliyor; burası sadece izi koyulaştırır, kabarmayı açar.
        /// </summary>
        Color32 ColorAt(int g)
        {
            var k = (SurfaceKind)surf[g];
            float depth = Mathf.Max(0f, -d[g]);
            float bermH = Mathf.Max(0f, d[g]);
            Color c;
            float wet;
            switch (k)
            {
                case SurfaceKind.Kar:
                    // karda iz: grimsi mavi, sıkışmış kar biraz parlar
                    c = Color.Lerp(Color.white, new Color(0.72f, 0.76f, 0.86f), Mathf.Clamp01(depth * 4f + wear[g] * 0.5f));
                    wet = 0.1f + Mathf.Clamp01(depth * 2.5f) * 0.45f;
                    break;
                case SurfaceKind.Asfalt:
                    c = Color.white * (1f - wear[g] * 0.3f); // lastik izi
                    wet = 0.05f;
                    break;
                case SurfaceKind.Camur:
                    c = Color.white * (1f - Mathf.Clamp01(depth * 1.4f) * 0.3f - wear[g] * 0.1f + bermH * 0.35f);
                    wet = Mathf.Clamp01(0.3f + depth * 2.2f + wear[g] * 0.3f - bermH * 1.5f);
                    break;
                case SurfaceKind.Kum:
                    c = Color.white * (1f - Mathf.Clamp01(depth * 1.6f) * 0.25f + bermH * 0.2f);
                    wet = Mathf.Clamp01(depth * 0.8f);
                    break;
                default: // orman toprağı
                    c = Color.white * (1f - Mathf.Clamp01(depth * 2f) * 0.35f - wear[g] * 0.15f);
                    wet = Mathf.Clamp01(0.05f + depth * 3f);
                    break;
            }
            c *= 0.5f;
            c.a = wet;
            return c;
        }

        // ---------------- Sorgular (araç fiziği bunları kullanır) ----------------

        public bool Contains(float x, float z)
        {
            float s = cells * cellSize;
            return x > org && z > org && x < org + s && z < org + s;
        }

        public bool IsChunkCollider(Collider c) => chunkColliders.Contains(c);

        /// <summary>İzler dahil zemin yüksekliği (çift doğrusal).</summary>
        public float Height(float x, float z) => Sample(x, z, true);

        /// <summary>İzler hariç taban yüksekliği.</summary>
        public float BaseHeight(float x, float z) => Sample(x, z, false);

        float Sample(float x, float z, bool withDef)
        {
            float fx = Mathf.Clamp((x - org) / cellSize, 0f, cells - 1e-3f);
            float fz = Mathf.Clamp((z - org) / cellSize, 0f, cells - 1e-3f);
            int i = (int)fx, j = (int)fz;
            float u = fx - i, v = fz - j;
            int g = j * nv + i;
            float a = hb[g], b = hb[g + 1], c = hb[g + nv], e = hb[g + nv + 1];
            if (withDef) { a += d[g]; b += d[g + 1]; c += d[g + nv]; e += d[g + nv + 1]; }
            return a + (b - a) * u + (c - a) * v + (a - b - c + e) * u * v;
        }

        int Nearest(float x, float z)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt((x - org) / cellSize), 0, cells);
            int j = Mathf.Clamp(Mathf.RoundToInt((z - org) / cellSize), 0, cells);
            return j * nv + i;
        }

        public SurfaceKind SurfaceAt(float x, float z) => (SurfaceKind)surf[Nearest(x, z)];

        /// <summary>O noktadaki iz derinliği (çukur negatif).</summary>
        public float DeformAt(float x, float z) => d[Nearest(x, z)];

        /// <summary>
        /// Teker için zemin normali: tabanın eğimi + izin yanal eğimi (iz duvarları aracı izin içinde tutar).
        /// İzin ileri-geri eğimi kullanılmaz; yoksa teker kendi izine takılır.
        /// </summary>
        public Vector3 WheelNormal(float x, float z, Vector3 right)
        {
            const float e = 0.3f;
            float gx = (BaseHeight(x + e, z) - BaseHeight(x - e, z)) / (2f * e);
            float gz = (BaseHeight(x, z + e) - BaseHeight(x, z - e)) / (2f * e);
            Vector2 r = new Vector2(right.x, right.z);
            if (r.sqrMagnitude < 1e-6f) r = Vector2.right; else r.Normalize();
            const float el = 0.22f;
            float lat = (DefLin(x + r.x * el, z + r.y * el) - DefLin(x - r.x * el, z - r.y * el)) / (2f * el);
            return new Vector3(-(gx + lat * r.x), 1f, -(gz + lat * r.y)).normalized;
        }

        float DefLin(float x, float z) => Height(x, z) - BaseHeight(x, z);

        // ---------------- İz açma ----------------

        /// <summary>
        /// (x, z) noktasına yarı genişliği hw olan bir iz basar. depth: hedef derinlik (pozitif m).
        /// Kazılan toprak berm oranında kenarlara kabarır. Sadece aynı zemin türündeki hücreleri etkiler.
        /// </summary>
        public void Stamp(float x, float z, float depth, float hw, float berm, float wearAdd, SurfaceKind kind)
        {
            int R = Mathf.CeilToInt((hw + 0.45f) / cellSize);
            int i0 = Mathf.RoundToInt((x - org) / cellSize), j0 = Mathf.RoundToInt((z - org) / cellSize);
            float moved = 0f;
            ringCount = 0;
            byte kb = (byte)kind;
            for (int dj = -R; dj <= R; dj++)
                for (int di = -R; di <= R; di++)
                {
                    int I = i0 + di, J = j0 + dj;
                    if (I < 1 || J < 1 || I >= cells || J >= cells) continue;
                    int g = J * nv + I;
                    byte s = surf[g];
                    if (s != kb && !(kind == SurfaceKind.Orman && s != (byte)SurfaceKind.Asfalt)) continue;
                    float px = org + I * cellSize - x, pz = org + J * cellSize - z;
                    float dist = Mathf.Sqrt(px * px + pz * pz);
                    if (dist < hw)
                    {
                        float f = 1f - (dist / hw) * (dist / hw) * 0.55f;
                        float t = -depth * f;
                        if (d[g] > t) { moved += d[g] - t; d[g] = t; MarkDirty(I, J); }
                        if (wearAdd > 0f) { wear[g] = Mathf.Min(1f, wear[g] + wearAdd); MarkDirty(I, J); }
                    }
                    else if (dist < hw + 0.42f && berm > 0f && ringCount < ring.Length)
                    {
                        ring[ringCount] = g; ringI[ringCount] = I; ringJ[ringCount] = J; ringD[ringCount] = dist;
                        ringCount++;
                    }
                }

            if (moved > 0f && ringCount > 0)
            {
                float add = moved * berm / ringCount * 1.6f;
                float cap = depth * 0.55f + 0.02f;
                for (int k = 0; k < ringCount; k++)
                {
                    int g = ring[k];
                    if (d[g] <= -0.03f) continue; // başka bir izin içi
                    float f = 1f - Mathf.Abs(ringD[k] - hw - 0.2f) / 0.25f;
                    d[g] = Mathf.Min(d[g] + add * Mathf.Max(0f, f), cap);
                    MarkDirty(ringI[k], ringJ[k]);
                }
            }
        }

        // halka için önceden ayrılmış diziler (her damgada çöp üretmesin)
        readonly int[] ring = new int[512], ringI = new int[512], ringJ = new int[512];
        readonly float[] ringD = new float[512];
        int ringCount;

        void MarkDirty(int I, int J)
        {
            int cx = Mathf.Min(nChunk - 1, I / chunkCells), cy = Mathf.Min(nChunk - 1, J / chunkCells);
            Dirty(cx, cy);
            // parça sınırındaki köşeler iki parçada da var; normaller için komşuyu da yenile
            if (I % chunkCells <= 1 && cx > 0) Dirty(cx - 1, cy);
            if (J % chunkCells <= 1 && cy > 0) Dirty(cx, cy - 1);
            if (I % chunkCells >= chunkCells - 1 && cx < nChunk - 1) Dirty(cx + 1, cy);
            if (J % chunkCells >= chunkCells - 1 && cy < nChunk - 1) Dirty(cx, cy + 1);
        }

        void Dirty(int cx, int cy)
        {
            var c = chunks[cy * nChunk + cx];
            c.dirty = true; c.colDirty = true;
        }

        /// <summary>Bütün izleri siler (test için).</summary>
        public void ClearTracks()
        {
            System.Array.Clear(d, 0, d.Length);
            System.Array.Clear(wear, 0, wear.Length);
            foreach (var c in chunks) { c.dirty = true; c.colDirty = true; }
        }

        // ---------------- Görüntü güncelleme ----------------

        void LateUpdate()
        {
            if (chunks == null) return; // Play sırasında kod yeniden derlendi; sahneyi yeniden başlatmak gerekir
            float now = Time.time;
            foreach (var c in chunks)
            {
                if (c.dirty)
                {
                    int w = Mathf.Min(chunkCells, cells - c.i0) + 1;
                    int h = Mathf.Min(chunkCells, cells - c.j0) + 1;
                    FillChunk(c, w, h);
                    c.mesh.vertices = c.verts;
                    c.mesh.normals = c.normals;
                    c.mesh.colors32 = c.colors;
                    c.mesh.RecalculateBounds();
                    c.dirty = false;
                }
                if (c.colDirty && now - c.lastCol > colliderRefresh)
                {
                    c.col.sharedMesh = null;
                    c.col.sharedMesh = c.mesh;
                    c.colDirty = false;
                    c.lastCol = now;
                }
            }
        }
    }
}
