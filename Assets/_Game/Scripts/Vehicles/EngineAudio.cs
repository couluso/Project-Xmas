using System.Collections;
using UnityEngine;

namespace Mowtow.Vehicles
{
    /// <summary>
    /// Son moteur en 3 couches (bas/moyen/haut régime) croisées selon le régime, filtrées selon la charge.
    /// + vent, démarreur, passages de vitesse, pétarades au lâcher de gaz et klaxon.
    /// </summary>
    public class EngineAudio : MonoBehaviour
    {
        [SerializeField] private MotorcycleController bike;
        [SerializeField] private BikeInput input;

        [Header("Couches moteur (boucles)")]
        [SerializeField] private AudioSource low;
        [SerializeField] private AudioSource mid;
        [SerializeField] private AudioSource high;
        [SerializeField] private float lowBaseRpm = 1500f;
        [SerializeField] private float midBaseRpm = 3810f;
        [SerializeField] private float highBaseRpm = 7530f;
        [SerializeField, Range(0f, 1f)] private float engineVolume = 0.8f;

        [Header("Vent")]
        [SerializeField] private AudioSource wind;
        [SerializeField, Range(0f, 1f)] private float windVolume = 0.6f;

        [Header("One-shots")]
        [SerializeField] private AudioSource oneShot;
        [SerializeField] private AudioClip starterClip;
        [SerializeField] private AudioClip shiftClip;
        [SerializeField] private AudioClip hornClip;
        [SerializeField] private AudioClip[] backfireClips;
        [SerializeField, Range(0f, 1f)] private float backfireChance = 0.55f;

        private AudioLowPassFilter lpLow, lpMid, lpHigh;
        private bool running;
        private float startDelay;
        private float gain;
        private float load;
        private float previousThrottle;

        private void Awake()
        {
            lpLow = low.GetComponent<AudioLowPassFilter>();
            lpMid = mid.GetComponent<AudioLowPassFilter>();
            lpHigh = high.GetComponent<AudioLowPassFilter>();
            foreach (var s in new[] { low, mid, high, wind }) s.volume = 0f;
        }

        private void OnEnable() => bike.Shifted += OnShifted;
        private void OnDisable() => bike.Shifted -= OnShifted;

        public void StartEngine()
        {
            if (running) return;
            running = true;
            startDelay = starterClip != null ? starterClip.length * 0.75f : 0f;
            if (starterClip != null) oneShot.PlayOneShot(starterClip, 0.9f);
            foreach (var s in new[] { low, mid, high, wind }) if (!s.isPlaying) s.Play();
            StartCoroutine(EnableEngineAfterDelay());
        }

        private IEnumerator EnableEngineAfterDelay()
        {
            yield return new WaitForSeconds(startDelay);
            if (running) bike.EngineRunning = true;
        }

        public void StopEngine()
        {
            running = false;
            bike.EngineRunning = false;
        }

        private void OnShifted(int gear, bool up)
        {
            if (shiftClip != null) oneShot.PlayOneShot(shiftClip, up ? 0.55f : 0.35f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (startDelay > 0f) startDelay -= dt;

            float rpm = Mathf.Max(bike.Rpm, 1f);
            bool audible = bike.EngineRunning || rpm > 300f;
            gain = Mathf.MoveTowards(gain, audible ? 1f : 0f, dt * (audible ? 4f : 1.5f));
            load = Mathf.Lerp(load, bike.Throttle, 1f - Mathf.Exp(-8f * dt));

            // Fondu en échelle log entre deux couches voisines : chaque boucle est pure à son régime d'enregistrement
            float lr = Mathf.Log(rpm);
            float wLow = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Mathf.Log(lowBaseRpm), Mathf.Log(midBaseRpm), lr));
            float wHigh = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Mathf.Log(midBaseRpm), Mathf.Log(highBaseRpm), lr));
            float wMid = Mathf.Clamp01(1f - wLow - wHigh);

            float baseVol = engineVolume * gain * Mathf.Lerp(0.55f, 1f, load);
            Layer(low, lpLow, wLow * baseVol, rpm / lowBaseRpm);
            Layer(mid, lpMid, wMid * baseVol, rpm / midBaseRpm);
            Layer(high, lpHigh, wHigh * baseVol, rpm / highBaseRpm);

            float s = Mathf.Clamp01(bike.Speed01);
            wind.volume = Mathf.Pow(s, 1.6f) * windVolume;
            wind.pitch = 0.6f + 0.8f * s;

            if (bike.EngineRunning && previousThrottle > 0.6f && bike.Throttle < 0.15f && rpm > 6500f && Random.value < backfireChance)
                StartCoroutine(Backfire(Random.Range(1, 4)));
            previousThrottle = bike.Throttle;

            if (bike.HasControl && input != null && input.HornPressed && hornClip != null)
                oneShot.PlayOneShot(hornClip, 0.8f);
        }

        private void Layer(AudioSource source, AudioLowPassFilter lp, float volume, float pitch)
        {
            source.volume = volume;
            source.pitch = Mathf.Clamp(pitch, 0.3f, 3f);
            if (lp != null) lp.cutoffFrequency = Mathf.Lerp(1400f, 9000f, load) * Mathf.Lerp(0.8f, 1.3f, bike.Rpm / bike.RedlineRpm);
        }

        private IEnumerator Backfire(int count)
        {
            yield return new WaitForSeconds(Random.Range(0.05f, 0.15f));
            for (int i = 0; i < count; i++)
            {
                if (backfireClips != null && backfireClips.Length > 0)
                {
                    oneShot.pitch = Random.Range(0.85f, 1.15f);
                    oneShot.PlayOneShot(backfireClips[Random.Range(0, backfireClips.Length)], Random.Range(0.4f, 0.75f));
                    oneShot.pitch = 1f;
                }
                yield return new WaitForSeconds(Random.Range(0.06f, 0.18f));
            }
        }
    }
}
