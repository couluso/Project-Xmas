using Mowtow.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mowtow.UI
{
    /// <summary>Point de visée qui grossit sur un objet interactif + texte d'action qui glisse.</summary>
    public class InteractionHUD : MonoBehaviour
    {
        [SerializeField] private PlayerInteractor interactor;
        [SerializeField] private RectTransform crosshair;
        [SerializeField] private Image crosshairImage;
        [SerializeField] private TMP_Text promptLabel;
        [SerializeField] private CanvasGroup promptGroup;
        [SerializeField] private string keyHint = "E";

        [Header("Animation")]
        [SerializeField] private float idleSize = 5f;
        [SerializeField] private float focusSize = 13f;
        [SerializeField, Range(0f, 1f)] private float idleAlpha = 0.5f;
        [SerializeField, Range(0f, 1f)] private float focusAlpha = 0.95f;
        [SerializeField] private float speed = 14f;
        [SerializeField] private float promptSlide = 12f;
        [SerializeField] private float interactPunch = 1.8f;

        private float size;
        private float punch;
        private Vector2 promptBasePos;
        private RectTransform promptRect;

        private void Awake()
        {
            size = idleSize;
            if (promptLabel != null)
            {
                promptRect = promptLabel.rectTransform;
                promptBasePos = promptRect.anchoredPosition;
            }
            if (promptGroup != null) promptGroup.alpha = 0f;
        }

        private void OnEnable()
        {
            if (interactor != null) interactor.Interacted += OnInteracted;
        }

        private void OnDisable()
        {
            if (interactor != null) interactor.Interacted -= OnInteracted;
        }

        private void OnInteracted(Interactable target) => punch = interactPunch;

        private void Update()
        {
            float dt = Time.deltaTime;
            float k = 1f - Mathf.Exp(-speed * dt);
            Interactable current = interactor != null ? interactor.Current : null;
            bool focused = current != null;
            string hint = !focused && interactor != null ? interactor.Hint : null;

            punch = Mathf.Lerp(punch, 0f, k);
            size = Mathf.Lerp(size, focused ? focusSize : idleSize, k);
            float s = size * (1f + punch * 0.5f);
            if (crosshair != null) crosshair.sizeDelta = new Vector2(s, s);
            if (crosshairImage != null)
            {
                Color c = crosshairImage.color;
                c.a = Mathf.Lerp(c.a, focused ? focusAlpha : idleAlpha, k);
                crosshairImage.color = c;
            }

            if (promptGroup != null)
            {
                promptGroup.alpha = Mathf.Lerp(promptGroup.alpha, focused ? 1f : hint != null ? 0.75f : 0f, k);
                if (promptRect != null)
                    promptRect.anchoredPosition = promptBasePos + Vector2.down * ((1f - promptGroup.alpha) * promptSlide);
            }

            if (focused && promptLabel != null)
                promptLabel.text = $"<size=80%><b>[{keyHint}]</b></size>  {current.Prompt}";
            else if (hint != null && promptLabel != null)
                promptLabel.text = $"<i>{hint}</i>";
        }
    }
}
