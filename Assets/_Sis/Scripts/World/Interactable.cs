using UnityEngine;

namespace Sis.World
{
    /// <summary>
    /// E ile etkileşilen şeyler (kamp ateşi, sandık...). Oyuncu nişan alınca Prompt gösterilir.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        /// <summary>Ekranda görünen yazı, örn. "<b>E</b> Ateşi yak". Boşsa etkileşim yok.</summary>
        public abstract string Prompt(GameObject player);
        /// <summary>E'ye basılınca. true dönerse başka bir şey yapılmaz.</summary>
        public abstract bool Interact(GameObject player);
        /// <summary>Nişan alınınca görünen ad.</summary>
        public virtual string Title => name;
    }
}
