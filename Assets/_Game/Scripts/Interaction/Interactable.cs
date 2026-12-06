using System;
using UnityEngine;

namespace Mowtow.Interaction
{
    /// <summary>
    /// Base de tout objet avec lequel on interagit en le regardant. Hériter et implémenter <see cref="Interact"/>.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        [SerializeField] protected string promptText = "Interagir";
        [SerializeField] private bool interactable = true;

        public event Action<bool> FocusChanged;
        public event Action Interacted;

        public bool IsFocused { get; private set; }
        public virtual string Prompt => promptText;

        public virtual bool CanInteract(PlayerInteractor interactor) => interactable && isActiveAndEnabled;

        /// <summary>Indication affichée quand on regarde l'objet sans pouvoir interagir (null = rien).</summary>
        public virtual string Hint(PlayerInteractor interactor) => null;

        public void SetInteractable(bool value) => interactable = value;

        public void SetFocused(bool focused)
        {
            if (IsFocused == focused) return;
            IsFocused = focused;
            OnFocusChanged(focused);
            FocusChanged?.Invoke(focused);
        }

        public void Interact(PlayerInteractor interactor)
        {
            OnInteract(interactor);
            Interacted?.Invoke();
        }

        protected virtual void OnFocusChanged(bool focused) { }
        protected abstract void OnInteract(PlayerInteractor interactor);
    }
}
