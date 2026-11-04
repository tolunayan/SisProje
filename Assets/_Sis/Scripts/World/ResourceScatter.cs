using System.Collections.Generic;
using UnityEngine;
using Sis.Core;
using Sis.Ground;

namespace Sis.World
{
    /// <summary>
    /// Oyun başında araziye ağaç ve kaya dağıtır; kütük, taş ve kütük kalıntısı üretir.
    /// Ağaçlar çoğunlukla ormanda, biraz karda ve çamurda; yollara ve başlangıç noktasına yakın yere konmaz.
    /// </summary>
    public class ResourceScatter : MonoBehaviour
    {
        public static ResourceScatter Instance { get; private set; }

        [Header("Dağılım")]
        public int seed = 77;
        public int tries = 9000;
        public int maxTrees = 260;
        public int maxRocks = 70;
        [Tooltip("Yol kenarından bu kadar uzak dur (m).")]
        public float roadClearance = 7.5f;
        [Tooltip("Başlangıç noktasının etrafını boş bırak (m).")]
        public float spawnClearance = 14f;

        [Header("Hazır modeller (boşsa kodla üretilmiş şekiller kullanılır)")]
        public GameObject[] treePrefabs;
        [Tooltip("Karlı bölge ağaçları (boşsa treePrefabs).")]
        public GameObject[] snowTreePrefabs;
        public GameObject[] rockPrefabs;

        [Header("Malzemeler")]
        public Material trunkMat;
        public Material crownMat;
        public Material snowCrownMat;
        public Material rockMat;
        public Material logMat;
        public Material stoneMat;
        public Material chipWoodMat;
        public Material chipStoneMat;
        public Material leafMat;
        [Header("Üretim")]
        public Material fireMat;
        public Material smokeMat;
        public Material plankMat;
        public Material ghostMat;
        public Material ghostBadMat;

        /// <summary>Yere çarpma (ağaç devrilmesi, kaya parçalanması) olayı; kamera sarsıntısı için.</summary>
        public System.Action<Vector3, float> Impact;

        DeformableGround ground;
        readonly List<Vector3> placed = new List<Vector3>();

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            ground = DeformableGround.Instance;
            if (ground == null) return;
            var rnd = new System.Random(seed);
            float half = ground.Size * 0.5f - 4f;
            int trees = 0, rocks = 0;

            for (int t = 0; t < tries && (trees < maxTrees || rocks < maxRocks); t++)
            {
                float x = ((float)rnd.NextDouble() * 2f - 1f) * half;
                float z = ((float)rnd.NextDouble() * 2f - 1f) * half;
                if (Mathf.Min(Mathf.Abs(x), Mathf.Abs(z)) < roadClearance) continue;
                if (x * x + z * z < spawnClearance * spawnClearance) continue;
                if (NearTestPoint(x, z)) continue;
                var s = ground.SurfaceAt(x, z);
                if (s == SurfaceKind.Asfalt) continue;

                bool wantRock = rnd.NextDouble() < (s == SurfaceKind.Kum ? 0.55 : 0.18);
                if (wantRock)
                {
                    if (rocks >= maxRocks || !Free(x, z, 3f)) continue;
                    float size = 0.7f + (float)rnd.NextDouble() * 0.9f;
                    MakeRock(new Vector3(x, 0f, z), size, (float)rnd.NextDouble() * 360f);
                    rocks++;
                }
                else
                {
                    double p = s switch
                    {
                        SurfaceKind.Orman => 0.95,
                        SurfaceKind.Kar => 0.45,
                        SurfaceKind.Camur => 0.2,
                        _ => 0.06,
                    };
                    if (rnd.NextDouble() > p || trees >= maxTrees || !Free(x, z, 3.2f)) continue;
                    float h = 6f + (float)rnd.NextDouble() * 4f;
                    MakeTree(new Vector3(x, 0f, z), h, (float)rnd.NextDouble() * 360f, s == SurfaceKind.Kar);
                    trees++;
                }
            }
        }

        // test ışınlama noktaları (1–5 tuşları) boş kalsın
        static readonly Vector2[] testPoints = { new(12f, 30f), new(-12f, 30f), new(-12f, -30f), new(12f, -30f) };
        static bool NearTestPoint(float x, float z)
        {
            foreach (var p in testPoints)
                if ((p.x - x) * (p.x - x) + (p.y - z) * (p.y - z) < 12f * 12f) return true;
            return false;
        }

        bool Free(float x, float z, float r)
        {
            foreach (var p in placed)
                if ((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) < r * r) return false;
            placed.Add(new Vector3(x, 0f, z));
            return true;
        }

        float GroundY(float x, float z) => ground != null && ground.Contains(x, z) ? ground.Height(x, z) : 0f;

