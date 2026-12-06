using System;
using UnityEngine;

namespace Mowtow.Vehicles
{
    /// <summary>
    /// Physique arcade de la R7 : boîte 6 vitesses auto, couple selon le régime, inclinaison physique
    /// dans les virages, suivi du sol par raycasts, frottements sur les rails et détection de chute.
    /// Le pivot de l'objet est au sol, entre les deux roues.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class MotorcycleController : MonoBehaviour
    {
        [Header("Références")]
        [SerializeField] private BikeInput input;
        [Tooltip("Pivot qui porte tout le visuel (s'incline dans les virages).")]
        [SerializeField] private Transform leanPivot;
        [SerializeField] private Transform steeringPivot;
        [SerializeField] private Transform frontWheel;
        [SerializeField] private Transform rearWheel;
        [SerializeField] private Transform frontContact;
        [SerializeField] private Transform rearContact;
        [SerializeField] private LayerMask groundMask = ~0;

        [Header("Moteur (CP2 689 cm³)")]
        [SerializeField] private float idleRpm = 1300f;
        [SerializeField] private float redlineRpm = 10500f;
        [SerializeField] private float shiftUpRpm = 9900f;
        [SerializeField] private float shiftDownRpm = 4300f;
        [Tooltip("Vitesse (m/s) atteinte à la zone rouge sur chaque rapport.")]
        [SerializeField] private float[] gearTopSpeeds = { 14f, 21f, 28f, 35f, 42f, 50f };
        [Tooltip("Accélération max (m/s²) par rapport.")]
        [SerializeField] private float[] gearAccel = { 8.5f, 7.2f, 6f, 4.8f, 3.8f, 3f };
        [SerializeField] private AnimationCurve powerCurve = new AnimationCurve(
            new Keyframe(0f, 0.65f), new Keyframe(0.55f, 1f), new Keyframe(0.9f, 1f), new Keyframe(1f, 0.85f));
        [SerializeField] private float shiftCutTime = 0.12f;

        [Header("Freinage & résistances")]
        [SerializeField] private float brakeDecel = 13f;
        [SerializeField] private float engineBraking = 1.8f;
        [SerializeField] private float rollingResistance = 0.25f;
        [SerializeField] private float airDrag = 0.0012f;

        [Header("Direction")]
        [SerializeField] private float lowSpeedTurnRate = 75f;
        [SerializeField] private float highSpeedTurnRate = 20f;
        [SerializeField] private float steerResponse = 5f;
        [SerializeField] private float maxLean = 38f;
        [Tooltip("Temps (s) pour que la moto rejoigne son inclinaison : plus haut = plus doux.")]
        [SerializeField] private float leanSmoothTime = 0.45f;
        [Tooltip("Vitesse max de bascule (degrés/s).")]
        [SerializeField] private float maxLeanRate = 55f;
        [SerializeField] private float handlebarAngle = 14f;
        [SerializeField] private float wheelRadius = 0.31f;
        [Tooltip("Axe local du guidon (axe de colonne).")]
        [SerializeField] private Vector3 steerAxis = Vector3.up;
        [Tooltip("Axe local de rotation des roues.")]
        [SerializeField] private Vector3 wheelSpinAxis = Vector3.right;
        [SerializeField] private float wheelSpinSign = 1f;

        [Header("Sol")]
        [SerializeField] private float groundProbe = 1.2f;
        [SerializeField] private float groundSnap = 12f;
        [SerializeField] private float gravity = -20f;

        [Header("Chocs")]
        [Tooltip("Vitesse d'impact (m/s) au-delà de laquelle on chute.")]
        [SerializeField] private float crashImpactSpeed = 11f;
        [SerializeField] private float fallOutY = -30f;

        public event Action<int, bool> Shifted;
        public event Action<float, Vector3> Impact;
        public event Action Crashed;

        public bool Mounted { get; set; }
        public bool ControlLocked { get; set; }
        public bool HasControl => Mounted && !ControlLocked;

        /// <summary>Pilotage automatique (scène scriptée) : ces commandes remplacent celles de la joueuse.</summary>
        public bool Autopilot { get; set; }
        public float AutoThrottle { get; set; }
        public float AutoBrake { get; set; }
        public float AutoSteer { get; set; }
        public bool EngineRunning { get; set; }

        /// <summary>Aide au freinage (arrivée au parking) : frein minimal imposé, gaz coupés ; la joueuse garde la direction.</summary>
        public float AssistBrake { get; set; }
        /// <summary>Gaz imposés pendant l'aide (pour avancer au pas), sinon gaz coupés.</summary>
        public float AssistThrottle { get; set; }
        public bool Assisted { get; set; }

        public float Speed { get; private set; }
        public float SpeedKmh => Speed * 3.6f;
        public float Speed01 => Speed / gearTopSpeeds[gearTopSpeeds.Length - 1];
        public float Rpm { get; private set; }
        public float RedlineRpm => redlineRpm;
        public float ShiftUpRpm => shiftUpRpm;
        public float IdleRpm => idleRpm;
        public int Gear => gear + 1;
        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public float Steer { get; private set; }
        public float Lean { get; private set; }
        public float PitchFx { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool IsScraping { get; private set; }
        public Vector3 ScrapePoint { get; private set; }

        private Rigidbody rb;
        private int gear;
        private float shiftTimer;
        private float heading;
        private float yawRate;
        private float airVelocityY;
        private float accelFx;
        private float wheelAngle;
        private float leanVelocity;
        private int scrapeFrames;
        private Quaternion steerBase = Quaternion.identity, frontBase = Quaternion.identity, rearBase = Quaternion.identity;

        private void Awake()
        {
            if (steeringPivot != null) steerBase = steeringPivot.localRotation;
            if (frontWheel != null) frontBase = frontWheel.localRotation;
            if (rearWheel != null) rearBase = rearWheel.localRotation;
            rb = GetComponent<Rigidbody>();
            rb.useGravity = false;
            rb.freezeRotation = true;
            heading = transform.eulerAngles.y;
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector3 flatFwd = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            Speed = Mathf.Max(0f, Vector3.Dot(rb.linearVelocity, transform.forward));

            float tIn = Autopilot && Mounted ? (EngineRunning ? AutoThrottle : 0f) : HasControl && EngineRunning ? input.Throttle : 0f;
            float bIn = Autopilot && Mounted ? AutoBrake : HasControl ? input.Brake : (Mounted ? 0.3f : 1f);
            float sIn = Autopilot && Mounted ? AutoSteer : HasControl ? input.Steer : 0f;
            if (Assisted && Mounted && !Autopilot)
            {
                tIn = EngineRunning ? AssistThrottle : 0f;
                bIn = Mathf.Max(bIn, AssistBrake);
            }
            Throttle = Mathf.MoveTowards(Throttle, tIn, 6f * dt);
            Brake = Mathf.MoveTowards(Brake, bIn, 8f * dt);
            Steer = Mathf.MoveTowards(Steer, sIn, steerResponse * dt);

            UpdateGearbox(dt);

            // --- Sol
            bool hitF = Probe(frontContact, out RaycastHit hf);
            bool hitR = Probe(rearContact, out RaycastHit hr);
            Vector3 normal = Vector3.up;
            float groundY = rb.position.y;
            IsGrounded = false;
            if (hitF || hitR)
            {
                normal = hitF && hitR ? (hf.normal + hr.normal).normalized : (hitF ? hf.normal : hr.normal);
                float fy = hitF ? hf.point.y : hr.point.y;
                float ry = hitR ? hr.point.y : hf.point.y;
                groundY = (fy + ry) * 0.5f;
                IsGrounded = rb.position.y - groundY < 0.25f;
            }

            // --- Longitudinal
            float a = 0f;
            if (IsGrounded)
            {
                if (shiftTimer <= 0f) a += Throttle * gearAccel[gear] * powerCurve.Evaluate(Rpm / redlineRpm);
                if (gear == gearTopSpeeds.Length - 1 && Speed >= gearTopSpeeds[gear]) a = Mathf.Min(a, 0f);
                a -= Brake * brakeDecel;
                if (Speed > 0.3f) a -= (1f - Throttle) * engineBraking + rollingResistance;
            }
            a -= airDrag * Speed * Speed;
            accelFx = Mathf.Lerp(accelFx, a, 1f - Mathf.Exp(-6f * dt));
            Speed = Mathf.Max(0f, Speed + a * dt);

            // --- Direction
            float sN = Mathf.Clamp01(Speed01);
            float turnRate = Mathf.Lerp(lowSpeedTurnRate, highSpeedTurnRate, sN) * Mathf.Clamp01(Speed / 2.5f);
            yawRate = IsGrounded ? Steer * turnRate : 0f;
            heading += yawRate * dt;
            flatFwd = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;

            // --- Vitesse & orientation
            Vector3 fwd = IsGrounded ? Vector3.ProjectOnPlane(flatFwd, normal).normalized : flatFwd;
            Vector3 v = fwd * Speed;
            if (IsGrounded)
            {
                v.y += (groundY - rb.position.y) * groundSnap;
                airVelocityY = v.y;
            }
            else
            {
                airVelocityY += gravity * dt;
                v.y = airVelocityY;
            }
            rb.linearVelocity = v;

            Quaternion target = Quaternion.LookRotation(IsGrounded ? fwd : flatFwd, IsGrounded ? normal : Vector3.up);
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, target, 1f - Mathf.Exp(-12f * dt)));

            if (scrapeFrames > 0) scrapeFrames--;
            IsScraping = scrapeFrames > 0;

            if (rb.position.y < fallOutY) Crashed?.Invoke();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Inclinaison physique : tan(angle) = v·ω / g
            float omega = yawRate * Mathf.Deg2Rad;
            float targetLean = -Mathf.Clamp(Mathf.Atan(Speed * omega / 9.81f) * Mathf.Rad2Deg, -maxLean, maxLean);
            if (Speed < 3f) targetLean += -Steer * 6f * (1f - Speed / 3f);
            Lean = Mathf.SmoothDamp(Lean, targetLean, ref leanVelocity, leanSmoothTime, maxLeanRate, dt);

            float pitchTarget = Mathf.Clamp(-accelFx * 0.35f, -3f, 4f);
            PitchFx = Mathf.Lerp(PitchFx, pitchTarget, 1f - Mathf.Exp(-5f * dt));

            if (leanPivot != null) leanPivot.localRotation = Quaternion.Euler(PitchFx, 0f, Lean);
            if (steeringPivot != null)
                steeringPivot.localRotation = steerBase * Quaternion.AngleAxis(Steer * handlebarAngle * (1f - 0.75f * Mathf.Clamp01(Speed01)), steerAxis);

            wheelAngle = Mathf.Repeat(wheelAngle + Speed / wheelRadius * Mathf.Rad2Deg * dt, 360f);
            Quaternion spin = Quaternion.AngleAxis(wheelAngle * wheelSpinSign, wheelSpinAxis);
            if (frontWheel != null) frontWheel.localRotation = frontBase * spin;
            if (rearWheel != null) rearWheel.localRotation = rearBase * spin;
        }

