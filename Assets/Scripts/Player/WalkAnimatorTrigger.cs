using UnityEngine;

namespace Player
{
    /// <summary>
    /// One-shot walk animation trigger.
    /// - Default state should be Idle (empty)
    /// - Walk state plays once (Loop OFF)
    /// - Transition: Idle -> Walk uses Trigger; Walk -> Idle uses Exit Time
    ///
    /// This component triggers walk when movement input becomes non-zero.
    /// </summary>
    [DisallowMultipleComponent]
    public class WalkAnimatorTrigger : MonoBehaviour
    {
        [Header("Animator")]
        [SerializeField] private Animator animator;
        [SerializeField] private string walkTrigger = "WalkTrig";

        [Header("Behavior")]
        [Tooltip("If true, disables root motion so the clip won't push the character forward.")]
        [SerializeField] private bool disableRootMotion = true;

        private int _walkTriggerHash;
        private bool _wasMoving;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            _walkTriggerHash = Animator.StringToHash(walkTrigger);

            if (animator != null && disableRootMotion)
                animator.applyRootMotion = false;
        }

        private void Update()
        {
            // Prefer centralized InputReader if present.
            Vector2 move = Vector2.zero;

            var reader = InputSystem.InputReader.Instance;
            if (reader != null)
                move = reader.MovementInput;
            else
            {
                // Fallback: legacy keys
                float x = 0f;
                float y = 0f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))  x -= 1f;
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))    y += 1f;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))  y -= 1f;
                move = new Vector2(x, y).normalized;
            }

            bool isMoving = move.sqrMagnitude > 0.0001f;

            // Trigger once on movement start.
            if (isMoving && !_wasMoving && animator != null)
            {
                animator.ResetTrigger(_walkTriggerHash);
                animator.SetTrigger(_walkTriggerHash);
            }

            _wasMoving = isMoving;
        }
    }
}
