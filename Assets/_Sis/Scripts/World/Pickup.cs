using UnityEngine;

namespace Sis.World
{
    /// <summary>Yerde duran, E ile toplanabilen eşya (kütük, taş...).</summary>
    public class Pickup : MonoBehaviour
    {
        public string itemId = Items.Kutuk;
        public int count = 1;

        public string Label => count > 1 ? $"{Items.Name(itemId)} ×{count}" : Items.Name(itemId);
    }
}
