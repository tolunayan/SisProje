using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Sis.Cameras;
using Sis.Core;
using Sis.Ground;
using Sis.Vehicles;

namespace Sis.Player
{
    /// <summary>
    /// Yaya karakter: yürüme / koşma / zıplama, birinci ve üçüncü şahıs kamera (V),
    /// yumuşak zeminde ayak izi, E ile araca binme ve inme.
    /// Hareket CharacterController ile; zemin türüne göre hız değişir (demodaki değerler).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Bağlantılar")]
        public Camera cam;
        public FollowCamera vehicleCamera;
        [Tooltip("Birinci şahısta gizlenecek gövde görselleri.")]
        public Renderer[] bodyRenderers;

        [Header("Hareket")]
        public float walkSpeed = 3.8f;
        public float runSpeed = 6.5f;
        public float jumpSpeed = 4.3f;
        public float gravity = 9.81f;
        public float eyeHeight = 1.65f;
        public float mouseSensitivity = 0.1f;

        [Header("Araç")]
        public float enterDistance = 4.2f;
        [Tooltip("Araçtan inerken bu hızın (m/s) altında olmak gerekir.")]
        public float maxExitSpeed = 3f;

        public bool InVehicle => vehicle != null;
        public bool ThirdPerson => thirdPerson;
        public RaycastVehicle Vehicle => vehicle;

        // zemin türü başına yürüme hızı çarpanı ve ayak izi derinliği (Asfalt, Çamur, Kar, Kum, Orman)
        static readonly float[] surfSpeed = { 1f, 0.6f, 0.7f, 0.8f, 0.95f };
        static readonly float[] footDepth = { 0f, 0.07f, 0.11f, 0.05f, 0.015f };

        CharacterController cc;
        Vector3 vel;
        float yaw, pitch;
        bool thirdPerson;
        float stride;
        bool leftFoot;
        float tpYaw, tpPitch = 15f;
        RaycastVehicle vehicle;
        RaycastVehicle nearby;
        string toast;
        float toastT;
        PlayerTools tools;
        Inventory inventory;
        float shake;

