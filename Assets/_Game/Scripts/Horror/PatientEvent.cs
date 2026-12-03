using System.Collections;
using Mowtow.Care;
using UnityEngine;

namespace Mowtow.Horror
{
    /// <summary>
    /// La patiente cesse de respirer, s'affole, ou tourne lentement la tête vers le joueur.
    /// Tout revient à la normale à la fin (sauf si la durée est 0).
    /// </summary>
    public class PatientEvent : HorrorEvent
    {
        public enum Action { Freeze, Panic, Stare }

        [SerializeField] private PatientBreathing patient;
        [SerializeField] private Action action = Action.Freeze;
        [Tooltip("Cible du regard (vide = caméra principale).")]
        [SerializeField] private Transform lookTarget;
        [SerializeField] private float blendIn = 2.5f;
        [Tooltip("Temps passé dans l'état. 0 = y reste.")]
        [SerializeField] private float hold = 5f;
        [SerializeField] private float blendOut = 1.5f;
        [Tooltip("Rythme respiratoire en panique (multiplicateur).")]
        [SerializeField] private float panicRate = 3.2f;
        [Tooltip("Regard : tant qu'un soin est en cours sur cette patiente, elle continue de suivre le joueur des yeux.")]
        [SerializeField] private bool followDuringCare = true;

        protected override IEnumerator Perform()
        {
            if (patient == null) yield break;
            if (action == Action.Stare)
            {
                var cam = Camera.main;
                patient.LookTarget = lookTarget != null ? lookTarget : cam != null ? cam.transform : null;
            }

            yield return Blend(0f, 1f, blendIn);
            if (hold <= 0f) yield break;
            yield return new WaitForSeconds(hold);
            if (action == Action.Stare && followDuringCare)
            {
                var station = patient.GetComponentInParent<CareStation>();
                var bed = patient.GetComponentInParent<PatientCare>();
                while ((station != null && station.InSession) || (bed != null && bed.AnyInSession)) yield return null;
            }
            yield return Blend(1f, 0f, blendOut);
        }

        private IEnumerator Blend(float a, float b, float time)
        {
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                Apply(Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t / time)));
                yield return null;
            }
            Apply(b);
        }

        private void Apply(float k)
        {
            switch (action)
            {
                // Respiration bloquée + regard figé : la patiente devient un objet
                case Action.Freeze: patient.Stillness = k; break;
                case Action.Panic: patient.RateMultiplier = Mathf.Lerp(1f, panicRate, k); break;
                case Action.Stare: patient.LookWeight = k; patient.Stillness = k * 0.85f; break;
            }
        }

        protected override void OnReset()
        {
            if (patient == null) return;
            patient.Stillness = 0f;
            patient.RateMultiplier = 1f;
            patient.LookWeight = 0f;
        }
    }
}
