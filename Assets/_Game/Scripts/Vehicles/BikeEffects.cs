using Mowtow.Feel;
using UnityEngine;

namespace Mowtow.Vehicles
{
    /// <summary>Étincelles et crissement contre les rails, chocs légers.</summary>
    public class BikeEffects : MonoBehaviour
    {
        [SerializeField] private MotorcycleController bike;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private AudioSource scrapeLoop;
        [SerializeField] private AudioSource impactSource;
        [SerializeField] private AudioClip[] impactClips;
        [SerializeField] private float sparksPerSecond = 120f;
        [SerializeField] private float scrapeTrauma = 0.25f;

        private float sparkAccumulator;

        private void OnEnable() => bike.Impact += OnImpact;
        private void OnDisable() => bike.Impact -= OnImpact;

        private void OnImpact(float speed, Vector3 point)
        {
            CameraShaker.ShakeAll(Mathf.Clamp01(speed * 0.06f));
            if (impactClips != null && impactClips.Length > 0)
            {
                impactSource.pitch = Random.Range(0.9f, 1.1f);
                impactSource.PlayOneShot(impactClips[Random.Range(0, impactClips.Length)], Mathf.Clamp01(0.3f + speed * 0.08f));
            }
            if (sparks != null)
            {
                sparks.transform.position = point;
                sparks.Emit(Mathf.RoundToInt(10 + speed * 4));
            }
        }

        private void Update()
        {
            bool scraping = bike.IsScraping;
            if (scrapeLoop != null)
            {
                float target = scraping ? Mathf.Clamp01(bike.Speed01 * 2f) * 0.7f : 0f;
                scrapeLoop.volume = Mathf.MoveTowards(scrapeLoop.volume, target, Time.deltaTime * 6f);
                if (scrapeLoop.volume > 0f && !scrapeLoop.isPlaying) scrapeLoop.Play();
                else if (scrapeLoop.volume <= 0f && scrapeLoop.isPlaying) scrapeLoop.Stop();
            }

            if (!scraping) return;
            CameraShaker.ShakeAll(scrapeTrauma * Time.deltaTime * 4f);
            if (sparks == null) return;
            sparks.transform.position = bike.ScrapePoint;
            sparkAccumulator += sparksPerSecond * Time.deltaTime;
            int count = Mathf.FloorToInt(sparkAccumulator);
            if (count > 0)
            {
                sparks.Emit(count);
                sparkAccumulator -= count;
            }
        }
    }
}
