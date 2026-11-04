using System.Collections.Generic;
using UnityEngine;
using Sis.Core;
using Sis.Ground;

namespace Sis.Vehicles
{
    /// <summary>
    /// Dört (veya daha fazla) tekerleği ayrı ayrı hesaplanan raycast araç.
    /// Tarayıcı demosundaki (Zemin Laboratuvarı) step() fonksiyonunun Unity'ye taşınmış hali.
    /// Unity'nin WheelCollider'ı kullanılmaz; bütün kuvvetler Rigidbody.AddForceAtPosition ile uygulanır.
    ///
    /// Her FixedUpdate'te:
    ///  1) Her teker için bağlantı noktasından aşağı ışın → yay sıkışması
    ///  2) Viraj denge çubuğu (aynı akstaki iki tekerin sıkışma farkı)
    ///  3) Yay + amortisör kuvveti, zemin türü, yük duyarlılığı
    ///  4) Boyuna kuvvet: motor torku, fren, el freni, yuvarlanma direnci (sürtünme dairesiyle sınırlı, patinaj)
    ///  5) Yanal kuvvet: Pacejka benzeri eğri, sürtünme dairesinin kalanıyla sınırlı
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class RaycastVehicle : MonoBehaviour
    {
        public VehicleConfig config;

        [Tooltip("Tekerlek görselleri, config.wheels ile aynı sırada. Her biri dönme ekseni yerel X olan bir pivot.")]
        public Transform[] wheelVisuals;

        [Tooltip("Tekerlek ışınlarının çarpabileceği katmanlar.")]
        public LayerMask groundMask = ~0;

        public class WheelState
        {
            public bool grounded;
            public float comp, compPrev, arb;
            public float Fz, vLong, vLat, slipAngle;
            [Tooltip("0..1 patinaj (görsel ve ses için)")]
            public float spin;
            public Vector3 contact, normal;
            public Collider collider;
            public SurfaceKind surface;
            public float spinAngle;
            // deforme olan zemin
            public bool onGround;      // temas DeformableGround üzerinde mi
            public float tgt;          // tekerin gömüldüğü hedef iz derinliği
            public float depth;        // o anki iz derinliği
            public bool hasLast;
            public Vector2 last;       // son damganın konumu (iz aralıksız olsun)
            public float muS = -1f, crrS; // yumuşatılmış tutuş ve yuvarlanma direnci (zemin geçişi)
        }

        /// <summary>Sahnedeki bütün araçlar (yakındaki aracı bulmak için).</summary>
        public static readonly System.Collections.Generic.List<RaycastVehicle> All = new System.Collections.Generic.List<RaycastVehicle>();
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public WheelState[] Wheels { get; private set; }
        /// <summary>-1 geri, 1..n ileri vitesler.</summary>
        public int Gear { get; private set; } = 1;
        public float Rpm { get; private set; }
        public bool Awd { get; private set; }
        public float SpeedKmh => rb ? rb.linearVelocity.magnitude * 3.6f : 0f;
        public float SteerAngle => steer;
        public float Throttle => thr;
        public float Brake => brk;
        /// <summary>0..1 aracın ne kadar çamurlu / tozlu olduğu (kirlenme görseli için).</summary>
        public float Dirt { get; set; }

        Rigidbody rb;
        float inUp, inDown, inSteer;
        bool inHb, inGentle;
        float thr, brk, steer, shiftT;

        readonly RaycastHit[] hits = new RaycastHit[8];
        readonly Dictionary<Collider, SurfaceTag> surfaceCache = new Dictionary<Collider, SurfaceTag>();

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            // Demo 240 Hz'de çalışıyordu; Unity'de 200 Hz yeterli.
            Time.fixedDeltaTime = 1f / 200f;
            ApplyConfig();
        }

