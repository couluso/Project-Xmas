using UnityEngine;

namespace Mowtow.Audio
{
    /// <summary>
    /// Étouffe une source quand un mur (ou une porte fermée) se trouve entre elle et l'oreille :
    /// volume baissé et aigus coupés. Sans toucher au volume de la source (d'autres scripts le pilotent),
    /// le gain est appliqué dans la chaîne audio.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class AudioOcclusion : MonoBehaviour
    {
        [Tooltip("Gain quand un obstacle sépare la source de l'oreille (multiplié par obstacle).")]
        [SerializeField, Range(0f, 1f)] private float occludedGain = 0.2f;
        [SerializeField] private float occludedCutoff = 700f;
        [SerializeField] private float openCutoff = 22000f;
        [Tooltip("Taille minimale d'un obstacle (m) : les petits objets ne bloquent pas le son.")]
        [SerializeField] private float minObstacleSize = 2.05f;
        [SerializeField] private LayerMask mask = Physics.DefaultRaycastLayers;
        [SerializeField] private float checkInterval = 0.12f;
        [SerializeField] private float smoothing = 6f;

        private static readonly RaycastHit[] Hits = new RaycastHit[8];
        private static AudioListener listener;

        private AudioLowPassFilter lowPass;
        private float target = 1f, current = 1f;
        private volatile float gain = 1f;
        private float nextCheck;

        private void Awake()
        {
            lowPass = GetComponent<AudioLowPassFilter>();
            if (lowPass == null) lowPass = gameObject.AddComponent<AudioLowPassFilter>();
            nextCheck = Random.value * checkInterval;
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + checkInterval;
                target = Mathf.Pow(occludedGain, Obstacles());
            }
            current = Mathf.Lerp(current, target, 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime));
            gain = current;
            float k = Mathf.InverseLerp(occludedGain, 1f, current);
            lowPass.cutoffFrequency = Mathf.Lerp(occludedCutoff, openCutoff, k * k);
        }

        private int Obstacles()
        {
            if (listener == null || !listener.isActiveAndEnabled) listener = FindAnyObjectByType<AudioListener>();
            if (listener == null) return 0;
            Vector3 from = listener.transform.position, to = transform.position;
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            if (dist < 0.05f) return 0;
            int n = Physics.RaycastNonAlloc(from, dir / dist, Hits, dist - 0.05f, mask, QueryTriggerInteraction.Ignore);
            int count = 0;
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                // Le boîtier de la source elle-même (moniteur, frigo...) ne compte pas
                if (c.transform.IsChildOf(transform) || transform.IsChildOf(c.transform) || c.bounds.Contains(to)) continue;
                Vector3 size = c.bounds.size;
                if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < minObstacleSize) continue;
                count++;
            }
            return Mathf.Min(count, 2);
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            float g = gain;
            if (g >= 0.999f) return;
            for (int i = 0; i < data.Length; i++) data[i] *= g;
        }
    }
}