        private void UpdateGearbox(float dt)
        {
            if (shiftTimer > 0f) shiftTimer -= dt;

            float wheelRpm = Speed / gearTopSpeeds[gear] * redlineRpm;
            float target = Mathf.Max(idleRpm, wheelRpm);
            if (gear == 0) target = Mathf.Max(target, idleRpm + Throttle * 4200f * (1f - Mathf.Clamp01(Speed / 8f)));
            if (!EngineRunning) target = 0f;
            Rpm = Mathf.Lerp(Rpm, Mathf.Min(target, redlineRpm), 1f - Mathf.Exp(-(EngineRunning ? 12f : 3f) * dt));

            if (!EngineRunning || shiftTimer > 0f) return;

            if (Rpm >= shiftUpRpm && gear < gearTopSpeeds.Length - 1 && Throttle > 0.1f)
            {
                gear++;
                shiftTimer = shiftCutTime;
                Shifted?.Invoke(Gear, true);
            }
            else if (gear > 0 && wheelRpm < shiftDownRpm && Speed / gearTopSpeeds[gear - 1] * redlineRpm < shiftUpRpm * 0.85f)
            {
                gear--;
                shiftTimer = shiftCutTime * 0.5f;
                Shifted?.Invoke(Gear, false);
            }
        }

