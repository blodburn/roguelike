using UnityEngine;
using UnityEngine.EventSystems;

namespace InputSystem
{
    /// <summary>
    /// Simple Input Reader wrapping legacy Input (Keyboard / Mouse only).
    /// Mobile input can be added later.
    /// </summary>
    public class InputReader : MonoBehaviour
    {
        [Header("Controls")]
        [SerializeField] private bool useMobileInput = false; // 현재는 사용 안 함
        [SerializeField] private bool useMouseLeftForAttack = false;
        [SerializeField] private bool blockMouseAttackWhenPointerOverUi = true;

        // Exposed input states
        public Vector2 MovementInput { get; private set; }
        public bool IsAttacking { get; private set; }
        public bool IsRunning { get; private set; }

        public static InputReader Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void Update()
        {
            HandleMovementInput();
            HandleActionInput();
            HandleRunInput();
        }

        private void HandleMovementInput()
        {
            // Mobile: VirtualJoystick (optional)
            if (useMobileInput && VirtualJoystick.Instance != null)
            {
                MovementInput = Vector2.ClampMagnitude(VirtualJoystick.Instance.InputVector, 1f);
                return;
            }

            // Keyboard (Editor / PC)
            float x = 0f;
            float y = 0f;

            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))  x -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))    y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))  y -= 1f;

            MovementInput = new Vector2(x, y).normalized;
        }

        private void HandleActionInput()
        {
            bool keyboardAttack =
                Input.GetKeyDown(KeyCode.N) ||
                Input.GetKeyDown(KeyCode.Space);

            bool mouseAttack = false;
            if (useMouseLeftForAttack && Input.GetMouseButtonDown(0))
            {
                bool blockedByUi = blockMouseAttackWhenPointerOverUi &&
                                   EventSystem.current != null &&
                                   EventSystem.current.IsPointerOverGameObject();
                bool blockedByDebugWindow = UI.PlayerStatDebugWindow.IsPointerBlockingAttackInput();
                mouseAttack = !blockedByUi && !blockedByDebugWindow;
            }

            IsAttacking = keyboardAttack || mouseAttack;
        }

        private void HandleRunInput()
        {
            // Run: Shift
            IsRunning = Input.GetKey(KeyCode.LeftShift);
        }
    }
}
