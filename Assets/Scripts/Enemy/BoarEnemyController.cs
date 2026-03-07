using UnityEngine;

namespace Enemy
{
    /// <summary>
    /// Legacy compatibility wrapper.
    /// Existing boar-prefab references can keep using this component,
    /// while actual behavior is implemented in EnemyController.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("SAMSARA/Enemy/Boar Enemy Controller (Legacy)")]
    public class BoarEnemyController : EnemyController
    {
    }
}
