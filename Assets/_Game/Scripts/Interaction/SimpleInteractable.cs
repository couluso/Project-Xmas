using Mowtow.Feel;
using UnityEngine;
using UnityEngine.Events;

namespace Mowtow.Interaction
{
    /// <summary>Interactable générique : son + pop + shake + UnityEvent configurable dans l'Inspector.</summary>
    public class SimpleInteractable : Interactable
    {
        [Header("Feedback")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip[] sounds;
        [SerializeField] private PunchScale punch;
        [SerializeField, Range(0f, 1f)] private float shake = 0.08f;
        [SerializeField] private bool singleUse;

        [Header("Événement")]
        [SerializeField] private UnityEvent onInteract;

        protected override void OnInteract(PlayerInteractor interactor)
        {
            if (audioSource != null && sounds != null && sounds.Length > 0)
            {
                audioSource.pitch = Random.Range(0.94f, 1.06f);
                audioSource.PlayOneShot(sounds[Random.Range(0, sounds.Length)]);
            }
            if (punch != null) punch.Punch();
            if (shake > 0f) CameraShaker.ShakeAll(shake);
            onInteract?.Invoke();
            if (singleUse) SetInteractable(false);
        }
    }
}
