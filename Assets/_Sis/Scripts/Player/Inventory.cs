using System.Collections.Generic;
using UnityEngine;
using Sis.World;

namespace Sis.Player
{
    /// <summary>
    /// Envanter: eşya kimliği → adet. Oyuncuda da sandıkta da aynı bileşen.
    /// (İleride yuva sınırı ve co-op için host tarafına taşınacak.)
    /// </summary>
    public class Inventory : MonoBehaviour
    {
        [Tooltip("Taşıma sınırı (kg). 0 = sınırsız (sandık).")]
        public float maxWeight = 35f;

        readonly Dictionary<string, int> items = new Dictionary<string, int>();
        readonly List<string> order = new List<string>();

        public event System.Action Changed;

        public IReadOnlyList<string> Order => order;

        public int Count(string id) => items.TryGetValue(id, out var n) ? n : 0;

        public float Weight
        {
            get
            {
                float w = 0f;
                foreach (var kv in items) w += Items.Get(kv.Key).weight * kv.Value;
                return w;
            }
        }

        public bool Overweight => maxWeight > 0f && Weight > maxWeight;

        public void Add(string id, int n = 1)
        {
            if (n <= 0) return;
            if (!items.ContainsKey(id)) { items[id] = 0; order.Add(id); }
            items[id] += n;
            Changed?.Invoke();
        }

        public bool Remove(string id, int n = 1)
        {
            if (Count(id) < n) return false;
            items[id] -= n;
            if (items[id] == 0) { items.Remove(id); order.Remove(id); }
            Changed?.Invoke();
            return true;
        }

        /// <summary>Bu envanterden diğerine n adet taşır (az varsa olanı).</summary>
        public int MoveTo(Inventory other, string id, int n)
        {
            n = Mathf.Min(n, Count(id));
            if (n <= 0 || other == null) return 0;
            Remove(id, n);
            other.Add(id, n);
            return n;
        }
    }
}
