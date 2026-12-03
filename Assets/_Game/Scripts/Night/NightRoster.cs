using System;
using System.Collections.Generic;
using System.Linq;
using Mowtow.Care;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace Mowtow.Night
{
    /// <summary>
    /// Les patientes de la nuit. Au lancement, on tire combien il y en a, lesquelles sont déjà couchées et lesquelles
    /// attendent en salle d'attente qu'on les admette à l'accueil. Une patiente admise quitte sa chaise
    /// quand on ne la regarde plus, et réapparaît dans son lit.
    /// Chaque chambre (« slot ») a son lit et sa version assise de la même patiente.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class NightRoster : MonoBehaviour
    {
        [Serializable]
        public class Slot
        {
            public string room = "Chambre 1";
            public PatientCare bed;
            [Tooltip("Même patiente, assise (salle d'attente).")]
            public GameObject seated;
            [Tooltip("Toujours occupée et déjà couchée (le lit 7...).")]
            public bool alwaysInBed;
            [Tooltip("Nom imposé (vide = tiré au hasard).")]
            public string fixedName;
            public string fixedLabel;
        }

        public enum State { Waiting, Admitted, InBed }

        public class Patient
        {
            public Slot Slot;
            public string FullName, Label, Birth, Reason, Allergies;
            public int Age;
            public State State;
            public Transform Seat;
            public PatientCare Bed => Slot.bed;
            public string Room => Slot.room;
        }

        public static NightRoster Current { get; private set; }

        [SerializeField] private Slot[] slots;
        [SerializeField] private Transform[] waitingSeats;

        [Header("Tirage")]
        [SerializeField, Min(1)] private int minPatients = 3;
        [SerializeField, Min(1)] private int maxPatients = 6;
        [SerializeField, Min(0)] private int minAdmissions = 1;
        [SerializeField, Min(0)] private int maxAdmissions = 3;
        [Tooltip("Graine fixe pour les tests (0 = au hasard).")]
        [SerializeField] private int seed;

        [Header("Liens")]
        [SerializeField] private ShiftTracker tracker;
        [Tooltip("Planning punaisé à l'accueil, réécrit selon le tirage.")]
        [SerializeField] private TMP_Text board;
        [SerializeField] private UnityEvent onAllAdmitted;

        [Header("Transfert vers la chambre")]
        [Tooltip("La patiente quitte sa chaise quand elle sort du champ de vision (degrés depuis l'axe du regard).")]
        [SerializeField] private float transferAngle = 62f;

        private readonly List<Patient> patients = new List<Patient>();

        public IReadOnlyList<Patient> Patients => patients;
        public Patient NextWaiting => patients.FirstOrDefault(p => p.State == State.Waiting);
        public int WaitingCount => patients.Count(p => p.State == State.Waiting);

        /// <summary>Un statut a changé (admission, soin fait...).</summary>
        public event Action Changed;

        private static readonly string[] FirstNames = { "Claudia", "Carla", "Inès", "Margaux", "Odile", "Sofia", "Jeanne", "Lucie", "Nadia", "Hélène", "Maëlle", "Rose" };
        private static readonly string[] LastNames = { "Morel", "Lefèvre", "Garnier", "Roux", "Fontaine", "Perrin", "Masson", "Blanchard", "Leroy", "Caron", "Mercier", "Aubert" };
        private static readonly string[] Reasons =
        {
            "Fracture du poignet", "Surveillance post-opératoire", "Déshydratation", "Malaise vagal", "Pneumopathie",
            "Chute à domicile", "Douleurs abdominales", "Traumatisme crânien léger", "Plaie à l'avant-bras", "Fièvre persistante",
        };
        private static readonly string[] Allergies = { "Aucune", "Aucune", "Aucune", "Pénicilline", "Aspirine", "Iode", "Latex" };

        private void Awake()
        {
            Current = this;
            var rng = seed != 0 ? new System.Random(seed) : new System.Random(Guid.NewGuid().GetHashCode());
            var valid = slots.Where(s => s.bed != null).ToList();
            var fixedSlots = valid.Where(s => s.alwaysInBed).ToList();
            var free = valid.Where(s => !s.alwaysInBed).OrderBy(_ => rng.Next()).ToList();

            int total = Mathf.Clamp(rng.Next(minPatients, maxPatients + 1), fixedSlots.Count + 1, valid.Count);
            int others = total - fixedSlots.Count;
            int seatCount = waitingSeats != null ? waitingSeats.Length : 0;
            int maxAdm = Mathf.Min(maxAdmissions, others, seatCount, free.Count(s => s.seated != null));
            int admissions = Mathf.Clamp(rng.Next(minAdmissions, maxAdmissions + 1), Mathf.Min(minAdmissions, maxAdm), maxAdm);

            var usedNames = new HashSet<string>();
            var seats = (waitingSeats ?? new Transform[0]).OrderBy(_ => rng.Next()).ToList();
            var chosen = new HashSet<Slot>(fixedSlots);
            foreach (var s in fixedSlots) patients.Add(Make(s, State.InBed, rng, usedNames));
            // Les admissions d'abord parmi les chambres qui ont une version assise
            foreach (var s in free.Where(s => s.seated != null).Take(admissions))
            {
                var p = Make(s, State.Waiting, rng, usedNames);
                p.Seat = seats[patients.Count(x => x.State == State.Waiting)];
                patients.Add(p);
                chosen.Add(s);
            }
            foreach (var s in free.Where(s => !chosen.Contains(s)).Take(others - admissions))
            {
                patients.Add(Make(s, State.InBed, rng, usedNames));
                chosen.Add(s);
            }
            // Ordre des chambres pour le calepin
            patients.Sort((a, b) => Array.IndexOf(slots, a.Slot).CompareTo(Array.IndexOf(slots, b.Slot)));

            foreach (var s in valid)
            {
                var p = patients.FirstOrDefault(x => x.Slot == s);
                s.bed.EnsureDrawn();
                s.bed.SetPresent(p != null && p.State == State.InBed);
                if (p != null) s.bed.Label = p.Label;
                if (s.seated != null)
                {
                    s.seated.SetActive(p != null && p.State == State.Waiting);
                    if (p != null && p.Seat != null) s.seated.transform.SetPositionAndRotation(p.Seat.position, p.Seat.rotation);
                }
            }
            RefreshBoard();
        }

        private void Start()
        {
            foreach (var p in patients) p.Bed.CareCompleted += OnCare;
            if (tracker != null) tracker.AddTotal(patients.Sum(p => p.Bed.Count) + patients.Count(p => p.State == State.Waiting));
        }

        private void OnDestroy()
        {
            foreach (var p in patients) if (p.Bed != null) p.Bed.CareCompleted -= OnCare;
            if (Current == this) Current = null;
        }

        private Patient Make(Slot s, State state, System.Random rng, HashSet<string> used)
        {
            string name = s.fixedName;
            if (string.IsNullOrEmpty(name))
                do name = $"{FirstNames[rng.Next(FirstNames.Length)]} {LastNames[rng.Next(LastNames.Length)]}"; while (!used.Add(name));
            int age = rng.Next(19, 86);
            var birth = new DateTime(2026 - age, 1 + rng.Next(12), 1 + rng.Next(28));
            return new Patient
            {
                Slot = s,
                State = state,
                FullName = name,
                Label = string.IsNullOrEmpty(s.fixedLabel) ? name.Split(' ')[0] : s.fixedLabel,
                Age = age,
                Birth = birth.ToString("dd/MM/yyyy"),
                Reason = s.alwaysInBed ? "—" : Reasons[rng.Next(Reasons.Length)],
                Allergies = s.alwaysInBed ? "?" : Allergies[rng.Next(Allergies.Length)],
            };
        }

        private void OnCare(CareStation station)
        {
            if (tracker != null) tracker.Count();
            Changed?.Invoke();
        }

        /// <summary>Dossier validé à l'accueil : la patiente ira dans sa chambre dès qu'on ne la regarde plus.</summary>
        public void Admit(Patient p)
        {
            if (p == null || p.State != State.Waiting) return;
            p.State = State.Admitted;
            if (tracker != null) tracker.Count();
            RefreshBoard();
            Changed?.Invoke();
            if (WaitingCount == 0) onAllAdmitted?.Invoke();
        }

        private void Update()
        {
            if (CareStation.ActiveSessions > 0) return; // pas pendant la paperasse : la caméra est sur le bureau
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var p in patients)
            {
                if (p.State != State.Admitted) continue;
                Vector3 head = p.Slot.seated != null ? p.Slot.seated.transform.position + Vector3.up * 1f : p.Bed.transform.position;
                Vector3 to = head - cam.transform.position;
                // Hors champ, loin, ou derrière un mur (un obstacle tout près d'elle, comme une chaise, ne compte pas)
                bool unseen = Vector3.Angle(cam.transform.forward, to) > transferAngle || to.magnitude > 16f
                              || (Physics.Linecast(cam.transform.position, head, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                                  && Vector3.Distance(hit.point, head) > 1.5f);
                if (!unseen) continue;
                if (p.Slot.seated != null) p.Slot.seated.SetActive(false);
                p.Bed.SetPresent(true);
                p.State = State.InBed;
                Changed?.Invoke();
            }
        }

        private void RefreshBoard()
        {
            if (board == null) return;
            var lines = patients.Select(p => $"{p.Room} — {(p.State == State.Waiting ? "<i>à admettre</i>" : p.FullName)}");
            board.text = "<b>GARDE DE NUIT</b>\n\n" + string.Join("\n", lines) + "\n\n<size=70%>Admettre les entrées à l'accueil.\nFaire les soins prescrits.\nNe pas réveiller les patientes.</size>";
        }
    }
}
