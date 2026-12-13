using System.Collections;
using Mowtow.Horror;
using Mowtow.Interaction;
using Mowtow.Player;
using Mowtow.Vehicles;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>
    /// Trajet retour : attend que la joueuse remonte sur la moto ; en passant la zone de fondu sur la route
    /// (ou au bout de <c>rideDuration</c> secondes de route, au cas où), fondu au noir
    /// (l'heure s'affiche) ; dans le noir, la moto est garée devant la maison et la joueuse se retrouve à l'intérieur
/// (l'appartement est remis comme au départ : portes, placards, tiroirs, lumières).
    /// Le noir se dissipe, <c>onFinished</c> enchaîne (objectif : aller dormir).
    /// </summary>
    public class RideHomeEvent : HorrorEvent
    {
        [SerializeField] private MotorcycleRider rider;
        [SerializeField] private MotorcycleController bike;
        [Tooltip("Point de la route où le fondu commence (en roulant).")]
        [SerializeField] private Transform fadeZone;
        [SerializeField] private float fadeZoneRadius = 9f;
        [Tooltip("Secours : secondes de route (moto en mouvement) avant le fondu, si la zone n'est jamais traversée.")]
        [SerializeField] private float rideDuration = 45f;
        [SerializeField] private float minSpeed = 2f;
        [Tooltip("Événements joués au départ du trajet (objectif, son...).")]
        [SerializeField] private HorrorEvent[] onDeparture;

        [Header("Fondu et arrivée")]
        [SerializeField] private TitleCard card;
        [SerializeField] private string title = "";
        [SerializeField, TextArea] private string subtitle = "06:31";
        [SerializeField] private float fadeIn = 2.5f;
        [SerializeField] private float hold = 2f;
        [SerializeField] private float fadeOut = 2f;
        [Tooltip("Place de la moto devant la maison (axe Z = avant de la moto).")]
        [SerializeField] private Transform homeBikePoint;
        [Tooltip("Où se retrouve la joueuse, dans la maison (axe Z = regard).")]
        [SerializeField] private Transform homePlayerPoint;
        [Tooltip("Lieux remis dans leur état de départ pendant le noir (l'appartement...).")]
        [SerializeField] private StateReset[] resetOnArrival;

        public float Ridden { get; private set; }

        private bool InFadeZone()
        {
            if (fadeZone == null || bike == null || !rider.IsMounted) return false;
            Vector3 d = bike.transform.position - fadeZone.position;
            d.y = 0f;
            return d.magnitude < fadeZoneRadius;
        }

        protected override IEnumerator Perform()
        {
            if (rider == null) yield break;
            while (!rider.IsMounted) yield return null;
            if (onDeparture != null) foreach (var e in onDeparture) if (e != null) e.Play();

            Ridden = 0f;
            while (Ridden < rideDuration && !InFadeZone())
            {
                if (rider.IsMounted && (bike == null || bike.Speed > minSpeed)) Ridden += Time.deltaTime;
                yield return null;
            }

            // Fondu en roulant ; dans le noir, on est déjà rentrée
            if (card != null) yield return card.Show(title, subtitle, fadeIn, hold, 0f, true);
            if (bike != null) bike.ControlLocked = true;
            var playerObject = rider.Rider;
            rider.Dismount();
            if (resetOnArrival != null) foreach (var r in resetOnArrival) if (r != null) r.ResetAll();
            if (bike != null && homeBikePoint != null) bike.ResetTo(homeBikePoint.position, homeBikePoint.forward);
            if (playerObject != null && homePlayerPoint != null)
            {
                var controller = playerObject.GetComponent<FirstPersonController>();
                if (controller != null) controller.Teleport(homePlayerPoint.position, Quaternion.Euler(0f, homePlayerPoint.eulerAngles.y, 0f));
                var look = playerObject.GetComponent<FirstPersonLook>();
                if (look != null) look.SetRotation(homePlayerPoint.eulerAngles.y, 5f);
            }
            yield return new WaitForSecondsRealtime(0.6f);
            if (bike != null) bike.ControlLocked = false;
            if (card != null) yield return card.FadeClear(fadeOut);
        }
    }
}
