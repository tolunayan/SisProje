using System.Collections.Generic;
using UnityEngine;
using Sis.Player;

namespace Sis.World
{
    /// <summary>
    /// Kamp ateşi: E ile yak, yanarken E ile odun at. Yakıt biter, söner; tekrar odunla yakılır.
    /// Yanarken titreyen turuncu ışık, alev, kıvılcım ve duman; çevresi sıcak bölge (ısınma ileride bağlanacak).
    /// </summary>
    public class Campfire : Interactable
    {
        public static readonly List<Campfire> All = new List<Campfire>();

        [Tooltip("Kalan yakıt (sn).")]
        public float fuel = 0f;
        public float maxFuel = 900f;
        [Tooltip("Bir odunun yanma süresi (sn).")]
        public float perLog = 90f;
        public float warmRadius = 4.5f;

        public Light fireLight;
        public ParticleSystem flames, sparks, smoke;

        public bool Lit { get; private set; }
        float baseIntensity = 3.2f, flick;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public override string Title => Lit ? $"Kamp ateşi  <color=#bbb>({Mathf.CeilToInt(fuel / 60f)} dk)</color>" : "Kamp ateşi";

        public override string Prompt(GameObject player)
        {
            var inv = player.GetComponent<Inventory>();
            int logs = inv != null ? inv.Count(Items.Odun) : 0;
            if (!Lit)
            {
                if (fuel > 1f) return "<b>E</b>  Ateşi yak";
                return logs > 0 ? $"<b>E</b>  Odun koy ve yak  <color=#999>({logs} odun)</color>" : "<color=#d88>Odun lazım</color>  <color=#999>(Tab → Üretim: kütükten odun)</color>";
            }
            if (fuel > maxFuel - perLog) return "<color=#999>Ateş dolu</color>";
            return logs > 0 ? $"<b>E</b>  Odun at  <color=#999>({logs} odun)</color>" : "<color=#999>Ateşe atacak odun yok</color>";
        }

        public override bool Interact(GameObject player)
        {
            var inv = player.GetComponent<Inventory>();
            if (!Lit && fuel > 1f) { SetLit(true); return true; }
            if (inv == null || inv.Count(Items.Odun) == 0 || fuel > maxFuel - perLog) return false;
            inv.Remove(Items.Odun, 1);
            fuel = Mathf.Min(maxFuel, fuel + perLog);
            if (!Lit) SetLit(true);
            else if (sparks != null) sparks.Emit(14); // odun atınca kıvılcım
            return true;
        }

        void Start()
        {
            if (fireLight != null) baseIntensity = fireLight.intensity;
            SetLit(Lit);
        }

        public void SetLit(bool on)
        {
            Lit = on;
            if (fireLight != null) fireLight.enabled = on;
            if (on)
            {
                flames?.Play(); sparks?.Play(); smoke?.Play();
            }
            else
            {
                flames?.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                sparks?.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                // söndükten sonra biraz daha tütsün
                if (smoke != null) Invoke(nameof(StopSmoke), 6f);
            }
        }

        void StopSmoke() { if (!Lit && smoke != null) smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting); }

        void Update()
        {
            if (!Lit) return;
            float dt = Time.deltaTime;
            fuel -= dt;
            if (fuel <= 0f) { fuel = 0f; SetLit(false); return; }

            // yakıt azaldıkça alev küçülür; ışık titrer
            float strength = Mathf.Clamp01(fuel / 120f) * 0.6f + 0.4f;
            flick = Mathf.PerlinNoise(Time.time * 7f, 3.1f) * 0.6f + Mathf.PerlinNoise(Time.time * 19f, 8.4f) * 0.4f;
            if (fireLight != null)
            {
                fireLight.intensity = baseIntensity * strength * (0.75f + flick * 0.5f);
                fireLight.range = 9f + strength * 4f;
            }
            if (flames != null)
            {
                var e = flames.emission;
                e.rateOverTimeMultiplier = 38f * strength;
            }
        }

        /// <summary>Bu nokta yanan bir ateşin sıcak bölgesinde mi.</summary>
        public static Campfire WarmAt(Vector3 p)
        {
            foreach (var c in All)
                if (c.Lit && (c.transform.position - p).sqrMagnitude < c.warmRadius * c.warmRadius) return c;
            return null;
        }
    }
}
