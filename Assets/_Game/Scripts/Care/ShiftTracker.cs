using UnityEngine;
using UnityEngine.Events;

namespace Mowtow.Care
{
    /// <summary>Suit les soins de la garde (posés dans la scène) et déclenche un événement quand tout est fait.</summary>
    public class ShiftTracker : MonoBehaviour
    {
        [SerializeField] private CareStation[] stations;
        [SerializeField] private CareHUD hud;
        [SerializeField] private UnityEvent onShiftComplete;

        public int Done { get; private set; }
        public int Total => stations != null ? stations.Length : 0;

        private void OnEnable()
        {
            foreach (var s in stations) if (s != null) s.Completed += OnCompleted;
        }

        private void OnDisable()
        {
            foreach (var s in stations) if (s != null) s.Completed -= OnCompleted;
        }

        private void Start()
        {
            if (hud != null) hud.SetShift(Done, Total);
        }

        private void OnCompleted(CareStation station)
        {
            Done++;
            if (hud != null) hud.SetShift(Done, Total);
            if (Done >= Total) onShiftComplete?.Invoke();
        }
    }
}
