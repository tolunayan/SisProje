using UnityEngine;
using Sis.Player;

namespace Sis.World
{
    /// <summary>
    /// Yere konan üretilmiş şeylerin kuruluşu: kamp ateşi, sığınak, sandık.
    /// ghost = true: sadece görsel (yerleştirme önizlemesi), çarpışma ve davranış yok.
    /// Şimdilik kodla kurulu basit şekiller; ileride hazır modellerle değişecek.
    /// </summary>
    public static class Buildables
    {
        public static GameObject Build(string id, bool ghost)
        {
            var rs = ResourceScatter.Instance;
            switch (id)
            {
                case Items.KampAtesi: return Campfire(rs, ghost);
                case Items.Siginak: return Shelter(rs, ghost);
                case Items.Sandik: return Chest(rs, ghost);
            }
            return null;
        }

        /// <summary>Yerleştirme önizlemesinde kapladığı yarıçap (çakışma kontrolü).</summary>
        public static float Radius(string id) => id switch
        {
            Items.KampAtesi => 0.7f,
            Items.Siginak => 1.5f,
            Items.Sandik => 0.55f,
            _ => 0.6f,
        };

        static GameObject Prim(PrimitiveType t, Transform parent, string name, Material m, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            if (m != null) go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        static void Tint(GameObject go, Color c)
        {
            var mpb = new MaterialPropertyBlock();
            var r = go.GetComponent<Renderer>();
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", c);
            r.SetPropertyBlock(mpb);
        }

        /// <summary>İki nokta arasında silindir (kütük, direk).</summary>
        static GameObject Pole(Transform parent, string name, Material m, Vector3 a, Vector3 b, float radius)
        {
            Vector3 mid = (a + b) * 0.5f, d = b - a;
            var go = Prim(PrimitiveType.Cylinder, parent, name, m, mid,
                new Vector3(radius * 2f, d.magnitude * 0.5f, radius * 2f), Quaternion.FromToRotation(Vector3.up, d.normalized));
            return go;
        }

        // ---------------- Kamp ateşi ----------------

        static GameObject Campfire(ResourceScatter rs, bool ghost)
        {
            var root = new GameObject("Kamp ateşi");
            var t = root.transform;
            var rnd = new System.Random(ghost ? 1 : Random.Range(0, 99999));

            // taş çember
            int n = 10;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.2f;
                var s = new GameObject("Taş");
                s.transform.SetParent(t, false);
                s.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.55f, 0.06f, Mathf.Sin(a) * 0.55f);
                s.transform.localRotation = Quaternion.Euler((float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 360f, 0f);
                float k = 0.24f + (float)rnd.NextDouble() * 0.1f;
                s.transform.localScale = new Vector3(k * 1.2f, k * 0.8f, k);
                s.AddComponent<MeshFilter>().sharedMesh = MeshGen.Rock();
                s.AddComponent<MeshRenderer>().sharedMaterial = rs != null ? rs.stoneMat : null;
            }
            // kül zemini
            var ash = Prim(PrimitiveType.Cylinder, t, "Kül", rs != null ? rs.stoneMat : null, new Vector3(0f, 0.01f, 0f), new Vector3(0.85f, 0.01f, 0.85f), Quaternion.identity);
            Tint(ash, new Color(0.12f, 0.11f, 0.1f));
            // çadır gibi dizilmiş odunlar
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f + 0.3f;
                Vector3 foot = new Vector3(Mathf.Cos(a) * 0.32f, 0.02f, Mathf.Sin(a) * 0.32f);
                var log = Pole(t, "Odun", rs != null ? rs.logMat : null, foot, new Vector3(0f, 0.42f, 0f) + foot * 0.12f, 0.045f);
                Tint(log, new Color(0.4f, 0.3f, 0.2f));
            }

            if (ghost) return root;

            var col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0.2f, 0f);
            col.radius = 0.6f;

