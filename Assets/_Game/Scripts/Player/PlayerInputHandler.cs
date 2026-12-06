using UnityEngine;
using UnityEngine.InputSystem;

namespace Mowtow.Player
{
    /// <summary>
    /// Point d'entrée unique des inputs joueur. Les actions sont assignées dans l'Inspector
    /// (InputActionReference vers Assets/InputSystem_Actions).
    /// </summary>
    public class PlayerInputHandler : MonoBehaviour
    {
        [Header("Actions")]
        [SerializeField] private InputActionReference moveAction;
        [SerializeField] private InputActionReference lookAction;
        [SerializeField] private InputActionReference sprintAction;
        [SerializeField] private InputActionReference crouchAction;
        [SerializeField] private InputActionReference jumpAction;
        [SerializeField] private InputActionReference interactAction;
        [SerializeField] private InputActionReference useAction;

        [Header("Curseur")]
        [SerializeField] private bool lockCursorOnStart = true;

        /// <summary>Coupe tous les inputs de gameplay (cinématiques, menus...).</summary>
        public bool InputEnabled { get; set; } = true;

        /// <summary>Curseur libre géré par un autre système (mini-jeux de soin) : on ne le verrouille plus au clic.</summary>
        public bool CursorFree { get; set; }

        /// <summary>Un menu (téléphone) gère Échap : on ne libère plus le curseur ici.</summary>
        public static bool MenuHandlesEscape { get; set; }

        public Vector2 Move => Active ? Read(moveAction) : Vector2.zero;
        public Vector2 Look => Active ? Read(lookAction) : Vector2.zero;
        public bool SprintHeld => Active && IsPressed(sprintAction);
        public bool CrouchHeld => Active && IsPressed(crouchAction);
        public bool JumpPressed => Active && WasPressed(jumpAction);
        public bool InteractPressed => Active && (WasPressed(interactAction) || WasPressed(useAction));
        public bool UseHeld => Active && IsPressed(useAction);

        public bool LookIsGamepad =>
            lookAction != null && lookAction.action.activeControl != null &&
            lookAction.action.activeControl.device is Gamepad;

        public bool CursorLocked => Cursor.lockState == CursorLockMode.Locked;

        private bool Active => InputEnabled && CursorLocked;

        private void OnEnable()
        {
            Enable(moveAction); Enable(lookAction); Enable(sprintAction); Enable(crouchAction);
            Enable(jumpAction); Enable(interactAction); Enable(useAction);
        }

        private void Start()
        {
            if (lockCursorOnStart) SetCursorLocked(true);
        }

        private void Update()
        {
            if (CursorFree) return;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (!MenuHandlesEscape && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                SetCursorLocked(false);
            else if (!CursorLocked && mouse != null && mouse.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);
        }

        public void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private static void Enable(InputActionReference r) { if (r != null) r.action.Enable(); }
        private static Vector2 Read(InputActionReference r) => r != null ? r.action.ReadValue<Vector2>() : Vector2.zero;
        private static bool IsPressed(InputActionReference r) => r != null && r.action.IsPressed();
        private static bool WasPressed(InputActionReference r) => r != null && r.action.WasPressedThisFrame();
    }
}
