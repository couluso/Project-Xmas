using Mowtow.Feel;
using Mowtow.Interaction;
using UnityEngine;

namespace Mowtow.World
{
    /// <summary>
    /// Bouton d'ascenseur : appel au palier, ou départ depuis la cabine. Le bouton s'enfonce au clic et son voyant
    /// reste allumé tant que la cabine est en route.
    /// </summary>
    public class ElevatorButton : Interactable
    {
        [SerializeField] private Elevator elevator;
        [Tooltip("Étage où se trouve le bouton (0 = RDC).")]
        [SerializeField] private int stop;
        [Tooltip("Bouton dans la cabine (sinon : bouton d'appel du palier).")]
        [SerializeField] private bool inCabin;
        [SerializeField] private Renderer lamp;
        [Tooltip("Partie qui s'enfonce quand on appuie.")]
        [SerializeField] private Transform cap;
        [SerializeField] private float pressDepth = 0.006f;
        [SerializeField] private AudioSource click;

        private Vector3 capHome;
        private float press;

        public override string Prompt => inCabin ? (stop == 0 ? "Monter à l'étage" : "Descendre au rez-de-chaussée") : "Appeler l'ascenseur";

        public override bool CanInteract(PlayerInteractor who) =>
            elevator != null && !elevator.Busy && !elevator.Blocked && (inCabin || !elevator.IsOpen(stop)) && base.CanInteract(who);

        public override string Hint(PlayerInteractor who)
        {
            if (elevator != null && elevator.Blocked) return "L'ascenseur ne répond pas";
            if (elevator == null || !elevator.Busy) return null;
            return inCabin ? "En route..." : elevator.IsComing(stop) ? "L'ascenseur arrive..." : "L'ascenseur est occupé";
        }

        private void Awake()
        {
            if (cap != null) capHome = cap.localPosition;
        }

        protected override void OnInteract(PlayerInteractor who)
        {
            if (click != null) click.Play();
            press = 1f;
            CameraShaker.ShakeAll(0.02f);
            if (inCabin) elevator.Ride(stop, who);
            else elevator.Call(stop);
        }

        private void Update()
        {
            if (cap != null)
            {
                press = Mathf.MoveTowards(press, 0f, Time.deltaTime * 4f);
                cap.localPosition = capHome + Vector3.forward * (pressDepth * Mathf.Sin(press * Mathf.PI * 0.5f));
            }
            if (lamp == null || elevator == null) return;
            // Le voyant s'allume pour la cabine qui vient (palier) ou qui roule (cabine)
            lamp.enabled = inCabin ? elevator.Busy && elevator.At == stop : elevator.IsComing(stop);
        }
    }
}
