using System.Collections.Generic;
using UnityEngine;

namespace Sis.Player
{
    /// <summary>
    /// Oyuncunun envanteri: eşya kimliği → adet. (İleride ağırlık, yuva ve co-op için host tarafına taşınacak.)
    /// </summary>
    public class Inventory : MonoBehaviour
    {
        readonly Dictionary<string, int> items = new Dictionary<string, int>();
        readonly List<string> order = new List<string>();

        public event System.Action Changed;

        public IReadOnlyList<string> Order => order;

        public int Count(string id) => items.TryGetValue(id, out var n) ? n : 0;

        public void Add(string id, int n = 1)
        {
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
    }
}
