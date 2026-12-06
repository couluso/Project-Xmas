using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>
    /// Médicaments : trier les comprimés dans le pilulier (Matin / Midi / Soir) selon l'ordonnance.
    /// L'ordonnance (quels comprimés, combien, à quel moment) découle de la combinaison de soins de la patiente :
    /// une même combinaison donne toujours la même ordonnance.
    /// Clic sur un comprimé pour le prendre (un 2e clic en prend un deuxième), clic sur une case pour poser,
    /// clic ailleurs pour reposer.
    /// </summary>
    public class PillStation : CareStation
    {
        [Header("Objets")]
        [SerializeField] private Pill[] pills;
        [SerializeField] private Collider[] compartments;
        [SerializeField] private Transform[] compartmentAnchors;
        [SerializeField] private float liftHeight = 0.06f;
        [Tooltip("Comprimés qu'on peut tenir en même temps.")]
        [SerializeField, Min(1)] private int maxHeld = 2;

        [Header("Ordonnance")]
        [Tooltip("Nom de chaque sorte de comprimé (index = Pill.kind).")]
        [SerializeField] private string[] kindNames = { "comprimé blanc", "gélule rouge", "bille jaune", "gros comprimé bleu", "losange vert", "gélule orange" };
        [SerializeField] private string[] compartmentNames = { "Matin", "Midi", "Soir" };
        [Tooltip("Feuille d'ordonnance posée sur la table (réécrite au lancement).")]
        [SerializeField] private TMP_Text prescriptionText;
        [Tooltip("Sans lit : ordonnance tirée de cette graine.")]
        [SerializeField] private int fallbackSeed = 7;

        [Header("Sons")]
        [SerializeField] private AudioClip clinkClip;
        [SerializeField] private AudioClip rattleClip;

        private readonly List<Pill> held = new List<Pill>();
        private int[] expected = new int[0];
        private int kindCount;
        private string prescription = "";
        private bool busy;
        private bool done;

        private void Start() => BuildPrescription();

        /// <summary>Ordonnance déterministe : la graine vient de la liste des soins tirés pour la patiente.</summary>
        private void BuildPrescription()
        {
            kindCount = pills.Length > 0 ? pills.Max(p => p.Kind) + 1 : 0;
            int slots = compartments.Length;
            expected = new int[slots * kindCount];

            string who = "";
            int seed = fallbackSeed;
            bool prescribed = true;
            if (Patient != null)
            {
                Patient.EnsureDrawn();
                who = Patient.Label;
                prescribed = Patient.Selected.Contains(this);
                seed = StableHash(string.Join("+", Patient.Selected.Select(s => s.CareName)));
            }
            if (!prescribed || kindCount == 0)
            {
                prescription = "";
                if (prescriptionText != null) prescriptionText.text = $"<b>ORDONNANCE</b>{(who != "" ? " — " + who : "")}\n\n<i>Pas de traitement cette nuit.</i>";
                return;
            }

            var rng = new System.Random(seed);
            int[] stock = new int[kindCount];
            foreach (var p in pills) stock[p.Kind]++;
            int[] perKind = new int[kindCount];
            int used = rng.Next(2, Mathf.Min(4, kindCount) + 1);
            var kinds = Enumerable.Range(0, kindCount).OrderBy(_ => rng.Next()).Take(used).ToList();

            // Chaque sorte retenue apparaît au moins une fois, parfois en double
            foreach (int k in kinds)
            {
                int c = rng.Next(slots);
                int n = Mathf.Min(rng.Next(3) == 0 ? 2 : 1, stock[k] - perKind[k]);
                expected[c * kindCount + k] += n;
                perKind[k] += n;
            }
            // Les moments encore vides reçoivent parfois un comprimé
            for (int c = 0; c < slots; c++)
            {
                if (Enumerable.Range(0, kindCount).Any(k => expected[c * kindCount + k] > 0) || rng.Next(2) == 0) continue;
                int k = kinds[rng.Next(kinds.Count)];
                if (perKind[k] >= stock[k]) continue;
                expected[c * kindCount + k]++;
                perKind[k]++;
            }

            var sb = new StringBuilder();
            for (int c = 0; c < slots; c++)
            {
                var items = Enumerable.Range(0, kindCount).Where(k => expected[c * kindCount + k] > 0)
                    .Select(k => $"{expected[c * kindCount + k]}× {KindName(k)}").ToList();
                sb.Append($"<b>{compartmentNames[Mathf.Min(c, compartmentNames.Length - 1)]}</b> : {(items.Count > 0 ? string.Join(" + ", items) : "—")}");
                if (c < slots - 1) sb.Append('\n');
            }
            prescription = sb.ToString();
            if (prescriptionText != null) prescriptionText.text = $"<b>ORDONNANCE</b>{(who != "" ? " — " + who : "")}\n{prescription}";
        }

        private string KindName(int k) => k < kindNames.Length ? kindNames[k] : $"comprimé {k + 1}";

        private static int StableHash(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char ch in s) { h ^= ch; h *= 16777619; }
                return (int)(h & 0x7FFFFFFF) | 1;
            }
        }

        protected override void OnBegin()
        {
            held.Clear();
            busy = false;
            Instruction(prescription);
            RefreshHover();
        }

        protected override void OnEnd(bool success)
        {
            foreach (var p in held) ReturnHome(p);
            held.Clear();
        }

        protected override void Tick(float dt)
        {
            if (busy || done) return;

            if (held.Count > 0)
            {
                Vector3 trayPoint = compartmentAnchors[0].position;
                if (MouseOnPlane(trayPoint + Vector3.up * liftHeight, Vector3.up, out Vector3 p))
                {
                    float k = 1f - Mathf.Exp(-22f * dt);
                    Vector3 side = Cam != null ? Vector3.ProjectOnPlane(Cam.transform.right, Vector3.up).normalized : Vector3.right;
                    for (int i = 0; i < held.Count; i++)
                    {
                        Vector3 target = p + side * ((i - (held.Count - 1) * 0.5f) * 0.022f);
                        held[i].transform.position = Vector3.Lerp(held[i].transform.position, target, k);
                        held[i].transform.rotation *= Quaternion.Euler(0f, 160f * dt, 90f * dt);
                    }
                }

                if (Clicked)
                {
                    bool hitSomething = MouseRay(out RaycastHit hit);
                    int target = hitSomething ? System.Array.IndexOf(compartments, hit.collider) : -1;
                    Pill other = null;
                    if (hitSomething && target < 0 && hit.collider.TryGetComponent(out other) && other.Compartment >= 0) target = other.Compartment;

                    if (target >= 0) StartCoroutine(Drop(held.ToList(), target));
                    else if (other != null && held.Count < maxHeld) { Take(other); return; }
                    else foreach (var h in held) ReturnHome(h);
                    held.Clear();
                    RefreshHover();
                }
            }
            else if (Clicked && MouseRay(out RaycastHit hit) && PillUnder(hit.collider, out Pill pill))
                Take(pill);
        }

        private void Take(Pill pill)
        {
            held.Add(pill);
            pill.Collider.enabled = false;
            int from = pill.Compartment;
            pill.Compartment = -1;
            if (from >= 0) Arrange(from);
            Play(rattleClip, 0.6f, held.Count == 1 ? 1.2f : 1.35f);
            string more = held.Count < maxHeld ? "Clic sur un autre comprimé pour en prendre un de plus · " : "";
            Instruction(prescription + $"\n<size=75%>{more}clic sur une case pour poser, ailleurs pour reposer</size>");
            SetHover(compartments.Concat(pills.Where(p => !held.Contains(p)).Select(p => p.Collider)).ToArray());
        }

        /// <summary>Le comprimé cliqué, ou le dernier posé dans la case cliquée.</summary>
        private bool PillUnder(Collider c, out Pill pill)
        {
            if (c.TryGetComponent(out pill)) return true;
            int comp = System.Array.IndexOf(compartments, c);
            pill = comp >= 0 ? pills.LastOrDefault(p => p.Compartment == comp) : null;
            return pill != null;
        }

        private IEnumerator Drop(List<Pill> group, int compartment)
        {
            busy = true;
            for (int i = 0; i < group.Count; i++)
            {
                var pill = group[i];
                pill.Compartment = compartment;
                pill.Collider.enabled = true;
                int slot = pills.Count(p => p.Compartment == compartment) - 1;
                var fly = Fly(pill.transform, SlotPosition(compartment, slot), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * pill.transform.parent.rotation, 0.18f, 0.03f);
                if (i < group.Count - 1) { StartCoroutine(fly); yield return new WaitForSeconds(0.07f); }
                else yield return fly;
                Play(clinkClip, 0.9f, 1f + slot * 0.05f, 0.1f);
            }
            busy = false;
            Instruction(prescription);
            Check();
        }

        private Vector3 SlotPosition(int compartment, int slot)
        {
            Transform a = compartmentAnchors[compartment];
            float x = (slot % 2 == 0 ? -1f : 1f) * 0.014f;
            float z = (slot / 2) * 0.022f - 0.022f;
            return a.TransformPoint(new Vector3(x, 0f, z));
        }

        private void Arrange(int compartment)
        {
            int i = 0;
            foreach (var p in pills.Where(p => p.Compartment == compartment))
                p.transform.position = SlotPosition(compartment, i++);
        }

        private void ReturnHome(Pill pill)
        {
            pill.Compartment = -1;
            pill.Collider.enabled = true;
            StartCoroutine(Fly(pill.transform, pill.transform.parent.TransformPoint(pill.HomePosition), pill.transform.parent.rotation * pill.HomeRotation, 0.25f, 0.04f));
            Play(rattleClip, 0.4f, 0.9f);
        }

        private void RefreshHover() => SetHover(pills.Select(p => p.Collider).ToArray());

        private void Check()
        {
            int total = expected.Sum();
            int placed = pills.Count(p => p.Compartment >= 0);
            bool match = true;
            for (int c = 0; c < compartments.Length && match; c++)
                for (int k = 0; k < kindCount; k++)
                    if (pills.Count(p => p.Compartment == c && p.Kind == k) != expected[c * kindCount + k]) { match = false; break; }

            Progress(Mathf.Clamp01(placed / (float)Mathf.Max(1, total)));
            if (match)
            {
                done = true;
                Complete();
            }
            else if (placed >= total) Fail("Ça ne correspond pas à l'ordonnance...");
        }
    }
}
