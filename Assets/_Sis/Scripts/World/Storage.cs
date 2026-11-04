using UnityEngine;
using Sis.Player;

namespace Sis.World
{
    /// <summary>Sandık: kendi envanteri olan, E ile açılan kap.</summary>
    [RequireComponent(typeof(Inventory))]
    public class Storage : Interactable
    {
        public string title = "Sandık";
        public Inventory Contents { get; private set; }
        /// <summary>Kapak (açılınca döner).</summary>
        public Transform lid;
        float open, openTarget;

        void Awake()
        {
            Contents = GetComponent<Inventory>();
            Contents.maxWeight = 0f;
        }

        public override string Title => title;
        public override string Prompt(GameObject player) => "<b>E</b>  Aç";

        public override bool Interact(GameObject player)
        {
            var screen = player.GetComponent<InventoryScreen>();
            if (screen == null) return false;
            screen.OpenStorage(this);
            return true;
        }

        public void SetOpen(bool on) => openTarget = on ? 1f : 0f;

        void Update()
        {
            if (lid == null) return;
            open = Mathf.MoveTowards(open, openTarget, Time.deltaTime * 3f);
            float e = open * open * (3f - 2f * open);
            lid.localRotation = Quaternion.Euler(-80f * e, 0f, 0f);
        }
    }
}
