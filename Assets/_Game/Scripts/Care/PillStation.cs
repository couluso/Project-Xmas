using System.Collections;
using System.Linq;
using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>
    /// Médicaments : trier les comprimés dans le pilulier (Matin / Midi / Soir) selon l'ordonnance.
    /// Clic sur un comprimé pour le prendre, clic sur une case pour le poser, clic ailleurs pour le reposer.
    /// </summary>
    public class PillStation : CareStation
    {
        [Header("Objets")]
        [SerializeField] private Pill[] pills;
        [SerializeField] private Collider[] compartments;
        [SerializeField] private Transform[] compartmentAnchors;
        [SerializeField] private float liftHeight = 0.06f;

        [Header("Ordonnance")]
        [SerializeField] private int kindCount = 3;
        [Tooltip("Nombre attendu par case et par type : index = case * kindCount + type.")]
        [SerializeField] private int[] expected = { 1, 1, 0, 0, 0, 1, 2, 0, 0 };
        [SerializeField, TextArea] private string prescription = "Matin : 1 blanc + 1 rouge   •   Midi : 1 jaune   •   Soir : 2 blancs";

        [Header("Sons")]
        [SerializeField] private AudioClip clinkClip;
        [SerializeField] private AudioClip rattleClip;

        private Pill held;
        private bool busy;
        private bool done;

        protected override void OnBegin()
        {
            held = null;
            busy = false;
            Instruction(prescription);
            RefreshHover();
        }

        protected override void OnEnd(bool success)
        {
            if (held != null) { ReturnHome(held); held = null; }
        }

        protected override void Tick(float dt)
        {
            if (busy || done) return;

            if (held != null)
            {
                Vector3 trayPoint = compartmentAnchors[0].position;
                if (MouseOnPlane(trayPoint + Vector3.up * liftHeight, Vector3.up, out Vector3 p))
                {
                    float k = 1f - Mathf.Exp(-22f * dt);
                    held.transform.position = Vector3.Lerp(held.transform.position, p, k);
                    held.transform.rotation *= Quaternion.Euler(0f, 160f * dt, 90f * dt);
                }

                if (Clicked)
                {
                    int target = -1;
                    if (MouseRay(out RaycastHit hit)) target = System.Array.IndexOf(compartments, hit.collider);
                    if (target >= 0) StartCoroutine(Drop(held, target));
                    else ReturnHome(held);
                    held.Collider.enabled = true;
                    held = null;
                    RefreshHover();
                }
            }
            else if (Clicked && MouseRay(out RaycastHit hit) && PillUnder(hit.collider, out Pill pill))
            {
                held = pill;
                pill.Collider.enabled = false;
                int from = pill.Compartment;
                pill.Compartment = -1;
                if (from >= 0) Arrange(from);
                Play(rattleClip, 0.6f, 1.2f);
                Instruction(prescription + "\n<size=75%>Clic sur une case pour le poser, ailleurs pour le reposer</size>");
                SetHover(compartments);
            }
        }

        /// <summary>Le comprimé cliqué, ou le dernier posé dans la case cliquée.</summary>
        private bool PillUnder(Collider c, out Pill pill)
        {
            if (c.TryGetComponent(out pill)) return true;
            int comp = System.Array.IndexOf(compartments, c);
            pill = comp >= 0 ? pills.LastOrDefault(p => p.Compartment == comp) : null;
            return pill != null;
        }

        private IEnumerator Drop(Pill pill, int compartment)
        {
            busy = true;
            pill.Compartment = compartment;
            int slot = pills.Count(p => p.Compartment == compartment) - 1;
            Vector3 pos = SlotPosition(compartment, slot);
            yield return Fly(pill.transform, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * pill.transform.parent.rotation, 0.18f, 0.03f);
            Play(clinkClip, 0.9f, 1f + slot * 0.05f, 0.1f);
            busy = false;
            Instruction(prescription);
            Check();
        }

        private Vector3 SlotPosition(int compartment, int slot)
        {
            Transform a = compartmentAnchors[compartment];
            float x = (slot % 2 == 0 ? -1f : 1f) * 0.012f;
            float z = (slot / 2) * 0.02f - 0.01f;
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

            Progress(Mathf.Clamp01(placed / (float)total));
            if (match)
            {
                done = true;
                Complete();
            }
            else if (placed >= total) Fail("Ça ne correspond pas à l'ordonnance...");
        }
    }
}
