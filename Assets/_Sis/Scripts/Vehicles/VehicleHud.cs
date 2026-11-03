using UnityEngine;

namespace Sis.Vehicles
{
    /// <summary>
    /// Test için basit gösterge (hız, vites, devir, 4×4, teker başına zemin ve patinaj).
    /// Asıl araç HUD'u ileride UI Toolkit ile yapılacak; bu sadece geliştirme ekranı.
    /// </summary>
    [RequireComponent(typeof(RaycastVehicle))]
    public class VehicleHud : MonoBehaviour
    {
        public bool show = true;
        RaycastVehicle v;
        GUIStyle style;

        void Awake() => v = GetComponent<RaycastVehicle>();

        void Update()
        {
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k != null && k.f1Key.wasPressedThisFrame) show = !show;
            if (k != null && k.f2Key.wasPressedThisFrame && Sis.Ground.DeformableGround.Instance != null)
                Sis.Ground.DeformableGround.Instance.ClearTracks();
        }

        void OnGUI()
        {
            if (!show || v.Wheels == null) return;
            if (TryGetComponent(out VehicleInput vi) && !vi.hasDriver) return;
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true };

            string gear = v.Gear == -1 ? "R" : v.Gear.ToString();
            string txt =
                $"<b>{v.config.displayName}</b>\n" +
                $"Hız: <b>{v.SpeedKmh:0}</b> km/h   Vites: <b>{gear}</b>   Devir: {v.Rpm:0}\n" +
                $"Çekiş: <b>{(v.Awd ? "4×4" : "4×2")}</b>   Gaz: {v.Throttle:0.00}\n";
            for (int i = 0; i < v.Wheels.Length; i++)
            {
                var w = v.Wheels[i];
                string spin = w.spin > 0.15f ? "  <color=#ff8a3d>patinaj</color>" : "";
                txt += $"{v.config.wheels[i].name}: {(w.grounded ? w.surface.ToString() : "<color=#aaa>havada</color>")}  " +
                       $"yük {w.Fz / 1000f:0.0} kN  iz {w.depth * 100f:0} cm{spin}\n";
            }
            txt += "\n<color=#bbb>W/S gaz-fren · A/D direksiyon · Space el freni · Shift yumuşak gaz\n" +
                   "F 4×4 · R doğrult · Fare kamera (tıkla: kilitle, Esc: bırak)\nF1 bu panel · F2 izleri temizle\n1 kavşak · 2 çamur · 3 kar · 4 kum · 5 orman (ışınla)</color>";

            GUI.Box(new Rect(12, 12, 450, 290), GUIContent.none);
            GUI.Label(new Rect(22, 18, 440, 280), txt, style);
        }
    }
}
