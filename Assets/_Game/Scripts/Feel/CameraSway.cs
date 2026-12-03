using Mowtow.Player;
using UnityEngine;

namespace Mowtow.Feel
{
    /// <summary>
    /// Inclinaison de la caméra en strafe et léger retard au mouvement de souris (donne du poids).
    /// </summary>
    public class CameraSway : MonoBehaviour
    {
        [SerializeField] private PlayerInputHandler input;
        [SerializeField] private FirstPersonLook look;

        [Header("Strafe")]
        [SerializeField] private float strafeRoll = 1.4f;

        [Header("Retard du regard")]
        [Tooltip("Degrés de retard par degré/seconde de rotation.")]
        [SerializeField] private float lookSwayFactor = 0.006f;
        [SerializeField] private float maxLookSway = 2.5f;
        [SerializeField] private float lookRollFactor = 0.5f;

        [SerializeField] private float smoothing = 9f;

        public float Intensity { get; set; } = 1f;

        private Vector3 current;

        private void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector2 lookSpeed = look != null ? look.LookDelta / dt : Vector2.zero;

            float swayYaw = Mathf.Clamp(-lookSpeed.x * lookSwayFactor, -maxLookSway, maxLookSway);
            float swayPitch = Mathf.Clamp(lookSpeed.y * lookSwayFactor, -maxLookSway, maxLookSway);
            float roll = -input.Move.x * strafeRoll + swayYaw * lookRollFactor;

            Vector3 target = new Vector3(swayPitch, swayYaw, roll) * Intensity;
            current = Vector3.Lerp(current, target, 1f - Mathf.Exp(-smoothing * dt));
            transform.localRotation = Quaternion.Euler(current);
        }
    }
}
