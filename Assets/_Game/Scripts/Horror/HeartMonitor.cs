using TMPro;
using UnityEngine;

namespace Mowtow.Horror
{
    /// <summary>
    /// Scope cardiaque : bip à chaque battement, écran qui pulse et fréquence affichée.
    /// Les événements peuvent le dérégler (<see cref="Desync"/>), l'emballer ou le faire passer en asystolie.
    /// </summary>
    public class HeartMonitor : MonoBehaviour
    {
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public enum Mode { Normal, Desync, Flatline }

        [SerializeField] private float bpm = 72f;
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip beepClip;
        [Tooltip("Son continu de l'asystolie (boucle).")]
        [SerializeField] private AudioSource flatlineSource;

        [Header("Écran")]
        [SerializeField] private Renderer screen;
        [SerializeField, ColorUsage(false, true)] private Color glowColor = new Color(0.18f, 0.54f, 0.29f) * 0.8f;
        [SerializeField, ColorUsage(false, true)] private Color alarmColor = new Color(0.8f, 0.12f, 0.1f) * 1.2f;
        [SerializeField] private TMP_Text readout;
        [Tooltip("Spot de l'onde : petit point qui saute à chaque battement.")]
        [SerializeField] private Transform blip;
        [SerializeField] private float blipHeight = 0.05f;

        public Mode Current { get; private set; } = Mode.Normal;
        public float Bpm
        {
            get => bpm;
            set => bpm = Mathf.Max(1f, value);
        }

        private MaterialPropertyBlock block;
        private float nextBeat;
        private float pulse;
        private float shownBpm;
        private Vector3 blipBase;
        private float readoutTimer;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            shownBpm = bpm;
            if (blip != null) blipBase = blip.localPosition;
            if (flatlineSource != null) flatlineSource.volume = 0f;
        }

        private void OnEnable() => nextBeat = Time.time + Random.Range(0.1f, 0.6f);

        public void SetMode(Mode mode)
        {
            Current = mode;
            if (flatlineSource != null) flatlineSource.volume = mode == Mode.Flatline ? 0.45f : 0f;
            if (mode != Mode.Flatline) nextBeat = Time.time + 0.2f;
        }

        public void Desync() => SetMode(Mode.Desync);
        public void Flatline() => SetMode(Mode.Flatline);
        public void Restore() => SetMode(Mode.Normal);

        private void Update()
        {
            if (Current != Mode.Flatline && Time.time >= nextBeat) Beat();

            pulse = Mathf.MoveTowards(pulse, 0f, Time.deltaTime * 5f);
            bool alarm = Current == Mode.Flatline;
            float level = alarm ? 0.55f + 0.45f * Mathf.Round(Mathf.Repeat(Time.time * 2f, 1f)) : 0.35f + pulse * 0.9f;
            if (screen != null)
            {
                screen.GetPropertyBlock(block);
                block.SetColor(EmissionId, (alarm ? alarmColor : glowColor) * level);
                screen.SetPropertyBlock(block);
            }
            if (blip != null)
                blip.localPosition = blipBase + Vector3.up * (alarm ? 0f : Mathf.Sin(pulse * Mathf.PI) * blipHeight);

            readoutTimer -= Time.deltaTime;
            if (readout != null && readoutTimer <= 0f)
            {
                readoutTimer = 0.5f;
                if (alarm) readout.text = "<color=#FF4A3A>---</color>";
                else if (Current == Mode.Desync) readout.text = $"<color=#E8D36A>{Mathf.RoundToInt(shownBpm + Random.Range(-35f, 50f))}</color>";
                else
                {
                    shownBpm = Mathf.Lerp(shownBpm, bpm, 0.5f);
                    readout.text = Mathf.RoundToInt(shownBpm + Random.Range(-1f, 1f)).ToString();
                }
            }
        }

        private void Beat()
        {
            float period = 60f / bpm;
            if (Current == Mode.Desync)
            {
                // Arythmie : intervalles imprévisibles, parfois un double bip, parfois un trou
                float r = Random.value;
                period *= r < 0.25f ? Random.Range(0.25f, 0.4f) : r < 0.4f ? Random.Range(1.6f, 2.4f) : Random.Range(0.6f, 1.3f);
            }
            nextBeat = Time.time + period;
            pulse = 1f;
            if (source != null && beepClip != null)
            {
                source.pitch = Current == Mode.Desync ? Random.Range(0.92f, 1.04f) : 1f;
                source.PlayOneShot(beepClip);
            }
        }
    }
}