        public void ApplyConfig()
        {
            if (config == null) { Debug.LogError("RaycastVehicle: config atanmamış.", this); enabled = false; return; }
            rb.mass = config.mass;
            rb.centerOfMass = config.centerOfMass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearDamping = 0f;
            rb.angularDamping = 0.05f;
            Wheels = new WheelState[config.wheels.Length];
            for (int i = 0; i < Wheels.Length; i++) Wheels[i] = new WheelState();
            Awd = config.has4x4 && config.start4x4;
        }

        void OnValidate()
        {
            // Oyun çalışırken Inspector'dan kütle / ağırlık merkezi değişirse anında uygula.
            if (Application.isPlaying && rb != null && config != null)
            {
                rb.mass = config.mass;
                rb.centerOfMass = config.centerOfMass;
            }
        }

        // ---------- Dışarıdan çağrılanlar ----------

        public void SetInput(float up, float down, float steerInput, bool handbrake, bool gentle)
        {
            inUp = up; inDown = down; inSteer = Mathf.Clamp(steerInput, -1f, 1f);
            inHb = handbrake; inGentle = gentle;
        }

        public void Toggle4x4()
        {
            if (config.has4x4) Awd = !Awd;
        }

        /// <summary>Aracı dik konuma getirir (test için; oyunda halat/kriko gerekecek).</summary>
        public void Upright()
        {
            Vector3 f = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (f.sqrMagnitude < 1e-3f) f = Vector3.forward;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position += Vector3.up * 1.2f;
            rb.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
        }

        /// <summary>Test için ışınlama: aracı (x, z) noktasına, verilen yöne bakar şekilde koyar.</summary>
        public void Teleport(float x, float z, float yawDeg)
        {
            float y = 0f;
            var g = DeformableGround.Instance;
            if (g != null && g.Contains(x, z)) y = g.Height(x, z);
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = new Vector3(x, y + 1.4f, z);
            rb.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            transform.SetPositionAndRotation(rb.position, rb.rotation);
            foreach (var w in Wheels) { w.tgt = 0f; w.hasLast = false; w.comp = w.compPrev = 0f; }
        }

        // ---------- Fizik ----------