        /// <summary>Kamera sarsıntısı ekler (vuruş, devrilen ağaç...).</summary>
        public void AddShake(float amount) => shake = Mathf.Max(shake, amount);

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            tools = GetComponent<PlayerTools>();
            inventory = GetComponent<Inventory>();
            yaw = transform.eulerAngles.y;
        }

        void Start()
        {
            if (vehicleCamera != null) vehicleCamera.enabled = false;
            SetBodyVisible(thirdPerson);
            var rs = Sis.World.ResourceScatter.Instance;
            if (rs != null) rs.Impact += (p, s) =>
            {
                float d = Vector3.Distance(p, transform.position);
                if (!InVehicle && d < 20f) AddShake(s * (1f - d / 20f));
            };
        }

        void Update()
        {
            var k = Keyboard.current;
            var m = Mouse.current;
            float dt = Time.deltaTime;

            // imleç kilidi (araçtayken FollowCamera yönetiyor)
            if (!InVehicle)
            {
                if (m != null && m.leftButton.wasPressedThisFrame && !UiState.MenuOpen) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
                if (k != null && k.escapeKey.wasPressedThisFrame) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            }

            if (k != null && k.eKey.wasPressedThisFrame)
            {
                if (InVehicle) TryExit();
                else if (UiState.MenuOpen) { }
                else if (tools != null && tools.TryCollect()) { }
                else if (tools != null && tools.TryInteract()) { }
                else if (nearby != null) Enter(nearby);
            }

            if (InVehicle)
            {
                // oyuncu koltukta; konumu araçla birlikte taşınır (ileride co-op ve kayıt için)
                transform.position = vehicle.transform.TransformPoint(vehicle.config.seat);
                return;
            }

            if (k != null && k.hKey.wasPressedThisFrame) showHelp = !showHelp;
            if (k != null && k.vKey.wasPressedThisFrame) { thirdPerson = !thirdPerson; SetBodyVisible(thirdPerson); }

            // fare ile bakış
            if (m != null && Cursor.lockState == CursorLockMode.Locked && !UiState.MenuOpen)
            {
                Vector2 d = m.delta.ReadValue() * mouseSensitivity;
                yaw += d.x;
                pitch = Mathf.Clamp(pitch - d.y, -85f, 85f);
            }
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // hareket
            float f = 0, r = 0;
            bool run = false, jump = false;
            if (k != null && !UiState.MenuOpen)
            {
                f = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0);
                r = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
                run = k.leftShiftKey.isPressed;
                jump = k.spaceKey.wasPressedThisFrame;
            }

            SurfaceKind surf = SurfaceKind.Asfalt;
            var ground = DeformableGround.Instance;
            if (ground != null && ground.Contains(transform.position.x, transform.position.z))
                surf = ground.SurfaceAt(transform.position.x, transform.position.z);

            float spd = (run ? runSpeed : walkSpeed) * surfSpeed[(int)surf];
            if (inventory != null && inventory.Overweight) spd *= 0.6f;
            Vector3 wish = transform.forward * f + transform.right * r;
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            bool grounded = cc.isGrounded;
            float acc = grounded ? 12f : 2.5f;
            Vector3 hv = new Vector3(vel.x, 0f, vel.z);
            hv = Vector3.Lerp(hv, wish * spd, Mathf.Min(1f, dt * acc));
            vel.x = hv.x; vel.z = hv.z;

            if (grounded && vel.y < 0f) vel.y = -2f; // zemine yapışık kalsın
            if (grounded && jump) vel.y = jumpSpeed;
            vel.y -= gravity * dt;
            cc.Move(vel * dt);

            // ayak izi
            float hs = hv.magnitude;
            if (cc.isGrounded && hs > 0.3f && ground != null)
            {
                stride += hs * dt;
                if (stride > (run ? 1.5f : 1.05f))
                {
                    stride = 0f;
                    leftFoot = !leftFoot;
                    float depth = footDepth[(int)surf];
                    if (depth > 0f)
                    {
                        Vector3 p = transform.position + transform.right * (leftFoot ? -0.13f : 0.13f);
                        var sp = SurfaceProps.Get(surf);
                        ground.Stamp(p.x, p.z, depth * ground.softness, 0.17f, sp.berm * 0.5f, 0.15f, surf);
                    }
                }
            }

            nearby = FindNearbyVehicle();
            if (toastT > 0f) toastT -= dt;
        }

        void LateUpdate()
        {
            shake *= Mathf.Exp(-Time.deltaTime * 9f);
            if (InVehicle || cam == null) return;
            Quaternion look = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            if (!thirdPerson)
            {
                cam.transform.SetPositionAndRotation(eye, look);
            }
            else
            {
                // omuz üstü kamera
                Vector3 pivot = eye + transform.right * 0.45f;
                Vector3 dir = look * Vector3.back;
                float dist = 3.2f;
                if (Physics.SphereCast(pivot, 0.2f, dir, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore)
                    && hit.collider.gameObject != gameObject)
                    dist = Mathf.Max(0.6f, hit.distance - 0.1f);
                cam.transform.SetPositionAndRotation(pivot + dir * dist, look);
            }
            if (shake > 0.001f)
            {
                float t = Time.time * 40f;
                cam.transform.position += cam.transform.right * (Mathf.PerlinNoise(t, 0f) - 0.5f) * shake
                                        + cam.transform.up * (Mathf.PerlinNoise(0f, t) - 0.5f) * shake;
                cam.transform.rotation *= Quaternion.Euler((Mathf.PerlinNoise(t, 5f) - 0.5f) * shake * 30f, 0f, 0f);
            }
        }

        RaycastVehicle FindNearbyVehicle()
        {
            RaycastVehicle best = null;
            float bd = enterDistance;
            foreach (var v in RaycastVehicle.All)
            {
                Vector3 d = v.transform.position - transform.position;
                if (Mathf.Abs(d.y) > 2.5f) continue;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist < bd) { bd = dist; best = v; }
            }
            return best;
        }

        void Enter(RaycastVehicle v)
        {
            vehicle = v;
            cc.enabled = false;
            SetBodyVisible(false);
            if (v.TryGetComponent(out VehicleInput vi)) vi.hasDriver = true;
            if (vehicleCamera != null)
            {
                vehicleCamera.target = v.transform;
                vehicleCamera.seatLocal = v.config.seat;
                vehicleCamera.enabled = true;
                vehicleCamera.Snap();
            }
        }

        void TryExit()
        {
            float speed = vehicle.SpeedKmh / 3.6f;
            if (speed > maxExitSpeed) { Toast("Araç hareket halindeyken inemezsin"); return; }

            var v = vehicle;
            if (v.TryGetComponent(out VehicleInput vi)) vi.hasDriver = false;
            vehicle = null;
            if (vehicleCamera != null) vehicleCamera.enabled = false;

            // sürücü kapısından in: aracın soluna, yere
            Vector3 p = v.transform.TransformPoint(new Vector3((v.config.seat.x > 0f ? 1f : -1f) * 1.95f, 0f, v.config.seat.z));
            p.y += 1.5f;
            if (Physics.Raycast(p, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y + 0.05f;
            transform.position = p;
            yaw = v.transform.eulerAngles.y;
            pitch = 0f;
            vel = Vector3.zero;
            cc.enabled = true;
            SetBodyVisible(thirdPerson);
        }

        void SetBodyVisible(bool on)
        {
            if (bodyRenderers == null) return;
            foreach (var r in bodyRenderers)
                if (r != null) r.shadowCastingMode = on
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly; // 1. şahısta gölgen yine görünür
        }

        void Toast(string s) { toast = s; toastT = 2f; }

        void OnGUI()
        {
            if (UiState.MenuOpen) return;
            Sis.UI.UiSkin.Ensure();
            float w = Screen.width, h = Screen.height;

            string msg = null;
            if (!InVehicle && nearby != null && (tools == null || !tools.HasPickupNearby)) msg = $"<b>E</b>  {nearby.config.displayName} — bin";
            else if (InVehicle) msg = "<color=#ccc><b>E</b> in · <b>V</b> kamera</color>";
            if (toastT > 0f) msg = $"<color=#ffb070>{toast}</color>";
            if (msg != null)
            {
                var content = new GUIContent(msg);
                var size = Sis.UI.UiSkin.Pill.CalcSize(content);
                GUI.Box(new Rect(w / 2 - size.x / 2, h * 0.74f, size.x, 30f), content, Sis.UI.UiSkin.Pill);
            }

            if (!InVehicle && showHelp)
                GUI.Label(new Rect(0, h - 16, w, 14),
                    "<size=11>WASD yürü · Shift koş · Space zıpla · V 1./3. şahıs · 1–4 alet · sol tık vur (basılı tut) · E al / kullan / bin · Tab envanter · C üretim · H yardımı gizle</size>", Sis.UI.UiSkin.Hint);
        }

        bool showHelp = true;
    }
}
