using Mowtow.Feel;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mowtow.Horror
{
    /// <summary>
    /// Stress caché (0 → 1). Il redescend doucement vers un niveau de base fixé par la nuit,
    /// et pilote tout ce qui rend l'écran et le son malades : volume de post-process « stress »,
    /// distorsion du shader RetroScreen, acouphène, respiration, cœur, tremblement et FOV.
    /// Chaque événement d'horreur provoque un sursaut (<see cref="Spike"/>) : vignette qui se referme, champ de vision
    /// qui se pince, coup au cœur. Au-delà d'un seuil, la vignette bat au rythme du cœur et des bruits
    /// imaginaires (coups, grincements) surgissent autour de la joueuse.
    /// Un seul par scène, posé à la main.
    /// </summary>
    public class StressManager : MonoBehaviour
    {
        private static readonly int DistortionId = Shader.PropertyToID("_MowtowStress");

        public static StressManager Current { get; private set; }

        [Header("Valeur")]
        [Tooltip("Niveau vers lequel le stress redescend (dépend de la nuit).")]
        [SerializeField, Range(0f, 1f)] private float baseline = 0.1f;
        [Tooltip("Vitesse de retour vers la base (par seconde).")]
        [SerializeField] private float recoverRate = 0.022f;
        [Tooltip("Après un sursaut, le stress ne redescend pas pendant ce temps (secondes).")]
        [SerializeField] private float recoverDelay = 5f;
        [Tooltip("Multiplicateur du stress apporté par les événements d'horreur.")]
        [SerializeField] private float eventGain = 1.6f;
        [Tooltip("Temps de lissage de la valeur affichée (montée).")]
        [SerializeField] private float riseSmoothing = 0.25f;
        [Tooltip("Temps de lissage de la valeur affichée (descente).")]
        [SerializeField] private float fallSmoothing = 1.2f;

        [Header("Rendu")]
        [Tooltip("Volume global dont le poids suit le stress (vignette, aberration, grain, distorsion, désaturation).")]
        [SerializeField] private Volume stressVolume;
        [SerializeField] private AnimationCurve volumeCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [Tooltip("Distorsion du shader RetroScreen à stress max (via la globale _MowtowStress).")]
        [SerializeField] private float maxDistortion = 0.7f;
        [Tooltip("Poids de volume ajouté d'un coup par un sursaut, qui retombe ensuite.")]
        [SerializeField] private float spikeFlash = 0.9f;
        [SerializeField] private float spikeFlashDecay = 1.4f;
        [Tooltip("Amplitude du battement de la vignette à stress max (au rythme du cœur).")]
        [SerializeField] private float pulseAmount = 0.25f;
        [SerializeField] private float pulseFromStress = 0.4f;

        [Header("Son")]
        [SerializeField] private AudioSource tinnitus;
        [SerializeField] private AnimationCurve tinnitusCurve = new AnimationCurve(new Keyframe(0.45f, 0f), new Keyframe(1f, 0.35f));
        [SerializeField] private AudioSource breathing;
        [SerializeField] private Vector2 breathingVolume = new Vector2(0f, 0.55f);
        [SerializeField] private Vector2 breathingPitch = new Vector2(0.9f, 1.45f);
        [SerializeField] private AudioSource heartbeat;
        [SerializeField] private AnimationCurve heartbeatCurve = new AnimationCurve(new Keyframe(0.3f, 0f), new Keyframe(1f, 0.6f));
        [SerializeField] private Vector2 heartbeatPitch = new Vector2(0.85f, 1.6f);
        [Tooltip("Source 2D des stingers des événements.")]
        [SerializeField] private AudioSource oneShots;
        [Tooltip("Coup au cœur joué à chaque sursaut.")]
        [SerializeField] private AudioClip spikeThump;
        [SerializeField] private float spikeThumpVolume = 0.9f;

        [Header("Hallucinations")]
        [Tooltip("Bruits imaginaires joués autour de la joueuse quand le stress est haut.")]
        [SerializeField] private AudioClip[] hallucinations;
        [SerializeField] private AudioSource hallucinationSource;
        [SerializeField] private float hallucinationFrom = 0.55f;
        [Tooltip("Intervalle (secondes) entre deux bruits : à peine au-dessus du seuil → à stress max.")]
        [SerializeField] private Vector2 hallucinationInterval = new Vector2(22f, 7f);
        [SerializeField] private float hallucinationVolume = 0.5f;

        [Header("Caméra")]
        [SerializeField] private CameraShaker shaker;
        [SerializeField] private float maxConstantTrauma = 0.22f;
        [SerializeField] private FovKick fovKick;
        [Tooltip("Rétrécissement du champ de vision à stress max (degrés).")]
        [SerializeField] private float fovSqueeze = -9f;
        [Tooltip("Coup de FOV (vitesse, négatif = se pince) par point de stress d'un sursaut.")]
        [SerializeField] private float spikeFovPunch = -90f;
        [SerializeField] private CameraSway sway;
        [Tooltip("Balancement de la caméra à stress max (multiplicateur).")]
        [SerializeField] private float maxSway = 3f;

        /// <summary>Stress réel (cible), sans lissage.</summary>
        public float Target { get; private set; }
        /// <summary>Stress lissé, celui qu'on voit et qu'on entend.</summary>
        public float Value { get; private set; }
        public float Baseline
        {
            get => baseline;
            set => baseline = Mathf.Clamp01(value);
        }

        private float velocity;
        private float flash;
        private float holdUntil;
        private float pulsePhase;
        private float nextHallucination;

        private void OnEnable() => Current = this;

        private void OnDisable()
        {
            if (Current == this) Current = null;
            Shader.SetGlobalFloat(DistortionId, 0f);
            if (fovKick != null) fovKick.ExternalOffset = 0f;
            if (shaker != null) shaker.ConstantTrauma = 0f;
        }

        private void Start()
        {
            Target = Value = baseline;
            Apply();
        }

        /// <summary>Pic de stress (peut être négatif pour apaiser).</summary>
        public void Add(float amount) => Target = Mathf.Clamp01(Target + amount);

        /// <summary>Force le stress à une valeur (ex. retour au calme en fin de garde).</summary>
        public void Set(float value) => Target = Mathf.Clamp01(value);

        public static void AddStress(float amount)
        {
            if (Current != null) Current.Add(amount);
        }

        /// <summary>Sursaut d'un événement d'horreur : stress amplifié et retour au calme différé.</summary>
        public void Spike(float amount)
        {
            if (amount <= 0f) { Add(amount); return; }
            float a = amount * eventGain;
            Target = Mathf.Clamp01(Target + a);
            holdUntil = Time.time + recoverDelay;
            flash = Mathf.Clamp01(flash + spikeFlash * Mathf.Clamp01(a * 3f));
            velocity = Mathf.Max(velocity, a * 4f);
            if (fovKick != null) fovKick.Punch(spikeFovPunch * a);
            if (shaker != null) shaker.AddTrauma(Mathf.Clamp01(a * 1.2f));
            if (oneShots != null && spikeThump != null) oneShots.PlayOneShot(spikeThump, spikeThumpVolume * Mathf.Clamp01(0.4f + a * 2f));
        }

        public static void SpikeStress(float amount)
        {
            if (Current != null) Current.Spike(amount);
        }

        public void PlayOneShot2D(AudioClip clip, float volume)
        {
            if (oneShots != null && clip != null) oneShots.PlayOneShot(clip, volume);
        }

        private void Update()
        {
            // Au-dessus de la base, on se calme ; en dessous, la nuit nous rattrape.
            if (Time.time >= holdUntil || Target < baseline)
                Target = Mathf.MoveTowards(Target, baseline, recoverRate * Time.deltaTime);
            float smoothing = Target > Value ? riseSmoothing : fallSmoothing;
            Value = Mathf.Clamp01(Mathf.SmoothDamp(Value, Target, ref velocity, smoothing));
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime / spikeFlashDecay);
            // Le cœur bat de 60 à 150 par minute
            pulsePhase += Time.deltaTime * Mathf.Lerp(1f, 2.5f, Value) * Mathf.PI * 2f;
            UpdateHallucinations();
            Apply();
        }

        private void Apply()
        {
            float s = Value;
            if (stressVolume != null)
            {
                // Double battement (lub-dub) de la vignette, puis le flash du dernier sursaut par-dessus
                float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(pulsePhase)), 8f) + 0.6f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(pulsePhase - 0.9f)), 8f);
                float pulse = pulseAmount * Mathf.InverseLerp(pulseFromStress, 1f, s) * beat;
                stressVolume.weight = Mathf.Clamp01(volumeCurve.Evaluate(s) + pulse + flash);
            }
            Shader.SetGlobalFloat(DistortionId, s * s * maxDistortion);

            if (tinnitus != null) tinnitus.volume = tinnitusCurve.Evaluate(s);
            if (breathing != null)
            {
                breathing.volume = Mathf.Lerp(breathingVolume.x, breathingVolume.y, Mathf.InverseLerp(0.2f, 1f, s));
                breathing.pitch = Mathf.Lerp(breathingPitch.x, breathingPitch.y, s);
            }
            if (heartbeat != null)
            {
                heartbeat.volume = heartbeatCurve.Evaluate(s);
                heartbeat.pitch = Mathf.Lerp(heartbeatPitch.x, heartbeatPitch.y, s);
            }

            if (shaker != null) shaker.ConstantTrauma = Mathf.InverseLerp(0.55f, 1f, s) * maxConstantTrauma;
            if (fovKick != null) fovKick.ExternalOffset = fovSqueeze * s * s;
            if (sway != null) sway.Intensity = Mathf.Lerp(1f, maxSway, s * s);
        }

        private void UpdateHallucinations()
        {
            if (hallucinations == null || hallucinations.Length == 0 || hallucinationSource == null) return;
            if (Value < hallucinationFrom)
            {
                nextHallucination = 0f;
                return;
            }
            float k = Mathf.InverseLerp(hallucinationFrom, 1f, Value);
            if (nextHallucination <= 0f) nextHallucination = Time.time + Mathf.Lerp(hallucinationInterval.x, hallucinationInterval.y, k) * Random.Range(0.4f, 1f);
            if (Time.time < nextHallucination) return;
            nextHallucination = Time.time + Mathf.Lerp(hallucinationInterval.x, hallucinationInterval.y, k) * Random.Range(0.7f, 1.3f);

            // Derrière ou sur le côté, jamais en face : on se retourne et il n'y a rien
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 back = -cam.transform.forward;
            back.y = 0f;
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-80f, 80f), 0f) * back.normalized;
            hallucinationSource.transform.position = cam.transform.position + dir * Random.Range(2.5f, 5f) + Vector3.up * Random.Range(-0.8f, 0.6f);
            hallucinationSource.pitch = Random.Range(0.8f, 1.05f);
            hallucinationSource.PlayOneShot(hallucinations[Random.Range(0, hallucinations.Length)], hallucinationVolume * Mathf.Lerp(0.5f, 1f, k));
        }
    }
}
