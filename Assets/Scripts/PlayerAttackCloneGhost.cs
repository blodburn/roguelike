using System.Collections.Generic;
using Combat;
using Core.Stats;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public class PlayerAttackCloneGhost : MonoBehaviour
{
    private readonly List<Material> _ownedMaterials = new List<Material>();
    private PlayerMovement _source;
    private Animator _animator;
    private float _lifetime = 0.65f;
    private float _fadeOutSeconds = 0.22f;
    private float _replayDelay = 0.5f;
    private float _elapsed;
    private Color _tint = new Color(0.42f, 0.82f, 1f, 0.46f);
    private string _attackStateName = "yacha_h_slash";
    private string _attackTriggerName = "h_slash";
    private string _walkStateName = "yacha_walk";
    private string _runStateName = "yacha_run";
    private string _idleStateName = "Idle";
    private string _activeLocomotionStateName = string.Empty;
    private float _attackSpeed = 1f;
    private Vector3 _visualLocalPosition;
    private Quaternion _visualLocalRotation = Quaternion.identity;
    private string _attackEntryId = string.Empty;
    private float _hitDistance = 2.2f;
    private float _hitRadius = 1f;
    private float _hitForwardOffset = 1.2f;
    private float _damageMultiplier = 1f;
    private bool _configured;
    private bool _attackStarted;
    private bool _hitApplied;

    public void Configure(float lifetime, Color tint, float fadeOutSeconds = 0.22f)
    {
        _lifetime = Mathf.Max(0.05f, lifetime);
        _fadeOutSeconds = Mathf.Clamp(fadeOutSeconds, 0.01f, _lifetime);
        _tint = tint;
        _animator = GetComponentInChildren<Animator>(true);
        _configured = true;
        SetupRenderers();
        SetAlpha(_tint.a);
    }

    public void ConfigureReplay(
        PlayerMovement source,
        float replayDelay,
        float lifetime,
        Color tint,
        string attackStateName,
        string attackTriggerName,
        string walkStateName,
        string runStateName,
        string idleStateName,
        float attackSpeed,
        Vector3 visualLocalPosition,
        Quaternion visualLocalRotation,
        string attackEntryId,
        float hitDistance,
        float hitRadius,
        float hitForwardOffset,
        float damageMultiplier,
        float fadeOutSeconds = 0.22f)
    {
        _source = source;
        _replayDelay = Mathf.Max(0f, replayDelay);
        _lifetime = Mathf.Max(0.05f, lifetime);
        _fadeOutSeconds = Mathf.Clamp(fadeOutSeconds, 0.01f, _lifetime);
        _tint = tint;
        _attackStateName = string.IsNullOrWhiteSpace(attackStateName) ? _attackStateName : attackStateName.Trim();
        _attackTriggerName = string.IsNullOrWhiteSpace(attackTriggerName) ? _attackTriggerName : attackTriggerName.Trim();
        _walkStateName = string.IsNullOrWhiteSpace(walkStateName) ? _walkStateName : walkStateName.Trim();
        _runStateName = string.IsNullOrWhiteSpace(runStateName) ? _runStateName : runStateName.Trim();
        _idleStateName = string.IsNullOrWhiteSpace(idleStateName) ? _idleStateName : idleStateName.Trim();
        _attackSpeed = Mathf.Max(0.01f, attackSpeed);
        _visualLocalPosition = visualLocalPosition;
        _visualLocalRotation = visualLocalRotation;
        _attackEntryId = string.IsNullOrWhiteSpace(attackEntryId) ? string.Empty : attackEntryId.Trim();
        _hitDistance = Mathf.Max(0.1f, hitDistance);
        _hitRadius = Mathf.Max(0.1f, hitRadius);
        _hitForwardOffset = Mathf.Max(0f, hitForwardOffset);
        _damageMultiplier = Mathf.Max(0.05f, damageMultiplier);
        _animator = GetComponentInChildren<Animator>(true);
        if (_animator != null)
        {
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _animator.speed = _attackSpeed;
        }

        _configured = true;
        SetupRenderers();
        ApplyReplayPose();
        SetAlpha(_tint.a);
    }

    private void Update()
    {
        if (!_configured)
            Configure(_lifetime, _tint, _fadeOutSeconds);

        _elapsed += Time.deltaTime;
        ApplyReplayPose();
        if (!_attackStarted && _elapsed >= _replayDelay)
            PlayAttack();
        if (_attackStarted && !_hitApplied)
        {
            float hitDelay = 0f;
            if (_source != null && _source.IsLandingDamageOnlyAttackEntry(_attackEntryId))
                hitDelay = _source.GetAttackLandingHitDelaySeconds(_attackEntryId);
            if (_elapsed >= _replayDelay + hitDelay)
                ApplyCloneHit();
        }

        float fadeStart = Mathf.Max(0f, _lifetime - _fadeOutSeconds);
        float alpha = _tint.a;
        if (_elapsed >= fadeStart)
        {
            float fade01 = Mathf.InverseLerp(_lifetime, fadeStart, _elapsed);
            alpha *= Mathf.Clamp01(fade01);
        }

        SetAlpha(alpha);

        if (_elapsed >= _lifetime)
            Destroy(gameObject);
    }

    private void ApplyReplayPose()
    {
        if (_source == null)
            return;

        if (!_source.TryGetCloneReplayFrame(Time.time - _replayDelay, out PlayerMovement.CloneReplayFrame frame))
            return;

        transform.SetPositionAndRotation(
            frame.Position + frame.Rotation * _visualLocalPosition,
            frame.Rotation * _visualLocalRotation);

        if (!_attackStarted)
            ApplyReplayLocomotion(frame);
    }

    private void ApplyReplayLocomotion(PlayerMovement.CloneReplayFrame frame)
    {
        if (_animator == null)
            _animator = GetComponentInChildren<Animator>(true);
        if (_animator == null)
            return;

        _animator.applyRootMotion = false;
        _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        _animator.speed = 1f;

        if (HasParameter(_animator, "IsWalking", AnimatorControllerParameterType.Bool))
            _animator.SetBool("IsWalking", frame.IsMoving && !frame.IsRunning);
        if (HasParameter(_animator, "IsRunning", AnimatorControllerParameterType.Bool))
            _animator.SetBool("IsRunning", frame.IsRunning);

        int attackLayer = GetLayerIndex(_animator, "AttackUpper");
        if (attackLayer >= 0)
            _animator.SetLayerWeight(attackLayer, 0f);

        string desiredStateName = frame.IsRunning ? _runStateName : (frame.IsMoving ? _walkStateName : _idleStateName);
        if (string.IsNullOrWhiteSpace(desiredStateName) ||
            string.Equals(_activeLocomotionStateName, desiredStateName, System.StringComparison.Ordinal) ||
            !HasState(_animator, 0, desiredStateName))
        {
            return;
        }

        _activeLocomotionStateName = desiredStateName;
        _animator.Play(GetStateFullPath(_animator, 0, desiredStateName), 0, 0f);
        _animator.Update(0f);
    }

    private void PlayAttack()
    {
        _attackStarted = true;
        if (_source != null)
            _source.SpawnAttackEffectsForEntry(_attackEntryId, transform);

        if (_animator == null)
            _animator = GetComponentInChildren<Animator>(true);
        if (_animator == null)
            return;

        _animator.applyRootMotion = false;
        _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        _animator.speed = _attackSpeed;
        _activeLocomotionStateName = string.Empty;
        if (HasParameter(_animator, "IsWalking", AnimatorControllerParameterType.Bool))
            _animator.SetBool("IsWalking", false);
        if (HasParameter(_animator, "IsRunning", AnimatorControllerParameterType.Bool))
            _animator.SetBool("IsRunning", false);

        int attackLayer = GetLayerIndex(_animator, "AttackUpper");
        if (attackLayer >= 0)
            _animator.SetLayerWeight(attackLayer, 1f);

        if (!string.IsNullOrWhiteSpace(_attackStateName))
        {
            if (attackLayer >= 0 && HasState(_animator, attackLayer, _attackStateName))
            {
                _animator.Play(GetStateFullPath(_animator, attackLayer, _attackStateName), attackLayer, 0f);
                _animator.Update(0f);
                return;
            }

            if (HasState(_animator, 0, _attackStateName))
            {
                _animator.Play(GetStateFullPath(_animator, 0, _attackStateName), 0, 0f);
                _animator.Update(0f);
                return;
            }
        }

        if (HasParameter(_animator, _attackTriggerName, AnimatorControllerParameterType.Trigger))
        {
            _animator.ResetTrigger(_attackTriggerName);
            _animator.SetTrigger(_attackTriggerName);
            _animator.Update(0f);
        }
    }

    private void ApplyCloneHit()
    {
        _hitApplied = true;
        if (_source == null)
            return;

        Vector3 forward = transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;
        else
            forward.Normalize();

        Vector3 origin = transform.position + forward * _hitForwardOffset;
        float searchRadius = Mathf.Max(_hitDistance, _hitRadius) + 2f;
        Collider[] colliders = Physics.OverlapSphere(origin, searchRadius, ~0, QueryTriggerInteraction.Ignore);
        if (colliders == null || colliders.Length == 0)
            return;

        HashSet<int> processedTargets = new HashSet<int>();
        int rawDamage = _source.ResolveAttackRawDamageForReplay(_damageMultiplier);

        for (int i = 0; i < colliders.Length; i++)
        {
            Collider candidateCollider = colliders[i];
            if (candidateCollider == null)
                continue;
            if (candidateCollider.transform.IsChildOf(transform))
                continue;
            if (candidateCollider.transform.IsChildOf(_source.transform))
                continue;

            IDamageable damageable = candidateCollider.GetComponentInParent<IDamageable>();
            if (damageable == null)
                continue;

            Component damageableComponent = damageable as Component;
            if (damageableComponent == null || damageableComponent.transform == null)
                continue;
            if (damageableComponent.transform.IsChildOf(transform) || damageableComponent.transform.IsChildOf(_source.transform))
                continue;

            int targetId = damageableComponent.GetInstanceID();
            if (!processedTargets.Add(targetId))
                continue;

            Vector3 targetPoint = candidateCollider.ClosestPoint(origin);
            if ((targetPoint - origin).sqrMagnitude < 0.000001f)
                targetPoint = damageableComponent.transform.position;

            if (!IsInsideCloneSlashVolume(origin, forward, targetPoint, candidateCollider))
                continue;

            int finalDamage = ResolveFinalDamage(damageableComponent, rawDamage, out int defenseValue, out float reductionPercent);
            if (finalDamage <= 0)
                continue;

            DamageLogContext context = _source.BuildOutgoingDamageLogContextForEntry(_attackEntryId, rawDamage);
            context.defenseValue = defenseValue;
            context.damageReductionPercent = reductionPercent;
            damageable.TakeDamage(finalDamage, DamagePopupStyle.PlayerToEnemy, context);
        }
    }

    private bool IsInsideCloneSlashVolume(Vector3 origin, Vector3 forward, Vector3 targetPoint, Collider targetCollider)
    {
        Vector3 toTarget = targetPoint - origin;
        toTarget.y = 0f;
        float planarDistance = toTarget.magnitude;
        float bodyRadius = ResolveColliderPlanarRadius(targetCollider);
        if (planarDistance <= 0.0001f)
            return true;

        Vector3 direction = toTarget / planarDistance;
        float along = Vector3.Dot(forward, direction) * planarDistance;
        if (along < -bodyRadius)
            return false;
        if (along > _hitDistance + bodyRadius)
            return false;

        float sideSqr = Mathf.Max(0f, planarDistance * planarDistance - along * along);
        float side = Mathf.Sqrt(sideSqr);
        return side <= _hitRadius + bodyRadius;
    }

    private static float ResolveColliderPlanarRadius(Collider targetCollider)
    {
        if (targetCollider == null)
            return 0.35f;

        Bounds bounds = targetCollider.bounds;
        return Mathf.Max(0.2f, Mathf.Max(bounds.extents.x, bounds.extents.z));
    }

    private static int ResolveFinalDamage(Component target, int rawDamage, out int defenseValue, out float reductionPercent)
    {
        defenseValue = -1;
        reductionPercent = -1f;
        int incoming = Mathf.Max(1, rawDamage);

        if (target == null)
            return incoming;

        if (target.GetComponent<Health>() != null)
            return incoming;

        BaseStatComponent statComponent = target.GetComponent<BaseStatComponent>();
        if (statComponent == null)
            statComponent = target.GetComponentInChildren<BaseStatComponent>(true);
        if (statComponent == null || statComponent.RuntimeStats == null)
            return incoming;

        defenseValue = Mathf.Max(0, statComponent.RuntimeStats.GetEffectiveDefense());
        reductionPercent = Mathf.Max(0f, statComponent.RuntimeStats.GetEffectiveDamageReductionPercent());
        return BaseStatData.ComputeMitigatedDamage(incoming, defenseValue, reductionPercent);
    }

    private void SetupRenderers()
    {
        if (_ownedMaterials.Count > 0)
            return;

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
        {
            Renderer targetRenderer = renderers[rendererIndex];
            if (targetRenderer == null)
                continue;

            targetRenderer.shadowCastingMode = ShadowCastingMode.Off;
            targetRenderer.receiveShadows = false;

            Material[] sourceMaterials = targetRenderer.sharedMaterials;
            int materialCount = Mathf.Max(1, sourceMaterials != null ? sourceMaterials.Length : 0);
            Material[] ghostMaterials = new Material[materialCount];
            for (int i = 0; i < materialCount; i++)
            {
                Material source = sourceMaterials != null && i < sourceMaterials.Length ? sourceMaterials[i] : null;
                ghostMaterials[i] = CreateGhostMaterial(source);
                _ownedMaterials.Add(ghostMaterials[i]);
            }

            targetRenderer.materials = ghostMaterials;
        }
    }

    private Material CreateGhostMaterial(Material source)
    {
        Shader shader =
            Shader.Find("Universal Render Pipeline/Unlit") ??
            Shader.Find("Unlit/Color") ??
            Shader.Find("Standard");

        Material material = new Material(shader);
        material.name = "PlayerCloneGhostMaterial";
        CopyMainTexture(source, material);
        ConfigureTransparentMaterial(material);
        ApplyColor(material, _tint);
        return material;
    }

    private static void CopyMainTexture(Material source, Material target)
    {
        if (source == null || target == null)
            return;

        Texture texture = null;
        if (source.HasProperty("_BaseMap"))
            texture = source.GetTexture("_BaseMap");
        if (texture == null && source.HasProperty("_MainTex"))
            texture = source.GetTexture("_MainTex");

        if (texture == null)
            return;

        if (target.HasProperty("_BaseMap"))
            target.SetTexture("_BaseMap", texture);
        if (target.HasProperty("_MainTex"))
            target.SetTexture("_MainTex", texture);
    }

    private static void ConfigureTransparentMaterial(Material material)
    {
        if (material == null)
            return;

        material.SetOverrideTag("RenderType", "Transparent");
        if (material.HasProperty("_Surface"))
            material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_Mode"))
            material.SetFloat("_Mode", 3f);
        if (material.HasProperty("_SrcBlend"))
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (material.HasProperty("_DstBlend"))
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_ZWrite"))
            material.SetInt("_ZWrite", 0);

        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.DisableKeyword("_ALPHATEST_ON");
        material.renderQueue = (int)RenderQueue.Transparent;
    }

    private void SetAlpha(float alpha)
    {
        Color color = _tint;
        color.a = Mathf.Clamp01(alpha);
        for (int i = 0; i < _ownedMaterials.Count; i++)
            ApplyColor(_ownedMaterials[i], color);
    }

    private static void ApplyColor(Material material, Color color)
    {
        if (material == null)
            return;

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color"))
            material.SetColor("_Color", color);
    }

    private static bool HasParameter(Animator animator, string parameterName, AnimatorControllerParameterType type)
    {
        if (animator == null || string.IsNullOrWhiteSpace(parameterName))
            return false;

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.name == parameterName && parameter.type == type)
                return true;
        }

        return false;
    }

    private static int GetLayerIndex(Animator animator, string layerName)
    {
        if (animator == null || string.IsNullOrEmpty(layerName))
            return -1;

        for (int i = 0; i < animator.layerCount; i++)
        {
            if (animator.GetLayerName(i) == layerName)
                return i;
        }

        return -1;
    }

    private static bool HasState(Animator animator, int layer, string stateName)
    {
        if (animator == null || string.IsNullOrWhiteSpace(stateName) || layer < 0 || layer >= animator.layerCount)
            return false;

        string layerName = animator.GetLayerName(layer);
        int shortHash = Animator.StringToHash(stateName);
        int layerHash = Animator.StringToHash(layerName + "." + stateName);
        int nestedLayerHash = Animator.StringToHash(layerName + "." + layerName + "." + stateName);
        return animator.HasState(layer, shortHash) ||
               animator.HasState(layer, layerHash) ||
               animator.HasState(layer, nestedLayerHash);
    }

    private static string GetStateFullPath(Animator animator, int layer, string stateName)
    {
        if (animator == null || layer < 0 || layer >= animator.layerCount || string.IsNullOrWhiteSpace(stateName))
            return stateName;

        string layerName = animator.GetLayerName(layer);
        string nestedPath = layerName + "." + layerName + "." + stateName;
        if (animator.HasState(layer, Animator.StringToHash(nestedPath)))
            return nestedPath;

        string scopedPath = layerName + "." + stateName;
        if (animator.HasState(layer, Animator.StringToHash(scopedPath)))
            return scopedPath;

        return stateName;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _ownedMaterials.Count; i++)
        {
            Material material = _ownedMaterials[i];
            if (material == null)
                continue;

            if (Application.isPlaying)
                Destroy(material);
            else
                DestroyImmediate(material);
        }

        _ownedMaterials.Clear();
    }
}
