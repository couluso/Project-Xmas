using UnityEngine;

namespace Mowtow.Care
{
    /// <summary>
    /// Respiration lente sous le drap + micro-mouvements de la tête et de la main.
    /// <see cref="RateMultiplier"/> et <see cref="Stillness"/> serviront aux événements d'horreur (J3).
    /// </summary>
    public class PatientBreathing : MonoBehaviour
    {
        [SerializeField] private Transform chest;
        [SerializeField] private Transform head;
        [SerializeField] private Transform hand;
        [Tooltip("Respirations par minute.")]
        [SerializeField] private float breathsPerMinute = 13f;
        [SerializeField] private float chestRise = 0.1f;
        [SerializeField] private float headSway = 1.5f;

        /// <summary>Multiplie le rythme (panique &gt; 1).</summary>
        public float RateMultiplier { get; set; } = 1f;
        /// <summary>1 = parfaitement immobile (plus inquiétant que n'importe quel cri).</summary>
        public float Stillness { get; set; }
        /// <summary>Ce que la tête fixe quand <see cref="LookWeight"/> &gt; 0 (le joueur, en général).</summary>
        public Transform LookTarget { get; set; }
        /// <summary>0 = tête au repos, 1 = tournée vers <see cref="LookTarget"/>.</summary>
        public float LookWeight { get; set; }

        private const float MaxHeadTurn = 75f;

        private Vector3 chestScale;
        private Quaternion headRot, handRot;
        private float phase;
        private float seed;

        private void Awake()
        {
            seed = Random.value * 100f;
            phase = Random.value * Mathf.PI * 2f;
            if (chest != null) chestScale = chest.localScale;
            if (head != null) headRot = head.localRotation;
            if (hand != null) handRot = hand.localRotation;
        }

        private void Update()
        {
            float live = 1f - Mathf.Clamp01(Stillness);
            phase += Time.deltaTime * breathsPerMinute / 60f * Mathf.PI * 2f * RateMultiplier * live;
            // Inspiration un peu plus rapide que l'expiration
            float b = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(phase), 1.6f) * live;

            if (chest != null)
            {
                chest.localScale = new Vector3(chestScale.x, chestScale.y * (1f + chestRise * b), chestScale.z);
            }

            float t = Time.time + seed;
            if (head != null)
            {
                head.localRotation = headRot * Quaternion.Euler(b * 2f * live, (Mathf.PerlinNoise(t * 0.15f, 0f) - 0.5f) * headSway * 2f * live, 0f);
                if (LookTarget != null && LookWeight > 0f && head.parent != null)
                {
                    // La tête roule sur l'oreiller (autour de l'axe du lit) pour faire face à la cible
                    Vector3 to = head.parent.InverseTransformPoint(LookTarget.position) - head.localPosition;
                    to.x = 0f;
                    Quaternion turn = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, to), MaxHeadTurn);
                    head.localRotation = Quaternion.Slerp(head.localRotation, turn * headRot, Mathf.Clamp01(LookWeight));
                }
            }
            if (hand != null)
            {
                // Rare petite crispation des doigts
                float twitch = Mathf.Pow(Mathf.PerlinNoise(t * 0.9f, 3.1f), 6f) * 18f * live;
                hand.localRotation = handRot * Quaternion.Euler(0f, 0f, twitch);
            }
        }
    }
}
