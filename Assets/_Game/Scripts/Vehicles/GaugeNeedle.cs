using UnityEngine;

namespace Mowtow.Vehicles
{
    /// <summary>Fait tourner l'aiguille physique du compte-tours selon le régime moteur.</summary>
    public class GaugeNeedle : MonoBehaviour
    {
        [SerializeField] private MotorcycleController bike;
        [SerializeField] private Transform needle;
        [Tooltip("Axe local de rotation de l'aiguille.")]
        [SerializeField] private Vector3 axis = Vector3.up;
        [Tooltip("Angle (degrés) ajouté à zone rouge, par rapport à la pose d'origine (0 tr/min).")]
        [SerializeField] private float sweep = -240f;
        [SerializeField] private float smoothing = 18f;

        private Quaternion baseRotation;
        private float current;

        private void Awake()
        {
            if (needle != null) baseRotation = needle.localRotation;
        }

        private void LateUpdate()
        {
            if (bike == null || needle == null) return;
            float t = Mathf.Clamp01(bike.Rpm / bike.RedlineRpm);
            current = Mathf.Lerp(current, t, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
            needle.localRotation = baseRotation * Quaternion.AngleAxis(current * sweep, axis);
        }
    }
}
