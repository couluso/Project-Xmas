using System.Linq;
using UnityEngine;
using UnityEngine.Events;

namespace Mowtow.Care
{
    /// <summary>
    /// Suit les soins de la garde (postes isolés et lits de patientes posés dans la scène)
    /// et déclenche un événement quand tout est fait. Le total dépend du tirage des patientes.
    /// </summary>
    public class ShiftTracker : MonoBehaviour
    {
        [SerializeField] private CareStation[] stations;
        [Tooltip("Lits dont les soins sont tirés au hasard.")]
        [SerializeField] private PatientCare[] patients;
        [SerializeField] private CareHUD hud;
        [SerializeField] private UnityEvent onShiftComplete;

        public int Done { get; private set; }
        public int Total { get; private set; }

        /// <summary>Tâches ajoutées par un autre système (admissions, lits tirés au sort).</summary>
        public void AddTotal(int count)
        {
            Total += count;
            if (hud != null) hud.SetShift(Done, Total);
        }

        /// <summary>Une tâche externe est faite.</summary>
        public void Count() => OnCompleted(null);

        private void Start()
        {
            // Après les Awake : les patientes ont tiré leurs soins
            if (stations != null) foreach (var s in stations) if (s != null) s.Completed += OnCompleted;
            if (patients != null) foreach (var p in patients) if (p != null) p.CareCompleted += OnCompleted;
            Total += (stations?.Count(s => s != null) ?? 0) + (patients?.Where(p => p != null).Sum(p => p.Count) ?? 0);
            if (hud != null) hud.SetShift(Done, Total);
        }

        private void OnDestroy()
        {
            if (stations != null) foreach (var s in stations) if (s != null) s.Completed -= OnCompleted;
            if (patients != null) foreach (var p in patients) if (p != null) p.CareCompleted -= OnCompleted;
        }

        private void OnCompleted(CareStation station)
        {
            Done++;
            if (hud != null) hud.SetShift(Done, Total);
            if (Done >= Total) onShiftComplete?.Invoke();
        }
    }
}
