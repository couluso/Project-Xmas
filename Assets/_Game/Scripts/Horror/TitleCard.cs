using System.Collections;
using TMPro;
using UnityEngine;

namespace Mowtow.Horror
{
    /// <summary>Carton plein écran (fond noir + texte) : fin de garde, titre de nuit...</summary>
    public class TitleCard : MonoBehaviour
    {
        [SerializeField] private CanvasGroup background;
        [SerializeField] private CanvasGroup textGroup;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text subtitle;
        [Tooltip("Écran noir dès le lancement (carton d'ouverture de nuit).")]
        [SerializeField] private bool startBlack;

        public bool IsShowing { get; private set; }

        private void Awake()
        {
            if (background != null) background.alpha = startBlack ? 1f : 0f;
            if (textGroup != null) textGroup.alpha = 0f;
        }

        /// <summary>Fond au noir, texte, attente. Le fond reste noir si <paramref name="stayBlack"/>.</summary>
        public IEnumerator Show(string titleText, string subtitleText, float fadeIn, float hold, float fadeOut, bool stayBlack)
        {
            IsShowing = true;
            if (title != null) title.text = titleText;
            if (subtitle != null) subtitle.text = subtitleText;

            yield return Fade(background, 1f, fadeIn);
            yield return Fade(textGroup, 1f, 1.2f);
            yield return new WaitForSecondsRealtime(hold);
            yield return Fade(textGroup, 0f, 1f);
            if (!stayBlack) yield return Fade(background, 0f, fadeOut);
            IsShowing = false;
        }

        /// <summary>Carton qui reste affiché (fin provisoire du jeu).</summary>
        public IEnumerator Hold(string titleText, string subtitleText, float fadeIn)
        {
            IsShowing = true;
            if (title != null) title.text = titleText;
            if (subtitle != null) subtitle.text = subtitleText;
            yield return Fade(background, 1f, fadeIn);
            yield return Fade(textGroup, 1f, 1.2f);
        }

        /// <summary>Fondu au noir, sans texte.</summary>
        public IEnumerator FadeBlack(float time)
        {
            IsShowing = true;
            yield return Fade(background, 1f, time);
        }

        /// <summary>Le noir se dissipe.</summary>
        public IEnumerator FadeClear(float time)
        {
            yield return Fade(textGroup, 0f, 0.3f);
            yield return Fade(background, 0f, time);
            IsShowing = false;
        }

        public void Hide()
        {
            StopAllCoroutines();
            if (background != null) background.alpha = 0f;
            if (textGroup != null) textGroup.alpha = 0f;
            IsShowing = false;
        }

        private static IEnumerator Fade(CanvasGroup g, float target, float time)
        {
            if (g == null) yield break;
            float start = g.alpha;
            for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
            {
                g.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / time));
                yield return null;
            }
            g.alpha = target;
        }
    }
}
