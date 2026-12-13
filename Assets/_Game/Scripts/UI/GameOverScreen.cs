using System.Collections;
using Mowtow.Night;
using Mowtow.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mowtow.UI
{
    /// <summary>
    /// Écran de mort : noir brutal, message, puis Recommencer la nuit / Menu principal / Quitter.
    /// Appelé par les événements mortels (<see cref="Show"/>).
    /// </summary>
    public class GameOverScreen : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private CanvasGroup buttonsGroup;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text messageLabel;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button menuButton;
        [SerializeField] private Button quitButton;

        [Header("Son")]
        [SerializeField] private AudioSource source;
        [Tooltip("Grave sourd joué quand l'écran tombe.")]
        [SerializeField] private AudioClip hitClip;

        [Header("Rythme")]
        [Tooltip("Noir complet avant que le texte n'apparaisse (s).")]
        [SerializeField] private float blackHold = 1.6f;
        [SerializeField] private float textFade = 1.5f;

        public static GameOverScreen Current { get; private set; }
        public static bool IsShown { get; private set; }

        private void Awake()
        {
            Current = this;
            IsShown = false;
            group.alpha = 0f;
            group.blocksRaycasts = false;
            buttonsGroup.alpha = 0f;
            buttonsGroup.interactable = false;
            retryButton.onClick.AddListener(NightState.RestartNight);
            menuButton.onClick.AddListener(NightState.LoadMenu);
            quitButton.onClick.AddListener(NightState.QuitGame);
        }

        private void OnDestroy()
        {
            if (Current == this) { Current = null; IsShown = false; }
        }

        /// <summary>La joueuse meurt : coupe tout et affiche l'écran.</summary>
        public static void Show(string message = "")
        {
            if (Current == null || IsShown) return;
            Current.StartCoroutine(Current.Perform(message));
        }

        private IEnumerator Perform(string message)
        {
            IsShown = true;
            var input = FindAnyObjectByType<PlayerInputHandler>();
            if (input != null) input.InputEnabled = false;
            var player = FindAnyObjectByType<FirstPersonController>();
            if (player != null) player.MovementLocked = true;

            // Noir instantané : le screamer vient de couper l'image
            group.alpha = 1f;
            group.blocksRaycasts = true;
            AudioListener.pause = false;
            foreach (var s in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (s != source) s.Stop();
            if (source != null && hitClip != null) source.PlayOneShot(hitClip, 0.9f);
            Time.timeScale = 0f;

            if (titleLabel != null) titleLabel.alpha = 0f;
            if (messageLabel != null) { messageLabel.text = message; messageLabel.alpha = 0f; }
            yield return new WaitForSecondsRealtime(blackHold);

            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / textFade)
            {
                if (titleLabel != null) titleLabel.alpha = t;
                if (messageLabel != null) messageLabel.alpha = t * 0.8f;
                buttonsGroup.alpha = Mathf.Clamp01(t * 2f - 1f);
                yield return null;
            }
            if (titleLabel != null) titleLabel.alpha = 1f;
            buttonsGroup.alpha = 1f;
            buttonsGroup.interactable = true;
            if (input != null) input.CursorFree = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