        void FixedUpdate()
        {
            // Play modundayken kod yeniden derlenirse kaydedilmeyen alanlar sıfırlanır; toparlan.
            if (Wheels == null) { rb = GetComponent<Rigidbody>(); ApplyConfig(); if (!enabled) return; }
            var c = config;
            float dt = Time.fixedDeltaTime;
            int n = Wheels.Length;
            float r = c.wheelRadius;

            Vector3 up = transform.up, fw = transform.forward;
            Vector3 v = rb.linearVelocity;
            float speed = v.magnitude;
            float vLongCar = Vector3.Dot(v, fw);

            // --- Girdiler: gaz / fren / geri vites ---
            float thrT = 0f, brkT = 0f;
            if (Gear == -1)
            {
                thrT = inDown; brkT = inUp;
                if (inUp > 0f && vLongCar > -0.5f) Gear = 1;
            }
            else
            {
                thrT = inUp; brkT = inDown;
                if (inDown > 0f && inUp <= 0f && vLongCar < 0.5f) Gear = -1;
            }
            if (inGentle) thrT *= 0.3f;
            thr += Mathf.Clamp(thrT - thr, -dt * 5f, dt * 3.5f);
            brk += Mathf.Clamp(brkT - brk, -dt * 8f, dt * 8f);

            // --- Direksiyon: hız arttıkça azalan açı ve hız ---
            float maxSt = c.steerMax / (1f + speed * c.steerFade);
            float stRate = (Mathf.Abs(inSteer) > 0.01f ? 2.4f : 3.5f) / (1f + speed * 0.04f);
            steer += Mathf.Clamp(inSteer * maxSt - steer, -dt * stRate, dt * stRate);

            // --- Motor ve otomatik şanzıman ---
            if (shiftT > 0f) shiftT -= dt;
            float wsum = 0f; int nd = 0;
            for (int i = 0; i < n; i++)
            {
                if (Awd || !c.wheels[i].front)
                {
                    wsum += Mathf.Abs(Wheels[i].vLong) / r + Wheels[i].spin * 25f;
                    nd++;
                }
            }
            if (nd == 0) nd = 1;
            float ratio = Gear == -1 ? c.reverseGear : c.gears[Gear - 1];
            const float toRpm = 60f / (2f * Mathf.PI);
            float rpmW = wsum / nd * ratio * c.finalDrive * toRpm;
            float clutch = speed < 5f ? thr * 2000f * (1f - speed / 5f) : 0f;
            float rpm = Mathf.Clamp(Mathf.Max(c.idleRpm, rpmW + clutch), c.idleRpm, c.redlineRpm + 200f);

            if (Gear > 0 && shiftT <= 0f)
            {
                if (rpmW > c.redlineRpm * 0.92f && Gear < c.gears.Length) { Gear++; shiftT = 0.2f; }
                else if (Gear > 1)
                {
                    float down = wsum / nd * c.gears[Gear - 2] * c.finalDrive * toRpm;
                    if (rpmW < c.redlineRpm * 0.36f && down < c.redlineRpm * 0.83f) { Gear--; shiftT = 0.15f; }
                }
            }
            Rpm += (rpm - Rpm) * Mathf.Min(1f, dt * 12f);

            float wheelTorque = 0f;
            if (shiftT <= 0f && thr > 0.01f && rpm < c.redlineRpm)
                wheelTorque = thr * c.TorqueAt(rpm) * ratio * c.finalDrive * c.drivetrainEfficiency;
            if (Gear == -1) wheelTorque = vLongCar < -c.maxReverseSpeed ? 0f : -wheelTorque;

            // Gaz yokken neredeyse duruyorsa hafif fren tutar (yokuşta kaymasın).
            float hold = (thr < 0.02f && speed < 0.6f) ? 0.6f : 0f;

            // --- 1) Işınlar ve yay sıkışması ---
            // İki kaynak: normal collider'lar (rampa, kaya...) için ışın; deforme olan zemin için doğrudan yükseklik.
            // Hangisi daha yüksekse teker ona basar.
            var ground = DeformableGround.Instance;
            float maxDist = c.restLength + r;
            Vector3 rt = transform.right;
            for (int i = 0; i < n; i++)
            {
                var W = Wheels[i];
                Vector3 origin = transform.TransformPoint(c.wheels[i].mount);
                W.compPrev = W.comp;
                float bestLen = float.MaxValue;
                W.onGround = false;
                W.collider = null;

                if (CastWheel(origin, -up, maxDist, out RaycastHit hit))
                {
                    bestLen = hit.distance - r;
                    W.contact = hit.point;
                    W.normal = hit.normal;
                    W.collider = hit.collider;
                }

                if (ground != null && ground.Contains(origin.x, origin.z))
                {
                    // demo: teker, izin hedef derinliğine kadar gömülür (zemin ondan da derinse zemine)
                    float g = Mathf.Min(ground.Height(origin.x, origin.z), ground.BaseHeight(origin.x, origin.z) - W.tgt);
                    float upY = Mathf.Max(0.25f, up.y);
                    float len = (origin.y - g) / upY - r;
                    if (len < c.restLength && len < bestLen)
                    {
                        bestLen = len;
                        W.onGround = true;
                        W.collider = null;
                        W.contact = new Vector3(origin.x, g, origin.z);
                        W.normal = ground.WheelNormal(origin.x, origin.z, rt);
                    }
                }

                if (bestLen < c.restLength)
                {
                    W.grounded = true;
                    W.comp = Mathf.Min(c.restLength, c.restLength - bestLen);
                }
                else
                {
                    W.grounded = false;
                    W.comp = 0f;
                    W.onGround = false;
                }
            }

            // --- 2) Viraj denge çubuğu (tekerler sırayla: aks başına sol, sağ) ---
            for (int a = 0; a + 1 < n; a += 2)
            {
                var L = Wheels[a]; var R = Wheels[a + 1];
                if (L.grounded && R.grounded)
                {
                    float ar = (L.comp - R.comp) * c.antiRoll;
                    L.arb = ar; R.arb = -ar;
                }
                else { L.arb = 0f; R.arb = 0f; }
            }

            // --- 3–5) Kuvvetler ---
            float staticLoad = c.mass * 9.81f / n;
            for (int i = 0; i < n; i++)
            {
                var W = Wheels[i];
                var spec = c.wheels[i];
                if (!W.grounded)
                {
                    W.Fz = 0f;
                    W.spin *= 0.95f;
                    W.vLong = vLongCar;
                    continue;
                }

                // Yay + amortisör (+ dip tamponu)
                Vector3 origin = transform.TransformPoint(spec.mount);
                float Fs = c.springK * W.comp + c.damperC * (W.comp - W.compPrev) / dt + W.arb;
                if (W.comp > c.restLength * 0.82f) Fs += 250000f * (W.comp - c.restLength * 0.82f);
                Fs = Mathf.Max(0f, Fs);
                rb.AddForceAtPosition(up * Fs, origin);

                Vector3 nrm = W.normal;
                float Fz = Fs * Mathf.Max(0.2f, Vector3.Dot(nrm, up));
                W.Fz = Fz;

                float sMu, sCrr;
                if (W.onGround)
                {
                    W.surface = ground.SurfaceAt(W.contact.x, W.contact.z);
                    var sp = SurfaceProps.Get(W.surface);
                    W.depth = Mathf.Max(W.tgt, -ground.DeformAt(W.contact.x, W.contact.z));
                    sMu = sp.grip * (W.surface == SurfaceKind.Camur ? 1f - Mathf.Min(0.2f, W.depth * 0.4f) : 1f);
                    // izin içinde yuvarlanmak zor: derinlik direnci artırır
                    sCrr = sp.rolling + W.depth * 0.45f * ground.softness;
                }
                else
                {
                    W.depth = 0f;
                    GetSurface(W.collider, out sMu, out sCrr, out W.surface);
                }

                // zemin geçişinde tutuş birden zıplamasın: teker yol aldıkça yeni değere yaklaşır
                if (W.muS < 0f) { W.muS = sMu; W.crrS = sCrr; }
                else
                {
                    float travel = (Mathf.Abs(W.vLong) + 0.3f) * dt / Mathf.Max(0.05f, c.surfaceBlendDistance);
                    float kb = Mathf.Clamp01(travel * 2.5f);
                    W.muS += (sMu - W.muS) * kb;
                    W.crrS += (sCrr - W.crrS) * kb;
                }
                sMu = W.muS; sCrr = W.crrS;

                // Teker yönü (ön tekerler direksiyonla döner), zemine yatırılmış
                Vector3 fwW = spec.front ? Quaternion.AngleAxis(steer * Mathf.Rad2Deg, up) * fw : fw;
                Vector3 fwG = Vector3.ProjectOnPlane(fwW, nrm).normalized;
                Vector3 rtG = Vector3.Cross(nrm, fwG);

                Vector3 vc = rb.GetPointVelocity(W.contact);
                float vLong = Vector3.Dot(vc, fwG), vLat = Vector3.Dot(vc, rtG);
                W.vLong = vLong; W.vLat = vLat;

                float loadK = Mathf.Clamp(1f - c.loadSensitivity * (Fz / staticLoad - 1f), 0.72f, 1.1f);
                float mu = sMu * c.gripMul * loadK;
                float maxF = mu * Fz;

                // Boyuna
                bool driven = Awd || !spec.front;
                bool hbWheel = inHb && !spec.front;
                float Fd = driven ? wheelTorque / nd / r : 0f;
                float bdir = -Mathf.Clamp(vLong / 0.4f, -1f, 1f);
                // fren dağılımı (ön ağırlıklı) + ABS: tutuşun bir kısmı hep yanal kuvvete kalsın
                float bias = spec.front ? c.brakeBias : 1f - c.brakeBias;
                float Fb = bdir * brk * bias * c.brakeStrength * staticLoad;
                Fb = Mathf.Clamp(Fb, -maxF * c.absLimit, maxF * c.absLimit);
                Fb += bdir * hold * Fz;
                if (hbWheel) Fb = bdir * Fz * 0.9f;
                float Frr = -Mathf.Clamp(vLong / 0.5f, -1f, 1f) * sCrr * Fz;

                float Fx = Fd + Fb;
                float spin = 0f;
                if (Mathf.Abs(Fx) > maxF)
                {
                    if (Mathf.Abs(Fd) > 0.1f && thr > 0.1f && !hbWheel)
                        spin = Mathf.Clamp01((Mathf.Abs(Fx) - maxF) / maxF);
                    Fx = Mathf.Sign(Fx) * maxF * (spin > 0f ? 0.85f : 0.95f);
                }
                if (hbWheel && Mathf.Abs(vLong) > 0.5f) spin = Mathf.Max(spin, 0.4f);
                W.spin += (spin - W.spin) * Mathf.Min(1f, dt * 8f);
                float FxTire = Fx;
                Fx += Frr;

                // Yanal (Pacejka benzeri), sürtünme dairesinin kalanıyla sınırlı
                float alpha = Mathf.Atan2(vLat, Mathf.Abs(vLong) + 0.6f);
                W.slipAngle = alpha;
                float Fy = -mu * Fz * Mathf.Sin(c.pacC * Mathf.Atan(c.pacB * alpha));
                float lim = Mathf.Sqrt(Mathf.Max(0f, maxF * maxF - Mathf.Min(maxF * maxF, FxTire * FxTire)));
                Fy = Mathf.Clamp(Fy * (hbWheel ? 0.45f : 1f), -lim, lim);
                Fy *= Mathf.Min(1f, Mathf.Sqrt(vLong * vLong + vLat * vLat) / 1.2f + 0.3f);

                rb.AddForceAtPosition(fwG * Fx + rtG * Fy, W.contact);
            }

            // Hava direnci
            rb.AddForce(-c.aeroDrag * speed * v);

            if (ground != null) DeformGround(ground, dt);
        }

