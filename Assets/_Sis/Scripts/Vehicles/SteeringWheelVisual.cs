using UnityEngine;

namespace Sis.Vehicles
{
    /// <summary>
    /// Kabindeki direksiyon simidini tekerlerin dönüşüne göre çevirir.
    /// pivot: simidin merkezindeki boş obje (aracın kökünün çocuğu), axis: simidin dönme ekseni (aracın yerel uzayında, ileri bakan).
    /// </summary>
    [RequireComponent(typeof(RaycastVehicle))]
    public class SteeringWheelVisual : MonoBehaviour
    {
        public Transform pivot;
        public Vector3 axis = Vector3.forward;
        [Tooltip("Simit açısı / teker açısı. 15 → teker sonuna kadar kırılınca simit ~1,5 tur.")]
        public float ratio = 15f;

        RaycastVehicle vehicle;
        Quaternion baseRot;

        void Awake()
        {
            vehicle = GetComponent<RaycastVehicle>();
            if (pivot != null) baseRot = pivot.localRotation;
        }

        void LateUpdate()
        {
            if (pivot == null || vehicle == null) return;
            float a = vehicle.SteerAngle * Mathf.Rad2Deg * ratio;
            pivot.localRotation = Quaternion.AngleAxis(a, axis) * baseRot;
        }
    }
}
