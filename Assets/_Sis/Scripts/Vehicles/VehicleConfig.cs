using UnityEngine;

namespace Sis.Vehicles
{
    [System.Serializable]
    public class WheelSpec
    {
        public string name = "Ön sol";
        [Tooltip("Süspansiyonun gövdeye bağlandığı nokta (aracın yerel koordinatı). +Z ileri, +X sağ.")]
        public Vector3 mount;
        public bool front;
    }

    /// <summary>
    /// Bir aracın bütün ayarları. Assets/_Sis/Configs altında araç başına bir tane.
    /// Değerler tarayıcı demosundaki kamyonetten taşındı.
    /// </summary>
    [CreateAssetMenu(menuName = "Sis/Araç Ayarı", fileName = "AracAyari")]
    public class VehicleConfig : ScriptableObject
    {
        [Header("Gövde")]
        public string displayName = "Arazi kamyoneti";
        public float mass = 1750f;
        [Tooltip("Ağırlık merkezi (yerel). Düşük tutmak devrilmeyi azaltır.")]
        public Vector3 centerOfMass = new Vector3(0f, -0.15f, 0.05f);
        [Tooltip("Hava direnci katsayısı: F = -k * hız * hız_vektörü")]
        public float aeroDrag = 0.9f;

        [Tooltip("Sürücü gözünün yeri (yerel). Kokpit kamerası ve oyuncunun oturduğu nokta.")]
        public Vector3 seat = new Vector3(-0.42f, 0.78f, 0.35f);

        [Header("Tekerlekler")]
        public WheelSpec[] wheels =
        {
            new WheelSpec { name = "Ön sol",   mount = new Vector3(-0.82f, -0.22f,  1.40f), front = true  },
            new WheelSpec { name = "Ön sağ",   mount = new Vector3( 0.82f, -0.22f,  1.40f), front = true  },
            new WheelSpec { name = "Arka sol", mount = new Vector3(-0.82f, -0.22f, -1.45f), front = false },
            new WheelSpec { name = "Arka sağ", mount = new Vector3( 0.82f, -0.22f, -1.45f), front = false },
        };
        public float wheelRadius = 0.43f;
        [Tooltip("Lastik genişliği (görsel ve ileride iz genişliği için).")]
        public float tireWidth = 0.34f;

        [Header("Süspansiyon")]
        [Tooltip("Boştaki yay boyu (m).")]
        public float restLength = 0.52f;
        [Tooltip("Yay sertliği (N/m).")]
        public float springK = 50000f;
        [Tooltip("Amortisör (N·s/m).")]
        public float damperC = 4800f;
        [Tooltip("Viraj denge çubuğu (N/m). Aynı akstaki iki tekerin sıkışma farkına karşı koyar.")]
        public float antiRoll = 26000f;

        [Header("Lastik")]
        [Tooltip("Lastiğin genel tutuş çarpanı (zeminin μ'süyle çarpılır).")]
        public float gripMul = 1f;
        [Tooltip("Pacejka B (sertlik).")]
        public float pacB = 8f;
        [Tooltip("Pacejka C (şekil).")]
        public float pacC = 1.45f;
        [Tooltip("Yük duyarlılığı: tekere binen yük arttıkça tutuş oranı düşer.")]
        public float loadSensitivity = 0.12f;

        [Header("Motor ve şanzıman")]
        public float peakTorque = 400f;
        public float idleRpm = 850f;
        public float redlineRpm = 6000f;
        public float[] gears = { 3.9f, 2.3f, 1.55f, 1.15f, 0.9f };
        public float reverseGear = 3.6f;
        public float finalDrive = 4.1f;
        public float drivetrainEfficiency = 0.85f;
        [Tooltip("Geri viteste azami hız (m/s).")]
        public float maxReverseSpeed = 7f;

        [Header("Çekiş")]
        [Tooltip("Araçta 4×4 var mı (F ile açılıp kapanır).")]
        public bool has4x4 = true;
        [Tooltip("Başlangıçta 4×4 açık mı.")]
        public bool start4x4 = true;

        [Header("Direksiyon")]
        [Tooltip("Dururken azami direksiyon açısı (radyan). 0.62 ≈ 35°")]
        public float steerMax = 0.62f;
        [Tooltip("Hız arttıkça açının azalması: maks / (1 + hız * bu).")]
        public float steerFade = 0.055f;

        [Header("Fren")]
        [Tooltip("Ön tekerlere giden fren payı (arka = 1 - bu). 0.62 ≈ %62 ön.")]
        [Range(0.3f, 0.8f)] public float brakeBias = 0.62f;
        [Tooltip("Azami fren gücü (tekerin yüküne oran, iki aks toplamı).")]
        public float brakeStrength = 2.0f;
        [Tooltip("ABS: fren, tutuşun en fazla bu oranını kullanır; kalanı direksiyona kalır.")]
        [Range(0.5f, 1f)] public float absLimit = 0.78f;

        [Header("Zemin geçişi")]
        [Tooltip("Teker yeni zemine geçince tutuş bu kadar metrede yeni değere ulaşır (ani tutuş sıçraması olmasın).")]
        public float surfaceBlendDistance = 0.8f;

        public float TorqueAt(float rpm)
        {
            float x = rpm / redlineRpm;
            return peakTorque * Mathf.Max(0.35f, 1f - (x - 0.55f) * (x - 0.55f) * 1.7f);
        }
    }
}
