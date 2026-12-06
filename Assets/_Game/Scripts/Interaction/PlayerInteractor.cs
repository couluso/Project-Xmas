using System;
using Mowtow.Player;
using UnityEngine;

namespace Mowtow.Interaction
{
    /// <summary>Sur la caméra : détecte l'objet regardé et déclenche l'interaction.</summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] private PlayerInputHandler input;
        [SerializeField] private float range = 2.3f;
        [SerializeField] private float radius = 0.06f;
        [SerializeField] private LayerMask mask = ~0;

        public Interactable Current { get; private set; }
        /// <summary>Indication de l'objet regardé quand on ne peut pas interagir avec (« au bureau », « verrouillé »...).</summary>
        public string Hint { get; private set; }
        public bool Locked { get; set; }

        public event Action<Interactable> TargetChanged;
        public event Action<Interactable> Interacted;

        private void Update()
        {
            Interactable found = null;
            Hint = null;
            // Le calque « Ignore Raycast » (zones de déclenchement) ne doit jamais masquer un objet
            int layers = mask & Physics.DefaultRaycastLayers;
            if (!Locked && Physics.SphereCast(transform.position, radius, transform.forward, out RaycastHit hit, range, layers, QueryTriggerInteraction.Collide))
            {
                found = hit.collider.GetComponentInParent<Interactable>();
                if (found != null && !found.CanInteract(this))
                {
                    Hint = found.isActiveAndEnabled ? found.Hint(this) : null;
                    found = null;
                }
            }

            if (found != Current)
            {
                if (Current != null) Current.SetFocused(false);
                Current = found;
                if (Current != null) Current.SetFocused(true);
                TargetChanged?.Invoke(Current);
            }

            if (Current != null && input.InteractPressed)
            {
                Interactable target = Current;
                target.Interact(this);
                Interacted?.Invoke(target);
            }
        }
    }
}
