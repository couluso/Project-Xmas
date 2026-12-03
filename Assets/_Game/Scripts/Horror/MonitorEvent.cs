using System.Collections;
using UnityEngine;

namespace Mowtow.Horror
{
    /// <summary>Le scope cardiaque se dérègle (arythmie ou asystolie) pendant un temps, puis revient.</summary>
    public class MonitorEvent : HorrorEvent
    {
        [SerializeField] private HeartMonitor monitor;
        [SerializeField] private HeartMonitor.Mode mode = HeartMonitor.Mode.Desync;
        [Tooltip("Durée du dérèglement. 0 = reste déréglé.")]
        [SerializeField] private float duration = 6f;
        [Tooltip("Fréquence pendant l'événement (0 = inchangée).")]
        [SerializeField] private float bpmDuring;

        protected override IEnumerator Perform()
        {
            if (monitor == null) yield break;
            float oldBpm = monitor.Bpm;
            if (bpmDuring > 0f) monitor.Bpm = bpmDuring;
            monitor.SetMode(mode);
            if (duration <= 0f) yield break;
            yield return new WaitForSeconds(duration);
            monitor.Bpm = oldBpm;
            monitor.Restore();
        }
    }
}
