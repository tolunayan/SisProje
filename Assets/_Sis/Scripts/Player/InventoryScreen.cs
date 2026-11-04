using UnityEngine;
using UnityEngine.InputSystem;
using Sis.Core;
using Sis.UI;
using Sis.World;

namespace Sis.Player
{
    /// <summary>
    /// Envanter / üretim / sandık ekranı.
    /// Tab: envanter, C: üretim, Esc veya aynı tuş: kapat. Sandıkta E ile açılır: sol sırt çantası, sağ sandık.
    /// Açıkken oyun arkada sürer ama oyuncu bakmaz, yürümez, vurmaz.
    /// </summary>
    [RequireComponent(typeof(Inventory), typeof(Crafting))]
    public class InventoryScreen : MonoBehaviour
    {
        enum Page { Envanter, Uretim, Sandik }

        Inventory inv;
        Crafting craft;
        PlayerController pc;
        PlayerTools tools;

        bool open;
        Page page;
        string selItem;
        int selRecipe;
        Storage storage;
        Vector2 scroll;

        public bool IsOpen => open;

        void Awake()
        {
            inv = GetComponent<Inventory>();
            craft = GetComponent<Crafting>();
            pc = GetComponent<PlayerController>();
            tools = GetComponent<PlayerTools>();
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (pc != null && pc.InVehicle) { if (open) Close(); return; }

            if (k.tabKey.wasPressedThisFrame) Toggle(Page.Envanter);
            else if (k.cKey.wasPressedThisFrame) Toggle(Page.Uretim);
            else if (open && k.escapeKey.wasPressedThisFrame) Close();
            if (open && page == Page.Sandik && (storage == null || (storage.transform.position - transform.position).sqrMagnitude > 16f)) Close();
        }

        void Toggle(Page p)
        {
            if (open && page == p) { Close(); return; }
            Open(p);
        }

