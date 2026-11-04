using System.Collections.Generic;
using UnityEngine;

namespace Sis.UI
{
    /// <summary>
    /// Eşya ikonları: kodla çizilmiş sade silüetler (gerçek ikonlar gelene kadar).
    /// Koordinatlar 0..1, y yukarı. Kenarlar yumuşatılmış.
    /// </summary>
    public static class ItemIcons
    {
        const int S = 96;
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        public static Texture2D Get(string id)
        {
            if (cache.TryGetValue(id, out var t) && t != null) return t;
            var c = new Canvas();
            switch (id)
            {
                case "kutuk": Log(c); break;
                case "tas": Stone(c); break;
                case "odun": Firewood(c); break;
                case "kamp_atesi": Campfire(c); break;
                case "mesale": Torch(c); break;
                case "siginak": Shelter(c); break;
                case "sandik": Chest(c); break;
                case "balta": Axe(c); break;
                case "kazma": Pick(c); break;
                case "el": Hand(c); break;
                default: c.Circle(0.5f, 0.5f, 0.3f, new Color(0.6f, 0.6f, 0.6f)); break;
            }
            t = c.ToTexture();
            cache[id] = t;
            return t;
        }

        static readonly Color Bark = new Color(0.36f, 0.25f, 0.16f), BarkD = new Color(0.24f, 0.16f, 0.1f);
        static readonly Color Wood = new Color(0.82f, 0.66f, 0.45f), WoodD = new Color(0.64f, 0.48f, 0.3f);
        static readonly Color Rock = new Color(0.56f, 0.56f, 0.55f), RockL = new Color(0.72f, 0.72f, 0.7f), RockD = new Color(0.38f, 0.38f, 0.38f);
        static readonly Color Steel = new Color(0.72f, 0.74f, 0.78f), SteelD = new Color(0.46f, 0.48f, 0.52f);
        static readonly Color Flame = new Color(1f, 0.55f, 0.15f), FlameL = new Color(1f, 0.86f, 0.4f);

        static void Log(Canvas c)
        {
            c.Capsule(0.2f, 0.42f, 0.74f, 0.58f, 0.17f, Bark);
            c.Capsule(0.22f, 0.37f, 0.7f, 0.5f, 0.05f, BarkD);
            c.Ellipse(0.76f, 0.58f, 0.12f, 0.17f, Wood);
            c.Ellipse(0.76f, 0.58f, 0.08f, 0.115f, WoodD);
            c.Ellipse(0.76f, 0.58f, 0.045f, 0.065f, Wood);
            c.Circle(0.76f, 0.58f, 0.015f, WoodD);
        }

        static void Stone(Canvas c)
        {
            c.Poly(new[] { new Vector2(0.2f, 0.3f), new Vector2(0.32f, 0.62f), new Vector2(0.55f, 0.74f), new Vector2(0.78f, 0.6f), new Vector2(0.82f, 0.34f), new Vector2(0.6f, 0.22f) }, Rock);
            c.Poly(new[] { new Vector2(0.32f, 0.62f), new Vector2(0.55f, 0.74f), new Vector2(0.62f, 0.55f), new Vector2(0.4f, 0.5f) }, RockL);
            c.Poly(new[] { new Vector2(0.6f, 0.22f), new Vector2(0.82f, 0.34f), new Vector2(0.62f, 0.4f) }, RockD);
        }

        static void Firewood(Canvas c)
        {
            for (int i = 0; i < 3; i++)
            {
                float y = 0.3f + i * 0.17f, x = 0.18f + (i % 2) * 0.06f;
                c.Poly(new[] { new Vector2(x, y), new Vector2(x + 0.6f, y + 0.08f), new Vector2(x + 0.58f, y + 0.2f), new Vector2(x - 0.02f, y + 0.12f) }, i % 2 == 0 ? Wood : WoodD);
                c.Poly(new[] { new Vector2(x, y + 0.12f), new Vector2(x + 0.58f, y + 0.2f), new Vector2(x + 0.56f, y + 0.23f), new Vector2(x - 0.01f, y + 0.15f) }, Bark);
            }
        }

