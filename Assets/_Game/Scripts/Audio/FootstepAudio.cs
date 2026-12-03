using Mowtow.Player;
using UnityEngine;

namespace Mowtow.Audio
{
    /// <summary>Joue les pas et les atterrissages selon la surface sous le joueur.</summary>
    [RequireComponent(typeof(AudioSource))]
    public class FootstepAudio : MonoBehaviour
    {
        [SerializeField] private FirstPersonController controller;
        [SerializeField] private SurfaceData defaultSurface;
        [SerializeField] private float rayDistance = 0.5f;
        [SerializeField] private LayerMask groundMask = ~0;

        private AudioSource source;
        private AudioClip lastClip;

        private void Awake() => source = GetComponent<AudioSource>();

        private void OnEnable()
        {
            if (controller == null) return;
            controller.Footstep += OnFootstep;
            controller.Landed += OnLanded;
        }

        private void OnDisable()
        {
            if (controller == null) return;
            controller.Footstep -= OnFootstep;
            controller.Landed -= OnLanded;
        }

        private void OnFootstep(float intensity) => Play(false, intensity);

        private void OnLanded(float speed) => Play(true, Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(2.5f, 10f, speed)));

        private void Play(bool landing, float intensity)
        {
            SurfaceData surface = FindSurface();
            if (surface == null) return;

            AudioClip[] clips = landing && surface.landingClips != null && surface.landingClips.Length > 0
                ? surface.landingClips
                : surface.footstepClips;
            if (clips == null || clips.Length == 0) return;

            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clips.Length > 1 && clip == lastClip) clip = clips[(System.Array.IndexOf(clips, clip) + 1) % clips.Length];
            lastClip = clip;

            source.pitch = Random.Range(surface.pitchRange.x, surface.pitchRange.y);
            source.PlayOneShot(clip, surface.volume * intensity);
        }

        private SurfaceData FindSurface()
        {
            Vector3 origin = transform.position + Vector3.up * 0.2f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, rayDistance + 0.2f, groundMask, QueryTriggerInteraction.Ignore))
            {
                var id = hit.collider.GetComponentInParent<SurfaceIdentifier>();
                if (id != null && id.Surface != null) return id.Surface;
            }
            return defaultSurface;
        }
    }
}
