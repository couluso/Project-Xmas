using Mowtow.Vehicles;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>
    /// Parking de la clinique. En entrant dans le parking, la moto freine toute seule jusqu'à l'arrêt au point
    /// <see cref="stopPoint"/> ; la joueuse garde la direction pendant le freinage. Pendant la garde, <see cref="Park"/>
    /// la remet garée sur une place, tournée vers la route, prête pour le retour.
    /// </summary>
    public class ClinicParking : MonoBehaviour
    {
        [SerializeField] private MotorcycleController bike;
        [SerializeField] private MotorcycleRider rider;
        [Tooltip("Entrée du parking : le freinage commence en franchissant ce plan (axe Z = sens d'arrivée).")]
        [SerializeField] private Transform brakeStart;
        [Tooltip("Où la moto s'arrête en arrivant (axe Z = sens d'arrivée).")]
        [SerializeField] private Transform stopPoint;
        [Tooltip("Décélération maximale (m/s²) qu'on s'autorise ; plus rapide, le freinage commence avant l'entrée.")]
        [SerializeField] private float maxDecel = 9f;
        [Tooltip("Décélération visée (m/s²) jusqu'au point d'arrêt.")]
        [SerializeField] private float comfortDecel = 4f;
        [Tooltip("Gaz pour avancer au pas si la moto s'arrête avant le point.")]
        [SerializeField, Range(0f, 1f)] private float creepThrottle = 0.15f;
        [Tooltip("Place de parking pour le retour (axe Z = vers la route).")]
        [SerializeField] private Transform parkedPoint;

        private bool arrived, braking;

        private float DistanceToStop => Vector3.Dot(Vector3.ProjectOnPlane(stopPoint.position - bike.transform.position, Vector3.up), stopPoint.forward);

        private void Update()
        {
            if (bike == null || stopPoint == null) return;
            if (!arrived && !braking && bike.Mounted && Vector3.Dot(bike.transform.forward, stopPoint.forward) > 0.3f)
            {
                float dist = DistanceToStop;
                Vector3 lateral = Vector3.ProjectOnPlane(stopPoint.position - bike.transform.position, Vector3.up) - stopPoint.forward * dist;
                bool inside = brakeStart != null && Vector3.Dot(bike.transform.position - brakeStart.position, brakeStart.forward) > 0f;
                // Trop vite pour s'arrêter après l'entrée : on commence plus tôt
                bool tooFast = dist > 0f && bike.Speed * bike.Speed / (2f * maxDecel) > dist - 1f;
                if (lateral.magnitude < 25f && dist > -2f && (inside || tooFast)) braking = true;
            }
            if (!braking)
            {
                bike.Assisted = false;
                return;
            }

            float left = DistanceToStop;
            // Vitesse visée : décélération qui tombe à zéro sur le point d'arrêt ; trop lente, elle avance au pas
            float desired = Mathf.Sqrt(2f * comfortDecel * Mathf.Max(0f, left - 0.3f));
            bike.Assisted = true;
            if (bike.Speed > desired)
            {
                float needed = bike.Speed * bike.Speed / (2f * Mathf.Max(0.5f, left));
                bike.AssistThrottle = 0f;
                bike.AssistBrake = Mathf.Clamp01(Mathf.Max(comfortDecel, needed) / 13f + (bike.Speed - desired) * 0.2f);
            }
            else
            {
                bike.AssistBrake = 0f;
                bike.AssistThrottle = left > 1.5f ? creepThrottle : 0f;
            }
            // Arrêtée sur le point (ou dépassé : la joueuse reprend la main)
            if ((left < 1.5f && bike.Speed < 0.3f) || left < -2f || !bike.Mounted)
            {
                braking = false;
                arrived = true;
                bike.Assisted = false;
            }
        }

        /// <summary>Remet la moto garée sur sa place, tournée vers la route (si personne n'est dessus).</summary>
        public void Park()
        {
            if (bike == null || parkedPoint == null || (rider != null && rider.IsMounted)) return;
            bike.ControlLocked = false;
            bike.ResetTo(parkedPoint.position, parkedPoint.forward);
        }
    }
}
