using System.Collections;
using UnityEngine;

namespace Mowtow.World
{
    /// <summary>
    /// Néon : lumière + tube émissif + bourdonnement. Démarrage qui bégaie et micro-coupures aléatoires.
    /// </summary>
    public class NeonLight : MonoBehaviour
    {
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Light lightSource;
        [SerializeField] private Renderer[] emissiveRenderers;
        [SerializeField, ColorUsage(false, true)] private Color emissionColor = new Color(0.72f, 0.85f, 0.75f) * 2.5f;
        [SerializeField] private AudioSource buzzSource;

        [Header("Comportement")]
        [SerializeField] private bool startOn = true;
        [Tooltip("Fréquence des micro-coupures (0 = stable, 1 = agonisant).")]
        [SerializeField, Range(0f, 1f)] private float flickerAmount = 0.08f;
        [SerializeField] private float startupDuration = 0.7f;

        public bool IsOn { get; private set; }

        /// <summary>Teinte multipliée à la lumière et au tube (blanc = normal ; rouge pour la mise en scène).</summary>
        public Color Tint
        {
            get => tint;
            set { tint = value; Apply(level); }
        }

        private Color tint = Color.white;
        private Color baseColor = Color.white;
        private float level = 1f;

        public float FlickerAmount
        {
            get => flickerAmount;
            set => flickerAmount = Mathf.Clamp01(value);
        }

        private float baseIntensity;
        private float baseBuzzVolume;
        private MaterialPropertyBlock block;
        private Coroutine routine;
        private float dipTimer;
        private float dipLevel;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            if (lightSource != null) { baseIntensity = lightSource.intensity; baseColor = lightSource.color; }
            if (buzzSource != null) baseBuzzVolume = buzzSource.volume;
            IsOn = startOn;
            Apply(IsOn ? 1f : 0f);
        }

        public void Toggle() => SetOn(!IsOn);

        public void SetOn(bool on)
        {
            if (on == IsOn) return;
            IsOn = on;
            if (routine != null) StopCoroutine(routine);
            routine = null;
            if (on) routine = StartCoroutine(Startup());
            else Apply(0f);
        }

        public void SetOnInstant(bool on)
        {
            IsOn = on;
            if (routine != null) StopCoroutine(routine);
            routine = null;
            Apply(on ? 1f : 0f);
        }

        private IEnumerator Startup()
        {
            float t = 0f;
            while (t < startupDuration)
            {
                Apply(Random.value > 0.45f ? Random.Range(0.25f, 1f) : 0f);
                float wait = Random.Range(0.03f, 0.12f);
                t += wait;
                yield return new WaitForSeconds(wait);
            }
            Apply(1f);
            routine = null;
        }

        private void Update()
        {
            if (!IsOn || routine != null) return;

            if (dipTimer > 0f)
            {
                dipTimer -= Time.deltaTime;
                Apply(dipTimer > 0f ? dipLevel : 1f);
                return;
            }

            if (Random.value < flickerAmount * Time.deltaTime * 6f)
            {
                dipTimer = Random.Range(0.03f, 0.15f);
                dipLevel = Random.Range(0f, 0.45f);
            }
        }

        private void Apply(float level)
        {
            this.level = level;
            if (lightSource != null)
            {
                lightSource.color = baseColor * tint;
                lightSource.intensity = baseIntensity * level;
                lightSource.enabled = level > 0.001f;
            }
            if (emissiveRenderers != null)
            {
                foreach (Renderer r in emissiveRenderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(block);
                    block.SetColor(EmissionId, emissionColor * tint * level);
                    r.SetPropertyBlock(block);
                }
            }
            if (buzzSource != null) buzzSource.volume = baseBuzzVolume * level;
        }
    }
}
