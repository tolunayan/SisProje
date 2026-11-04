namespace Sis.Core
{
    /// <summary>
    /// Arayüz durumu: bir menü açıkken oyuncu bakmaz, yürümez, vuramaz; yerleştirme modunda vuruş yerine yerleştirme olur.
    /// </summary>
    public static class UiState
    {
        public static bool MenuOpen;
        public static bool Placing;
        public static bool BlocksGameplay => MenuOpen;
    }
}
