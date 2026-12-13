using Mowtow.Feel;
using Mowtow.Interaction;
using UnityEngine;

namespace Mowtow.Horror
{
    /// <summary>
    /// Porte à charnière : s'ouvre et se ferme à la main (interaction), avec un petit ressort en fin de course.
    /// <see cref="Slam"/> la claque violemment (événement d'horreur) ; <see cref="Lock"/> empêche de la rouvrir.
    /// </summary>
    public class Door : Interactable
    {
        [SerializeField] private Transform hinge;
        [Tooltip("Angle d'ouverture (degrés, autour de Y).")]
        [SerializeField] private float openAngle = 100f;
        [SerializeField] private bool startOpen;
        [SerializeField] private float openTime = 0.9f;
        [SerializeField] private float slamTime = 0.16f;

        [Header("Son")]
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip openClip;
        [SerializeField] private AudioClip closeClip;
        [SerializeField] private AudioClip slamClip;
        [SerializeField] private AudioClip lockedClip;

        public bool IsOpen { get; private set; }
        public bool IsLocked { get; private set; }

        public override string Prompt => IsLocked ? "Verrouillée" : IsOpen ? "Fermer" : "Ouvrir";

        private float angle;
        private float from, to;
        private float t = 1f, duration = 1f;
        private bool slamming;

        private void Awake()
        {
            IsOpen = startOpen;
            angle = to = from = startOpen ? openAngle : 0f;
            ApplyAngle();
        }

        protected override void OnInteract(PlayerInteractor interactor)
        {
            if (IsLocked)
            {
                Play(lockedClip, 0.8f);
                CameraShaker.ShakeAll(0.05f);
                return;
            }
            if (IsOpen) Close(); else Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            MoveTo(openAngle, openTime, false);
            Play(openClip, 0.6f);
        }

        /// <summary>S'ouvre toute seule, avec un son choisi (grincement fort de la mise en scène).</summary>
        public void OpenWith(AudioClip clip, float volume)
        {
            if (IsOpen) return;
            IsOpen = true;
            MoveTo(openAngle, openTime * 1.8f, false);
            Play(clip != null ? clip : openClip, volume);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            MoveTo(0f, openTime * 0.8f, false);
            Play(closeClip, 0.7f);
        }

        /// <summary>Claque la porte d'un coup (le son part à l'impact).</summary>
        public void Slam()
        {
            IsOpen = false;
            MoveTo(0f, slamTime, true);
        }

        /// <summary>Revient instantanément à l'état de départ (le verrou ne change pas).</summary>
        public void ResetState()
        {
            IsOpen = startOpen;
            angle = from = to = startOpen ? openAngle : 0f;
            t = 1f;
            slamming = false;
            ApplyAngle();
        }

        public void Lock() => IsLocked = true;
        public void Unlock() => IsLocked = false;

        private void MoveTo(float target, float time, bool slam)
        {
            from = angle;
            to = target;
            t = 0f;
            duration = Mathf.Max(0.01f, time);
            slamming = slam;
        }

        private void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Min(1f, t + Time.deltaTime / duration);
            float k;
            if (slamming)
            {
                // Accélère jusqu'à l'impact, puis petit rebond
                k = t * t;
                if (t >= 1f)
                {
                    Play(slamClip, 1f);
                    CameraShaker.ShakeAll(0.35f);
                    slamming = false;
                    from = 4f; to = 0f; t = 0f; duration = 0.25f;
                    angle = 4f;
                    ApplyAngle();
                    return;
                }
            }
            else
            {
                // Ease-out avec un léger dépassement (ressort)
                float x = t - 1f;
                k = 1f + 2.2f * x * x * x + 1.2f * x * x;
            }
            angle = Mathf.LerpUnclamped(from, to, k);
            ApplyAngle();
        }

        private void ApplyAngle()
        {
            if (hinge != null) hinge.localRotation = Quaternion.Euler(0f, angle, 0f);
        }

        private void Play(AudioClip clip, float volume)
        {
            if (source == null || clip == null) return;
            source.pitch = Random.Range(0.95f, 1.05f);
            source.PlayOneShot(clip, volume);
        }
    }
}
