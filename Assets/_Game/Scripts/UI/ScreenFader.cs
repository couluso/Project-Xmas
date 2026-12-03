using System.Collections;
using UnityEngine;

namespace Mowtow.UI
{
    /// <summary>Fondu plein écran (noir par défaut), indépendant du timeScale.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ScreenFader : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private bool startBlack = true;
        [SerializeField] private float startFadeDuration = 1.2f;

        public float Alpha => group.alpha;

        private Coroutine routine;

        private void Awake()
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.alpha = startBlack ? 1f : 0f;
        }

        private void Start()
        {
            if (startBlack) FadeTo(0f, startFadeDuration);
        }

        public Coroutine FadeTo(float alpha, float duration)
        {
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Fade(alpha, duration));
            return routine;
        }

        private IEnumerator Fade(float target, float duration)
        {
            float start = group.alpha;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }
            group.alpha = target;
            routine = null;
        }
    }
}
