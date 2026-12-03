using UnityEngine;
using UnityEngine.InputSystem;

namespace Mowtow.Vehicles
{
    /// <summary>Inputs de la moto : Z/S gaz-frein, Q/D direction, souris regard, E descendre, Espace klaxon.</summary>
    public class BikeInput : MonoBehaviour
    {
        [SerializeField] private InputActionReference moveAction;
        [SerializeField] private InputActionReference lookAction;
        [SerializeField] private InputActionReference dismountAction;
        [SerializeField] private InputActionReference hornAction;

        public bool InputEnabled { get; set; } = true;

        private bool Active => InputEnabled && Cursor.lockState == CursorLockMode.Locked;

        public float Throttle => Active ? Mathf.Max(0f, Move.y) : 0f;
        public float Brake => Active ? Mathf.Max(0f, -Move.y) : 0f;
        public float Steer => Active ? Mathf.Clamp(Move.x, -1f, 1f) : 0f;
        public Vector2 Look => Active && lookAction != null ? lookAction.action.ReadValue<Vector2>() : Vector2.zero;
        public bool LookIsGamepad => lookAction != null && lookAction.action.activeControl?.device is Gamepad;
        public bool DismountPressed => Active && dismountAction != null && dismountAction.action.WasPressedThisFrame();
        public bool HornPressed => Active && hornAction != null && hornAction.action.WasPressedThisFrame();

        /// <summary>Le composite clavier normalise les diagonales (0.71, 0.71) : on remet à plein gaz + pleine direction.</summary>
        private Vector2 Move
        {
            get
            {
                Vector2 m = moveAction != null ? moveAction.action.ReadValue<Vector2>() : Vector2.zero;
                float max = Mathf.Max(Mathf.Abs(m.x), Mathf.Abs(m.y));
                return max > 0.001f ? m * (m.magnitude / max) : m;
            }
        }

        private void OnEnable()
        {
            foreach (var r in new[] { moveAction, lookAction, dismountAction, hornAction })
                if (r != null) r.action.Enable();
        }
    }
}
