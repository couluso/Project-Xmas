using System.Collections;
using Mowtow.Horror;
using Mowtow.Interaction;
using Mowtow.Player;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>Carton plein écran (titre de nuit, heure...). La joueuse est figée pendant qu'il est affiché.</summary>
    public class TitleCardEvent : HorrorEvent
    {
        [SerializeField] private TitleCard card;
        [SerializeField] private string title = "NUIT 1";
        [SerializeField, TextArea] private string subtitle = "23:47";
        [SerializeField] private float fadeIn = 0f;
        [SerializeField] private float hold = 2.5f;
        [SerializeField] private float fadeOut = 2f;
        [SerializeField] private bool stayBlack;

        [Header("Joueur")]
        [SerializeField] private FirstPersonController player;
        [SerializeField] private PlayerInteractor interactor;

        protected override IEnumerator Perform()
        {
            if (card == null) yield break;
            Lock(true);
            yield return card.Show(title, subtitle, fadeIn, hold, fadeOut, stayBlack);
            if (!stayBlack) Lock(false);
        }

        private void Lock(bool value)
        {
            if (player != null) player.MovementLocked = value;
            if (interactor != null) interactor.Locked = value;
        }
    }
}