            var lg = new GameObject("Ateş ışığı");
            lg.transform.SetParent(t, false);
            lg.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.58f, 0.25f);
            l.intensity = 3.2f;
            l.range = 12f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.8f;

            var cf = root.AddComponent<Campfire>();
            cf.fireLight = l;
            cf.fuel = cf.perLog * 2f; // tarifteki iki odun içinde hazır
            if (rs != null && rs.fireMat != null)
            {
                cf.flames = Fx.Flames(t, new Vector3(0f, 0.08f, 0f), rs.fireMat);
                cf.sparks = Fx.Sparks(t, new Vector3(0f, 0.3f, 0f), rs.fireMat);
            }
            if (rs != null && rs.smokeMat != null) cf.smoke = Fx.Smoke(t, new Vector3(0f, 0.9f, 0f), rs.smokeMat);
            return root;
        }

        // ---------------- Sığınak (yarım çatı) ----------------

        static GameObject Shelter(ResourceScatter rs, bool ghost)
        {
            var root = new GameObject("Sığınak");
            var t = root.transform;
            var m = rs != null ? rs.logMat : null;
            var bark = rs != null ? rs.trunkMat : null;
            const float w = 1.4f, h = 1.75f, depth = 2.1f;

            // iki çatal direk + mertek
            Pole(t, "Direk sol", bark, new Vector3(-w, -0.1f, 0.05f), new Vector3(-w + 0.05f, h + 0.15f, 0f), 0.08f);
            Pole(t, "Direk sağ", bark, new Vector3(w, -0.1f, 0.05f), new Vector3(w - 0.05f, h + 0.15f, 0f), 0.08f);
            Pole(t, "Mertek", bark, new Vector3(-w - 0.25f, h, 0f), new Vector3(w + 0.25f, h, 0f), 0.075f);
            // çatı kütükleri: mertekten yere eğik
            int n = 9;
            for (int i = 0; i < n; i++)
            {
                float x = Mathf.Lerp(-w + 0.1f, w - 0.1f, i / (float)(n - 1)) + Random.Range(-0.03f, 0.03f);
                var log = Pole(t, "Çatı " + (i + 1), m, new Vector3(x, h + 0.08f, 0.2f), new Vector3(x, 0.02f, -depth), 0.075f);
                Tint(log, Color.Lerp(new Color(0.75f, 0.65f, 0.55f), Color.white, Random.value * 0.4f));
            }
            // yan dallar (rüzgâr kesici)
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 3; i++)
                    Pole(t, "Yan dal", bark, new Vector3(s * (w + 0.05f), h - 0.25f - i * 0.45f, 0f), new Vector3(s * (w + 0.1f), 0.02f, -depth * (0.9f - i * 0.25f)), 0.04f);

            if (ghost) return root;

            // çatı çarpışması: eğik ince kutu
            var roof = new GameObject("Çatı çarpışma");
            roof.transform.SetParent(t, false);
            Vector3 top = new Vector3(0f, h, 0.1f), bot = new Vector3(0f, 0f, -depth);
            roof.transform.localPosition = (top + bot) * 0.5f;
            roof.transform.localRotation = Quaternion.LookRotation(top - bot, Vector3.back);
            var bc = roof.AddComponent<BoxCollider>();
            bc.size = new Vector3(w * 2f + 0.3f, 0.15f, (top - bot).magnitude);
            return root;
        }

        // ---------------- Sandık ----------------

        static GameObject Chest(ResourceScatter rs, bool ghost)
        {
            var root = new GameObject("Sandık");
            var t = root.transform;
            var wood = rs != null ? rs.plankMat != null ? rs.plankMat : rs.logMat : null;
            var dark = rs != null ? rs.stoneMat : null;
            const float W = 0.95f, H = 0.5f, D = 0.58f;

            var body = Prim(PrimitiveType.Cube, t, "Gövde", wood, new Vector3(0f, H * 0.5f, 0f), new Vector3(W, H, D), Quaternion.identity);
            // demir bantlar
            foreach (float x in new[] { -W * 0.32f, W * 0.32f })
            {
                var band = Prim(PrimitiveType.Cube, t, "Bant", dark, new Vector3(x, H * 0.5f, 0f), new Vector3(0.05f, H + 0.01f, D + 0.012f), Quaternion.identity);
                Tint(band, new Color(0.2f, 0.2f, 0.21f));
            }
            // kapak: arka üst kenardan menteşeli
            var hinge = new GameObject("Kapak menteşe").transform;
            hinge.SetParent(t, false);
            hinge.localPosition = new Vector3(0f, H, -D * 0.5f);
            Prim(PrimitiveType.Cube, hinge, "Kapak", wood, new Vector3(0f, 0.05f, D * 0.5f), new Vector3(W + 0.03f, 0.1f, D + 0.03f), Quaternion.identity);
            var lock_ = Prim(PrimitiveType.Cube, hinge, "Kilit", dark, new Vector3(0f, 0.0f, D + 0.025f), new Vector3(0.1f, 0.12f, 0.03f), Quaternion.identity);
            Tint(lock_, new Color(0.35f, 0.3f, 0.2f));
            body.name = "Gövde";

            if (ghost) return root;

            var bc = root.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, (H + 0.1f) * 0.5f, 0f);
            bc.size = new Vector3(W, H + 0.1f, D);
            var inv = root.AddComponent<Inventory>();
            inv.maxWeight = 0f;
            var st = root.AddComponent<Storage>();
            st.lid = hinge;
            return root;
        }
    }
}
