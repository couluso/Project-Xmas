using Mowtow.Player;
using UnityEngine;

namespace Mowtow.Feel
{
    /// <summary>
    /// FOV dynamique : élargi en sprint, resserré accroupi, "punch" ponctuel par ressort.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class FovKick : MonoBehaviour
    {
        [SerializeField] private FirstPersonController controller;
        [SerializeField] private float baseFov = 68f;
        [SerializeField] private float sprintBonus = 7f;
        [SerializeField] private float crouchBonus = -3f;
        [SerializeField] private float smoothing = 6f;

        [Header("Punch (ressort)")]
        [SerializeField] private float stiffness = 140f;
        [SerializeField] private float damping = 12f;

        /// <summary>Décalage additionnel (vitesse moto, stress...).</summary>
        public float ExternalOffset { get; set; }

        public float BaseFov
        {
            get => baseFov;
            set => baseFov = value;
        }

        private Camera cam;
        private float current;
        private float punchPos;
        private float punchVel;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            current = baseFov;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float target = baseFov + ExternalOffset;
            if (controller != null)
            {
                if (controller.IsSprinting && controller.PlanarSpeed > controller.WalkSpeed * 1.1f) target += sprintBonus;
                else if (controller.IsCrouching) target += crouchBonus;
            }
            current = Mathf.Lerp(current, target, 1f - Mathf.Exp(-smoothing * dt));

            float accel = -stiffness * punchPos - damping * punchVel;
            punchVel += accel * dt;
            punchPos += punchVel * dt;

            cam.fieldOfView = current + punchPos;
        }

        /// <summary>Impulsion de FOV (négatif = zoom). Ex : Punch(-30) pour un sursaut.</summary>
        public void Punch(float velocity) => punchVel += velocity;
    }
}
