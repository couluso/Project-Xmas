using Mowtow.Feel;
using Mowtow.Interaction;
using UnityEngine;

namespace Mowtow.World
{
    /// <summary>Bouton d'ascenseur : appel au palier, ou départ depuis la cabine.</summary>
    public class ElevatorButton : Interactable
    {
        [SerializeField] private Elevator elevator;
        [Tooltip("Étage où se trouve le bouton (0 = RDC).")]
        [SerializeField] private int stop;
        [Tooltip("Bouton dans la cabine (sinon : bouton d'appel du palier).")]
        [SerializeField] private bool inCabin;
        [SerializeField] private Renderer lamp;
        [SerializeField] private AudioSource click;

        public override string Prompt => inCabin ? (stop == 0 ? "Monter à l'étage" : "Descendre au rez-de-chaussée") : "Appeler l'ascenseur";

        public override bool CanInteract(PlayerInteractor who) =>
            elevator != null && !elevator.Busy && (inCabin || !elevator.IsOpen(stop)) && base.CanInteract(who);

        protected override void OnInteract(PlayerInteractor who)
        {
            if (click != null) click.Play();
            CameraShaker.ShakeAll(0.02f);
            if (inCabin) elevator.Ride(stop, who);
            else elevator.Call(stop);
        }

        private void Update()
        {
            if (lamp == null || elevator == null) return;
            lamp.enabled = elevator.Busy;
        }
    }
}
