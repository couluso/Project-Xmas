using System.Collections;
using Mowtow.Feel;
using Mowtow.Horror;
using Mowtow.Interaction;
using Mowtow.Player;
using Mowtow.UI;
using UnityEngine;

namespace Mowtow.Night
{
    /// <summary>
    /// Screamer mortel : la patiente surgit à quelques centimètres du visage avec un hurlement, puis l'écran de mort.
    /// </summary>
    public class Screamer : MonoBehaviour
    {
        [Tooltip("Patiente debout (pivot aux pieds, face +Z), cachée hors du screamer.")]
        [SerializeField] private Transform figure;
        [Tooltip("Hauteur des yeux de la silhouette (m).")]
        [SerializeField] private float eyeHeight = 1.56f;
        [SerializeField] private float distance = 0.42f;
        [SerializeField] private float hold = 0.8f;

        [Header("Sons")]
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip screamClip;
        [SerializeField] private AudioClip stingerClip;

        public static Screamer Current { get; private set; }
        public static bool Running { get; private set; }

        private void Awake()
        {
            Current = this;
            Running = false;
            if (figure != null) figure.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Déclenche le screamer puis l'écran de mort avec ce message.</summary>
        public static void Play(string message)
        {
            if (Current == null) { GameOverScreen.Show(message); return; }
            if (Running) return;
            Current.StartCoroutine(Current.Run(message));
        }

        private IEnumerator Run(string message)
        {
            Running = true;
            var fp = FindAnyObjectByType<FirstPersonController>();
            if (fp != null) fp.MovementLocked = true;
            var look = FindAnyObjectByType<FirstPersonLook>();
            if (look != null) look.LookLocked = true;
            var who = FindAnyObjectByType<PlayerInteractor>();
            if (who != null) who.Locked = true;

            var cam = Camera.main != null ? Camera.main.transform : null;
            if (figure != null && cam != null)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
                if (fwd.sqrMagnitude < 0.01f) fwd = cam.up;
                figure.SetPositionAndRotation(cam.position + fwd * distance - Vector3.up * eyeHeight, Quaternion.LookRotation(-fwd));
                figure.gameObject.SetActive(true);
            }
            if (source != null)
            {
                if (screamClip != null) source.PlayOneShot(screamClip, 1f);
                if (stingerClip != null) source.PlayOneShot(stingerClip, 1f);
            }
            StressManager.SpikeStress(1f);
            for (float t = 0f; t < hold; t += Time.unscaledDeltaTime)
            {
                CameraShaker.ShakeAll(0.5f);
                // Elle avance encore un peu vers le visage
                if (figure != null && cam != null) figure.position += Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized * (0.25f * Time.unscaledDeltaTime);
                yield return null;
            }
            GameOverScreen.Show(message);
        }
    }
}
