using System.Collections;
using Mowtow.Feel;
using Mowtow.UI;
using Mowtow.World;
using UnityEngine;

namespace Mowtow.Vehicles
{
    /// <summary>
    /// Chute : ralenti, gros shake, son, fondu au noir, la moto réapparaît sur la route la plus proche.
    /// Pas de game over : juste assez pour que ça fasse peur.
    /// </summary>
    public class BikeCrashHandler : MonoBehaviour
    {
        [SerializeField] private MotorcycleController bike;
        [SerializeField] private ScreenFader fader;
        [SerializeField] private RoadPath road;
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip crashClip;

        [Header("Réglages")]
        [SerializeField] private float slowMotionScale = 0.25f;
        [SerializeField] private float slowMotionDuration = 0.55f;
        [SerializeField] private float fadeOut = 0.35f;
        [SerializeField] private float blackHold = 0.5f;
        [SerializeField] private float fadeIn = 0.8f;

        private bool crashing;

        private void OnEnable() => bike.Crashed += OnCrashed;
        private void OnDisable() => bike.Crashed -= OnCrashed;

        private void OnCrashed()
        {
            if (!crashing) StartCoroutine(CrashRoutine());
        }

        private IEnumerator CrashRoutine()
        {
            crashing = true;
            bike.ControlLocked = true;
            CameraShaker.ShakeAll(1f);
            if (source != null && crashClip != null) source.PlayOneShot(crashClip);

            Time.timeScale = slowMotionScale;
            Time.fixedDeltaTime = 0.02f * slowMotionScale;
            yield return new WaitForSecondsRealtime(slowMotionDuration);

            if (fader != null) yield return fader.FadeTo(1f, fadeOut);
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;

            if (road != null && road.GetClosest(bike.transform.position, out Vector3 pos, out Vector3 fwd))
                bike.ResetTo(pos + Vector3.up * 0.05f, fwd);

            yield return new WaitForSecondsRealtime(blackHold);
            bike.ControlLocked = false;
            if (fader != null) yield return fader.FadeTo(0f, fadeIn);
            crashing = false;
        }
    }
}
