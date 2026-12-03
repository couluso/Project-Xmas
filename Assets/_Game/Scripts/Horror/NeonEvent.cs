using System.Collections;
using Mowtow.World;
using UnityEngine;

namespace Mowtow.Horror
{
    /// <summary>Néons qui agonisent : crise de clignotement, mort (avec claquement), ou rallumage.</summary>
    public class NeonEvent : HorrorEvent
    {
        public enum Action { FlickerBurst, Die, Revive }

        [SerializeField] private Action action = Action.FlickerBurst;
        [SerializeField] private NeonLight[] neons;
        [Tooltip("Durée de la crise (FlickerBurst) ou de l'agonie avant extinction (Die).")]
        [SerializeField] private float duration = 2.5f;
        [Tooltip("Délai entre chaque néon, pour une extinction en cascade.")]
        [SerializeField] private float stagger = 0.35f;
        [SerializeField] private AudioClip popClip;

        private float[] savedFlicker;

        protected override IEnumerator Perform()
        {
            if (neons == null) yield break;
            Save();
            for (int i = 0; i < neons.Length; i++)
            {
                var n = neons[i];
                if (n == null) continue;
                StartCoroutine(Single(n, savedFlicker[i]));
                if (stagger > 0f) yield return new WaitForSeconds(stagger);
            }
            yield return new WaitForSeconds(action == Action.Revive ? 1f : duration);
        }

        private IEnumerator Single(NeonLight n, float baseFlicker)
        {
            switch (action)
            {
                case Action.FlickerBurst:
                    n.FlickerAmount = 1f;
                    yield return new WaitForSeconds(duration);
                    n.FlickerAmount = baseFlicker;
                    break;
                case Action.Die:
                    n.FlickerAmount = 1f;
                    yield return new WaitForSeconds(duration);
                    n.SetOnInstant(false);
                    n.FlickerAmount = baseFlicker;
                    if (popClip != null) AudioSource.PlayClipAtPoint(popClip, n.transform.position, 0.8f);
                    break;
                case Action.Revive:
                    n.SetOn(true);
                    break;
            }
        }

        private void Save()
        {
            if (savedFlicker != null) return;
            savedFlicker = new float[neons.Length];
            for (int i = 0; i < neons.Length; i++) savedFlicker[i] = neons[i] != null ? neons[i].FlickerAmount : 0f;
        }
    }
}
