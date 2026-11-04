using UnityEngine;
using UnityEngine.InputSystem;
using Sis.World;

namespace Sis.Player
{
    /// <summary>
    /// Aletler ve toplama: 1 el, 2 balta, 3 kazma; sol tık vuruş; nişan alınan hedefin adı ve canı;
    /// E ile yerdeki eşyayı toplama (PlayerController çağırır); Tab envanter.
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

        public ToolKind Current { get; private set; } = ToolKind.Balta;

        PlayerController pc;
        Inventory inv;
        Transform vmRoot, vmAxe, vmPick;
        float swingT = -1f;
        bool hitDone, wasLocked, showInv;
        Harvestable aimH;
        Vector3 aimPoint;
        Pickup aimP;
        string toast;
        float toastT;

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

            vmRoot.localRotation = Quaternion.Euler(-10f, -12f, 0f);
            UpdateViewModelVisibility();
        }

        static void Part(Transform parent, PrimitiveType t, Material m, Vector3 pos, Vector3 scale, Quaternion rot)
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
        }

        void UpdateViewModelVisibility()
        {
            if (vmRoot == null) return;
            bool fp = !pc.InVehicle && !pc.ThirdPerson;
            vmRoot.gameObject.SetActive(fp && Current != ToolKind.El);
            vmAxe.gameObject.SetActive(Current == ToolKind.Balta);
            vmPick.gameObject.SetActive(Current == ToolKind.Kazma);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (toastT > 0f) toastT -= dt;
            var k = Keyboard.current;
            var m = Mouse.current;

            if (k != null && k.tabKey.wasPressedThisFrame) showInv = !showInv;

            if (pc.InVehicle)
            {
                aimH = null; aimP = null; swingT = -1f;
                UpdateViewModelVisibility();
                wasLocked = false;
                return;
            }

            if (k != null)
            {
                if (k.digit1Key.wasPressedThisFrame) Select(ToolKind.El);
                if (k.digit2Key.wasPressedThisFrame) Select(ToolKind.Balta);
                if (k.digit3Key.wasPressedThisFrame) Select(ToolKind.Kazma);
            }

            Aim();

            // ilk tık fareyi kilitler; vuruş ancak kilit zaten açıkken
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            if (m != null && m.leftButton.wasPressedThisFrame && wasLocked && swingT < 0f)
            {
                if (Current == ToolKind.El) Toast("Elinle kesemezsin — 2 balta, 3 kazma");
                else { swingT = 0f; hitDone = false; }
            }
            wasLocked = locked;

            if (swingT >= 0f)
            {
                swingT += dt / swingTime;
                if (!hitDone && swingT >= 0.45f) { hitDone = true; DoHit(); }
                if (swingT >= 1f) swingT = -1f;
            }

            AnimateViewModel();
            UpdateViewModelVisibility();
        }

        void Select(ToolKind t)
        {
            Current = t;
            swingT = -1f;
            UpdateViewModelVisibility();
        }

        void Aim()
        {
            aimH = null; aimP = null;
            if (pc.cam == null) return;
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
            vmRoot.localRotation = Quaternion.Euler(-10f + pose * 55f, -12f + pose * 8f, pose * -10f);
        }

        /// <summary>E'ye basılınca PlayerController çağırır. Toplanacak bir şey varsa toplar ve true döner.</summary>
        public bool TryCollect()
        {
            Pickup p = aimP;
            if (p == null)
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
            Toast($"+{p.count} {Items.Name(p.itemId)}  ({inv.Count(p.itemId)})");
            Destroy(p.gameObject);
            aimP = null;
            return true;
        }

        public bool HasPickupNearby => aimP != null;

        void Toast(string s) { toast = s; toastT = 1.6f; }

        // ---------------- Arayüz (geçici, IMGUI) ----------------

        GUIStyle mid, small, slot;
        void OnGUI()
        {
            mid ??= new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, richText = true };
            small ??= new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleCenter, richText = true };
            slot ??= new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.MiddleCenter, richText = true };
            float w = Screen.width, h = Screen.height;

            if (!pc.InVehicle)
            {
                // nişan alınan hedef: ad + dayanıklılık
                if (aimH != null)
                {
                    GUI.Label(new Rect(0, h / 2 + 18, w, 22), $"<b>{aimH.DisplayName}</b>", mid);
                    float bw = 120f, frac = Mathf.Clamp01(aimH.Hp / aimH.maxHp);
                    GUI.Box(new Rect(w / 2 - bw / 2, h / 2 + 42, bw, 6), GUIContent.none);
                    var old = GUI.color;
                    GUI.color = new Color(1f, 0.6f, 0.25f);
                    GUI.DrawTexture(new Rect(w / 2 - bw / 2, h / 2 + 42, bw * frac, 6), Texture2D.whiteTexture);
                    GUI.color = old;
                }
                else if (aimP != null)
                {
                    GUI.Label(new Rect(0, h / 2 + 18, w, 22), $"<b>E</b>  {aimP.Label} — al", mid);
                }

                // alet çubuğu
                string[] names = { "El", "Balta", "Kazma" };
                float sw = 74f, sh = 40f, x0 = w / 2 - sw * 1.5f - 4f, y0 = h - 86f;
                for (int i = 0; i < 3; i++)
                {
                    bool on = (int)Current == i;
                    string label = on ? $"<b><color=#ffb070>{i + 1}  {names[i]}</color></b>" : $"<color=#ccc>{i + 1}  {names[i]}</color>";
                    GUI.Box(new Rect(x0 + i * (sw + 4f), y0, sw, sh), label, slot);
                }
            }

            if (toastT > 0f)
                GUI.Label(new Rect(0, h * 0.64f, w, 26), $"<color=#ffd9a8>{toast}</color>", mid);

            if (showInv)
            {
                float pw = 260f, ph = 60f + Mathf.Max(1, inv.Order.Count) * 24f;
                var r = new Rect(w - pw - 16f, 16f, pw, ph);
                GUI.Box(r, GUIContent.none);
                GUI.Box(r, GUIContent.none);
                GUI.Label(new Rect(r.x, r.y + 8, pw, 22), "<b>Envanter</b>  <color=#999>(Tab)</color>", mid);
                if (inv.Order.Count == 0)
                    GUI.Label(new Rect(r.x, r.y + 36, pw, 22), "<color=#999>Boş</color>", small);
                for (int i = 0; i < inv.Order.Count; i++)
                {
                    string id = inv.Order[i];
                    GUI.Label(new Rect(r.x, r.y + 36 + i * 24, pw, 22), $"{Items.Name(id)}   <b>{inv.Count(id)}</b>", small);
                }
            }
        }
    }
}