        static void Campfire(Canvas c)
        {
            c.Poly(new[] { new Vector2(0.5f, 0.86f), new Vector2(0.66f, 0.5f), new Vector2(0.6f, 0.36f), new Vector2(0.4f, 0.36f), new Vector2(0.34f, 0.5f) }, Flame);
            c.Poly(new[] { new Vector2(0.5f, 0.7f), new Vector2(0.58f, 0.46f), new Vector2(0.5f, 0.38f), new Vector2(0.42f, 0.46f) }, FlameL);
            c.Capsule(0.28f, 0.3f, 0.66f, 0.42f, 0.05f, Bark);
            c.Capsule(0.34f, 0.42f, 0.72f, 0.3f, 0.05f, BarkD);
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.PI * (1.05f + i / 6f * 0.9f);
                c.Ellipse(0.5f + Mathf.Cos(a) * 0.34f, 0.3f + Mathf.Sin(a) * 0.14f, 0.075f, 0.055f, i % 2 == 0 ? Rock : RockD);
            }
        }

        static void Torch(Canvas c)
        {
            c.Capsule(0.3f, 0.16f, 0.6f, 0.62f, 0.045f, Bark);
            c.Capsule(0.56f, 0.56f, 0.63f, 0.68f, 0.07f, new Color(0.3f, 0.22f, 0.15f));
            c.Poly(new[] { new Vector2(0.67f, 0.92f), new Vector2(0.77f, 0.72f), new Vector2(0.68f, 0.64f), new Vector2(0.56f, 0.7f) }, Flame);
            c.Poly(new[] { new Vector2(0.66f, 0.82f), new Vector2(0.71f, 0.72f), new Vector2(0.66f, 0.68f), new Vector2(0.61f, 0.72f) }, FlameL);
        }

