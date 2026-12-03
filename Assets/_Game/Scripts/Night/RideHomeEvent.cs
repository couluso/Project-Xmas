using System.Collections;
using Mowtow.Horror;
using Mowtow.Vehicles;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>
    /// Trajet retour : attend que la joueuse remonte sur la moto, compte le temps passé à rouler,
    /// puis fondu et carton de fin de nuit. Des événements de route peuvent se glisser pendant le trajet
    /// (zones posées le long de la route). <c>onFinished</c> servira à enchaîner la nuit suivante.
    /// </summary>
    public class RideHomeEvent : HorrorEvent
    {
        [SerializeField] private MotorcycleRider rider;
        [SerializeField] private MotorcycleController bike;
        [Tooltip("Secondes de route (moto en mouvement) avant le fondu.")]
        [SerializeField] private float rideDuration = 40f;
        [SerializeField] private float minSpeed = 2f;
        [Tooltip("Événements joués au départ du trajet (objectif, son...).")]
        [SerializeField] private HorrorEvent[] onDeparture;

        [Header("Fin de nuit")]
        [SerializeField] private TitleCard card;
        [SerializeField] private string title = "FIN DE LA NUIT 1";
        [SerializeField, TextArea] private string subtitle = "06:31";
        [SerializeField] private float fadeIn = 3f;
        [SerializeField] private float hold = 4f;

        public float Ridden { get; private set; }

        protected override IEnumerator Perform()
        {
            if (rider == null) yield break;
            while (!rider.IsMounted) yield return null;
            if (onDeparture != null) foreach (var e in onDeparture) if (e != null) e.Play();

            Ridden = 0f;
            while (Ridden < rideDuration)
            {
                if (rider.IsMounted && (bike == null || bike.Speed > minSpeed)) Ridden += Time.deltaTime;
                yield return null;
            }

            // Fondu en roulant, puis la moto s'arrête dans le noir
            if (card != null) yield return card.Show(title, subtitle, fadeIn, hold, 1.5f, true);
            if (bike != null) bike.ControlLocked = true;
        }
    }
}
