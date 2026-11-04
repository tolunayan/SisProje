using UnityEngine;
using UnityEngine.InputSystem;
using Sis.Core;
using Sis.UI;
using Sis.World;

namespace Sis.Player
{
    /// <summary>
    /// Aletler, toplama ve etkileşim: 1 el, 2 balta, 3 kazma, 4 meşale.
    /// Sol tık vuruş; basılı tutunca vuruş kendiliğinden tekrar eder.
    /// Nişan alınan hedef: ağaç / kaya (can), yerdeki eşya (E al), etkileşim (E: ateş, sandık).
    /// Birinci şahısta eldeki alet ekranın sağ altında görünür ve vuruşta sallanır.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(Inventory))]
    public class PlayerTools : MonoBehaviour
    {
        [Header("Görsel (el modeli)")]
        public Material handleMat;
        public Material axeHeadMat;
        public Material pickHeadMat;

        [Header("Ayarlar")]
        [Tooltip("Vuruş menzili (gözden, m).")]
        public float reach = 2.8f;
        [Tooltip("Bir vuruşun süresi (sn).")]
        public float swingTime = 0.55f;
        [Tooltip("Toplama menzili (m).")]
        public float pickupRange = 2.2f;
        [Tooltip("Bir meşalenin yanma süresi (sn).")]
        public float torchBurn = 240f;

        public ToolKind Current { get; private set; } = ToolKind.Balta;

        PlayerController pc;
        Inventory inv;
        Transform vmRoot, vmAxe, vmPick, vmTorch;
        Light torchLight;
        ParticleSystem torchFlame;
        float swingT = -1f, torchLeft, holdTime;
        bool hitDone;
        Harvestable aimH;
        Vector3 aimPoint;
        Pickup aimP;
        Interactable aimI;
        string toast;
        float toastT, hpShowT;

        void Awake()
        {
            pc = GetComponent<PlayerController>();
            inv = GetComponent<Inventory>();
        }

        void Start() => BuildViewModel();

        void BuildViewModel()
        {
            if (pc.cam == null) return;
            vmRoot = new GameObject("El modeli").transform;
            vmRoot.SetParent(pc.cam.transform, false);
            vmRoot.localPosition = new Vector3(0.42f, -0.42f, 0.75f);

            vmAxe = new GameObject("Balta").transform;
            vmAxe.SetParent(vmRoot, false);
            Part(vmAxe, PrimitiveType.Cylinder, handleMat, new Vector3(0f, 0.12f, 0f), new Vector3(0.045f, 0.32f, 0.045f), Quaternion.identity);
            Part(vmAxe, PrimitiveType.Cube, axeHeadMat, new Vector3(0f, 0.4f, 0.07f), new Vector3(0.035f, 0.13f, 0.2f), Quaternion.identity);

            vmPick = new GameObject("Kazma").transform;
            vmPick.SetParent(vmRoot, false);
            Part(vmPick, PrimitiveType.Cylinder, handleMat, new Vector3(0f, 0.12f, 0f), new Vector3(0.045f, 0.32f, 0.045f), Quaternion.identity);
            Part(vmPick, PrimitiveType.Cube, pickHeadMat, new Vector3(0f, 0.42f, 0f), new Vector3(0.04f, 0.05f, 0.42f), Quaternion.Euler(8f, 0f, 0f));

            vmTorch = new GameObject("Meşale").transform;
            vmTorch.SetParent(vmRoot, false);
            vmTorch.localPosition = new Vector3(-0.08f, 0f, 0.05f);
            Part(vmTorch, PrimitiveType.Cylinder, handleMat, new Vector3(0f, 0.14f, 0f), new Vector3(0.04f, 0.3f, 0.04f), Quaternion.identity);
            var wrap = Part(vmTorch, PrimitiveType.Cylinder, handleMat, new Vector3(0f, 0.42f, 0f), new Vector3(0.065f, 0.06f, 0.065f), Quaternion.identity);
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", new Color(0.18f, 0.13f, 0.09f));
            wrap.GetComponent<Renderer>().SetPropertyBlock(mpb);
            var rs = ResourceScatter.Instance;
            if (rs != null && rs.fireMat != null)
            {
                torchFlame = Fx.Flames(vmTorch, new Vector3(0f, 0.46f, 0f), rs.fireMat, 0.32f);
                var m = torchFlame.main; m.simulationSpace = ParticleSystemSimulationSpace.Local;
                foreach (var r in torchFlame.GetComponentsInChildren<Renderer>()) r.gameObject.layer = vmRoot.gameObject.layer;
            }

            // meşale ışığı oyuncunun üstünde (üçüncü şahısta da yansın)
            var lg = new GameObject("Meşale ışığı");
            lg.transform.SetParent(transform, false);
            lg.transform.localPosition = new Vector3(0.35f, 1.7f, 0.4f);
            torchLight = lg.AddComponent<Light>();
            torchLight.type = LightType.Point;
            torchLight.color = new Color(1f, 0.62f, 0.3f);
            torchLight.range = 10f;
            torchLight.intensity = 2.2f;
            torchLight.shadows = LightShadows.Soft;
            torchLight.enabled = false;

            vmRoot.localRotation = Quaternion.Euler(-10f, -12f, 0f);
            UpdateViewModelVisibility();
        }

