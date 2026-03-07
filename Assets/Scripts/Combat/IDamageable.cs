using UnityEngine;

namespace Combat
{
    public enum DamagePopupStyle
    {
        Default = 0,
        PlayerToEnemy = 1,
        EnemyToPlayer = 2
    }

    public interface IDamageable
    {
        void TakeDamage(int damage, DamagePopupStyle popupStyle = DamagePopupStyle.Default);
        Transform transform { get; }
    }
}
