using System.Collections;
using UnityEngine;

namespace Mowtow.Horror
{
    /// <summary>
    /// Le monde se tait d'un coup (néons, ventilation, moniteur...) : le silence avant le coup.
    /// Coupe les sources listées, attend, puis les rend.
    /// </summary>
    public class SilenceEvent : HorrorEvent
    {
        [SerializeField] private AudioSource[] sources;
        [SerializeField] private float fadeOut = 0.15f;
        [SerializeField] private float hold = 3f;
        [SerializeField] private float fadeIn = 2f;

        private float[] volumes;

        protected override IEnumerator Perform()
        {
            if (sources == null) yield break;
            volumes = new float[sources.Length];
            for (int i = 0; i < sources.Length; i++) volumes[i] = sources[i] != null ? sources[i].volume : 0f;

            yield return Fade(1f, 0f, fadeOut);
            yield return new WaitForSeconds(hold);
            yield return Fade(0f, 1f, fadeIn);
        }

        private IEnumerator Fade(float a, float b, float time)
        {
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                Set(Mathf.Lerp(a, b, t / time));
                yield return null;
            }
            Set(b);
        }

        // Les sources pilotées par d'autres scripts (néons) reprennent leur volume d'elles-mêmes au besoin
        private void Set(float k)
        {
            for (int i = 0; i < sources.Length; i++)
                if (sources[i] != null) sources[i].volume = volumes[i] * k;
        }
    }
}
