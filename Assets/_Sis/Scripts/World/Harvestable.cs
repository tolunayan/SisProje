using System.Collections;
using UnityEngine;

namespace Sis.World
{
    public enum HarvestKind { Agac, Kaya }
    public enum ToolKind { El, Balta, Kazma, Mesale }

    /// <summary>
    /// Kesilebilen ağaç / kırılabilen kaya.
    /// Vuruşta: ağaç sallanır ve yonga saçar, kaya sarsılır ve kırıntı saçar.
    /// Can bitince: ağaç vurulan yönün tersine devrilir, yere çarpıp seker, kütüklere ayrılır (kütük kalır);
    /// kaya parçalanıp taşlara ayrılır.
    /// </summary>
    public class Harvestable : MonoBehaviour
    {
        public HarvestKind kind = HarvestKind.Agac;
        public float maxHp = 7f;
        public int yield = 3;
        [Tooltip("Ağaç boyu (devrilme hızı ve kütüklerin dizilişi için).")]
        public float height = 7f;
        [Tooltip("Sallanan / sarsılan görsel (ağaçta gövde+taç, kayada kaya).")]
        public Transform visual;

        public float Hp { get; private set; }
        public bool Dead => Hp <= 0f;
        public string DisplayName => kind == HarvestKind.Agac ? "Ağaç" : "Kaya";
        public ToolKind RequiredTool => kind == HarvestKind.Agac ? ToolKind.Balta : ToolKind.Kazma;

        // sallanma (ağaç) / sarsılma (kaya)
        float sway, swayVel;
        Vector3 swayAxis = Vector3.right;
        float jiggle;
        Vector3 visualScale, visualPos;

        void Awake() => Hp = maxHp;

        // görsel, bileşen eklendikten sonra atanıyor → ölçeği Start'ta al (Awake'te sıfır kalıyordu: kaya ilk vuruşta kayboluyordu)
        void Start()
        {
            Hp = maxHp;
            if (visual != null) { visualScale = visual.localScale; visualPos = visual.localPosition; }
        }

        /// <summary>fromDir: oyuncudan hedefe doğru yatay yön.</summary>
        public void Hit(float damage, Vector3 point, Vector3 fromDir)
        {
            if (Dead) return;
            Hp -= damage;
            var rs = ResourceScatter.Instance;
            fromDir.y = 0f;
            if (fromDir.sqrMagnitude < 1e-4f) fromDir = transform.forward;
            fromDir.Normalize();

            if (kind == HarvestKind.Agac)
            {
                // vurulan yöne doğru sallan
                swayAxis = transform.InverseTransformDirection(Vector3.Cross(Vector3.up, fromDir)).normalized;
                swayVel += 28f;
                if (rs != null) Debris.Burst(point, -fromDir, rs.chipWoodMat, 6, 0.06f, 3.5f);
            }
            else
            {
                jiggle = 1f;
                if (rs != null) Debris.Burst(point, -fromDir, rs.chipStoneMat, 7, 0.07f, 3f);
            }

            if (Dead)
            {
                if (kind == HarvestKind.Agac) StartCoroutine(Fall(fromDir));
                else Shatter(point);
            }
        }

        void Update()
        {
            if (visual == null) return;
            float dt = Time.deltaTime;
            if (kind == HarvestKind.Agac && !Dead)
            {
                // yay-amortisör: hızlı sallanıp söner
                swayVel += (-90f * sway - 7f * swayVel) * dt;
                sway += swayVel * dt;
                visual.localRotation = Quaternion.AngleAxis(sway, swayAxis);
            }
            else if (kind == HarvestKind.Kaya && jiggle > 0.001f)
            {
                jiggle *= Mathf.Exp(-dt * 9f);
                if (visualScale == Vector3.zero) visualScale = visual.localScale;
                // sarsıntı: küçük titreşim ve hafif yana kayma
                float s = 1f + Mathf.Sin(Time.time * 60f) * 0.035f * jiggle;
                visual.localScale = visualScale * s;
                visual.localPosition = visualPos + new Vector3(Mathf.Sin(Time.time * 53f), 0f, Mathf.Cos(Time.time * 47f)) * 0.025f * jiggle;
            }
        }

        IEnumerator Fall(Vector3 dir)
        {
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (visual != null) visual.localRotation = Quaternion.identity;

            Vector3 axis = Vector3.Cross(Vector3.up, dir).normalized;
            Quaternion start = transform.rotation;
            Vector3 basePos = transform.position;
            float th = 0.03f, w = 0f;
            const float rest = 1.5f; // ~86°, yerde yatıyor
            bool bounced = false;
            var rs = ResourceScatter.Instance;

            // çatırdama: ilk anda yavaş, sonra hızlanan devrilme (çubuk sarkacı)
            while (true)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.033f);
                w += 1.5f * 9.81f / Mathf.Max(2f, height) * Mathf.Sin(th) * dt;
                th += w * dt;
                if (th >= rest)
                {
                    th = rest;
                    if (!bounced)
                    {
                        bounced = true;
                        w = -w * 0.22f; // yere çarpıp sek
                        Vector3 tip = basePos + dir * height * 0.75f + Vector3.up * 0.5f;
                        if (rs != null)
                        {
                            Debris.Burst(tip, Vector3.up, rs.leafMat, 14, 0.18f, 4f);
                            rs.OnImpact(tip, 0.25f);
                        }
                    }
                    else if (w >= 0f) break;
                }
                transform.rotation = Quaternion.AngleAxis(th * Mathf.Rad2Deg, axis) * start;
                yield return null;
            }

            yield return new WaitForSeconds(0.8f);

            if (rs != null)
            {
                for (int i = 0; i < yield; i++)
                {
                    Vector3 p = basePos + dir * (1.4f + i * 1.7f);
                    rs.SpawnLog(p, dir);
                }
                rs.SpawnStump(basePos);
                Debris.Burst(basePos + dir * height * 0.4f + Vector3.up * 0.3f, Vector3.up, rs.chipWoodMat, 10, 0.08f, 2.5f);
            }
            Destroy(gameObject);
        }

        void Shatter(Vector3 point)
        {
            var rs = ResourceScatter.Instance;
            if (rs != null)
            {
                Vector3 c = visual != null ? visual.position : transform.position;
                Debris.Burst(c + Vector3.up * 0.2f, Vector3.up, rs.chipStoneMat, 18, 0.16f, 4.5f);
                rs.OnImpact(c, 0.15f);
                for (int i = 0; i < yield; i++)
                {
                    float a = i / (float)yield * Mathf.PI * 2f + Random.value;
                    rs.SpawnStone(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.7f);
                }
            }
            Destroy(gameObject);
        }
    }
}
