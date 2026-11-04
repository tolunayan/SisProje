using UnityEngine;

namespace Sis.World
{
    /// <summary>Vuruşta saçılan küçük parçalar (yonga, taş kırıntısı). Kısa süre sonra küçülüp kaybolur.</summary>
    public class Debris : MonoBehaviour
    {
        float life, age;
        Vector3 baseScale;

        public static void Burst(Vector3 pos, Vector3 dir, Material mat, int n, float size, float speed)
        {
            for (int i = 0; i < n; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Parça";
                Object.Destroy(go.GetComponent<Collider>());
                go.GetComponent<Renderer>().sharedMaterial = mat;
                float s = size * Random.Range(0.6f, 1.3f);
                go.transform.position = pos + Random.insideUnitSphere * 0.1f;
                go.transform.rotation = Random.rotation;
                go.transform.localScale = new Vector3(s, s * Random.Range(0.4f, 1f), s * Random.Range(0.6f, 1.6f));
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 0.05f;
                Vector3 v = (dir + Random.insideUnitSphere * 0.7f + Vector3.up * 0.6f).normalized * speed * Random.Range(0.6f, 1.2f);
                rb.linearVelocity = v;
                rb.angularVelocity = Random.insideUnitSphere * 15f;
                var col = go.AddComponent<BoxCollider>();
                col.size = Vector3.one;
                var d = go.AddComponent<Debris>();
                d.life = Random.Range(1.4f, 2.4f);
                d.baseScale = go.transform.localScale;
            }
        }

        void Update()
        {
            age += Time.deltaTime;
            float k = 1f - Mathf.Clamp01((age - life * 0.6f) / (life * 0.4f));
            transform.localScale = baseScale * k;
            if (age > life) Destroy(gameObject);
        }
    }
}
