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
            [Tooltip("Modèle d'homme : prénom masculin et accords au masculin.")]
            public bool male;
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
            public bool Male;
            public State State;
            public Transform Seat;
            /// <summary>Variante d'apparence (blouse, cheveux, teint), la même au lit et assise.</summary>
            public int Look = -1;
            /// <summary>Heure d'entrée notée au tableau (vide tant qu'elle n'est pas admise).</summary>
            public string AdmittedAt = "";
            public PatientCare Bed => Slot.bed;
            public string Room => Slot.room;
            /// <summary>Accord au féminin (« e ») ou au masculin (« »).</summary>
            public string E => Male ? "" : "e";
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
        [Tooltip("Tableau blanc de l'accueil : patientes présentes, puis les entrées dans l'ordre.")]
        [SerializeField] private TMP_Text board;
        [Tooltip("Heure au début de la garde (minutes après 23 h), et minutes de jeu par minute réelle.")]
        [SerializeField] private int shiftStartMinutes = 47;
        [SerializeField] private float clockSpeed = 5f;
        [SerializeField] private UnityEvent onAllAdmitted;
        [Tooltip("Première patiente prise en charge (admise ou soignée).")]
        [SerializeField] private UnityEvent onFirstPatient;
        private bool firstDone;

        [Header("Transfert vers la chambre")]
        [Tooltip("La patiente quitte sa chaise quand elle sort du champ de vision (degrés depuis l'axe du regard).")]
        [SerializeField] private float transferAngle = 62f;

        private readonly List<Patient> patients = new List<Patient>();
        private readonly List<Patient> admissions = new List<Patient>();

        public IReadOnlyList<Patient> Patients => patients;
        public Patient NextWaiting => patients.FirstOrDefault(p => p.State == State.Waiting);
        public int WaitingCount => patients.Count(p => p.State == State.Waiting);

        /// <summary>Un statut a changé (admission, soin fait...).</summary>
        public event Action Changed;

        private static readonly string[] FirstNames = { "Claudia", "Carla", "Inès", "Margaux", "Odile", "Sofia", "Jeanne", "Lucie", "Nadia", "Hélène", "Maëlle", "Rose" };
        private static readonly string[] MaleFirstNames = { "Éric", "Nathan", "Manuel", "Julien", "Bernard", "Thomas", "Karim", "Pierre", "Lucas", "Michel", "Antoine", "Yves" };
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
            // Ordre des chambres pour le téléphone
            patients.Sort((a, b) => Array.IndexOf(slots, a.Slot).CompareTo(Array.IndexOf(slots, b.Slot)));

            foreach (var s in valid)
            {
                var p = patients.FirstOrDefault(x => x.Slot == s);
                if (p != null) ApplyLook(p);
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
            {
                var first = s.male ? MaleFirstNames : FirstNames;
                do name = $"{first[rng.Next(first.Length)]} {LastNames[rng.Next(LastNames.Length)]}"; while (!used.Add(name));
            }
            int age = rng.Next(19, 86);
            var birth = new DateTime(2026 - age, 1 + rng.Next(12), 1 + rng.Next(28));
            return new Patient
            {
                Look = PickLook(s, age, rng),
                Slot = s,
                State = state,
                FullName = name,
                Male = s.male,
                Label = string.IsNullOrEmpty(s.fixedLabel) ? name.Split(' ')[0] : s.fixedLabel,
                Age = age,
                Birth = birth.ToString("dd/MM/yyyy"),
                Reason = s.alwaysInBed ? "—" : Reasons[rng.Next(Reasons.Length)],
                Allergies = s.alwaysInBed ? "?" : Allergies[rng.Next(Allergies.Length)],
            };
        }

        private readonly HashSet<(string, int)> usedLooks = new HashSet<(string, int)>();

        /// <summary>Variante au hasard : cheveux gris au-delà de 65 ans, jamais deux fois la même personne.</summary>
        private int PickLook(Slot s, int age, System.Random rng)
        {
            var look = s.bed.GetComponentInChildren<PatientLook>(true);
            if (look == null || look.Count == 0) return -1;
            var body = look.GetComponentInChildren<SkinnedMeshRenderer>(true);
            string key = body != null && body.sharedMesh != null ? body.sharedMesh.name : "";
            var options = Enumerable.Range(0, look.Count).Where(i => look.IsAged(i) == age > 65).ToList();
            if (options.Count == 0) options = Enumerable.Range(0, look.Count).ToList();
            var fresh = options.Where(i => !usedLooks.Contains((key, i))).ToList();
            int pick = (fresh.Count > 0 ? fresh : options)[rng.Next((fresh.Count > 0 ? fresh : options).Count)];
            usedLooks.Add((key, pick));
            return pick;
        }

        private static void ApplyLook(Patient p)
        {
            if (p.Look < 0) return;
            foreach (var look in p.Bed.GetComponentsInChildren<PatientLook>(true)) look.Apply(p.Look);
            // Le soin choisit ensuite entre corps sain et blessé : il doit connaître la variante
            p.Bed.SetLook(p.Look);
            if (p.Slot.seated != null)
                foreach (var look in p.Slot.seated.GetComponentsInChildren<PatientLook>(true)) look.Apply(p.Look);
        }

        private void FirstPatient()
        {
            if (firstDone) return;
            firstDone = true;
            onFirstPatient?.Invoke();
        }

        private void OnCare(CareStation station)
        {
            FirstPatient();
            if (tracker != null) tracker.Count();
            Changed?.Invoke();
        }

        /// <summary>Dossier validé à l'accueil : la patiente ira dans sa chambre dès qu'on ne la regarde plus.</summary>
        public void Admit(Patient p)
        {
            if (p == null || p.State != State.Waiting) return;
            p.State = State.Admitted;
            p.AdmittedAt = Clock();
            admissions.Add(p);
            FirstPatient();
            if (tracker != null) tracker.Count();
            RefreshBoard();
            Changed?.Invoke();
            if (WaitingCount == 0) onAllAdmitted?.Invoke();
        }

        private void Update()
        {
            // Pas pendant un soin ni la paperasse (la caméra est sur le bureau) ; mais quand on se retourne
            // pour écrire au tableau, la patiente peut filer dans sa chambre
            if (CareStation.ActiveSessions > 0 && !AdmissionStation.FacingBoard) return;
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

        /// <summary>Heure de la garde, d'après le temps passé dans la scène.</summary>
        public string Clock()
        {
            int minutes = 23 * 60 + shiftStartMinutes + Mathf.FloorToInt(Time.timeSinceLevelLoad / 60f * clockSpeed);
            return $"{minutes / 60 % 24:00}h{minutes % 60:00}";
        }

        private void RefreshBoard()
        {
            if (board == null) return;
            // Les entrées sont ajoutées à la fin : l'accueil peut « écrire » la dernière ligne au feutre
            var present = patients.Where(p => p.State == State.InBed && !admissions.Contains(p)).Select(p => $"{p.Room} — {p.FullName}");
            var entries = admissions.Select(p => $"{p.Room} — {p.FullName}  <size=75%>({p.AdmittedAt})</size>");
            board.text = "<b>GARDE DE NUIT</b>\n" + string.Join("\n", present)
                       + "\n\n<b>ENTRÉES</b>" + (admissions.Count > 0 ? "\n" + string.Join("\n", entries) : "");
        }
    }
}