        /// <summary>Tekerlerin zemine iz açması (demodaki deformFrame).</summary>
        void DeformGround(DeformableGround ground, float dt)
        {
            var c = config;
            float hw = c.tireWidth * 0.5f;
            for (int i = 0; i < Wheels.Length; i++)
            {
                var W = Wheels[i];
                if (!W.grounded || !W.onGround || W.Fz < 200f) { W.hasLast = false; W.tgt *= 0.9f; continue; }

                var sp = SurfaceProps.Get(W.surface);
                float cx = W.contact.x, cz = W.contact.z;
                float speedW = Mathf.Abs(W.vLong);
                float k = ground.softness;
                float depth = 0f, wearAdd;

                if (sp.maxDepth > 0f)
                {
                    float loadF = Mathf.Min(1.7f, W.Fz / 4200f);
                    depth = (sp.baseDepth + sp.load * loadF / (1f + speedW * 0.05f)) * k;
                    float here = Mathf.Max(0f, -ground.DeformAt(cx, cz));
                    depth = Mathf.Max(depth, here + sp.dig * W.spin * dt * k * (1f + W.spin));
                    depth = Mathf.Min(depth, sp.maxDepth * Mathf.Min(1.5f, k));
                    W.tgt += (Mathf.Min(depth, Mathf.Max(here, depth)) - W.tgt) * Mathf.Min(1f, dt * 20f);
                    wearAdd = W.surface == SurfaceKind.Kar ? W.spin * dt * 2f : dt * 0.6f + W.spin * dt;
                }
                else
                {
                    W.tgt = 0f;
                    // asfaltta sadece patinaj / kayma izi
                    wearAdd = (W.spin > 0.25f || Mathf.Abs(W.slipAngle) > 0.25f) && speedW > 1.5f ? dt * 1.5f : 0f;
                }

                if (depth <= 0f && wearAdd <= 0f) { W.hasLast = false; continue; }

                if (W.hasLast)
                {
                    float dx = cx - W.last.x, dz = cz - W.last.y;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (dist > 3f) { W.last = new Vector2(cx, cz); continue; }
                    int steps = Mathf.Min(40, Mathf.Max(1, Mathf.CeilToInt(dist / 0.1f)));
                    for (int s = 1; s <= steps; s++)
                    {
                        float t = s / (float)steps;
                        ground.Stamp(W.last.x + dx * t, W.last.y + dz * t, depth, hw, sp.berm, wearAdd / steps, W.surface);
                    }
                }
                else ground.Stamp(cx, cz, depth, hw, sp.berm, wearAdd, W.surface);

                W.last = new Vector2(cx, cz);
                W.hasLast = true;
            }
        }

