using Mowtow.Feel;
using UnityEngine;

namespace Mowtow.Vehicles
{
    /// <summary>
    /// Caméra pilote : regard libre limité qui se recentre, suit en partie l'inclinaison, la tête se
    /// décale vers l'intérieur du virage, vibrations moteur, FOV et tremblement liés à la vitesse.
    /// </summary>
    public class BikeCamera : MonoBehaviour
    {
        [SerializeField] private MotorcycleController bike;
        [SerializeField] private BikeInput input;
        [SerializeField] private Camera cam;
        [SerializeField] private CameraShaker shaker;

        [Header("Regard")]
        [SerializeField] private float mouseSensitivity = 0.08f;
        [SerializeField] private float gamepadSensitivity = 140f;
        [SerializeField] private float yawLimit = 110f;
        [SerializeField] private float minPitch = -45f;
        [SerializeField] private float maxPitch = 50f;
        [SerializeField] private float restPitch = 12f;
        [SerializeField] private float recenterDelay = 1.2f;
        [SerializeField] private float recenterSpeed = 3f;

        [Header("Inclinaison")]
        [SerializeField, Range(0f, 1f)] private float leanFollow = 0.3f;
        [Tooltip("Lissage du roulis caméra (plus bas = plus doux).")]
        [SerializeField] private float rollSmoothing = 2.5f;
        [SerializeField] private float headLateral = 0.2f;

        [Header("Vitesse")]
        [SerializeField] private float baseFov = 70f;
        [SerializeField] private float speedFov = 20f;
        [SerializeField] private float speedTrauma = 0.22f;
        [SerializeField] private float engineVibration = 0.0012f;
        [SerializeField] private float roadVibration = 0.004f;

        [Header("Passage de vitesse")]
        [SerializeField] private float shiftFovPunch = 30f;
        [SerializeField] private float shiftNod = 1.8f;

        private Vector3 basePos;
        private float yaw;
        private float pitch;
        private float idleLookTime;
        private float fovPunch, fovPunchVel;
        private float nod, nodVel;
        private float smoothLean;

        /// <summary>Point que la caméra est forcée de regarder (scène scriptée), et poids de ce regard (0-1).</summary>
        public Transform ForcedTarget { get; set; }
        public float ForcedWeight { get; set; }

        private void Awake()
        {
            basePos = transform.localPosition;
            pitch = restPitch;
        }

        private void OnEnable()
        {
            if (bike != null) bike.Shifted += OnShifted;
            yaw = 0f;
            pitch = restPitch;
        }

        private void OnDisable()
        {
            if (bike != null) bike.Shifted -= OnShifted;
            if (shaker != null) shaker.ConstantTrauma = 0f;
        }

        private void OnShifted(int gear, bool up)
        {
            if (!up) return;
            fovPunchVel += shiftFovPunch * Mathf.Clamp01(bike.Throttle);
            nodVel -= shiftNod * 10f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            Vector2 look = input.Look;
            Vector2 deg = input.LookIsGamepad ? look * (gamepadSensitivity * dt) : look * mouseSensitivity;
            if (deg.sqrMagnitude > 0.0001f) idleLookTime = 0f;
            else idleLookTime += dt;

            yaw = Mathf.Clamp(yaw + deg.x, -yawLimit, yawLimit);
            pitch = Mathf.Clamp(pitch - deg.y, minPitch, maxPitch);
            if (idleLookTime > recenterDelay && bike.Speed > 3f)
            {
                float k = 1f - Mathf.Exp(-recenterSpeed * dt);
                yaw = Mathf.Lerp(yaw, 0f, k);
                pitch = Mathf.Lerp(pitch, restPitch, k);
            }

            Spring(ref fovPunch, ref fovPunchVel, 140f, 12f, dt);
            Spring(ref nod, ref nodVel, 160f, 14f, dt);

            float s = Mathf.Clamp01(bike.Speed01);
            smoothLean = Mathf.Lerp(smoothLean, bike.Lean, 1f - Mathf.Exp(-rollSmoothing * dt));
            float lean = smoothLean;
            float t = Time.time;
            float rpmHz = bike.Rpm / 60f;
            Vector3 vib = new Vector3(
                (Mathf.PerlinNoise(t * rpmHz * 0.05f, 3f) - 0.5f) * engineVibration,
                (Mathf.PerlinNoise(t * rpmHz * 0.05f, 7f) - 0.5f) * engineVibration +
                (Mathf.PerlinNoise(t * 9f, 11f) - 0.5f) * roadVibration * s,
                0f);

            float lateral = -Mathf.Sin(lean * Mathf.Deg2Rad) * headLateral;
            transform.localPosition = basePos + new Vector3(lateral, 0f, 0f) + vib;
            transform.localRotation = Quaternion.Euler(pitch + bike.PitchFx * 0.5f + nod, yaw, lean * leanFollow);
            if (ForcedTarget != null && ForcedWeight > 0f)
            {
                // Le regard est happé : la tête se tourne vers la cible, l'horizon reste droit
                Quaternion forced = Quaternion.LookRotation(ForcedTarget.position - transform.position, Vector3.up);
                Quaternion local = Quaternion.Inverse(transform.parent.rotation) * forced;
                transform.localRotation = Quaternion.Slerp(transform.localRotation, local, Mathf.Clamp01(ForcedWeight));
                // La joueuse reprend la main là où la tête s'est tournée
                Vector3 eu = local.eulerAngles;
                yaw = Mathf.Lerp(yaw, Mathf.Clamp(Mathf.DeltaAngle(0f, eu.y), -yawLimit, yawLimit), ForcedWeight);
                pitch = Mathf.Lerp(pitch, Mathf.Clamp(Mathf.DeltaAngle(0f, eu.x), minPitch, maxPitch), ForcedWeight);
                idleLookTime = 0f;
            }

            cam.fieldOfView = baseFov + speedFov * Mathf.Pow(s, 1.3f) + fovPunch;
            if (shaker != null) shaker.ConstantTrauma = speedTrauma * s * s;
        }

        private static void Spring(ref float x, ref float v, float k, float c, float dt)
        {
            v += (-k * x - c * v) * dt;
            x += v * dt;
        }
    }
}
