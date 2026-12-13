using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>
    /// Sous-titres en bas de l'écran (appels téléphoniques, voix). <see cref="Say"/> met une réplique en file ;
    /// <see cref="Line"/> attend qu'elle soit lue (à utiliser dans une coroutine).
    /// </summary>
    public class Subtitles : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text label;
        [Tooltip("Temps de lecture par caractère (s), en plus du minimum.")]
        [SerializeField] private float perChar = 0.045f;
        [SerializeField] private float minTime = 1.6f;

        public static Subtitles Current { get; private set; }

        private readonly Queue<(string speaker, string text, float time)> queue = new();
        private bool showing;

        private void Awake()
        {
            Current = this;
            group.alpha = 0f;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Met une réplique en file (temps ≤ 0 : calculé d'après la longueur).</summary>
        public static void Say(string speaker, string text, float time = 0f)
        {
            if (Current == null) return;
            Current.queue.Enqueue((speaker, text, time > 0f ? time : Current.minTime + text.Length * Current.perChar));
            if (!Current.showing) Current.StartCoroutine(Current.Run());
        }

        /// <summary>Dit une réplique et attend la fin de son affichage.</summary>
        public static IEnumerator Line(string speaker, string text, float time = 0f)
        {
            Say(speaker, text, time);
            if (Current == null) yield break;
            while (Current.queue.Count > 0 || Current.showing) yield return null;
        }

        public static void Clear()
        {
            if (Current == null) return;
            Current.queue.Clear();
        }

        private IEnumerator Run()
        {
            showing = true;
            while (queue.Count > 0)
            {
                var (speaker, text, time) = queue.Dequeue();
                label.text = string.IsNullOrEmpty(speaker) ? text : $"<color=#8E8E93>{speaker} :</color> {text}";
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.15f) { group.alpha = t; yield return null; }
                group.alpha = 1f;
                yield return new WaitForSecondsRealtime(time);
                for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 0.2f) { group.alpha = t; yield return null; }
                group.alpha = 0f;
            }
            showing = false;
        }
    }
}
