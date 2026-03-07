using UnityEngine;

namespace Player
{
    public class ForceMoveTest : MonoBehaviour
    {
        private Rigidbody2D _rb;
        public float speed = 5f;

        void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            Debug.Log($"[ForceMove] Awake. RB attached: {_rb != null}");
        }

        void Update()
        {
            // Direct movement using legacy input, ignoring InputSystem settings if possible
            // (Note: Input.GetAxis works even if 'Input System Package (New)' is active IF 'Both' is selected. 
            // If only 'New' is selected, this will throw an error or return 0.)
            
            // To be absolutely safe, let's just create auto-movement (bouncing)
            // so we don't rely on keyboard input at all for this test.
            
            // Auto-move rightwards
            if (_rb != null)
            {
                _rb.linearVelocity = Vector2.right * speed;
            }
        }
    }
}
