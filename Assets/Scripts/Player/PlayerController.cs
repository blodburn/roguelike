using InputSystem;
using UnityEngine;

namespace Player
{
    // [RequireComponent(typeof(Rigidbody2D))] // Removed to allow RB destruction
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float moveSpeed = 5f;
        [SerializeField] private float runSpeedMultiplier = 1.5f;

        public float MoveSpeed
        {
            get => moveSpeed;
            set => moveSpeed = Mathf.Max(0.1f, value);
        }

        public float RunSpeedMultiplier
        {
            get => runSpeedMultiplier;
            set => runSpeedMultiplier = Mathf.Max(1f, value);
        }
        
        [Header("Model Settings")]
        [Tooltip("Idle model root (child GameObject). Expected to have an Animator with an idle/stand clip.")]
        [SerializeField] private GameObject modelIdle;
        [Tooltip("Walk model root (child GameObject). Expected to have an Animator with a walk loop.")]
        [SerializeField] private GameObject modelWalk;
        [Tooltip("Run model root (child GameObject). Expected to have an Animator with a run loop.")]
        [SerializeField] private GameObject modelRun;

        [Header("References")]
        [SerializeField] private InputReader inputReader;

        private Animator _idleAnimator;
        private Animator _walkAnimator;
        private Animator _runAnimator;
        private Animator _activeAnimator;

        private GameObject _activeModel;

        private Rigidbody2D _rb;
        private Vector2 _moveVelocity;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            if (_rb == null)
            {
                // Fail-safe: ensure movement works even if the component was forgotten in the prefab/scene.
                _rb = gameObject.AddComponent<Rigidbody2D>();
            }

            _rb.gravityScale = 0; // Top-down
            _rb.freezeRotation = true;
            
            // Auto-find input reader if not assigned
            if (inputReader == null)
            {
                inputReader = GetComponent<InputReader>();
                if (inputReader == null) inputReader = InputReader.Instance;
            }

            // Auto-find models if not assigned
            if (modelIdle == null)
            {
                Transform idle = transform.Find("Model_Idle");
                if (idle) modelIdle = idle.gameObject;
            }
            if (modelWalk == null)
            {
                Transform walk = transform.Find("Model_Walk");
                if (walk) modelWalk = walk.gameObject;
            }
            if (modelRun == null)
            {
                Transform run = transform.Find("Model_Run");
                if (run) modelRun = run.gameObject;
            }

            // Cache animators on each model (if present)
            _idleAnimator = modelIdle != null ? modelIdle.GetComponentInChildren<Animator>(true) : null;
            _walkAnimator = modelWalk != null ? modelWalk.GetComponentInChildren<Animator>(true) : null;
            _runAnimator  = modelRun  != null ? modelRun.GetComponentInChildren<Animator>(true)  : null;

            // Start in Idle if available, otherwise Walk
            SetActiveModel(modelIdle != null ? modelIdle : modelWalk);

            Debug.Log($"[PlayerController] Initialized. RB:{_rb != null} Input:{inputReader != null} Models(Id/W/R):{modelIdle != null}/{modelWalk != null}/{modelRun != null}");
            if (inputReader == null) Debug.LogWarning("[PlayerController] InputReader not found. Add InputReader to the scene or assign it in the Inspector.");
            if (modelWalk == null && modelIdle == null && modelRun == null) Debug.LogWarning("[PlayerController] No models assigned/found. Expect children named Model_Idle / Model_Walk / Model_Run or assign references in Inspector.");
        }

        private void Update()
        {
            CalculateMovement();
            HandleSpriteDirection();
            UpdateCharacterModel();
        }

        private void FixedUpdate()
        {
            ApplyMovement();
        }

        private void CalculateMovement()
        {
            if (inputReader == null) return;

            Vector2 input = inputReader.MovementInput;

            // ISOMETRIC CONVERSION
            // In standard 2D, (1,0) is Right. In Iso, 'Right' typically means moving Diagonally.
            // A simple approximation for 2:1 isometric tile grids:
            // Iso X = (Input X - Input Y)
            // Iso Y = (Input X + Input Y) / 2
            // However, often in Diablo-likes simple 2D movement is enough, just capturing diagonal inputs.
            // Let's stick to Cartesian input mapping to Velocity for now.
            // If the art is strictly isometric, we might want to rotate the input vector by -45 degrees.
            
            // To Cartesian -> Isometric Vector Transformation (Rotate -45 deg)
            // x' = x * cos(45) - y * sin(45)
            // y' = x * sin(45) + y * cos(45)
            // cos(45) approx 0.707
            
            // NOTE: Many modern top-down games just use direct mapping.
            // Cartesian control feels more precise on joysticks.
            // Let's implement the rotation so 'Up' on stick moves 'North-East' in Iso world (Up-Right).
            
            // Matrix rotation for 45 degrees clockwise
            // float inputX = input.x;
            // float inputY = input.y;
            // float isoX = (inputX - inputY) * 0.707f;
            // float isoY = (inputX + inputY) * 0.707f;
            
            // Simplified: Just use raw input for "feel" first, user can adjust if they want true iso-grid movement.
            float finalSpeed = moveSpeed;
            if (inputReader.IsRunning)
            {
                finalSpeed *= runSpeedMultiplier;
            }
            
            _moveVelocity = input * finalSpeed;
        }

        private void UpdateCharacterModel()
        {
            if (inputReader == null) return;

            bool isMoving = _moveVelocity.sqrMagnitude > 0.01f;
            bool isRunning = isMoving && inputReader.IsRunning;

            // Priority: Run > Walk > Idle
            if (isRunning && modelRun != null)
            {
                SetActiveModel(modelRun);
            }
            else if (isMoving && modelWalk != null)
            {
                SetActiveModel(modelWalk);
            }
            else
            {
                // Not moving
                if (modelIdle != null) SetActiveModel(modelIdle);
                else if (modelWalk != null) SetActiveModel(modelWalk); // fallback
            }
        }

        private void SetActiveModel(GameObject target)
        {
            if (target == null) return;
            if (_activeModel == target) return;

            _activeModel = target;

            if (modelIdle != null) modelIdle.SetActive(target == modelIdle);
            if (modelWalk != null) modelWalk.SetActive(target == modelWalk);
            if (modelRun != null)  modelRun.SetActive(target == modelRun);

            // Track currently active animator for facing flip
            if (target == modelIdle) _activeAnimator = _idleAnimator;
            else if (target == modelWalk) _activeAnimator = _walkAnimator;
            else if (target == modelRun) _activeAnimator = _runAnimator;
            else _activeAnimator = target.GetComponentInChildren<Animator>(true);

            Debug.Log($"[PlayerController] ActiveModel -> {target.name}");
        }

        private void HandleSpriteDirection()
        {
            if (_moveVelocity.x != 0 && _activeAnimator != null)
            {
                Transform targetFlip = _activeAnimator.transform;
                Vector3 scale = targetFlip.localScale;
                scale.x = Mathf.Sign(_moveVelocity.x) * Mathf.Abs(scale.x);
                targetFlip.localScale = scale;
            }
        }

        private void ApplyMovement()
        {
            // Debug.Log($"Move: {_moveVelocity}");
            // Use velocity for broad compatibility (some Unity versions expose linearVelocity).
            _rb.linearVelocity = _moveVelocity;
        }
    }
}
