using System.Collections;
using Mowtow.Feel;
using UnityEngine;
using UnityEngine.Events;

namespace Mowtow.Horror
{
    /// <summary>
    /// Base des événements d'horreur posés dans la scène. On les déclenche avec <see cref="Play"/>
    /// (depuis une <see cref="TriggerZone"/>, un UnityEvent, un autre événement...).
    /// Chaque événement peut ajouter du stress, secouer la caméra et jouer un « stinger ».
    /// </summary>
    public abstract class HorrorEvent : MonoBehaviour
    {
        [Header("Déclenchement")]
        [Tooltip("Attente avant que l'événement ne commence (secondes).")]
        [SerializeField] private float delay;
        [SerializeField] private bool playOnce = true;
        [Tooltip("Se joue tout seul au lancement de la scène.")]
        [SerializeField] private bool playOnStart;

        [Header("Impact")]
        [SerializeField, Range(-1f, 1f)] private float stress = 0.15f;
        [SerializeField, Range(0f, 1f)] private float shake;
        [Tooltip("Son d'appui (accent sourd), joué en 2D au début de l'événement.")]
        [SerializeField] private AudioClip stinger;
        [SerializeField, Range(0f, 1f)] private float stingerVolume = 0.6f;

        [Header("Enchaînement")]
        [SerializeField] private UnityEvent onStarted;
        [SerializeField] private UnityEvent onFinished;

        public bool HasPlayed { get; private set; }
        public bool IsRunning { get; private set; }

        protected virtual void Start()
        {
            if (playOnStart) Play();
        }

        [ContextMenu("Jouer")]
        public void Play()
        {
            if (!isActiveAndEnabled || IsRunning || (playOnce && HasPlayed)) return;
            HasPlayed = true;
            StartCoroutine(Run());
        }

        /// <summary>Remet l'événement à zéro (utile pour les tests).</summary>
        public void ResetEvent()
        {
            StopAllCoroutines();
            IsRunning = false;
            HasPlayed = false;
            OnReset();
        }

        private IEnumerator Run()
        {
            IsRunning = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);

            if (stress != 0f) StressManager.SpikeStress(stress);
            if (shake > 0f) CameraShaker.ShakeAll(shake);
            if (stinger != null) PlayStinger(stinger, stingerVolume);
            onStarted?.Invoke();

            yield return Perform();

            IsRunning = false;
            onFinished?.Invoke();
        }

        /// <summary>Le cœur de l'événement. Peut durer plusieurs secondes.</summary>
        protected abstract IEnumerator Perform();

        protected virtual void OnReset() { }

        /// <summary>Son 2D non spatialisé, joué par la source du <see cref="StressManager"/>.</summary>
        protected static void PlayStinger(AudioClip clip, float volume)
        {
            if (StressManager.Current != null) StressManager.Current.PlayOneShot2D(clip, volume);
        }
    }
}
