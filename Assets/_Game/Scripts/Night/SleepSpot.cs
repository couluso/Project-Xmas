using Mowtow.Interaction;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>Lit ou canapé : « Dormir » une fois rentrée à la maison, lance <see cref="SleepEvent"/>.</summary>
    public class SleepSpot : Interactable
    {
        [SerializeField] private SleepEvent sleep;
        [SerializeField] private string objectName = "le canapé";
        [Tooltip("Indice affiché quand on ne peut pas encore dormir.")]
        [SerializeField] private string notNow = "Pas maintenant : la garde commence bientôt";

        public override string Prompt => $"Dormir sur {objectName}";

        public override bool CanInteract(PlayerInteractor who) => SleepEvent.Allowed && sleep != null && !sleep.IsRunning && base.CanInteract(who);

        public override string Hint(PlayerInteractor who) => !SleepEvent.Allowed && sleep != null && !sleep.HasPlayed ? notNow : null;

        protected override void OnInteract(PlayerInteractor who) => sleep.Play();
    }
}
