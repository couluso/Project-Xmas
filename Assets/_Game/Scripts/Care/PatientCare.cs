using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Mowtow.Interaction;
using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>
    /// Un lit, une patiente, plusieurs soins possibles. Au lancement, un nombre et des types de soins sont tirés
    /// au hasard parmi <see cref="cares"/>. Les soins se font dans l'ordre de la liste : le matériel du soin suivant
    /// apparaît sur la desserte, celui du soin terminé est rangé (sauf ce qui reste sur la patiente).
    /// Regarder le lit (ou n'importe quel objet d'un soin) et interagir lance le soin suivant.
    /// </summary>
    public class PatientCare : Interactable
    {
        [Serializable]
        public class Entry
        {
            public CareStation station;
            [Tooltip("Objets rangés une fois le soin terminé (outils sur la desserte...).")]
            public GameObject[] tidy;
        }

        [SerializeField] private string patientLabel = "Patiente";
        [Tooltip("Corps de la patiente : caché quand le lit est vide ou qu'elle attend son admission.")]
        [SerializeField] private GameObject occupant;
        [SerializeField] private Entry[] cares;

        [Header("Tirage")]
        [SerializeField] private bool randomize = true;
        [SerializeField, Min(1)] private int minCares = 1;
        [SerializeField, Min(1)] private int maxCares = 3;
        [Tooltip("Graine fixe pour les tests (0 = au hasard).")]
        [SerializeField] private int seed;

        [Header("Plaie (seulement si le pansement est tiré)")]
        [SerializeField] private DressingStation dressing;
        [SerializeField] private Renderer body;
        [SerializeField] private Material healthyMaterial;
        [SerializeField] private Material woundedMaterial;
        [SerializeField] private GameObject[] woundObjects;
        [Tooltip("Apparence imposée (vide = variantes tirées pour la nuit).")]
        [SerializeField] private Material overrideMaterial;

        /// <summary>Un soin de cette patiente vient d'être validé.</summary>
        public event Action<CareStation> CareCompleted;

        private readonly List<Entry> selected = new List<Entry>();
        private int index;
        private bool drawn, wounded;

        public string Label { get => patientLabel; set => patientLabel = value; }
        public bool Present { get; private set; } = true;
        public string NextCareName => Next != null ? Next.CareName : null;
        public int DoneCount => index;

        public IReadOnlyList<CareStation> Selected => selected.Select(e => e.station).ToList();
        public int Count => selected.Count;
        public CareStation Next => index < selected.Count ? selected[index].station : null;
        public bool AllDone => index >= selected.Count;
        public bool AnyInSession => selected.Any(e => e.station.InSession);

        public override string Prompt =>
            Next == null ? $"{patientLabel} : soins faits"
            : Next.StartsAtStation ? $"{patientLabel} — {Next.CareName} : {Next.Prompt.ToLowerInvariant()} au bureau  ({index + 1}/{selected.Count})"
            : $"Soigner {patientLabel} — {Next.CareName}  ({index + 1}/{selected.Count})";

        // Un soin « au poste » (bureau) se lance depuis le poste : la patiente affiche juste la consigne
        public override bool CanInteract(PlayerInteractor who) => Present && Next != null && !Next.StartsAtStation && !AnyInSession && base.CanInteract(who);

        // Le soin suivant se fait à la table de la chambre : on le rappelle quand on regarde la patiente
        public override string Hint(PlayerInteractor who) =>
            Present && Next != null && Next.StartsAtStation && !AnyInSession
                ? $"{patientLabel} : {Next.CareName.ToLowerInvariant()} à préparer à la table de la chambre"
                : null;

        protected override void OnInteract(PlayerInteractor who)
        {
            if (Next != null) Next.Begin(who);
        }

        private void Awake() => EnsureDrawn();

        /// <summary>Tire les soins (une seule fois, au plus tard au premier besoin).</summary>
        /// <summary>
        /// Variante d'apparence tirée pour la nuit : les matériaux sain et blessé deviennent ceux de la variante
        /// (chaque <see cref="PatientLook"/> du corps couvre l'un des deux).
        /// </summary>
        public void SetLook(int index)
        {
            if (body == null) return;
            foreach (var look in body.GetComponentsInParent<PatientLook>(true))
            {
                if (look.BaseMaterial == null) continue;
                if (look.BaseMaterial.name == BaseName(healthyMaterial)) healthyMaterial = look.Get(index);
                else if (look.BaseMaterial.name == BaseName(woundedMaterial)) woundedMaterial = look.Get(index);
            }
            if (drawn) ApplyBodyMaterial();
        }

        // Nom du matériau d'origine, même si une variante est déjà en place (« M_Patient_X_Look3 » → « M_Patient_X »)
        private static string BaseName(Material m) => m == null ? null : System.Text.RegularExpressions.Regex.Replace(m.name, @"_Look\d+$", "");

        /// <summary>Apparence imposée (patiente du lit 7 couverte de coups) : ignore les variantes et la plaie.</summary>
        public Material OverrideMaterial { get => overrideMaterial; set { overrideMaterial = value; ApplyBodyMaterial(); } }

        private void ApplyBodyMaterial()
        {
            if (body != null && overrideMaterial != null) { body.sharedMaterial = overrideMaterial; return; }
            if (body != null && healthyMaterial != null && woundedMaterial != null) body.sharedMaterial = wounded ? woundedMaterial : healthyMaterial;
        }

        public void EnsureDrawn()
        {
            if (drawn) return;
            drawn = true;
            var pool = cares.Where(e => e.station != null).ToList();
            if (randomize && pool.Count > 0)
            {
                var rng = seed != 0 ? new System.Random(seed) : new System.Random(Guid.NewGuid().GetHashCode());
                int count = rng.Next(Mathf.Clamp(minCares, 1, pool.Count), Mathf.Clamp(maxCares, 1, pool.Count) + 1);
                var picked = new HashSet<Entry>(pool.OrderBy(_ => rng.Next()).Take(count));
                selected.AddRange(pool.Where(picked.Contains)); // garde l'ordre logique de la liste
            }
            else selected.AddRange(pool);

            // Les postes « à part » (table des médicaments) restent dans la chambre, prescrits ou non
            foreach (var e in pool) e.station.gameObject.SetActive(e.station.StartsAtStation);
            foreach (var e in selected) e.station.Completed += OnCompleted;

            wounded = dressing != null && selected.Any(e => e.station == dressing);
            ApplyBodyMaterial();
            if (woundObjects != null) foreach (var w in woundObjects) if (w != null) w.SetActive(wounded);

            ShowNext();
        }

        private void OnDestroy()
        {
            foreach (var e in selected) if (e.station != null) e.station.Completed -= OnCompleted;
        }

        private void ShowNext()
        {
            if (Next != null) Next.gameObject.SetActive(Present || Next.StartsAtStation);
        }

        /// <summary>Lit occupé ou vide (patiente pas encore admise, chambre libre).</summary>
        public void SetPresent(bool present)
        {
            EnsureDrawn();
            Present = present;
            if (occupant != null) occupant.SetActive(present);
            ShowNext();
        }

        private void OnCompleted(CareStation station)
        {
            CareCompleted?.Invoke(station);
            StartCoroutine(Advance(selected[index]));
        }

        private IEnumerator Advance(Entry done)
        {
            // On range une fois la caméra revenue au joueur
            while (done.station.InSession) yield return null;
            if (done.tidy != null) foreach (var t in done.tidy) if (t != null) t.SetActive(false);
            index++;
            ShowNext();
        }
    }
}
