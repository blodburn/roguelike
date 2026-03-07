using System.Collections.Generic;
using UnityEngine;

namespace Enemy
{
    [DisallowMultipleComponent]
    public class EnemyAnimationBridge : MonoBehaviour
    {
        [Header("Animator")]
        [SerializeField] private Animator animator;
        [SerializeField] private bool autoResolveAnimator = true;

        [Header("Parameters")]
        [SerializeField] private string movingBoolParameter = "IsMoving";
        [SerializeField] private string deadBoolParameter = "IsDead";
        [SerializeField] private string attackTriggerParameter = "Attack";
        [SerializeField] private string attackVariantIntParameter = "AttackVariant";
        [SerializeField] private string moveSpeedFloatParameter = "MoveSpeed";
        [SerializeField, Min(1)] private int attackVariantCount = 1;

        private readonly Dictionary<string, AnimatorControllerParameterType> _paramTypes =
            new Dictionary<string, AnimatorControllerParameterType>();

        private bool _resolved;

        public void SetAnimatorReference(Animator targetAnimator)
        {
            animator = targetAnimator;
            _resolved = false;
            ResolveAnimatorIfNeeded();
        }

        public void SetMoving(bool value)
        {
            ResolveAnimatorIfNeeded();
            if (!HasParameter(movingBoolParameter, AnimatorControllerParameterType.Bool))
                return;

            animator.SetBool(movingBoolParameter, value);
        }

        public void SetDead(bool value)
        {
            ResolveAnimatorIfNeeded();
            if (!HasParameter(deadBoolParameter, AnimatorControllerParameterType.Bool))
                return;

            animator.SetBool(deadBoolParameter, value);
        }

        public void TriggerAttack()
        {
            TriggerAttack(-1);
        }

        public void TriggerAttack(int variantIndex)
        {
            ResolveAnimatorIfNeeded();
            if (animator == null)
                return;

            int count = Mathf.Max(1, attackVariantCount);
            int resolvedVariant = variantIndex;
            if (resolvedVariant < 0)
                resolvedVariant = count > 1 ? Random.Range(0, count) : 0;
            resolvedVariant = Mathf.Clamp(resolvedVariant, 0, count - 1);

            if (HasParameter(attackVariantIntParameter, AnimatorControllerParameterType.Int))
                animator.SetInteger(attackVariantIntParameter, resolvedVariant);

            if (!HasParameter(attackTriggerParameter, AnimatorControllerParameterType.Trigger))
                return;

            animator.ResetTrigger(attackTriggerParameter);
            animator.SetTrigger(attackTriggerParameter);
        }

        public int AttackVariantCount => Mathf.Max(1, attackVariantCount);

        public void SetAttackVariantCount(int count)
        {
            attackVariantCount = Mathf.Max(1, count);
        }

        public void SetMoveSpeed(float value)
        {
            ResolveAnimatorIfNeeded();
            if (!HasParameter(moveSpeedFloatParameter, AnimatorControllerParameterType.Float))
                return;

            animator.SetFloat(moveSpeedFloatParameter, value);
        }

        private void Awake()
        {
            ResolveAnimatorIfNeeded();
        }

        private void OnEnable()
        {
            ResolveAnimatorIfNeeded();
        }

        private void ResolveAnimatorIfNeeded()
        {
            if (_resolved)
                return;

            if (animator == null && autoResolveAnimator)
            {
                animator = GetComponentInChildren<Animator>(true);
            }

            _paramTypes.Clear();
            if (animator != null)
            {
                AnimatorControllerParameter[] parameters = animator.parameters;
                for (int i = 0; i < parameters.Length; i++)
                {
                    AnimatorControllerParameter p = parameters[i];
                    if (p == null || string.IsNullOrWhiteSpace(p.name))
                        continue;

                    _paramTypes[p.name] = p.type;
                }
            }

            _resolved = true;
        }

        private bool HasParameter(string name, AnimatorControllerParameterType expectedType)
        {
            if (animator == null || string.IsNullOrWhiteSpace(name))
                return false;

            if (!_paramTypes.TryGetValue(name, out AnimatorControllerParameterType actualType))
                return false;

            return actualType == expectedType;
        }
    }
}
