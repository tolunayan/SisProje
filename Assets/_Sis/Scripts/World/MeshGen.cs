using UnityEngine;

namespace Sis.World
{
    /// <summary>Unity'de hazır olmayan basit şekiller (koni, alçak poligon kaya).</summary>
    public static class MeshGen
    {
        static Mesh cone, rock;

        /// <summary>Tabanı y=0'da, tepesi y=1'de, yarıçapı 0.5 olan koni.</summary>
        public static Mesh Cone()
        {
            if (cone != null) return cone;
            const int seg = 10;
            var v = new Vector3[seg * 2 + 2];
            var t = new int[seg * 6];
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                v[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);       // yan için taban halkası
                v[seg + i] = v[i];                                                         // alt kapak için
            }
            int top = seg * 2, bottom = seg * 2 + 1;
            v[top] = new Vector3(0f, 1f, 0f);
            v[bottom] = Vector3.zero;
            int k = 0;
            for (int i = 0; i < seg; i++)
            {
                int n = (i + 1) % seg;
                t[k++] = i; t[k++] = top; t[k++] = n;
                t[k++] = seg + i; t[k++] = seg + n; t[k++] = bottom;
            }
            cone = new Mesh { name = "Koni", vertices = v, triangles = t };
            cone.RecalculateNormals();
            cone.RecalculateBounds();
            return cone;
        }

        /// <summary>Köşeli, düz gölgeli kaya (birim boyda, merkez 0).</summary>
        public static Mesh Rock()
        {
            if (rock != null) return rock;
            // ikosahedron köşeleri, hafif bozulmuş
            float p = (1f + Mathf.Sqrt(5f)) / 2f;
            Vector3[] b =
            {
                new(-1, p, 0), new(1, p, 0), new(-1, -p, 0), new(1, -p, 0),
                new(0, -1, p), new(0, 1, p), new(0, -1, -p), new(0, 1, -p),
                new(p, 0, -1), new(p, 0, 1), new(-p, 0, -1), new(-p, 0, 1),
            };
            var rnd = new System.Random(7);
            for (int i = 0; i < b.Length; i++)
                b[i] = b[i].normalized * (0.42f + (float)rnd.NextDouble() * 0.16f);
            int[] f =
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
            };
            // düz gölge için her üçgen kendi köşelerini alır
            var v = new Vector3[f.Length];
            var t = new int[f.Length];
            // her üçgenin yüzü dışarı baksın: Unity'de ön yüz için cross(b-a, c-a) dışarıyı göstermeli
            for (int i = 0; i < f.Length; i += 3)
            {
                Vector3 a = b[f[i]], bb = b[f[i + 1]], c = b[f[i + 2]];
                Vector3 n = Vector3.Cross(bb - a, c - a);
                if (Vector3.Dot(n, a + bb + c) < 0f) { var tmp = bb; bb = c; c = tmp; }
                v[i] = a; v[i + 1] = bb; v[i + 2] = c;
                t[i] = i; t[i + 1] = i + 1; t[i + 2] = i + 2;
            }
            rock = new Mesh { name = "Kaya", vertices = v, triangles = t };
            rock.RecalculateNormals();
            rock.RecalculateBounds();
            return rock;
        }
    }
}
