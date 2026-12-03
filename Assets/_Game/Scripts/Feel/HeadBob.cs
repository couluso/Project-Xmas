using Mowtow.Player;
using UnityEngine;

namespace Mowtow.Feel
{
    /// <summary>
    /// Balancement de tête synchronisé sur la foulée, respiration au repos et ressort d'atterrissage.
    /// À placer sur un Transform intermédiaire entre le pivot de pitch et la caméra.
    /// </summary>
    public class HeadBob : MonoBehaviour
    {
        [SerializeField] private FirstPersonController controller;

        [Header("Marche")]
        [SerializeField] private float verticalAmplitude = 0.045f;
        [SerializeField] private float horizontalAmplitude = 0.028f;
        [SerializeField] private float rollAmplitude = 0.7f;
        [SerializeField] private float sprintMultiplier = 1.45f;
        [SerializeField] private float crouchMultiplier = 0.6f;
        [SerializeField] private float blendSpeed = 8f;

        [Header("Respiration (au repos)")]
        [SerializeField] private float breathAmplitude = 0.006f;
        [SerializeField] private float breathFrequency = 0.25f;

        [Header("Atterrissage / saut (ressort)")]
        [SerializeField] private float stiffness = 170f;
        [SerializeField] private float damping = 13f;
        [SerializeField] private float landingImpulsePerSpeed = 0.22f;
        [SerializeField] private float maxLandingImpulse = 2.2f;
        [SerializeField] private float jumpImpulse = 0.5f;
        [SerializeField] private float nodDegreesPerMeter = 40f;
        [SerializeField] private float landingShakePerSpeed = 0.035f;

        /// <summary>Multiplicateur global (réglages, nausée...).</summary>
        public float Intensity { get; set; } = 1f;

        private Vector3 basePosition;
        private float blend;
        private float springPos;
        private float springVel;

        private void Awake() => basePosition = transform.localPosition;

        private void OnEnable()
        {
            if (controller == null) return;
            controller.Landed += OnLanded;
            controller.Jumped += OnJumped;
        }

        private void OnDisable()
        {
            if (controller == null) return;
            controller.Landed -= OnLanded;
            controller.Jumped -= OnJumped;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float target = controller.IsGrounded ? Mathf.Clamp(controller.PlanarSpeed / controller.WalkSpeed, 0f, 1.5f) : 0f;
            blend = Mathf.Lerp(blend, target, 1f - Mathf.Exp(-blendSpeed * dt));

            float mult = (controller.IsSprinting ? sprintMultiplier : controller.IsCrouching ? crouchMultiplier : 1f) * Intensity;
            float phase = controller.StepPhase;
            float vertical = -Mathf.Cos(phase * Mathf.PI * 2f) * verticalAmplitude * blend * mult;
            float horizontal = Mathf.Sin(phase * Mathf.PI) * horizontalAmplitude * blend * mult;
            float roll = Mathf.Sin(phase * Mathf.PI) * rollAmplitude * blend * mult;

            float breath = Mathf.Sin(Time.time * breathFrequency * Mathf.PI * 2f) * breathAmplitude * (1f - Mathf.Clamp01(blend));

            float accel = -stiffness * springPos - damping * springVel;
            springVel += accel * dt;
            springPos += springVel * dt;

            transform.localPosition = basePosition + new Vector3(horizontal, vertical + breath + springPos, 0f);
            transform.localRotation = Quaternion.Euler(-springPos * nodDegreesPerMeter, 0f, roll);
        }

        private void OnLanded(float speed)
        {
            springVel -= Mathf.Min(speed * landingImpulsePerSpeed, maxLandingImpulse);
            CameraShaker.ShakeAll(Mathf.Clamp(speed * landingShakePerSpeed, 0f, 0.5f));
        }

        private void OnJumped() => springVel -= jumpImpulse;

        /// <summary>Coup de ressort manuel (impact, sursaut...). Valeur négative = la tête plonge.</summary>
        public void Kick(float velocity) => springVel += velocity;
    }
}
