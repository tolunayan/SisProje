using UnityEngine;
using UnityEngine.InputSystem;

namespace Sis.Cameras
{
    /// <summary>
    /// Aracı arkadan takip eden kamera. Fare ile etrafında döner (fare sağa → bakış sağa),
    /// fare bir süre durursa yavaşça tekrar aracın arkasına döner. Arada engel varsa yaklaşır.
    /// Tıklayınca imleç kilitlenir, Esc ile bırakılır.
    /// </summary>
    public class FollowCamera : MonoBehaviour
    {
        public Transform target;
        public float distance = 7.6f;
        public float lookHeight = 1.2f;
        [Tooltip("Varsayılan yukarıdan bakış açısı (derece).")]
        public float defaultPitch = 12f;
        public float sensitivity = 0.12f;
        [Tooltip("Fare durduktan kaç saniye sonra arkaya dönsün.")]
        public float returnDelay = 1.5f;
        public float returnSpeed = 2f;
        public float followSmooth = 0.12f;

        [Header("Kokpit")]
        [Tooltip("V ile arkadan / kokpit arasında geçiş.")]
        public bool cockpit;
        [Tooltip("Sürücü gözünün aracın içindeki yeri (yerel).")]
        public Vector3 seatLocal = new Vector3(-0.42f, 0.78f, 0.35f);

        float orbitYaw, pitch, idle, smoothYaw, yawVel;
        Rigidbody targetRb;

        void Start()
        {
            pitch = defaultPitch;
            if (target != null)
            {
                targetRb = target.GetComponentInParent<Rigidbody>();
                smoothYaw = YawOf(target.forward);
            }
        }

        static float YawOf(Vector3 f) => Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;

        /// <summary>Kamerayı hemen aracın arkasına alır (araca binince).</summary>
        public void Snap()
        {
            if (target == null) return;
            targetRb = target.GetComponentInParent<Rigidbody>();
            smoothYaw = YawOf(target.forward);
            yawVel = 0f;
            orbitYaw = 0f;
            pitch = cockpit ? 0f : defaultPitch;
            idle = 0f;
        }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.deltaTime;

            var m = Mouse.current;
            var k = Keyboard.current;
            if (m != null && m.leftButton.wasPressedThisFrame) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            if (k != null && k.escapeKey.wasPressedThisFrame) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            if (k != null && k.vKey.wasPressedThisFrame) { cockpit = !cockpit; orbitYaw = 0f; pitch = cockpit ? 0f : defaultPitch; }

            Vector2 d = Vector2.zero;
            if (m != null && Cursor.lockState == CursorLockMode.Locked) d = m.delta.ReadValue();
            if (d.sqrMagnitude > 0.01f)
            {
                orbitYaw += d.x * sensitivity;
                pitch = Mathf.Clamp(pitch - d.y * sensitivity, -10f, 70f);
                idle = 0f;
            }
            else idle += dt;

            if (idle > returnDelay)
            {
                orbitYaw = Mathf.LerpAngle(orbitYaw, 0f, dt * returnSpeed);
                pitch = Mathf.Lerp(pitch, cockpit ? 0f : defaultPitch, dt * returnSpeed);
            }

            if (cockpit)
            {
                // sürücü koltuğundan bakış; fare ile etrafa bakılır (fare sağa → bakış sağa)
                orbitYaw = Mathf.Clamp(orbitYaw, -150f, 150f);
                transform.position = target.TransformPoint(seatLocal);
                transform.rotation = target.rotation * Quaternion.Euler(Mathf.Clamp(pitch, -60f, 60f), orbitYaw, 0f);
                return;
            }

            Vector3 f = Vector3.ProjectOnPlane(target.forward, Vector3.up);
            if (f.sqrMagnitude > 1e-4f)
                smoothYaw = Mathf.SmoothDampAngle(smoothYaw, YawOf(f), ref yawVel, followSmooth);

            Quaternion rot = Quaternion.Euler(pitch, smoothYaw + orbitYaw, 0f);
            Vector3 pivot = target.position + Vector3.up * lookHeight;
            Vector3 dir = rot * Vector3.back;
            float dist = distance;

            // Engel: kamerayla araç arasında bir şey varsa yaklaş (aracın kendisi hariç)
            var hits = Physics.RaycastAll(pivot, dir, distance, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (targetRb != null && h.collider.attachedRigidbody == targetRb) continue;
                dist = Mathf.Min(dist, Mathf.Max(1.5f, h.distance - 0.3f));
            }

            transform.position = pivot + dir * dist;
            transform.rotation = Quaternion.LookRotation(pivot - transform.position, Vector3.up);
        }
    }
}