        void Open(Page p)
        {
            if (craft != null && craft.IsPlacing) craft.CancelPlace();
            if (page == Page.Sandik && p != Page.Sandik && storage != null) { storage.SetOpen(false); storage = null; }
            open = true;
            page = p;
            UiState.MenuOpen = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void OpenStorage(Storage s)
        {
            storage = s;
            s.SetOpen(true);
            Open(Page.Sandik);
        }

        public void Close()
        {
            open = false;
            UiState.MenuOpen = false;
            if (storage != null) { storage.SetOpen(false); storage = null; }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void OnDisable() { if (open) Close(); }

        // ---------------- Çizim ----------------

        void OnGUI()
        {
            if (!open) return;
            UiSkin.Ensure();
            GUI.depth = -10;
            float sw = Screen.width, sh = Screen.height;
            UiSkin.Fill(new Rect(0, 0, sw, sh), new Color(0.02f, 0.025f, 0.03f, 0.55f));

            float W = Mathf.Min(900f, sw - 40f), H = Mathf.Min(540f, sh - 40f);
            var P = new Rect((sw - W) * 0.5f, (sh - H) * 0.5f, W, H);
            GUI.Box(P, GUIContent.none, UiSkin.Panel);

            // üst: sekmeler + ağırlık
            float tx = P.x + 24f;
            if (page == Page.Sandik)
            {
                TabLabel(ref tx, P.y + 14f, "SANDIK", true);
            }
            else
            {
                if (TabLabel(ref tx, P.y + 14f, "ENVANTER", page == Page.Envanter)) page = Page.Envanter;
                if (TabLabel(ref tx, P.y + 14f, "ÜRETİM", page == Page.Uretim)) page = Page.Uretim;
            }
            float wt = inv.Weight;
            string wcol = inv.Overweight ? UiSkin.Hex(UiSkin.Bad) : UiSkin.Hex(UiSkin.Muted);
            GUI.Label(new Rect(P.xMax - 330f, P.y + 14f, 306f, 30f),
                $"<color=#{wcol}>Yük  <b>{wt:0.0}</b> / {inv.maxWeight:0} kg</color>    <color=#777>Tab · C · Esc</color>", UiSkin.SmallR);
            UiSkin.Fill(new Rect(P.x + 20f, P.y + 52f, W - 40f, 1f), new Color(1f, 1f, 1f, 0.07f));

            var body = new Rect(P.x + 20f, P.y + 66f, W - 40f, H - 86f);
            switch (page)
            {
                case Page.Envanter: DrawInventory(body); break;
                case Page.Uretim: DrawCrafting(body); break;
                case Page.Sandik: DrawStorage(body); break;
            }
        }

        bool TabLabel(ref float x, float y, string text, bool on)
        {
            float w = text.Length * 11f + 24f;
            var r = new Rect(x, y, w, 30f);
            bool clicked = GUI.Button(r, text, on ? UiSkin.TabOn : UiSkin.Tab);
            if (on) UiSkin.Fill(new Rect(r.x + 10f, r.yMax + 6f, w - 20f, 2f), UiSkin.Accent);
            x += w + 8f;
            return clicked;
        }

        // ---------- Envanter ----------

        void DrawInventory(Rect body)
        {
            float detailW = 290f;
            var grid = new Rect(body.x, body.y, body.width - detailW - 20f, body.height);
            var det = new Rect(grid.xMax + 20f, body.y, detailW, body.height);

            if (inv.Order.Count == 0)
                GUI.Label(new Rect(grid.x, grid.y + 4f, grid.width, 24f), "Çantan boş. Ağaç kes (2 balta), kaya kır (3 kazma), yerdekileri E ile topla.", UiSkin.Small);
            else if (selItem == null || inv.Count(selItem) == 0) selItem = inv.Order[0];

            Grid(grid, inv, id => selItem = id, selItem, 84f);
            DrawItemDetail(det, selItem);
        }

        /// <summary>Eşya yuvaları ızgarası. Tıklanan yuvanın kimliğini bildirir.</summary>
        void Grid(Rect area, Inventory src, System.Action<string> onClick, string selected, float cell, int minSlots = 24)
        {
            int cols = Mathf.Max(1, Mathf.FloorToInt((area.width + 8f) / (cell + 8f)));
            int slots = Mathf.Max(minSlots, src.Order.Count);
            slots = Mathf.CeilToInt(slots / (float)cols) * cols;
            for (int i = 0; i < slots; i++)
            {
                int cx = i % cols, cy = i / cols;
                var r = new Rect(area.x + cx * (cell + 8f), area.y + cy * (cell + 8f), cell, cell);
                if (r.yMax > area.yMax) break;
                if (i >= src.Order.Count) { GUI.Box(r, GUIContent.none, UiSkin.Slot); continue; }
                string id = src.Order[i];
                bool sel = id == selected;
                if (GUI.Button(r, GUIContent.none, sel ? UiSkin.SlotSel : UiSkin.Slot)) onClick(id);
                var icon = ItemIcons.Get(id);
                float pad = cell * 0.16f;
                GUI.DrawTexture(new Rect(r.x + pad, r.y + pad * 0.7f, cell - pad * 2f, cell - pad * 2f), icon, ScaleMode.ScaleToFit);
                GUI.Label(new Rect(r.x, r.y, r.width - 8f, r.height - 4f), src.Count(id).ToString(), UiSkin.Count);
                if (r.Contains(Event.current.mousePosition))
                    GUI.Label(new Rect(r.x + 6f, r.y + 2f, r.width - 10f, 18f), $"<size=11>{Items.Name(id)}</size>", UiSkin.Small);
            }
        }

        void DrawItemDetail(Rect r, string id)
        {
            GUI.Box(r, GUIContent.none, UiSkin.Slot);
            if (id == null || inv.Count(id) == 0) return;
            var def = Items.Get(id);
            float x = r.x + 18f, y = r.y + 18f, w = r.width - 36f;
            GUI.DrawTexture(new Rect(x, y, 96f, 96f), ItemIcons.Get(id), ScaleMode.ScaleToFit);
            GUI.Label(new Rect(x + 110f, y + 18f, w - 110f, 28f), def.name, UiSkin.H1);
            GUI.Label(new Rect(x + 110f, y + 52f, w - 110f, 20f), $"{inv.Count(id)} adet · {def.weight * inv.Count(id):0.#} kg", UiSkin.Small);
            y += 116f;
            float dh = UiSkin.Body.CalcHeight(new GUIContent(def.desc), w);
            GUI.Label(new Rect(x, y, w, dh), def.desc, UiSkin.Body);
            y += dh + 18f;

            // eylemler
            if (def.placeable)
            {
                if (GUI.Button(new Rect(x, y, w, 38f), "Yerleştir", UiSkin.Button)) { Close(); craft.BeginPlace(id); }
                y += 46f;
            }
            if (id == Items.Mesale && tools != null)
            {
                if (GUI.Button(new Rect(x, y, w, 38f), "Eline al  (4)", UiSkin.Button)) { Close(); tools.Select(ToolKind.Mesale); }
                y += 46f;
            }
            // ilgili tarifler: bu eşyadan ne yapılır
            string uses = "";
            foreach (var rc in Crafting.Recipes)
                foreach (var (nid, _) in rc.needs)
                    if (nid == id) uses += (uses.Length > 0 ? ", " : "") + Items.Name(rc.output);
            if (uses.Length > 0)
                GUI.Label(new Rect(x, r.yMax - 46f, w, 32f), $"<color=#888>Kullanıldığı yer:</color> {uses}", UiSkin.Small);
        }

        // ---------- Üretim ----------

        void DrawCrafting(Rect body)
        {
            float detailW = 330f;
            var list = new Rect(body.x, body.y, body.width - detailW - 20f, body.height);
            var det = new Rect(list.xMax + 20f, body.y, detailW, body.height);
            var recipes = Crafting.Recipes;
            selRecipe = Mathf.Clamp(selRecipe, 0, recipes.Length - 1);

            float rowH = 66f;
            for (int i = 0; i < recipes.Length; i++)
            {
                var rc = recipes[i];
                var r = new Rect(list.x, list.y + i * (rowH + 8f), list.width, rowH);
                bool can = craft.CanCraft(rc);
                if (GUI.Button(r, GUIContent.none, i == selRecipe ? UiSkin.SlotSel : UiSkin.Slot)) selRecipe = i;
                var old = GUI.color;
                if (!can) GUI.color = new Color(1f, 1f, 1f, 0.45f);
                GUI.DrawTexture(new Rect(r.x + 10f, r.y + 7f, 52f, 52f), ItemIcons.Get(rc.output), ScaleMode.ScaleToFit);
                GUI.color = old;
                string title = Items.Name(rc.output) + (rc.count > 1 ? $" ×{rc.count}" : "");
                GUI.Label(new Rect(r.x + 74f, r.y + 10f, r.width - 84f, 24f), can ? title : $"<color=#{UiSkin.Hex(UiSkin.Muted)}>{title}</color>", UiSkin.H2);
                GUI.Label(new Rect(r.x + 74f, r.y + 36f, r.width - 84f, 20f), Needs(rc), UiSkin.Small);
            }

            // ayrıntı
            GUI.Box(det, GUIContent.none, UiSkin.Slot);
            var sel = recipes[selRecipe];
            var def = Items.Get(sel.output);
            float x = det.x + 18f, y = det.y + 18f, w = det.width - 36f;
            GUI.DrawTexture(new Rect(x, y, 96f, 96f), ItemIcons.Get(sel.output), ScaleMode.ScaleToFit);
            GUI.Label(new Rect(x + 110f, y + 18f, w - 110f, 28f), def.name, UiSkin.H1);
            GUI.Label(new Rect(x + 110f, y + 52f, w - 110f, 20f), sel.count > 1 ? $"{sel.count} adet çıkar" : (def.placeable ? "Yere konur" : "Çantaya girer"), UiSkin.Small);
            y += 116f;
            float dh = UiSkin.Body.CalcHeight(new GUIContent(sel.note), w);
            GUI.Label(new Rect(x, y, w, dh), sel.note, UiSkin.Body);
            y += dh + 16f;

            GUI.Label(new Rect(x, y, w, 20f), "GEREKENLER", UiSkin.Small);
            y += 24f;
            foreach (var (id, n) in sel.needs)
            {
                int have = inv.Count(id);
                GUI.DrawTexture(new Rect(x, y, 30f, 30f), ItemIcons.Get(id), ScaleMode.ScaleToFit);
                GUI.Label(new Rect(x + 40f, y, w - 40f, 30f), Items.Name(id), UiSkin.Body);
                string c = have >= n ? UiSkin.Hex(UiSkin.Good) : UiSkin.Hex(UiSkin.Bad);
                GUI.Label(new Rect(x, y, w, 30f), $"<color=#{c}><b>{have}</b></color> / {n}", UiSkin.SmallR);
                y += 36f;
            }

            bool ok = craft.CanCraft(sel);
            var br = new Rect(x, det.yMax - 58f, w, 40f);
            string label = def.placeable ? "Üret ve yerleştir" : "Üret";
            if (GUI.Button(br, ok ? label : "Malzeme eksik", ok ? UiSkin.Button : UiSkin.ButtonOff) && ok)
            {
                craft.Craft(sel);
                if (def.placeable) { Close(); craft.BeginPlace(sel.output); }
            }
        }

        string Needs(Crafting.Recipe rc)
        {
            string s = "";
            foreach (var (id, n) in rc.needs)
            {
                bool ok = inv.Count(id) >= n;
                string c = ok ? "a8a49c" : UiSkin.Hex(UiSkin.Bad);
                s += (s.Length > 0 ? "   " : "") + $"<color=#{c}>{n} {Items.Name(id)}</color>";
            }
            return s;
        }

        // ---------- Sandık ----------

        void DrawStorage(Rect body)
        {
            if (storage == null) return;
            float half = (body.width - 30f) * 0.5f;
            var left = new Rect(body.x, body.y + 30f, half, body.height - 60f);
            var right = new Rect(body.x + half + 30f, body.y + 30f, half, body.height - 60f);
            GUI.Label(new Rect(left.x, body.y, half, 22f), "SIRT ÇANTASI", UiSkin.H2);
            GUI.Label(new Rect(right.x, body.y, half, 22f), storage.title.ToUpperInvariant(), UiSkin.H2);
            bool all = Event.current.shift;
            Grid(left, inv, id => inv.MoveTo(storage.Contents, id, all ? inv.Count(id) : 1), null, 76f, 12);
            Grid(right, storage.Contents, id => storage.Contents.MoveTo(inv, id, all ? storage.Contents.Count(id) : 1), null, 76f, 12);
            GUI.Label(new Rect(body.x, body.yMax - 22f, body.width, 22f), "Tıkla: 1 tane taşı · Shift + tıkla: hepsini taşı", UiSkin.Hint);
        }
    }
}
