using UnityEngine;

namespace Sis.UI
{
    /// <summary>
    /// Geçici arayüz (IMGUI) için ortak görünüm: köşeleri yuvarlatılmış yarı saydam paneller, yuvalar, düğmeler.
    /// Dokular kodla üretilir; ileride UI Toolkit'e taşınacak ama renk / ölçü dili aynı kalacak.
    /// </summary>
    public static class UiSkin
    {
        public static readonly Color Accent = new Color(1f, 0.66f, 0.32f);
        public static readonly Color Text = new Color(0.92f, 0.9f, 0.86f);
        public static readonly Color Muted = new Color(0.62f, 0.6f, 0.57f);
        public static readonly Color Bad = new Color(0.92f, 0.45f, 0.4f);
        public static readonly Color Good = new Color(0.6f, 0.85f, 0.55f);

        static bool ready;
        public static GUIStyle Panel, Slot, SlotSel, Button, ButtonOff, Tab, TabOn, H1, H2, Body, Small, SmallR, Count, Center, Hint, Pill;
        public static Texture2D White;

        public static void Ensure()
        {
            if (ready && Panel != null && Panel.normal.background != null) return;
            ready = true;
            White = Texture2D.whiteTexture;

            Panel = Box(Rounded(14, new Color(0.055f, 0.06f, 0.065f, 0.94f), new Color(1f, 1f, 1f, 0.08f), 1), 14);
            Slot = Box(Rounded(9, new Color(1f, 1f, 1f, 0.045f), new Color(1f, 1f, 1f, 0.06f), 1), 9);
            Slot.hover.background = Rounded(9, new Color(1f, 1f, 1f, 0.1f), new Color(1f, 1f, 1f, 0.18f), 1);
            Slot.active.background = Slot.hover.background;
            SlotSel = Box(Rounded(9, new Color(1f, 0.66f, 0.32f, 0.14f), new Color(1f, 0.66f, 0.32f, 0.9f), 2), 9);
            SlotSel.hover.background = SlotSel.normal.background;

            Button = Box(Rounded(8, new Color(1f, 0.64f, 0.3f, 0.95f), new Color(1f, 0.85f, 0.6f, 0.5f), 1), 8);
            Button.hover.background = Rounded(8, new Color(1f, 0.74f, 0.42f, 1f), new Color(1f, 0.9f, 0.7f, 0.7f), 1);
            Button.active.background = Rounded(8, new Color(0.85f, 0.52f, 0.22f, 1f), new Color(1f, 0.85f, 0.6f, 0.5f), 1);
            Button.fontSize = 14; Button.fontStyle = FontStyle.Bold; Button.alignment = TextAnchor.MiddleCenter;
            Button.normal.textColor = Button.hover.textColor = Button.active.textColor = new Color(0.12f, 0.08f, 0.04f);
            ButtonOff = Box(Rounded(8, new Color(1f, 1f, 1f, 0.06f), new Color(1f, 1f, 1f, 0.08f), 1), 8);
            ButtonOff.fontSize = 14; ButtonOff.fontStyle = FontStyle.Bold; ButtonOff.alignment = TextAnchor.MiddleCenter;
            ButtonOff.normal.textColor = ButtonOff.hover.textColor = Muted;

            Tab = new GUIStyle { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            Tab.normal.textColor = Muted; Tab.hover.textColor = Text;
            TabOn = new GUIStyle(Tab); TabOn.normal.textColor = TabOn.hover.textColor = Text;

            H1 = Label(22, FontStyle.Bold, Text);
            H2 = Label(15, FontStyle.Bold, Text);
            Body = Label(13, FontStyle.Normal, new Color(0.78f, 0.76f, 0.72f)); Body.wordWrap = true;
            Small = Label(12, FontStyle.Normal, Muted);
            SmallR = new GUIStyle(Small) { alignment = TextAnchor.MiddleRight };
            Count = Label(13, FontStyle.Bold, Text); Count.alignment = TextAnchor.LowerRight;
            Center = Label(15, FontStyle.Normal, Text); Center.alignment = TextAnchor.MiddleCenter;
            Hint = Label(13, FontStyle.Normal, Muted); Hint.alignment = TextAnchor.MiddleCenter;
            Pill = Box(Rounded(10, new Color(0.04f, 0.045f, 0.05f, 0.62f), new Color(1f, 1f, 1f, 0.06f), 1), 10);
            Pill.fontSize = 14; Pill.alignment = TextAnchor.MiddleCenter; Pill.richText = true;
            Pill.normal.textColor = Text; Pill.padding = new RectOffset(14, 14, 4, 4);
        }

        static GUIStyle Label(int size, FontStyle st, Color c)
        {
            var s = new GUIStyle { fontSize = size, fontStyle = st, richText = true, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            s.normal.textColor = c;
            return s;
        }

        static GUIStyle Box(Texture2D tex, int border)
        {
            var s = new GUIStyle { border = new RectOffset(border, border, border, border), richText = true };
            s.normal.background = tex;
            s.hover.background = tex;
            s.normal.textColor = Text;
            return s;
        }

        /// <summary>Kenarı yumuşak (kenar yumuşatmalı) yuvarlak köşeli dikdörtgen; 9 dilim olarak gerilir.</summary>
        public static Texture2D Rounded(int r, Color fill, Color border, int bw)
        {
            int size = r * 2 + 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // yuvarlak dikdörtgen işaretli mesafe
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - r - 0.5f);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - r - 0.5f);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                    float a = Mathf.Clamp01(0.5f - outside);
                    float inBorder = Mathf.Clamp01(outside + bw + 0.5f);
                    Color c = Color.Lerp(fill, border, bw > 0 ? inBorder : 0f);
                    c.a *= a;
                    px[y * size + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        public static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, White);
            GUI.color = old;
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
