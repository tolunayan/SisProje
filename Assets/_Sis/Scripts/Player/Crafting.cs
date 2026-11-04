using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Sis.Core;
using Sis.Ground;
using Sis.World;

namespace Sis.Player
{
    /// <summary>
    /// Üretim tarifleri ve yerleştirme.
    /// Yerleştirilebilir bir şey üretilince (ya da envanterden "Yerleştir" denince) önünde yarı saydam önizleme çıkar:
    /// sol tık koy, R / tekerlek döndür, sağ tık / Esc vazgeç.
    /// </summary>
    [RequireComponent(typeof(Inventory))]
    public class Crafting : MonoBehaviour
    {
        public class Recipe
        {
            public string output;
            public int count = 1;
            public (string id, int n)[] needs;
            public string note;
        }

        public static readonly Recipe[] Recipes =
        {
            new Recipe { output = Items.Odun, count = 3, needs = new[] { (Items.Kutuk, 1) }, note = "Bir kütüğü yar, üç odun çıkar." },
            new Recipe { output = Items.KampAtesi, needs = new[] { (Items.Tas, 4), (Items.Odun, 2) }, note = "Taş çember ve iki odun. Yerleştirince E ile yak." },
            new Recipe { output = Items.Mesale, needs = new[] { (Items.Odun, 1) }, note = "Odunun ucunu reçineyle sar. Yaklaşık dört dakika yanar." },
            new Recipe { output = Items.Sandik, needs = new[] { (Items.Kutuk, 3) }, note = "Kütüklerden kaba bir sandık." },
            new Recipe { output = Items.Siginak, needs = new[] { (Items.Kutuk, 4), (Items.Odun, 4) }, note = "Yarım çatı. Rüzgârı arkana al." },
        };

        [Tooltip("Yerleştirme menzili (m).")]
        public float placeRange = 6f;

        Inventory inv;
        PlayerController pc;
        PlayerTools tools;

        string placingId;
        GameObject ghost;
        float ghostYaw;
        bool ghostValid;
        Renderer[] ghostRenderers;

        public bool IsPlacing => placingId != null;
        public string PlacingId => placingId;

        void Awake()
        {
            inv = GetComponent<Inventory>();
            pc = GetComponent<PlayerController>();
            tools = GetComponent<PlayerTools>();
        }

        public bool CanCraft(Recipe r)
        {
            foreach (var (id, n) in r.needs) if (inv.Count(id) < n) return false;
            return true;
        }

        public bool Craft(Recipe r)
        {
            if (!CanCraft(r)) return false;
            foreach (var (id, n) in r.needs) inv.Remove(id, n);
            inv.Add(r.output, r.count);
            tools?.Toast($"Üretildi: {Items.Name(r.output)}{(r.count > 1 ? " ×" + r.count : "")}");
            return true;
        }

        // ---------------- Yerleştirme ----------------

        public void BeginPlace(string id)
        {
            if (!Items.IsPlaceable(id) || inv.Count(id) == 0) return;
            CancelPlace();
            placingId = id;
            ghost = Buildables.Build(id, true);
            if (ghost == null) { placingId = null; return; }
            ghost.name = "Önizleme";
            ghostRenderers = ghost.GetComponentsInChildren<Renderer>();
            foreach (var r in ghostRenderers) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ghostYaw = transform.eulerAngles.y + 180f; // ön yüzü oyuncuya baksın
            UiState.Placing = true;
        }

        public void CancelPlace()
        {
            if (ghost != null) Destroy(ghost);
            ghost = null;
            placingId = null;
            UiState.Placing = false;
        }

        void Update()
        {
            if (!IsPlacing) return;
            if (pc != null && pc.InVehicle) { CancelPlace(); return; }
            var k = Keyboard.current;
            var m = Mouse.current;

            if ((m != null && m.rightButton.wasPressedThisFrame) || (k != null && k.escapeKey.wasPressedThisFrame))
            {
                CancelPlace();
                return;
            }
            if (k != null && k.rKey.wasPressedThisFrame) ghostYaw += 45f;
            if (m != null) ghostYaw += m.scroll.ReadValue().y * 0.12f;

            // konum: kameranın baktığı yer (menzil içinde), yoksa önümüzde yere
            Camera cam = pc != null ? pc.cam : Camera.main;
            if (cam == null) return;
            Vector3 p;
            Vector3 nrm = Vector3.up;
            bool hitSomething = false;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            p = transform.position + transform.forward * 2.5f;
            foreach (var h in Physics.RaycastAll(ray, placeRange + 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if ((h.point - transform.position).magnitude > placeRange) continue;
                if (!hitSomething || (h.point - ray.origin).sqrMagnitude < (p - ray.origin).sqrMagnitude)
                {
                    p = h.point; nrm = h.normal; hitSomething = true;
                }
            }
            var g = DeformableGround.Instance;
            if (!hitSomething && g != null && g.Contains(p.x, p.z)) p.y = g.Height(p.x, p.z);

            ghost.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, ghostYaw, 0f));

            // geçerli mi: yeterince düz, çok yakın değil, başka bir şeyin içine girmiyor
            float rad = Buildables.Radius(placingId);
            bool flat = nrm.y > 0.8f;
            bool notOnMe = new Vector2(p.x - transform.position.x, p.z - transform.position.z).magnitude > rad * 0.6f + 0.4f;
            bool clear = true;
            foreach (var c in Physics.OverlapSphere(p + Vector3.up * (rad * 0.6f + 0.2f), rad * 0.8f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(ghost.transform)) continue;
                if (g != null && g.IsChunkCollider(c)) continue;
                if (c.bounds.max.y < p.y + 0.2f) continue; // zemin gibi düz şeyler
                clear = false; break;
            }
            ghostValid = flat && clear && notOnMe;
            var rs = ResourceScatter.Instance;
            var mat = ghostValid ? rs?.ghostMat : rs?.ghostBadMat;
            if (mat != null)
                foreach (var r in ghostRenderers)
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                }

            if (m != null && m.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked)
            {
                if (!ghostValid) { tools?.Toast("Buraya konmaz"); return; }
                Place(p, ghostYaw);
            }
        }

        void Place(Vector3 p, float yaw)
        {
            string id = placingId;
            if (!inv.Remove(id, 1)) { CancelPlace(); return; }
            var go = Buildables.Build(id, false);
            if (go != null)
            {
                go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
                tools?.Toast($"{Items.Name(id)} yerleştirildi");
                pc?.AddShake(0.03f);
            }
            CancelPlace();
            // aynı şeyden daha varsa yerleştirmeye devam
            if (inv.Count(id) > 0) BeginPlace(id);
        }

        void OnDisable() => CancelPlace();

        void OnGUI()
        {
            if (!IsPlacing) return;
            var st = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter, richText = true };
            float w = Screen.width, h = Screen.height;
            string head = $"<b>{Items.Name(placingId)}</b> yerleştir" + (ghostValid ? "" : "  <color=#e88>— buraya olmaz</color>");
            GUI.Label(new Rect(0, h - 132, w, 22), head, st);
            GUI.Label(new Rect(0, h - 110, w, 22), "<color=#bbb><b>Sol tık</b> koy · <b>R</b> / tekerlek döndür · <b>Sağ tık</b> vazgeç</color>", st);
        }
    }
}
