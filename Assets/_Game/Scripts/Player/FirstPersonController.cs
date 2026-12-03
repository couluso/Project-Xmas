using System;
using UnityEngine;

namespace Mowtow.Player
{
    /// <summary>
    /// Déplacement FPS au CharacterController : accélération douce, sprint, accroupi, saut,
    /// détection d'atterrissage et cycle de foulée (utilisé par le head bob et les bruits de pas).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Références")]
        [SerializeField] private PlayerInputHandler input;
        [Tooltip("Transform qui porte la hauteur des yeux (monte/descend à l'accroupi).")]
        [SerializeField] private Transform cameraRoot;

        [Header("Vitesses (m/s)")]
        [SerializeField] private float walkSpeed = 2.4f;
        [SerializeField] private float sprintSpeed = 4.4f;
        [SerializeField] private float crouchSpeed = 1.3f;
        [Tooltip("Réactivité à l'accélération (plus haut = plus nerveux).")]
        [SerializeField] private float acceleration = 10f;
        [SerializeField] private float deceleration = 14f;
        [SerializeField, Range(0f, 1f)] private float airControl = 0.3f;

        [Header("Saut & gravité")]
        [SerializeField] private bool allowJump = true;
        [SerializeField] private float jumpHeight = 0.9f;
        [SerializeField] private float gravity = -22f;
        [SerializeField] private float groundedStick = -2f;
        [Tooltip("Vitesse de chute minimale pour déclencher l'événement Landed.")]
        [SerializeField] private float minLandingSpeed = 2.5f;

        [Header("Accroupi")]
        [SerializeField] private float standHeight = 1.8f;
        [SerializeField] private float crouchHeight = 1.1f;
        [SerializeField] private float standEyeHeight = 1.65f;
        [SerializeField] private float crouchEyeHeight = 0.95f;
        [SerializeField] private float crouchTransitionSpeed = 10f;

        [Header("Foulée (mètres par pas)")]
        [SerializeField] private float walkStride = 1.45f;
        [SerializeField] private float sprintStride = 2.0f;
        [SerializeField] private float crouchStride = 0.95f;

        /// <summary>Un pas vient de toucher le sol (intensité 0..1).</summary>
        public event Action<float> Footstep;
        /// <summary>Atterrissage après une chute (vitesse d'impact en m/s).</summary>
        public event Action<float> Landed;
        public event Action Jumped;

        public bool IsGrounded { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public float PlanarSpeed { get; private set; }
        public float WalkSpeed => walkSpeed;
        public float SprintSpeed => sprintSpeed;
        /// <summary>Phase de foulée : +1 à chaque pas.</summary>
        public float StepPhase { get; private set; }
        public Vector3 Velocity => velocity;
        public bool MovementLocked { get; set; }
        public float SpeedMultiplier { get; set; } = 1f;

        private CharacterController controller;
        private Vector3 velocity;
        private Vector3 planarVelocity;
        private float crouchBlend;
        private float maxFallSpeed;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (input == null) input = GetComponent<PlayerInputHandler>();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool grounded = controller.isGrounded;

            Vector2 move = MovementLocked ? Vector2.zero : Vector2.ClampMagnitude(input.Move, 1f);
            UpdateCrouch(dt);

            IsSprinting = !IsCrouching && grounded && input.SprintHeld && move.y > 0.1f;
            float targetSpeed = (IsCrouching ? crouchSpeed : IsSprinting ? sprintSpeed : walkSpeed) * SpeedMultiplier;

            Vector3 wish = (transform.right * move.x + transform.forward * move.y) * targetSpeed;
            float rate = wish.sqrMagnitude >= planarVelocity.sqrMagnitude ? acceleration : deceleration;
            if (!grounded) rate *= airControl;
            planarVelocity = Vector3.Lerp(planarVelocity, wish, 1f - Mathf.Exp(-rate * dt));

            if (grounded && velocity.y < 0f) velocity.y = groundedStick;

            if (grounded && allowJump && !MovementLocked && !IsCrouching && input.JumpPressed)
            {
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                Jumped?.Invoke();
            }

            velocity.y += gravity * dt;
            velocity.x = planarVelocity.x;
            velocity.z = planarVelocity.z;

            CollisionFlags flags = controller.Move(velocity * dt);
            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;

            bool nowGrounded = controller.isGrounded;
            if (!nowGrounded) maxFallSpeed = Mathf.Max(maxFallSpeed, -velocity.y);
            if (nowGrounded && !IsGrounded)
            {
                if (maxFallSpeed >= minLandingSpeed) Landed?.Invoke(maxFallSpeed);
                maxFallSpeed = 0f;
            }
            IsGrounded = nowGrounded;

            Vector3 actual = controller.velocity;
            actual.y = 0f;
            PlanarSpeed = actual.magnitude;

            if (IsGrounded && PlanarSpeed > 0.15f)
            {
                float stride = IsCrouching ? crouchStride : IsSprinting ? sprintStride : walkStride;
                float previous = StepPhase;
                StepPhase += PlanarSpeed * dt / stride;
                if (Mathf.Floor(StepPhase) > Mathf.Floor(previous))
                    Footstep?.Invoke(IsCrouching ? 0.35f : IsSprinting ? 1f : 0.7f);
            }
        }

        private void UpdateCrouch(float dt)
        {
            bool wantCrouch = !MovementLocked && input.CrouchHeld;
            if (!wantCrouch && IsCrouching && !CanStand()) wantCrouch = true;
            IsCrouching = wantCrouch;

            crouchBlend = Mathf.Lerp(crouchBlend, IsCrouching ? 1f : 0f, 1f - Mathf.Exp(-crouchTransitionSpeed * dt));
            float height = Mathf.Lerp(standHeight, crouchHeight, crouchBlend);
            controller.height = height;
            controller.center = new Vector3(0f, height * 0.5f, 0f);

            if (cameraRoot != null)
            {
                Vector3 p = cameraRoot.localPosition;
                p.y = Mathf.Lerp(standEyeHeight, crouchEyeHeight, crouchBlend);
                cameraRoot.localPosition = p;
            }
        }

        private bool CanStand()
        {
            float r = controller.radius * 0.9f;
            Vector3 origin = transform.position + Vector3.up * (controller.height - r);
            float distance = standHeight - controller.height + 0.05f;
            return !Physics.SphereCast(origin, r, Vector3.up, out _, distance, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Téléporte le joueur proprement (le CharacterController écrase sinon la position).</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            velocity = planarVelocity = Vector3.zero;
            controller.enabled = true;
        }
    }
}
