using System.Collections.Generic;

namespace Sis.World
{
    /// <summary>
    /// Eşya kimlikleri ve görünen adları. İleride yerelleştirme anahtarlarına (item.kutuk vb.) taşınacak.
    /// </summary>
    public static class Items
    {
        public const string Kutuk = "kutuk";
        public const string Tas = "tas";

        static readonly Dictionary<string, string> names = new Dictionary<string, string>
        {
            { Kutuk, "Kütük" },
            { Tas, "Taş" },
        };

        public static string Name(string id) => names.TryGetValue(id, out var n) ? n : id;
    }
}
