using UnityEngine;

namespace Player
{
    [AddComponentMenu("SAMSARA/Player/Player Perception")]
    [DisallowMultipleComponent]
    public class PlayerPerception : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float sightRange = 18f;

        public float SightRange => sightRange;

        public void Configure(float newSightRange)
        {
            sightRange = Mathf.Max(1f, newSightRange);
        }
    }
}