        bool CastWheel(Vector3 origin, Vector3 dir, float maxDist, out RaycastHit best)
        {
            int count = Physics.RaycastNonAlloc(origin, dir, hits, maxDist, groundMask, QueryTriggerInteraction.Ignore);
            best = default;
            float bestDist = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                if (h.collider.attachedRigidbody == rb) continue; // kendi gövdemiz
                var dg = DeformableGround.Instance;
                if (dg != null && dg.IsChunkCollider(h.collider)) continue; // zemin ayrıca, doğrudan okunuyor
                if (h.distance < bestDist) { bestDist = h.distance; best = h; }
            }
            return bestDist < float.MaxValue;
        }

        void GetSurface(Collider col, out float mu, out float crr, out SurfaceKind kind)
        {
            SurfaceTag tag = null;
            if (col != null)
            {
                if (!surfaceCache.TryGetValue(col, out tag))
                {
                    col.TryGetComponent(out tag);
                    surfaceCache[col] = tag;
                }
            }
            if (tag != null) { mu = tag.grip; crr = tag.rolling; kind = tag.kind; }
            else { kind = SurfaceKind.Asfalt; SurfaceTag.Preset(kind, out mu, out crr); }
        }

        // ---------- Görsel ----------

        void LateUpdate()
        {
            if (wheelVisuals == null || Wheels == null || config == null) return;
            var c = config;
            float dt = Time.deltaTime;
            for (int i = 0; i < wheelVisuals.Length && i < Wheels.Length; i++)
            {
                var t = wheelVisuals[i];
                if (t == null) continue;
                var W = Wheels[i];
                var spec = c.wheels[i];
                Vector3 origin = transform.TransformPoint(spec.mount);
                t.position = origin - transform.up * (c.restLength - W.comp);

                bool driven = Awd || !spec.front;
                float spinBoost = driven ? W.spin * 25f * (Gear == -1 ? -1f : 1f) : 0f;
                W.spinAngle += (W.vLong / c.wheelRadius + spinBoost) * dt * Mathf.Rad2Deg;
                W.spinAngle %= 360f;

                float yaw = spec.front ? steer * Mathf.Rad2Deg : 0f;
                t.rotation = transform.rotation * Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(W.spinAngle, 0f, 0f);
            }
        }

        void OnDrawGizmosSelected()
        {
            if (config == null) return;
            Gizmos.color = Color.yellow;
            foreach (var w in config.wheels)
            {
                Vector3 o = transform.TransformPoint(w.mount);
                Gizmos.DrawLine(o, o - transform.up * (config.restLength + config.wheelRadius));
                Gizmos.DrawWireSphere(o - transform.up * config.restLength, config.wheelRadius);
            }
            Gizmos.color = Color.red;
            Gizmos.DrawSphere(transform.TransformPoint(config.centerOfMass), 0.08f);
        }
    }
}