        // ---------------- Yapıcılar ----------------

        static GameObject Pick(GameObject[] a) => a != null && a.Length > 0 ? a[Random.Range(0, a.Length)] : null;

        /// <summary>Hazır modeli sarmalayıcı altına koyar; sarmalayıcı Harvestable'ın sallayıp devirdiği "görsel" olur.</summary>
        static Transform PlaceModel(GameObject prefab, Transform parent, float yaw, float scale, out Bounds b)
        {
            var vis = new GameObject("Görsel").transform;
            vis.SetParent(parent, false);
            var inst = Instantiate(prefab, vis);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            inst.transform.localScale = Vector3.one * scale;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Destroy(c);
            b = new Bounds(parent.position, Vector3.zero);
            bool first = true;
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            return vis;
        }

        void MakeTree(Vector3 p, float h, float yaw, bool snowy)
        {
            var prefab = Pick(snowy && snowTreePrefabs != null && snowTreePrefabs.Length > 0 ? snowTreePrefabs : treePrefabs);
            if (prefab != null) { MakeTreeModel(prefab, p, yaw); return; }
            p.y = GroundY(p.x, p.z) - 0.05f;
            var root = new GameObject("Ağaç");
            root.transform.SetParent(transform, false);
            // her ağaç biraz farklı: hafif eğim, taç genişliği, renk tonu
            float tiltX = Random.Range(-3f, 3f), tiltZ = Random.Range(-3f, 3f);
            root.transform.SetPositionAndRotation(p, Quaternion.Euler(tiltX, yaw, tiltZ));

            var vis = new GameObject("Görsel").transform;
            vis.SetParent(root.transform, false);

            float tr = 0.17f + h * 0.012f;
            float wide = Random.Range(0.85f, 1.2f);
            var trunk = Prim(PrimitiveType.Cylinder, vis, "Gövde", trunkMat, new Vector3(0f, h * 0.3f, 0f), new Vector3(tr * 2f, h * 0.3f, tr * 2f));
            var cm = snowy ? snowCrownMat : crownMat;
            int tiers = h > 8.5f ? 4 : 3;
            var mpb = new MaterialPropertyBlock();
            Color baseC = cm.HasProperty("_BaseColor") ? cm.GetColor("_BaseColor") : Color.white;
            Color tint = snowy ? baseC * Random.Range(0.92f, 1.06f)
                               : new Color(baseC.r * Random.Range(0.8f, 1.25f), baseC.g * Random.Range(0.85f, 1.15f), baseC.b * Random.Range(0.8f, 1.1f));
            tint.a = 1f;
            mpb.SetColor("_BaseColor", tint);
            for (int i = 0; i < tiers; i++)
            {
                float t = i / (float)(tiers - 1);
                float y = h * Mathf.Lerp(0.2f, 0.66f, t);
                float ch = h * Mathf.Lerp(0.42f, 0.36f, t);
                float r = Mathf.Lerp(1.6f + h * 0.05f, 0.75f + h * 0.02f, t) * wide;
                Cone(vis, $"Taç {i + 1}", cm, y, ch, r).SetPropertyBlock(mpb);
            }
            var tmpb = new MaterialPropertyBlock();
            Color tb = trunkMat.HasProperty("_BaseColor") ? trunkMat.GetColor("_BaseColor") : Color.white;
            tmpb.SetColor("_BaseColor", tb * Random.Range(0.8f, 1.15f));
            trunk.GetComponent<Renderer>().SetPropertyBlock(tmpb);

            var col = root.AddComponent<CapsuleCollider>();
            col.radius = tr + 0.08f;
            col.height = 3.2f;
            col.center = new Vector3(0f, 1.6f, 0f);

            var hv = root.AddComponent<Harvestable>();
            hv.kind = HarvestKind.Agac;
            hv.maxHp = 7f;
            hv.yield = 3;
            hv.height = h;
            hv.visual = vis;
        }

        void MakeTreeModel(GameObject prefab, Vector3 p, float yaw)
        {
            p.y = GroundY(p.x, p.z) - 0.08f;
            var root = new GameObject("Ağaç");
            root.transform.SetParent(transform, false);
            root.transform.position = p;
            var vis = PlaceModel(prefab, root.transform, yaw, Random.Range(0.75f, 1.15f), out var b);
            float h = Mathf.Max(3f, b.max.y - p.y);

            var col = root.AddComponent<CapsuleCollider>();
            col.radius = Mathf.Clamp(h * 0.025f, 0.2f, 0.45f);
            col.height = 3.2f;
            col.center = new Vector3(0f, 1.6f, 0f);

            var hv = root.AddComponent<Harvestable>();
            hv.kind = HarvestKind.Agac;
            hv.maxHp = 7f;
            hv.yield = 3;
            hv.height = h;
            hv.visual = vis;
        }

