using System.Collections.Generic;
using UnityEngine;

namespace Mowtow.Feel
{
    /// <summary>
    /// Shake par "trauma" (bruit de Perlin, intensité = trauma²).
    /// N'importe quel script peut appeler <see cref="ShakeAll"/> ; le composant vit dans la hiérarchie caméra.
    /// </summary>
    public class CameraShaker : MonoBehaviour
    {
        private static readonly List<CameraShaker> Active = new List<CameraShaker>();

        [SerializeField] private float maxAngle = 3.5f;
        [SerializeField] private float maxOffset = 0.05f;
        [SerializeField] private float frequency = 22f;
        [SerializeField] private float traumaDecay = 1.4f;

        /// <summary>Trauma permanent (stress, moto à haute vitesse...).</summary>
        public float ConstantTrauma { get; set; }
        public float Trauma => trauma;

        private float trauma;
        private float seed;

        public static void ShakeAll(float amount)
        {
            for (int i = 0; i < Active.Count; i++) Active[i].AddTrauma(amount);
        }

        public void AddTrauma(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        private void Awake() => seed = Random.value * 100f;
        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        private void Update()
        {
            trauma = Mathf.MoveTowards(trauma, 0f, traumaDecay * Time.deltaTime);
            float t = Mathf.Max(trauma, ConstantTrauma);
            float s = t * t;
            if (s <= 0.00001f)
            {
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
                return;
            }

            float time = Time.time * frequency;
            transform.localRotation = Quaternion.Euler(
                Noise(0f, time) * maxAngle * s,
                Noise(10f, time) * maxAngle * s,
                Noise(20f, time) * maxAngle * s * 0.5f);
            transform.localPosition = new Vector3(Noise(30f, time), Noise(40f, time), 0f) * (maxOffset * s);
        }

        private float Noise(float offset, float time) => Mathf.PerlinNoise(seed + offset, time) * 2f - 1f;
    }
}
