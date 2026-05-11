using UnityEngine;

namespace Enemy
{
    /// <summary>
    /// Legacy prefab compatibility wrapper.
    /// Existing prefab references can keep using this component,
    /// while actual behavior is implemented in EnemyController.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("SAMSARA/Enemy/Legacy Enemy Controller Alias")]
    public class BoarEnemyController : EnemyController
    {
    }
}