        static GameObject Part(Transform parent, PrimitiveType t, Material m, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = rot;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        void UpdateViewModelVisibility()
        {
            if (vmRoot == null) return;
            bool fp = !pc.InVehicle && !pc.ThirdPerson && !UiState.Placing;
            vmRoot.gameObject.SetActive(fp && Current != ToolKind.El);
            vmAxe.gameObject.SetActive(Current == ToolKind.Balta);
            vmPick.gameObject.SetActive(Current == ToolKind.Kazma);
            vmTorch.gameObject.SetActive(Current == ToolKind.Mesale);
            bool torchOn = Current == ToolKind.Mesale && !pc.InVehicle;
            if (torchLight != null) torchLight.enabled = torchOn;
            if (torchFlame != null && torchOn && !torchFlame.isPlaying) torchFlame.Play();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (toastT > 0f) toastT -= dt;
            if (hpShowT > 0f) hpShowT -= dt;
            var k = Keyboard.current;
            var m = Mouse.current;

            TickTorch(dt);

            if (pc.InVehicle)
            {
                aimH = null; aimP = null; aimI = null; swingT = -1f;
                UpdateViewModelVisibility();
                return;
            }

            if (k != null && !UiState.MenuOpen)
            {
                if (k.digit1Key.wasPressedThisFrame) Select(ToolKind.El);
                if (k.digit2Key.wasPressedThisFrame) Select(ToolKind.Balta);
                if (k.digit3Key.wasPressedThisFrame) Select(ToolKind.Kazma);
                if (k.digit4Key.wasPressedThisFrame) Select(ToolKind.Mesale);
            }

            Aim();

            // vuruş: tık ya da basılı tutma (kilit açıkken; menü / yerleştirme yokken)
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            bool canAct = locked && !UiState.MenuOpen && !UiState.Placing;
            bool held = m != null && m.leftButton.isPressed;
            holdTime = held ? holdTime + dt : 0f;
            if (canAct && held && swingT < 0f)
            {
                if (Current == ToolKind.El || Current == ToolKind.Mesale)
                {
                    if (m.leftButton.wasPressedThisFrame && aimH != null) Toast("Bunun için alet lazım — 2 balta, 3 kazma");
                }
                else if (m.leftButton.wasPressedThisFrame || holdTime > 0.05f) { swingT = 0f; hitDone = false; }
            }

            if (swingT >= 0f)
            {
                swingT += dt / swingTime;
                if (!hitDone && swingT >= 0.45f) { hitDone = true; DoHit(); }
                if (swingT >= 1f) swingT = -1f;
            }

            AnimateViewModel();
            UpdateViewModelVisibility();
        }

        void TickTorch(float dt)
        {
            if (Current != ToolKind.Mesale) return;
            if (torchLeft <= 0f)
            {
                // yeni meşale yak
                if (inv.Remove(Items.Mesale, 1)) torchLeft = torchBurn;
                else { Select(ToolKind.El); Toast("Meşale bitti"); return; }
            }
            torchLeft -= dt;
            if (torchLight != null)
            {
                float f = Mathf.PerlinNoise(Time.time * 9f, 1.7f) * 0.5f + Mathf.PerlinNoise(Time.time * 23f, 5.2f) * 0.3f;
                float fade = Mathf.Clamp01(torchLeft / 20f) * 0.6f + 0.4f;
                torchLight.intensity = (1.6f + f * 1.1f) * fade;
            }
            if (torchLeft <= 0f) Toast("Meşale söndü");
        }

        /// <summary>Eldeki aleti değiştirir. Meşale ancak çantada varsa (ya da yanan varsa).</summary>
        public void Select(ToolKind t)
        {
            if (t == ToolKind.Mesale && torchLeft <= 0f && inv.Count(Items.Mesale) == 0)
            {
                Toast("Meşalen yok — Tab → Üretim");
                return;
            }
            if (t == ToolKind.Mesale && Current == ToolKind.Mesale) t = ToolKind.El; // tekrar basınca indir
            Current = t;
            swingT = -1f;
            UpdateViewModelVisibility();
        }

        void Aim()
        {
            aimH = null; aimP = null; aimI = null;
            if (pc.cam == null || UiState.MenuOpen) return;
            Transform c = pc.cam.transform;
            Vector3 eye = transform.position + Vector3.up * pc.eyeHeight;
            float extra = Vector3.Distance(c.position, eye);
            var hits = Physics.RaycastAll(c.position, c.forward, reach + extra, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue; // kendimiz
                if (h.distance < extra * 0.9f) continue;                 // 3. şahısta kameranın arkası
                if (h.distance >= best) continue;
                best = h.distance;
                aimH = h.collider.GetComponentInParent<Harvestable>();
                aimP = h.collider.GetComponentInParent<Pickup>();
                aimI = h.collider.GetComponentInParent<Interactable>();
                aimPoint = h.point;
            }
            if (aimH != null && aimH.Dead) aimH = null;
            if (aimP != null && Vector3.Distance(aimP.transform.position, transform.position) > pickupRange + 0.8f) aimP = null;
        }

        void DoHit()
        {
            if (aimH == null) return;
            if (aimH.RequiredTool != Current)
            {
                Toast(aimH.RequiredTool == ToolKind.Balta ? "Bunun için balta lazım (2)" : "Bunun için kazma lazım (3)");
                pc.AddShake(0.02f);
                return;
            }
            Vector3 dir = aimH.transform.position - transform.position;
            aimH.Hit(1f, aimPoint, dir);
            hpShowT = 3f;
            pc.AddShake(aimH.Dead ? 0.09f : 0.045f);
        }

        void AnimateViewModel()
        {
            if (vmRoot == null) return;
            float pose = 0f;
            if (swingT >= 0f)
            {
                // kaldır (geri) → hızlı indir → toparla
                float t = swingT;
                pose = t < 0.35f ? Mathf.Lerp(0f, -1f, t / 0.35f)
                     : t < 0.5f ? Mathf.Lerp(-1f, 1.1f, (t - 0.35f) / 0.15f)
                     : Mathf.Lerp(1.1f, 0f, (t - 0.5f) / 0.5f);
            }
            // meşale: hafif sallanma
            float idle = Current == ToolKind.Mesale ? Mathf.Sin(Time.time * 1.6f) * 2f : 0f;
            vmRoot.localRotation = Quaternion.Euler(-10f + pose * 55f + idle, -12f + pose * 8f, pose * -10f);
        }

        /// <summary>E'ye basılınca PlayerController çağırır. Toplanacak bir şey varsa toplar ve true döner.</summary>
        public bool TryCollect()
        {
            if (UiState.MenuOpen) return false;
            Pickup p = aimP;
            if (p == null && aimI == null)
            {
                // nişan almasan da ayağının dibindekini al
                float bd = pickupRange;
                foreach (var c in Physics.OverlapSphere(transform.position + Vector3.up * 0.5f, pickupRange, ~0, QueryTriggerInteraction.Ignore))
                {
                    var pk = c.GetComponentInParent<Pickup>();
                    if (pk == null) continue;
                    float d = Vector3.Distance(pk.transform.position, transform.position);
                    if (d < bd) { bd = d; p = pk; }
                }
            }
            if (p == null) return false;
            inv.Add(p.itemId, p.count);
            Toast($"+{p.count} {Items.Name(p.itemId)}  <color=#999>({inv.Count(p.itemId)})</color>");
            Destroy(p.gameObject);
            aimP = null;
            return true;
        }

        /// <summary>E: nişan alınan etkileşimli şey (ateş, sandık).</summary>
        public bool TryInteract()
        {
            if (aimI == null || UiState.MenuOpen) return false;
            if ((aimI.transform.position - transform.position).sqrMagnitude > (reach + 1.5f) * (reach + 1.5f)) return false;
            return aimI.Interact(gameObject);
        }

        public bool HasPickupNearby => aimP != null || aimI != null;

        public void Toast(string s) { toast = s; toastT = 1.8f; }

        // ---------------- Arayüz (geçici, IMGUI) ----------------

        static readonly string[] toolIds = { "el", "balta", "kazma", "mesale" };
        static readonly string[] toolNames = { "El", "Balta", "Kazma", "Meşale" };

        void OnGUI()
        {
            if (UiState.MenuOpen) return;
            UiSkin.Ensure();
            float w = Screen.width, h = Screen.height;

            if (!pc.InVehicle && !UiState.Placing)
            {
                // nişangâh: küçük nokta
                bool target = aimH != null || aimP != null || aimI != null;
                float ds = target ? 6f : 4f;
                UiSkin.Fill(new Rect(w / 2 - ds / 2, h / 2 - ds / 2, ds, ds), new Color(1f, 1f, 1f, target ? 0.9f : 0.5f));

                string line1 = null, line2 = null;
                if (aimI != null)
                {
                    line1 = aimI.Title;
                    line2 = aimI.Prompt(gameObject);
                }
                else if (aimH != null)
                {
                    line1 = aimH.DisplayName;
                    if (aimH.RequiredTool != Current)
                        line2 = $"<color=#999>{(aimH.RequiredTool == ToolKind.Balta ? "Balta" : "Kazma")} lazım ({(aimH.RequiredTool == ToolKind.Balta ? 2 : 3)})</color>";
                }
                else if (aimP != null) line2 = $"<b>E</b>  {aimP.Label} al";

                float y = h / 2 + 20f;
                if (line1 != null) { GUI.Label(new Rect(0, y, w, 22), $"<b>{line1}</b>", UiSkin.Center); y += 22f; }
                if (aimH != null && (hpShowT > 0f || aimH.Hp < aimH.maxHp))
                {
                    float bw = 90f, frac = Mathf.Clamp01(aimH.Hp / aimH.maxHp);
                    UiSkin.Fill(new Rect(w / 2 - bw / 2, y + 4f, bw, 3f), new Color(1f, 1f, 1f, 0.15f));
                    UiSkin.Fill(new Rect(w / 2 - bw / 2, y + 4f, bw * frac, 3f), UiSkin.Accent);
                    y += 12f;
                }
                if (line2 != null) GUI.Label(new Rect(0, y, w, 22), line2, UiSkin.Hint);

                // alet çubuğu: ikonlu, ince; seçili olan vurgulu
                float cell = 52f, gap = 6f;
                float total = 4 * cell + 3 * gap;
                float x0 = w / 2 - total / 2, y0 = h - cell - 22f;
                for (int i = 0; i < 4; i++)
                {
                    var r = new Rect(x0 + i * (cell + gap), y0, cell, cell);
                    bool on = (int)Current == i;
                    bool avail = i != 3 || inv.Count(Items.Mesale) > 0 || torchLeft > 0f;
                    GUI.Box(r, GUIContent.none, on ? UiSkin.SlotSel : UiSkin.Slot);
                    var old = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, avail ? (on ? 1f : 0.7f) : 0.25f);
                    GUI.DrawTexture(new Rect(r.x + 8f, r.y + 6f, cell - 16f, cell - 16f), ItemIcons.Get(toolIds[i]), ScaleMode.ScaleToFit);
                    GUI.color = old;
                    GUI.Label(new Rect(r.x + 5f, r.y + 2f, 20f, 14f), $"<size=10>{i + 1}</size>", UiSkin.Small);
                    if (i == 3 && inv.Count(Items.Mesale) > 0)
                        GUI.Label(new Rect(r.x, r.y, r.width - 5f, r.height - 2f), $"<size=11>{inv.Count(Items.Mesale)}</size>", UiSkin.Count);
                    if (i == 3 && on && torchLeft > 0f)
                        UiSkin.Fill(new Rect(r.x + 6f, r.yMax - 5f, (cell - 12f) * Mathf.Clamp01(torchLeft / torchBurn), 2f), UiSkin.Accent);
                }
                if (Current != ToolKind.El)
                    GUI.Label(new Rect(0, y0 - 22f, w, 18f), $"<size=12>{toolNames[(int)Current]}</size>", UiSkin.Hint);

                // sıcak bölge
                var fire = Campfire.WarmAt(transform.position);
                if (fire != null)
                    GUI.Label(new Rect(16f, h - 40f, 300f, 22f), "<color=#ffb070>●</color>  Ateşin yanında — ısınıyorsun", UiSkin.Small);
                if (inv.Overweight)
                    GUI.Label(new Rect(16f, h - 62f, 300f, 22f), $"<color=#{UiSkin.Hex(UiSkin.Bad)}>●</color>  Çok yüklüsün — yavaşladın", UiSkin.Small);
            }

            if (toastT > 0f)
            {
                var c = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(toastT * 3f));
                var content = new GUIContent(toast);
                var size = UiSkin.Pill.CalcSize(content);
                GUI.Box(new Rect(w / 2 - size.x / 2, h * 0.66f, size.x, 30f), content, UiSkin.Pill);
                GUI.color = c;
            }
        }
    }
}
