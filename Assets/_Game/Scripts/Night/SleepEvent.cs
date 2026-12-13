using System.Collections;
using Mowtow.Horror;
using Mowtow.Interaction;
using Mowtow.Player;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>
    /// S'endormir (lit ou canapé, via <see cref="SleepSpot"/>) : fondu au noir, un temps de silence, le réveil sonne
    /// dans le noir, carton de la nuit suivante. Sa scène se charge en arrière-plan pendant le noir : pas d'écran de chargement.
    /// </summary>
    public class SleepEvent : HorrorEvent
    {
        [SerializeField] private TitleCard card;
        [SerializeField] private FirstPersonController player;
        [SerializeField] private PlayerInteractor interactor;

        [Header("Réveil")]
        [SerializeField] private AudioSource alarmSource;
        [SerializeField] private AudioClip alarmClip;
        [SerializeField, Range(0f, 1f)] private float alarmVolume = 0.7f;
        [Tooltip("Silence dans le noir avant que le réveil ne sonne (s).")]
        [SerializeField] private float sleepSilence = 2.5f;

        [Header("Nuit suivante")]
        [SerializeField] private string nextTitle = "NUIT 2";
        [SerializeField, TextArea] private string nextSubtitle = "23:47";
        [Tooltip("Scène de la nuit suivante (doit être dans les Build Settings). Vide ou absente : on reste sur le carton.")]
        [SerializeField] private string nextScene = "Night02";
        [SerializeField, TextArea] private string notYet = "À suivre...";

        /// <summary>Le joueur peut-il aller dormir ? (après le retour à la maison)</summary>
        public static bool Allowed { get; private set; }

        private void OnEnable() => Allowed = false;

        /// <summary>Autorise le sommeil (branché sur la fin du trajet retour).</summary>
        public void Allow() => Allowed = true;

        protected override IEnumerator Perform()
        {
            Allowed = false;
            var load = NightState.Preload(nextScene);
            if (load != null) NightState.Save(NightState.Number + 1);
            if (player != null) player.MovementLocked = true;
            if (interactor != null) interactor.enabled = false;
            if (card != null) yield return card.FadeBlack(2.5f);

            // Le noir, le souffle qui ralentit... puis le réveil
            yield return new WaitForSecondsRealtime(sleepSilence);
            if (alarmSource != null && alarmClip != null)
            {
                alarmSource.PlayOneShot(alarmClip, alarmVolume);
                yield return new WaitForSecondsRealtime(Mathf.Min(alarmClip.length, 4f));
            }

            if (load == null)
            {
                // Pas encore de nuit suivante : le carton reste (Échap → téléphone → Réglages pour quitter)
                if (card != null) yield return card.Hold(nextTitle, notYet, 0.01f);
                yield break;
            }
            if (card != null) yield return card.Show(nextTitle, nextSubtitle, 0.01f, 3f, 0f, true);
            yield return NightState.Activate(load);
        }
    }
}
