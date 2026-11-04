using System.Collections.Generic;

namespace Sis.World
{
    /// <summary>
    /// Eşya kimlikleri, görünen adları, açıklamaları ve ağırlıkları.
    /// İleride yerelleştirme anahtarlarına (item.kutuk vb.) taşınacak.
    /// </summary>
    public static class Items
    {
        public const string Kutuk = "kutuk";
        public const string Tas = "tas";
        public const string Odun = "odun";
        public const string KampAtesi = "kamp_atesi";
        public const string Mesale = "mesale";
        public const string Siginak = "siginak";
        public const string Sandik = "sandik";

        public class Def
        {
            public string name, desc;
            public float weight;      // kg
            public bool placeable;    // envanterden yere konur
        }

        static readonly Dictionary<string, Def> defs = new Dictionary<string, Def>
        {
            { Kutuk, new Def { name = "Kütük", desc = "Ağır, ham odun. Yarılıp odun yapılır ya da inşaatta kullanılır.", weight = 6f } },
            { Tas, new Def { name = "Taş", desc = "Ateş çemberi ve ileride aletler için. Kazmayla kayalardan kırılır.", weight = 1.5f } },
            { Odun, new Def { name = "Odun", desc = "Yarılmış kuru odun. Ateşi besler: bir odun yaklaşık bir buçuk dakika yanar.", weight = 1f } },
            { KampAtesi, new Def { name = "Kamp ateşi", desc = "Taş çemberli ateş yeri. Isıtır ve aydınlatır. E ile yak, E ile odun at.", weight = 8f, placeable = true } },
            { Mesale, new Def { name = "Meşale", desc = "Elde taşınan ışık, birkaç dakika yanar. 4 ile eline al.", weight = 0.5f } },
            { Siginak, new Def { name = "Sığınak", desc = "Kütüklerden yarım çatı. Rüzgârdan ve kardan korur.", weight = 30f, placeable = true } },
            { Sandik, new Def { name = "Sandık", desc = "Ahşap sandık. E ile aç, eşyalarını bırak.", weight = 12f, placeable = true } },
        };

        public static Def Get(string id) => defs.TryGetValue(id, out var d) ? d : new Def { name = id, desc = "", weight = 1f };
        public static string Name(string id) => Get(id).name;
        public static bool IsPlaceable(string id) => Get(id).placeable;
    }
}