        void MakeRock(Vector3 p, float size, float yaw)
        {
            var prefab = Pick(rockPrefabs);
            if (prefab != null) { MakeRockModel(prefab, p, size, yaw); return; }
            p.y = GroundY(p.x, p.z) - size * 0.15f;
            var root = new GameObject("Kaya");
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));

            var vis = new GameObject("Görsel");
            vis.transform.SetParent(root.transform, false);
            vis.transform.localPosition = new Vector3(0f, size * 0.32f, 0f);
            vis.transform.localScale = new Vector3(size * 1.35f, size * 0.85f, size * 1.05f);
            vis.transform.localRotation = Quaternion.Euler(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f));
            vis.AddComponent<MeshFilter>().sharedMesh = MeshGen.Rock();
            vis.AddComponent<MeshRenderer>().sharedMaterial = rockMat;

            var col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, size * 0.32f, 0f);
            col.radius = size * 0.5f;

            var hv = root.AddComponent<Harvestable>();
            hv.kind = HarvestKind.Kaya;
            hv.maxHp = 6f;
            hv.yield = 4;
            hv.visual = vis.transform;
        }

        void MakeRockModel(GameObject prefab, Vector3 p, float size, float yaw)
        {
            p.y = GroundY(p.x, p.z);
            var root = new GameObject("Kaya");
            root.transform.SetParent(transform, false);
            root.transform.position = p;
            // önce 1 ölçekle koy, sonra en geniş yatay boyu hedef boya getir
            var vis = PlaceModel(prefab, root.transform, yaw, 1f, out var b);
            float ext = Mathf.Max(b.size.x, b.size.z, 0.1f);
            float target = size * 1.5f;
            var inst = vis.GetChild(0);
            inst.localScale *= target / ext;
            // tabanı biraz gömülü olsun (havada durmasın)
            float bottom = (b.min.y - p.y) * (target / ext);
            float hgt = b.size.y * (target / ext);
            inst.localPosition = new Vector3(-(b.center.x - p.x) * (target / ext), -bottom - hgt * 0.18f, -(b.center.z - p.z) * (target / ext));

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, hgt * 0.32f, 0f);
            float k = target / ext;
            col.size = new Vector3(b.size.x * k * 0.85f, hgt * 0.8f, b.size.z * k * 0.85f);

            var hv = root.AddComponent<Harvestable>();
            hv.kind = HarvestKind.Kaya;
            hv.maxHp = 6f;
            hv.yield = 4;
            hv.visual = vis;
        }

        public void SpawnLog(Vector3 p, Vector3 dir)
        {
            p.y = GroundY(p.x, p.z) + 0.2f;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Kütük";
            go.transform.SetParent(transform, true);
            go.transform.position = p;
            // silindir Y ekseninde; yere yatır, ağacın düştüğü yön boyunca
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(0.36f, 0.6f, 0.36f);
            go.GetComponent<Renderer>().sharedMaterial = logMat;
            var pk = go.AddComponent<Pickup>();
            pk.itemId = Items.Kutuk;
        }

        public void SpawnStone(Vector3 p)
        {
            p.y = GroundY(p.x, p.z) + 0.12f;
            var go = new GameObject("Taş");
            go.transform.SetParent(transform, true);
            go.transform.SetPositionAndRotation(p, Random.rotation);
            go.transform.localScale = Vector3.one * Random.Range(0.28f, 0.36f);
            go.AddComponent<MeshFilter>().sharedMesh = MeshGen.Rock();
            go.AddComponent<MeshRenderer>().sharedMaterial = stoneMat;
            go.AddComponent<SphereCollider>().radius = 0.5f;
            var pk = go.AddComponent<Pickup>();
            pk.itemId = Items.Tas;
        }

        public void SpawnStump(Vector3 p)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Kütük kalıntısı";
            go.transform.SetParent(transform, true);
            go.transform.position = p + Vector3.up * 0.2f;
            go.transform.localScale = new Vector3(0.5f, 0.22f, 0.5f);
            go.GetComponent<Renderer>().sharedMaterial = trunkMat;
        }

        public void OnImpact(Vector3 p, float strength) => Impact?.Invoke(p, strength);

        // ---------------- Yardımcılar ----------------

        static GameObject Prim(PrimitiveType t, Transform parent, string name, Material m, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        static Renderer Cone(Transform parent, string name, Material m, float y, float h, float r)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            go.transform.localScale = new Vector3(r * 2f, h, r * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = MeshGen.Cone();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            return mr;
        }
    }
}