        private bool Probe(Transform contact, out RaycastHit hit)
        {
            Vector3 origin = contact.position + Vector3.up * 0.7f;
            return Physics.Raycast(origin, Vector3.down, out hit, 0.7f + groundProbe, groundMask, QueryTriggerInteraction.Ignore);
        }

        private void OnCollisionEnter(Collision collision)
        {
            ContactPoint c = collision.GetContact(0);
            if (c.normal.y > 0.6f) return; // atterrissage
            float impact = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, c.normal));
            if (impact >= crashImpactSpeed) Crashed?.Invoke();
            else Impact?.Invoke(impact, c.point);
        }

        private void OnCollisionStay(Collision collision)
        {
            ContactPoint c = collision.GetContact(0);
            if (c.normal.y > 0.6f) return;
            Vector3 n = Vector3.ProjectOnPlane(c.normal, Vector3.up).normalized;
            Vector3 flatFwd = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            if (Vector3.Dot(flatFwd, n) < 0f)
            {
                Vector3 tangent = Vector3.ProjectOnPlane(flatFwd, n);
                if (tangent.sqrMagnitude > 0.0001f)
                {
                    float targetHeading = Quaternion.LookRotation(tangent).eulerAngles.y;
                    heading = Mathf.MoveTowardsAngle(heading, targetHeading, 120f * Time.fixedDeltaTime);
                }
            }
            if (Speed > 2f)
            {
                scrapeFrames = 3;
                ScrapePoint = c.point;
            }
        }

        /// <summary>Replace la moto à l'arrêt (respawn).</summary>
        public void ResetTo(Vector3 position, Vector3 forward)
        {
            forward.y = 0f;
            heading = Quaternion.LookRotation(forward.normalized).eulerAngles.y;
            rb.position = position;
            rb.rotation = Quaternion.Euler(0f, heading, 0f);
            transform.SetPositionAndRotation(position, rb.rotation);
            rb.linearVelocity = Vector3.zero;
            Speed = 0f;
            gear = 0;
            Throttle = Brake = Steer = Lean = leanVelocity = 0f;
            airVelocityY = 0f;
        }
    }
}
