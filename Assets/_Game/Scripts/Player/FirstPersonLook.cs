using UnityEngine;

namespace Mowtow.Player
{
    /// <summary>
    /// Regard souris / manette. Le yaw tourne le corps, le pitch tourne <see cref="pitchTarget"/>.
    /// </summary>
    public class FirstPersonLook : MonoBehaviour
    {
        [SerializeField] private PlayerInputHandler input;
        [SerializeField] private Transform pitchTarget;

        [Header("Sensibilité")]
        [Tooltip("Degrés par pixel de souris.")]
        [SerializeField] private float mouseSensitivity = 0.08f;
        [Tooltip("Degrés par seconde à fond de stick.")]
        [SerializeField] private float gamepadSensitivity = 150f;
        [SerializeField] private bool invertY;

        [Header("Limites")]
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;

        public bool LookLocked { get; set; }
        /// <summary>Rotation appliquée cette frame (degrés, x = yaw, y = pitch).</summary>
        public Vector2 LookDelta { get; private set; }
        public float Pitch => pitch;
        public float Yaw => yaw;

        public float MouseSensitivity
        {
            get => mouseSensitivity;
            set => mouseSensitivity = Mathf.Max(0.001f, value);
        }

        private float yaw;
        private float pitch;

        private void Awake()
        {
            if (input == null) input = GetComponent<PlayerInputHandler>();
        }

        private void Start()
        {
            yaw = transform.eulerAngles.y;
            pitch = pitchTarget != null ? Mathf.DeltaAngle(0f, pitchTarget.localEulerAngles.x) : 0f;
        }

        private void Update()
        {
            if (LookLocked)
            {
                LookDelta = Vector2.zero;
                return;
            }

            Vector2 raw = input.Look;
            Vector2 deg = input.LookIsGamepad ? raw * (gamepadSensitivity * Time.deltaTime) : raw * mouseSensitivity;
            if (invertY) deg.y = -deg.y;

            yaw += deg.x;
            pitch = Mathf.Clamp(pitch - deg.y, minPitch, maxPitch);
            LookDelta = deg;

            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (pitchTarget != null) pitchTarget.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        public void SetRotation(float newYaw, float newPitch)
        {
            yaw = newYaw;
            pitch = Mathf.Clamp(newPitch, minPitch, maxPitch);
        }
    }
}
