using System.Collections;
using Mowtow.Interaction;
using Mowtow.Player;
using UnityEngine;

namespace Mowtow.Horror
{
    /// <summary>
    /// Fin de garde : à brancher sur <c>ShiftTracker.onShiftComplete</c>.
    /// Un dernier frisson facultatif, puis le joueur est figé, le stress retombe, et le carton
    /// « Fin de garde » s'affiche. <c>onFinished</c> (base) servira à charger la suite (J4).
    /// </summary>
    public class ShiftEndEvent : HorrorEvent
    {
        [SerializeField] private TitleCard card;
        [SerializeField] private string title = "FIN DE GARDE";
        [SerializeField, TextArea] private string subtitle = "Nuit 1  ·  06:12";
        [Tooltip("Pause (en silence) avant le fondu.")]
        [SerializeField] private float pauseBefore = 2f;
        [SerializeField] private float fadeIn = 2.5f;
        [SerializeField] private float hold = 3.5f;
        [SerializeField] private bool stayBlack = true;
        [Tooltip("Événement joué juste avant le fondu (néons, moniteur...).")]
        [SerializeField] private HorrorEvent lastScare;

        [Header("Joueur")]
        [SerializeField] private FirstPersonController player;
        [SerializeField] private PlayerInteractor interactor;

        protected override IEnumerator Perform()
        {
            if (lastScare != null) lastScare.Play();
            yield return new WaitForSeconds(pauseBefore);

            if (player != null) player.MovementLocked = true;
            if (interactor != null) interactor.Locked = true;
            if (StressManager.Current != null) StressManager.Current.Set(0f);

            if (card != null) yield return card.Show(title, subtitle, fadeIn, hold, 1.5f, stayBlack);

            if (!stayBlack)
            {
                if (player != null) player.MovementLocked = false;
                if (interactor != null) interactor.Locked = false;
            }
        }
    }
}