        static void Shelter(Canvas c)
        {
            c.Capsule(0.18f, 0.2f, 0.5f, 0.78f, 0.035f, BarkD);
            c.Capsule(0.82f, 0.2f, 0.5f, 0.78f, 0.035f, BarkD);
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f;
                c.Capsule(Mathf.Lerp(0.24f, 0.46f, t), Mathf.Lerp(0.24f, 0.7f, t), Mathf.Lerp(0.76f, 0.54f, t), Mathf.Lerp(0.24f, 0.7f, t), 0.028f, i % 2 == 0 ? Bark : Wood);
            }
            c.Capsule(0.1f, 0.18f, 0.9f, 0.18f, 0.02f, new Color(0.3f, 0.4f, 0.22f));
        }

        static void Chest(Canvas c)
        {
            c.Rect(0.18f, 0.24f, 0.82f, 0.58f, Wood);
            c.Rect(0.16f, 0.58f, 0.84f, 0.74f, WoodD);
            c.Rect(0.18f, 0.4f, 0.82f, 0.43f, new Color(0.55f, 0.4f, 0.26f));
            c.Rect(0.3f, 0.24f, 0.36f, 0.74f, SteelD);
            c.Rect(0.64f, 0.24f, 0.7f, 0.74f, SteelD);
            c.Rect(0.46f, 0.5f, 0.54f, 0.64f, new Color(0.8f, 0.66f, 0.3f));
        }

        static void Axe(Canvas c)
        {
            c.Capsule(0.3f, 0.14f, 0.62f, 0.82f, 0.04f, Bark);
            c.Poly(new[] { new Vector2(0.5f, 0.66f), new Vector2(0.62f, 0.86f), new Vector2(0.86f, 0.8f), new Vector2(0.84f, 0.56f), new Vector2(0.62f, 0.58f) }, Steel);
            c.Poly(new[] { new Vector2(0.86f, 0.8f), new Vector2(0.84f, 0.56f), new Vector2(0.8f, 0.58f), new Vector2(0.82f, 0.78f) }, Color.white);
            c.Poly(new[] { new Vector2(0.5f, 0.66f), new Vector2(0.62f, 0.58f), new Vector2(0.58f, 0.52f) }, SteelD);
        }

        static void Pick(Canvas c)
        {
            c.Capsule(0.28f, 0.14f, 0.6f, 0.76f, 0.04f, Bark);
            c.Poly(new[] { new Vector2(0.16f, 0.62f), new Vector2(0.56f, 0.84f), new Vector2(0.9f, 0.68f), new Vector2(0.88f, 0.64f), new Vector2(0.58f, 0.74f), new Vector2(0.2f, 0.58f) }, Steel);
            c.Circle(0.58f, 0.76f, 0.05f, SteelD);
        }

        static void Hand(Canvas c)
        {
            var g = new Color(0.5f, 0.42f, 0.32f);
            c.Rect(0.32f, 0.2f, 0.68f, 0.56f, g);
            for (int i = 0; i < 4; i++) c.Capsule(0.36f + i * 0.09f, 0.52f, 0.36f + i * 0.09f, 0.78f - Mathf.Abs(i - 1.5f) * 0.05f, 0.04f, g);
            c.Capsule(0.32f, 0.38f, 0.2f, 0.56f, 0.045f, g);
            c.Rect(0.3f, 0.14f, 0.7f, 0.24f, new Color(0.35f, 0.3f, 0.24f));
        }

        /// <summary>Basit yumuşak kenarlı çizim tuvali.</summary>
        class Canvas
        {
            readonly Color[] px = new Color[S * S];

            void Blend(int x, int y, Color c, float a)
            {
                if (a <= 0f) return;
                int i = y * S + x;
                var d = px[i];
                float oa = a * c.a + d.a * (1f - a * c.a);
                if (oa <= 0f) return;
                Color o = (c * (a * c.a) + d * (d.a * (1f - a * c.a))) / oa;
                o.a = oa;
                px[i] = o;
            }

            void Sdf(System.Func<Vector2, float> sdf, Color c)
            {
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        var p = new Vector2((x + 0.5f) / S, (y + 0.5f) / S);
                        float d = sdf(p) * S;
                        Blend(x, y, c, Mathf.Clamp01(0.5f - d));
                    }
            }

            public void Circle(float cx, float cy, float r, Color c) => Sdf(p => (p - new Vector2(cx, cy)).magnitude - r, c);

            public void Ellipse(float cx, float cy, float rx, float ry, Color c) =>
                Sdf(p => { var q = new Vector2((p.x - cx) / rx, (p.y - cy) / ry); return (q.magnitude - 1f) * Mathf.Min(rx, ry); }, c);

            public void Capsule(float ax, float ay, float bx, float by, float r, Color c)
            {
                var a = new Vector2(ax, ay); var b = new Vector2(bx, by);
                Sdf(p =>
                {
                    Vector2 pa = p - a, ba = b - a;
                    float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, ba.sqrMagnitude));
                    return (pa - ba * h).magnitude - r;
                }, c);
            }

            public void Rect(float x0, float y0, float x1, float y1, Color c) =>
                Sdf(p => { float dx = Mathf.Max(x0 - p.x, p.x - x1), dy = Mathf.Max(y0 - p.y, p.y - y1); return Mathf.Max(dx, dy); }, c);

            public void Poly(Vector2[] v, Color c)
            {
                Sdf(p =>
                {
                    float d = (p - v[0]).sqrMagnitude; float s = 1f;
                    for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
                    {
                        Vector2 e = v[j] - v[i], w = p - v[i];
                        Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(1e-6f, e.sqrMagnitude));
                        d = Mathf.Min(d, b.sqrMagnitude);
                        bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                        if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
                    }
                    return s * Mathf.Sqrt(d);
                }, c);
            }

            public Texture2D ToTexture()
            {
                var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave };
                t.SetPixels(px);
                t.Apply(true);
                return t;
            }
        }
    }
}
