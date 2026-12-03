using System.Collections;
using TMPro;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>Objectif discret en haut à gauche (« Aller à la clinique »...). Glisse et s'estompe quand il change.</summary>
    public class ObjectiveHUD : MonoBehaviour
    {
        public static ObjectiveHUD Current { get; private set; }

        [SerializeField] private CanvasGroup group;
        [SerializeField] private RectTransform panel;
        [SerializeField] private TMP_Text label;
        [SerializeField, TextArea] private string startText = "";
        [Tooltip("L'objectif s'estompe après ce délai (0 = reste affiché).")]
        [SerializeField] private float visibleFor = 9f;
        [SerializeField, Range(0f, 1f)] private float restAlpha = 0.35f;

        private Vector2 home;
        private readonly System.Collections.Generic.List<string> history = new System.Collections.Generic.List<string>();

        /// <summary>Objectif en cours (vide s'il n'y en a pas).</summary>
        public string Text { get; private set; } = "";
        /// <summary>Objectifs déjà remplacés, du plus ancien au plus récent.</summary>
        public System.Collections.Generic.IReadOnlyList<string> History => history;
        private Coroutine routine;

        private void Awake()
        {
            Current = this;
            home = panel.anchoredPosition;
            group.alpha = 0f;
            if (!string.IsNullOrEmpty(startText)) Set(startText);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        public void Set(string text)
        {
            if (!string.IsNullOrEmpty(Text) && Text != text) history.Add(Text);
            Text = text ?? "";
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Change(text));
        }

        public void Clear() => Set("");

        private IEnumerator Change(string text)
        {
            yield return Fade(0f, 0.35f, 0f);
            label.text = text;
            if (string.IsNullOrEmpty(text)) yield break;
            yield return Fade(1f, 0.6f, -18f);
            if (visibleFor <= 0f) yield break;
            yield return new WaitForSeconds(visibleFor);
            yield return Fade(restAlpha, 1.5f, 0f);
        }

        private IEnumerator Fade(float target, float time, float slideFrom)
        {
            float start = group.alpha;
            for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, t / time);
                group.alpha = Mathf.Lerp(start, target, e);
                panel.anchoredPosition = home + new Vector2(Mathf.Lerp(slideFrom, 0f, e), 0f);
                yield return null;
            }
            group.alpha = target;
            panel.anchoredPosition = home;
        }
    }
}
