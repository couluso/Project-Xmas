using Mowtow.Feel;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mowtow.Horror
{
    /// <summary>
    /// Stress caché (0 → 1). Il redescend doucement vers un niveau de base fixé par la nuit,
    /// et pilote tout ce qui rend l'écran et le son malades : volume de post-process « stress »,
    /// distorsion du shader RetroScreen, acouphène, respiration, cœur, tremblement et FOV.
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
        [SerializeField] private float recoverRate = 0.035f;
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

        [Header("Caméra")]
        [SerializeField] private CameraShaker shaker;
        [SerializeField] private float maxConstantTrauma = 0.22f;
        [SerializeField] private FovKick fovKick;
        [Tooltip("Rétrécissement du champ de vision à stress max (degrés).")]
        [SerializeField] private float fovSqueeze = -6f;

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

        public void PlayOneShot2D(AudioClip clip, float volume)
        {
            if (oneShots != null && clip != null) oneShots.PlayOneShot(clip, volume);
        }

        private void Update()
        {
            // Au-dessus de la base, on se calme ; en dessous, la nuit nous rattrape.
            Target = Mathf.MoveTowards(Target, baseline, recoverRate * Time.deltaTime);
            float smoothing = Target > Value ? riseSmoothing : fallSmoothing;
            Value = Mathf.Clamp01(Mathf.SmoothDamp(Value, Target, ref velocity, smoothing));
            Apply();
        }

        private void Apply()
        {
            float s = Value;
            if (stressVolume != null) stressVolume.weight = volumeCurve.Evaluate(s);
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
        }
    }
}
