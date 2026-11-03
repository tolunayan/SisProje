using UnityEngine;
using UnityEngine.InputSystem;

namespace Sis.Vehicles
{
    /// <summary>
    /// Klavye ve gamepad girdisini okur, RaycastVehicle'a verir.
    /// W/S gaz-fren (durunca S geri vites), A/D direksiyon, Space el freni,
    /// Shift yumuşak gaz, F 4×4, R aracı doğrult.
    /// </summary>
    [RequireComponent(typeof(RaycastVehicle))]
    public class VehicleInput : MonoBehaviour
    {
        [Tooltip("Araçta sürücü var mı. Yoksa girdi okunmaz, el freni çekili durur.")]
        public bool hasDriver = true;

        RaycastVehicle vehicle;

        void Awake() => vehicle = GetComponent<RaycastVehicle>();

        void Update()
        {
            if (!hasDriver)
            {
                vehicle.SetInput(0f, 0f, 0f, true, false);
                return;
            }

            float up = 0f, down = 0f, steer = 0f;
            bool hb = false, gentle = false;

            var k = Keyboard.current;
            if (k != null)
            {
                if (k.wKey.isPressed || k.upArrowKey.isPressed) up = 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) down = 1f;
                steer = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f)
                      - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
                hb = k.spaceKey.isPressed;
                gentle = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;

                if (k.fKey.wasPressedThisFrame) vehicle.Toggle4x4();
                if (k.rKey.wasPressedThisFrame) vehicle.Upright();

                // Test ışınlaması: 1 kavşak, 2 çamur, 3 kar, 4 kum, 5 orman toprağı
                if (k.digit1Key.wasPressedThisFrame) vehicle.Teleport(0f, 0f, 90f);
                if (k.digit2Key.wasPressedThisFrame) vehicle.Teleport(12f, 30f, 90f);
                if (k.digit3Key.wasPressedThisFrame) vehicle.Teleport(-12f, 30f, -90f);
                if (k.digit4Key.wasPressedThisFrame) vehicle.Teleport(-12f, -30f, -90f);
                if (k.digit5Key.wasPressedThisFrame) vehicle.Teleport(12f, -30f, 90f);
            }

            var g = Gamepad.current;
            if (g != null)
            {
                up = Mathf.Max(up, g.rightTrigger.ReadValue());
                down = Mathf.Max(down, g.leftTrigger.ReadValue());
                float gs = g.leftStick.x.ReadValue();
                if (Mathf.Abs(gs) > 0.08f) steer = gs;
                hb |= g.buttonSouth.isPressed;
                if (g.buttonNorth.wasPressedThisFrame) vehicle.Toggle4x4();
                if (g.selectButton.wasPressedThisFrame) vehicle.Upright();
            }

            vehicle.SetInput(up, down, steer, hb, gentle);
        }
    }
}
