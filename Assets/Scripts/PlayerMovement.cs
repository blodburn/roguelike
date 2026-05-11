using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Playables;
using UnityEngine.Animations;
using InputSystem;
using Combat;
using Core.Stats;
using Items;
using Player;
using Player.Progression;
using UI;
using World;

/// <summary>
/// Minimal movement controller for the Player root.
/// - Uses CharacterController for stable collision.
/// - Keyboard (WASD/Arrows) + optional InputReader.Instance.MovementInput.
/// - Double-tap (same direction) to run while held.
/// - Freeze pose on stop (no Idle transitions required).
/// - Attack: press N, M, or the composer use key to trigger "h_slash".
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    public static int LastAttackSequence { get; private set; } = 0;
    public static float LastAttackTime { get; private set; } = -999f;

    [Header("Movement")]
    public float moveSpeed = 3f;
    public float runSpeed = 6f;
    public float rotateSpeed = 720f; // degrees/sec

    [Header("Run (double-tap)")]
    public float doubleTapWindow = 0.25f;
    [Tooltip("Keep run active across direction changes and very short input gaps.")]
    public bool keepRunOnDirectionChange = true;
    [Tooltip("When run is active, allow this long of no-input gap before run latch is released.")]
    public float runReleaseGraceSeconds = 0.12f;

    [Header("Input")]
    public float inputDeadzone = 0.15f;
    [Tooltip("If true, movement can be driven by InputReader when keyboard input is idle.")]
    public bool useInputReaderMovementFallback = false;
    [Tooltip("Legacy keyboard input only (kept for inspector compatibility).")]
    public bool preferNewInputSystemKeyboard = false;

    [Header("Animation")]
    [Tooltip("If true, when input is released we freeze the current pose.")]
    public bool freezePoseOnStop = true;

    [Tooltip("If true, when stopping from a run, snap to the start of the walk pose before freezing.")]
    public bool snapToWalkPoseWhenStopFromRun = false;

    [Tooltip("Animator state name for walk pose snapping (must match state name in Animator).")]
    public string walkStateName = "yacha_walk";

    [Tooltip("Animator state name for run detection (must match state name in Animator).")]
    public string runStateName = "yacha_run";

    [Tooltip("Animator idle state name used when stopping (must match state name in Animator).")]
    public string idleStateName = "Idle";

    [Tooltip("Sample this normalized time when forcing the stationary Idle pose.")]
    [Range(0f, 1f)]
    public float idlePoseNormalizedTime = 0.18f;

    [Tooltip("Replay only non-loop walk/run states while input is held so imported clips do not freeze into a sliding pose.")]
    public bool restartLocomotionStateWhenClipEnds = true;

    [SerializeField, Range(0.9f, 1f)]
    private float locomotionLoopRestartNormalizedTime = 0.995f;

    [Header("Death Animation")]
    [SerializeField] private Health health;
    [SerializeField] private bool playDeathAnimationOnHealthDeath = true;
    [SerializeField] private string deathBoolParameter = "IsDead";
    [SerializeField] private string deathStateName = "Dead";
    [SerializeField] private bool deactivateAfterDeathAnimation = false;
    [SerializeField, Min(0f)] private float deactivateAfterDeathAnimationDelay = 2.4f;
    [SerializeField] private bool applyProceduralDeathFall = true;
    [SerializeField, Min(0.05f)] private float proceduralDeathFallDuration = 0.75f;
    [SerializeField] private Vector3 proceduralDeathFallEulerOffset = new Vector3(86f, 0f, -18f);
    [SerializeField, Min(0f)] private float proceduralDeathSinkDistance = 0.08f;

    [Header("h_slash")]
    [FormerlySerializedAs("attackKey")]
    public KeyCode primaryAttackKey = KeyCode.N;
    public KeyCode secondaryAttackKey = KeyCode.M;
    [Tooltip("Uses the Skill Composer composed attack slot.")]
    public KeyCode composerUseKey = KeyCode.Comma;
    [Tooltip("Allow InputReader attack (Space/Mouse) as fallback trigger.")]
    public bool useInputReaderAttackFallback = true;
    [Tooltip("If attack is pressed while another attack is still locked, keep the latest input for this many seconds and fire it as soon as the lock clears.")]
    [Min(0f)] public float bufferedAttackWindowSeconds = 0.2f;

    [Tooltip("Animator Trigger name used by AnyState -> attack transition.")]
    public string attackTriggerName = "h_slash";

    [Tooltip("Animator state name of the attack animation.")]
    public string attackStateName = "yacha_h_slash";

    [Tooltip("Legacy option kept for inspector compatibility.")]
    public float attackUnfreezeSeconds = 0.15f;

    [Header("Jump Attack")]
    [SerializeField, Range(0f, 1f)] private float jumpAttackLandingHitStartNormalized = 0.92f;
    [SerializeField, Range(0f, 1f)] private float jumpAttackLandingHitEndNormalized = 1f;
    [SerializeField] private bool interruptJumpAttackWhenDamaged = true;

    [Header("Charge Hit Reaction")]
    [SerializeField] private bool enableChargeHitReaction = true;
    [SerializeField] private AnimationClip chargeHitReactionClip;
    [SerializeField] private string chargeHitReactionStateName = "charge_hit";
    [SerializeField, Min(0.1f)] private float chargeHitKnockbackDistance = 2.6f;
    [SerializeField, Min(0.05f)] private float chargeHitKnockbackDuration = 0.32f;
    [SerializeField, Min(0.05f)] private float chargeHitReactionLockSeconds = 0.42f;
    [SerializeField] private string[] chargeHitResistSkillKeywords =
    {
        "tenacity",
        "unstoppable",
        "super_armor",
        "charge_resist",
        "knockback_resist",
        "강인",
        "버티",
        "슈퍼아머",
        "돌진저항",
        "넉백저항"
    };

    [Header("Town Interaction")]
    [SerializeField] private bool disableCombatInVillageStages = true;
    [SerializeField, Min(0.1f)] private float townInteractionRadius = 2.25f;
    [SerializeField] private LayerMask townInteractionMask = ~0;

    [Tooltip("Spin 공격에서 적용할 루트 회전 각도입니다.")]
    public float spinAttackRotationDegrees = 360f;

    [Header("Clone Form")]
    [SerializeField] private bool showCloneFormVisuals = true;
    [SerializeField] private string cloneFormSkillId = "skill_form_clone";
    [SerializeField, Min(0f)] private float cloneFormReplayDelaySeconds = 0.5f;
    [SerializeField, Min(0.5f)] private float cloneFormReplayHistorySeconds = 2f;
    [SerializeField, Min(0f)] private float cloneFormLifetimePadding = 0.18f;
    [SerializeField] private Color cloneFormTint = new Color(0.42f, 0.82f, 1f, 0.46f);
    [SerializeField] private MasteryStatType cloneFormMasteryLevelStat = MasteryStatType.PhysicalDestruction;
    [SerializeField, Min(1)] private int cloneFormBaseCount = 1;
    [FormerlySerializedAs("cloneFormAdditionalCloneLevelInterval")]
    [SerializeField, Min(1)] private int cloneFormAdditionalCloneMasteryLevelInterval = 10;
    [SerializeField, Min(1)] private int cloneFormAdditionalClonesPerInterval = 1;
    [SerializeField, Min(1)] private int cloneFormMaxCount = 12;
    [SerializeField, Min(0f)] private float cloneFormReplayDelayStepSeconds = 0.18f;
    [SerializeField, Min(0.05f)] private float cloneFormBaseDamageMultiplier = 1f;
    [FormerlySerializedAs("cloneFormDamageMultiplierPerLevel")]
    [SerializeField, Min(0f)] private float cloneFormDamageMultiplierPerMasteryLevel = 0.02f;
    [SerializeField, Min(0.05f)] private float cloneFormMaxDamageMultiplier = 5f;

    [Header("Assigned Actions")]
    [SerializeField] private string primaryAssignedAttackEntryId = string.Empty;
    [SerializeField] private string secondaryAssignedAttackEntryId = string.Empty;
    [SerializeField] private string composerAssignedAttackEntryId = string.Empty;

    [FormerlySerializedAs("attackAnimationSpeed")]
    [Min(0.1f)]
    [Tooltip("Playback speed multiplier while h_slash animation is active.")]
    public float h_slashAnimationSpeed = 1.35f;
    [Tooltip("Applied from PlayerStatRuntime. 0 means no bonus.")]
    public float runtimeAttackSpeedPercent = 0f;
    [Tooltip("Fallback only. Direct full-body playback bypasses the locomotion/upper-body blend and can make moving attacks look like sliding.")]
    [SerializeField] private bool preferDirectAttackClipPlayback = false;

    [Header("Stamina")]
    [SerializeField] private Combat.Stamina stamina;
    [FormerlySerializedAs("staminaMoveCostPerSecond")]
    [SerializeField, Min(0f)] private float staminaWalkCostPerSecond = 0.5f;
    [SerializeField, Min(0f)] private float staminaRunCostPerSecond = 1f;

    [Header("Camera-relative movement")]
    public Transform cameraTransform;

    [Header("Ground Snap")]
    [Tooltip("Snap the controller to the current walkable surface height each frame.")]
    public bool snapToWalkableSurface = true;
    [Min(0.01f)]
    [Tooltip("Ignore extreme height changes larger than this distance to avoid snapping to the wrong floor.")]
    public float maxGroundSnapDistance = 1.5f;
    [Min(0)]
    [Tooltip("How many nearby walkable cells to probe when the current cell does not resolve to a surface.")]
    public int groundSnapSearchRadiusCells = 6;
    [Min(0.1f)]
    [Tooltip("Distance between nearby walkable probes.")]
    public float groundSnapStep = 1f;
    [Min(0f)]
    [Tooltip("Extra smoothing radius applied when sampling uneven ground. 0 keeps exact terrain height.")]
    public float groundSnapSampleRadius = 0.28f;
    [Min(0f)]
    [Tooltip("Additional smoothing based on CharacterController radius.")]
    public float groundSnapSampleRadiusFromController = 0.45f;

    [Header("Player Stat")]
    [Tooltip("Add PlayerStatRuntime automatically if missing.")]
    public bool autoEnsurePlayerStatRuntime = true;

    [Header("Transform Safety")]
    [Tooltip("Keep Player transform authoritative against animation/root-motion side effects.")]
    public bool lockPlayerTransformToController = true;

    [Header("Animation Fix")]
    [Tooltip("Lock animated model root local XZ to prevent clip root drift/rollback artifacts.")]
    public bool lockAnimatedModelRoot = true;

    [Tooltip("If true, only XZ are locked and original Y offset is preserved.")]
    public bool lockAnimatedModelRootXZOnly = false;

    [Tooltip("Minimum local-space delta before applying lock.")]
    public float modelRootLockTolerance = 0.0001f;

    [Tooltip("Optional animated bone name hint to lock local XZ drift (e.g. Hips, Armature).")]
    public string driftBoneNameHint = "Hips";

    [Tooltip("If true, lock the hinted drift bone local XZ as well.")]
    public bool lockDriftBoneXZ = true;

    [Tooltip("Align the animated model root when its rendered bottom drifts away from the controller ground.")]
    public bool keepAnimatedModelAboveControllerGround = true;

    [Min(0f)]
    [Tooltip("World-space tolerance before correcting the animated model's rendered bottom.")]
    public float modelGroundSnapTolerance = 0.002f;

    [Tooltip("Legacy visual correction. Keep off for locomotion clips with hips/root travel because it can accumulate visual sliding.")]
    public bool compensateDriftBoneWorldOffset = false;

    [Tooltip("If drift bone is not found by humanoid/hint, detect the most likely moving parent bone at runtime.")]
    public bool autoDetectDriftBone = true;

    [Tooltip("Minimum local XZ drift required for runtime drift-bone auto detection.")]
    public float autoDetectDriftThreshold = 0.0003f;

    [Header("Debug")]
    [Tooltip("Logs the attack selection -> trigger -> state flow to the Unity console.")]
    public bool enableAttackDebugLogs = false;
    [Tooltip("Minimum seconds between repeated runtime attack-state logs while an attack is being observed.")]
    [Min(0.05f)]
    public float attackDebugPollInterval = 0.2f;

    private Animator animator;
    private CharacterController cc;
    private AdaptiveMapGenerator _mapGenerator;
    private StageManager _stageManager;
    private PlayerWeaponRuntime _weaponRuntime;
    private BaseStatComponent _baseStatComponent;
    private bool _townCombatRulesActive;
    private bool _currentStageIsVillage;
    [SerializeField] private PlayerCombatLoadoutRuntime combatLoadoutRuntime;
    [SerializeField] private PlayerDefinitionRuntime playerDefinitionRuntime;
    private AnimatorOverrideController _attackOverrideController;
    private RuntimeAnimatorController _baseRuntimeAnimatorController;
    private AnimationClip _defaultAttackStateClip;
    private AnimationClip _defaultWalkStateClip;
    private AnimationClip _lastAppliedWalkOverrideSourceClip;
    private AnimationClip _lastAppliedWalkOverrideClip;
    private PlayableGraph _directAttackGraph;
    private AnimationPlayableOutput _directAttackOutput;
    private AnimationClipPlayable _directAttackPlayable;
    private AnimationClip _activeDirectAttackClip;
    private RuntimeAnimatorController _controllerBeforeDirectAttackPlayback;
    private float _directAttackEndTime = -1f;
    private bool _directPlaybackIsChargeHitReaction;
    private float _chargeHitReactionUntil = -1f;
    private Vector3 _chargeHitKnockbackDirection = Vector3.zero;
    private float _chargeHitKnockbackRemainingDistance;
    private float _chargeHitKnockbackEndTime = -1f;

    // Double-tap run state
    private float _lastTapTime = -999f;
    private Vector2Int _lastTapDir = Vector2Int.zero;
    private bool _runLatchWhileHeld = false;
    private Vector2Int _runPrimedDir = Vector2Int.zero;
    private float _runPrimedUntil = -1f;
    private Vector2Int _runActiveDir = Vector2Int.zero;
    private float _runLatchReleaseAt = -1f;

    // Robust key-edge backup for N key
    private bool _prevAttackHeld = false;
    private bool _prevFallbackAttackHeld = false;
    private bool _bufferedAttackQueued;
    private string _bufferedAttackEntryId = string.Empty;
    private float _bufferedAttackExpireAt = -1f;

    // Animated drift lock
    private Transform _animatedRoot;
    private Vector3 _animatedRootLocalPos;
    private Transform _driftBone;
    private Vector3 _driftBoneLocalPos;
    private Vector3 _driftBonePlayerLocalPos;
    private Transform[] _driftCandidates;
    private Vector3[] _driftCandidatesLocalPos;
    private int[] _driftCandidateDepth;
    private bool _driftDetectDone;
    private int _driftDetectFrames;
    private int _bindCooldownFrames;
    private bool _warnedNoAnimator;
    private bool _initialAnimatorPoseSampled;
    private Health _boundHealth;
    private bool _isDead;
    private bool _deathStateStarted;
    private Transform _deathVisualRoot;
    private Quaternion _deathStartLocalRotation;
    private Quaternion _deathTargetLocalRotation;
    private Vector3 _deathStartLocalPosition;
    private Vector3 _deathTargetLocalPosition;
    private float _deathFallElapsed;
    private bool _deathFallPrepared;

    private AnimationClip _lastAppliedOverrideClip;
    private bool _attackTriggerPending;
    private AnimationClip _attackTriggerPendingForClip;
    private string _attackTriggerPendingEntryId = string.Empty;
    private string _activeAttackEntryId = string.Empty;
    private float _activeAttackNormalizedStart = 0.35f;
    private float _activeAttackNormalizedEnd = 0.82f;
    private PlayerBaseAttackType _activeAttackMotionType = PlayerBaseAttackType.Melee;
    private float _activeAttackMotionTravelDistance;
    private float _activeAttackMotionJumpHeight;
    private float _activeAttackHitDistance = 2.2f;
    private float _activeAttackHitRadius = 1f;
    private float _activeAttackForwardOffset = 1.2f;
    private float _activeAttackDamageMultiplier = 1f;
    private float _activeAttackMotionStartTime = -1f;
    private float _activeAttackMotionDuration = -1f;
    private Vector3 _activeAttackMotionDirection = Vector3.forward;
    private Vector3 _activeAttackMotionAppliedOffset = Vector3.zero;
    private bool _jumpLandingDamageReleased;
    private float _activeAttackSpinDegrees;
    private Quaternion _activeAttackStartRotation = Quaternion.identity;
    private float _directAttackStartTime = -1f;

    private float _animUnfreezeUntil = -1f;
    private bool _wasMoving = false;
    private bool _wasRunning = false;
    private bool _wasAttackStateActive = false;
    private bool _attackInputLocked = false;
    private bool _attackStateSeenForCurrentLock = false;
    private float _attackLockMinUntil = -1f;
    private Vector3 _authoritativePosition;
    private Quaternion _authoritativeRotation;
    private float _moveStaminaAccumulator;
    private readonly Dictionary<string, float> _attackCooldownReadyTimes = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
    private bool _attackPendingWaitLogged;
    private int _lastLoggedAttackCurrentHash = int.MinValue;
    private int _lastLoggedAttackNextHash = int.MinValue;
    private float _lastLoggedAttackLayerWeight = -999f;
    private bool _lastLoggedAttackTransition;
    private float _nextAttackDebugPollAt = -1f;
    private readonly List<CloneReplayFrame> _cloneReplayFrames = new List<CloneReplayFrame>(128);

    public readonly struct CloneReplayFrame
    {
        public readonly float Time;
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly bool IsMoving;
        public readonly bool IsRunning;

        public CloneReplayFrame(float time, Vector3 position, Quaternion rotation, bool isMoving, bool isRunning)
        {
            Time = time;
            Position = position;
            Rotation = rotation;
            IsMoving = isMoving;
            IsRunning = isRunning;
        }
    }

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        _mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();
        _stageManager = FindFirstObjectByType<StageManager>();
        _weaponRuntime = GetComponent<PlayerWeaponRuntime>();
        _baseStatComponent = GetComponent<BaseStatComponent>();
        if (autoEnsurePlayerStatRuntime && GetComponent<PlayerStatRuntime>() == null)
            gameObject.AddComponent<PlayerStatRuntime>();
        ResolveCombatLoadoutRuntime();
        LoadAssignedAttackEntriesFromPrefs();
        TryBindAnimator(true);
        _authoritativePosition = transform.position;
        _authoritativeRotation = transform.rotation;
        RecordCloneReplayFrame(true);

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
        if (stamina == null)
            stamina = GetComponent<Combat.Stamina>();
        if (stamina != null)
        {
            stamina.SetRegenDelay(0f);
            stamina.SetRuntimeRegenMultiplier(1f);
        }

        BindHealthDeathEvent();
        RefreshTownCombatRules();
    }

    private void OnEnable()
    {
        StageManager.OnStageLoaded += HandleStageLoaded;
        BindHealthDeathEvent();
        RefreshTownCombatRules();
    }

    private void HandleStageLoaded(StageDefinition stage)
    {
        bool townInteractionMode = RefreshTownCombatRules(stage);
        if (townInteractionMode)
            CancelCombatStateForTown();
    }

    private bool RefreshTownCombatRules(StageDefinition knownStage = null)
    {
        bool isVillageStage = IsVillageStage(knownStage);
        bool active = disableCombatInVillageStages && isVillageStage;
        _currentStageIsVillage = isVillageStage;
        _townCombatRulesActive = active;

        if (_weaponRuntime == null)
            _weaponRuntime = GetComponent<PlayerWeaponRuntime>();
        if (_weaponRuntime != null)
            _weaponRuntime.SetWeaponVisualSuppressed(active);

        ApplyStageWalkClipOverride(isVillageStage);
        return active;
    }

    private bool IsTownCombatRulesStage(StageDefinition knownStage = null)
    {
        if (!disableCombatInVillageStages)
            return false;

        return IsVillageStage(knownStage);
    }

    private bool IsVillageStage(StageDefinition knownStage = null)
    {
        StageDefinition stage = knownStage != null ? knownStage : ResolveCurrentStageDefinition();
        return stage != null && stage.MapArchetype == StageMapArchetype.Village;
    }

    private StageDefinition ResolveCurrentStageDefinition()
    {
        if (_stageManager == null)
            _stageManager = FindFirstObjectByType<StageManager>();
        if (_stageManager != null && _stageManager.CurrentStage != null)
            return _stageManager.CurrentStage;

        if (_mapGenerator == null)
            _mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();
        return _mapGenerator != null ? _mapGenerator.CurrentStage : null;
    }

    private void CancelCombatStateForTown()
    {
        ClearBufferedAttack();
        _attackTriggerPending = false;
        _attackPendingWaitLogged = false;
        _attackTriggerPendingForClip = null;
        _attackTriggerPendingEntryId = string.Empty;
        _attackInputLocked = false;
        _attackStateSeenForCurrentLock = false;
        _attackLockMinUntil = -1f;
        _animUnfreezeUntil = -1f;
        StopDirectAttackPlayback();
        ClearAttackContext();

        if (animator == null)
            return;

        if (HasParameter(animator, attackTriggerName, AnimatorControllerParameterType.Trigger))
            animator.ResetTrigger(attackTriggerName);

        int attackLayer = GetLayerIndex(animator, "AttackUpper");
        if (attackLayer >= 0)
            animator.SetLayerWeight(attackLayer, 0f);
    }

    private bool TryUseTownInteraction()
    {
        if (!_townCombatRulesActive ||
            StorySceneManager.IsOverlayActive ||
            PlayerSkillQuickSlotMenu.IsVisible ||
            IsBlockingInteractionOpen())
            return false;

        IStageInteractable interactable = FindBestTownInteractable();
        if (interactable == null)
        {
            AttackDebugLog("Town interaction requested but no interactable is nearby.");
            return false;
        }

        bool interacted = interactable.TryInteract(gameObject);
        AttackDebugLog($"Town interaction {(interacted ? "accepted" : "rejected")} target='{DescribeInteractable(interactable)}'");
        return interacted;
    }

    private IStageInteractable FindBestTownInteractable()
    {
        float radius = Mathf.Max(0.1f, townInteractionRadius);
        Collider[] colliders = Physics.OverlapSphere(transform.position, radius, townInteractionMask, QueryTriggerInteraction.Collide);
        if (colliders == null || colliders.Length == 0)
            return null;

        IStageInteractable best = null;
        float bestDistanceSqr = float.MaxValue;
        HashSet<int> processed = new HashSet<int>();

        for (int i = 0; i < colliders.Length; i++)
        {
            Collider candidate = colliders[i];
            if (candidate == null || candidate.transform.IsChildOf(transform))
                continue;

            IStageInteractable interactable = ResolveStageInteractable(candidate);
            Component component = interactable as Component;
            if (interactable == null || component == null || !processed.Add(component.GetInstanceID()))
                continue;
            if (!interactable.CanInteract(gameObject))
                continue;

            float distanceSqr = (component.transform.position - transform.position).sqrMagnitude;
            if (distanceSqr >= bestDistanceSqr)
                continue;

            bestDistanceSqr = distanceSqr;
            best = interactable;
        }

        return best;
    }

    private static IStageInteractable ResolveStageInteractable(Collider candidate)
    {
        if (candidate == null)
            return null;

        MonoBehaviour[] parentBehaviours = candidate.GetComponentsInParent<MonoBehaviour>(true);
        for (int i = 0; i < parentBehaviours.Length; i++)
        {
            if (parentBehaviours[i] is IStageInteractable interactable)
                return interactable;
        }

        MonoBehaviour[] childBehaviours = candidate.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < childBehaviours.Length; i++)
        {
            if (childBehaviours[i] is IStageInteractable interactable)
                return interactable;
        }

        return null;
    }

    private static string DescribeInteractable(IStageInteractable interactable)
    {
        Component component = interactable as Component;
        return component != null ? component.name : interactable != null ? interactable.GetType().Name : "<none>";
    }

    void Update()
    {
        TryBindAnimator(false);
        BindHealthDeathEvent();

        if (_isDead)
        {
            UpdateDeathAnimationState();
            return;
        }

        bool townInteractionMode = RefreshTownCombatRules();
        if (townInteractionMode)
            CancelCombatStateForTown();
        else
        {
            UpdateDirectAttackPlayback();
        }
        bool chargeHitReactionActive = IsChargeHitReactionActive();
        if (!chargeHitReactionActive)
            FlushPendingAttackTrigger();

        bool suppressFallbackAttackInput = PlayerSkillQuickSlotMenu.IsVisible;

        bool primaryAttackHeld = primaryAttackKey != KeyCode.None && Input.GetKey(primaryAttackKey);
        bool secondaryAttackHeld = secondaryAttackKey != KeyCode.None && Input.GetKey(secondaryAttackKey);
        bool composerUseHeld = composerUseKey != KeyCode.None && Input.GetKey(composerUseKey);
        bool composerUseHasAssignment = !string.IsNullOrWhiteSpace(ResolveComposerAssignedEntryId());
        bool attackHeld = primaryAttackHeld || secondaryAttackHeld || (composerUseHasAssignment && composerUseHeld);
        bool primaryAttackDown = primaryAttackKey != KeyCode.None && Input.GetKeyDown(primaryAttackKey);
        bool secondaryAttackDown = secondaryAttackKey != KeyCode.None && Input.GetKeyDown(secondaryAttackKey);
        bool composerUseDown = composerUseKey != KeyCode.None && Input.GetKeyDown(composerUseKey);

        bool composerUseRequested = composerUseHasAssignment &&
                                    (composerUseDown || (!_prevAttackHeld && composerUseHeld && !primaryAttackHeld && !secondaryAttackHeld));
        bool keyboardAttackPressed =
            primaryAttackDown ||
            secondaryAttackDown ||
            composerUseRequested ||
            (!_prevAttackHeld && attackHeld);
        _prevAttackHeld = attackHeld;

        bool fallbackAttackHeld = false;
        bool fallbackAttackPressed = false;
        if (!suppressFallbackAttackInput && useInputReaderAttackFallback && InputReader.Instance != null)
        {
            fallbackAttackHeld = InputReader.Instance.IsAttacking;
            fallbackAttackPressed = fallbackAttackHeld && !_prevFallbackAttackHeld;
        }
        if (PlayerStatDebugWindow.IsPointerBlockingAttackInput())
        {
            fallbackAttackHeld = false;
            fallbackAttackPressed = false;
        }
        _prevFallbackAttackHeld = fallbackAttackHeld;

        ExpireBufferedAttackIfNeeded();

        bool physicalAttackPressed = keyboardAttackPressed || fallbackAttackPressed;
        string physicalRequestedAttackEntryId = ResolveRequestedAttackEntryId(primaryAttackDown, secondaryAttackDown, composerUseRequested, fallbackAttackPressed);
        bool bufferedAttackPressed = false;
        string bufferedAttackEntryId = string.Empty;
        if (!physicalAttackPressed && !_attackInputLocked && !_attackTriggerPending)
            bufferedAttackPressed = TryConsumeBufferedAttack(out bufferedAttackEntryId);
        else if (physicalAttackPressed && _bufferedAttackQueued)
            ClearBufferedAttack();

        bool rawAttackPressed = physicalAttackPressed || bufferedAttackPressed;
        bool blockingInteractionOpen = IsBlockingInteractionOpen();
        if (blockingInteractionOpen || chargeHitReactionActive)
        {
            if (_bufferedAttackQueued)
                ClearBufferedAttack();

            physicalAttackPressed = false;
            bufferedAttackPressed = false;
            rawAttackPressed = false;
        }

        if (!blockingInteractionOpen && townInteractionMode)
        {
            if (rawAttackPressed)
                TryUseTownInteraction();

            if (_bufferedAttackQueued)
                ClearBufferedAttack();

            physicalAttackPressed = false;
            bufferedAttackPressed = false;
            rawAttackPressed = false;
        }

        if (!blockingInteractionOpen && IsBlockingInteractionOpen())
            blockingInteractionOpen = true;

        string requestedAttackEntryId = bufferedAttackPressed ? bufferedAttackEntryId : physicalRequestedAttackEntryId;
        AnimationClip requestedAttackClip = ResolveAssignedAttackClip(requestedAttackEntryId);
        int requestedAttackStaminaCost = ResolveAssignedAttackStaminaCost(requestedAttackEntryId);

        if (physicalAttackPressed && _attackInputLocked)
            QueueBufferedAttack(requestedAttackEntryId);

        // Ignore new attack input while an attack animation is active/in transition.
        bool attackPressed = rawAttackPressed && !_attackInputLocked;

        if (rawAttackPressed)
        {
            AttackDebugLog(
                "Input received " +
                $"primaryDown={primaryAttackDown} secondaryDown={secondaryAttackDown} composerUse={composerUseRequested} fallbackDown={fallbackAttackPressed} " +
                $"buffered={bufferedAttackPressed} " +
                $"locked={_attackInputLocked} pending={_attackTriggerPending} " +
                $"requestedEntry='{NormalizeAttackEntryId(requestedAttackEntryId)}' clip={DescribeClip(requestedAttackClip)} " +
                $"cost={requestedAttackStaminaCost} stamina={DescribeStamina()} " +
                $"slots(N='{NormalizeAttackEntryId(primaryAssignedAttackEntryId)}', M='{NormalizeAttackEntryId(secondaryAssignedAttackEntryId)}') " +
                $"runtimeSlots(N='{NormalizeAttackEntryId(combatLoadoutRuntime != null ? combatLoadoutRuntime.PrimaryAssignedSkillId : string.Empty)}', " +
                $"M='{NormalizeAttackEntryId(combatLoadoutRuntime != null ? combatLoadoutRuntime.SecondaryAssignedSkillId : string.Empty)}') " +
                $"{BuildAttackRuntimeSnapshot()}");
        }

        if (attackPressed && TryGetAttackCooldownRemaining(requestedAttackEntryId, out float cooldownRemaining))
        {
            AttackDebugLog(
                "Attack blocked by cooldown " +
                $"requestedEntry='{NormalizeAttackEntryId(requestedAttackEntryId)}' remaining={cooldownRemaining:F2}s");
            attackPressed = false;
        }

        bool useDirectAttackPlaybackThisFrame = attackPressed && ShouldUseDirectAttackPlayback(requestedAttackClip);
        bool overrideChangedThisFrame = false;
        if (attackPressed && !useDirectAttackPlaybackThisFrame)
            overrideChangedThisFrame = ApplyAttackClipOverride(requestedAttackClip);
        if (attackPressed && !TryConsumeAttackStamina(requestedAttackStaminaCost))
        {
            AttackDebugLog(
                "Attack blocked by stamina " +
                $"requestedEntry='{NormalizeAttackEntryId(requestedAttackEntryId)}' cost={requestedAttackStaminaCost} stamina={DescribeStamina()}");
            attackPressed = false;
        }
        // override가 이번 프레임에 바뀌었으면 상태머신 리셋으로 trigger가 사라질 수 있음.
        // trigger를 다음 프레임으로 지연.
        if (attackPressed && overrideChangedThisFrame)
        {
            _attackTriggerPending = true;
            _attackPendingWaitLogged = false;
            _attackTriggerPendingForClip = requestedAttackClip;
            _attackTriggerPendingEntryId = NormalizeAttackEntryId(requestedAttackEntryId);
            AttackDebugLog(
                "Attack deferred for next frame after override change " +
                $"entry='{_attackTriggerPendingEntryId}' clip={DescribeClip(_attackTriggerPendingForClip)}");
            attackPressed = false; // 이번 프레임엔 trigger 발사 안 함
        }

        bool routeAttackToAnimatorThisFrame = false;
        bool startDirectAttackThisFrame = false;
        if (attackPressed)
        {
            AttackDebugLog(
                "Attack accepted " +
                $"entry='{NormalizeAttackEntryId(requestedAttackEntryId)}' clip={DescribeClip(requestedAttackClip)} " +
                $"overrideChanged={overrideChangedThisFrame} direct={useDirectAttackPlaybackThisFrame} {BuildAttackRuntimeSnapshot()}");
            ActivateAttackContext(requestedAttackEntryId);
            _attackInputLocked = true;
            _attackStateSeenForCurrentLock = false;
            _attackLockMinUntil = Time.time + 0.05f;
            _animUnfreezeUntil = Time.time + Mathf.Max(0.01f, attackUnfreezeSeconds);
            if (!IsLandingDamageOnlyAttackEntry(requestedAttackEntryId))
                RegisterPlayerAttackDamageSequence();
            StartAttackCooldown(requestedAttackEntryId);

            if (useDirectAttackPlaybackThisFrame && requestedAttackClip != null)
            {
                StartDirectAttackPlayback(requestedAttackClip);
                startDirectAttackThisFrame = true;
                AttackDebugLog(
                    "Attack started via direct clip playback " +
                    $"entry='{NormalizeAttackEntryId(requestedAttackEntryId)}' clip={DescribeClip(requestedAttackClip)}");
            }
            else
            {
                routeAttackToAnimatorThisFrame = true;
            }
        }

        // Pure digital keyboard input (avoid axis/device drift)
        bool kbRight = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
        bool kbLeft = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
        bool kbUp = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
        bool kbDown = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);

        bool kbRightDown = Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow);
        bool kbLeftDown = Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);
        bool kbUpDown = Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow);
        bool kbDownDown = Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow);

        float x = 0f;
        float y = 0f;
        if (kbRight) x += 1f;
        if (kbLeft) x -= 1f;
        if (kbUp) y += 1f;
        if (kbDown) y -= 1f;

        Vector2 input = new Vector2(x, y);
        bool usingKeyboard = kbRight || kbLeft || kbUp || kbDown;

        // Optional fallback to InputReader when keyboard idle
        if (!usingKeyboard && useInputReaderMovementFallback && InputReader.Instance != null)
            input = InputReader.Instance.MovementInput;

        // Double-tap detection (keyboard only)
        Vector2Int downDir = Vector2Int.zero;
        if (kbUpDown) downDir = new Vector2Int(0, 1);
        else if (kbDownDown) downDir = new Vector2Int(0, -1);
        else if (kbLeftDown) downDir = new Vector2Int(-1, 0);
        else if (kbRightDown) downDir = new Vector2Int(1, 0);

        if (blockingInteractionOpen || chargeHitReactionActive)
        {
            ClearRunInputState();
        }
        else if (downDir != Vector2Int.zero)
        {
            bool doubleTap = (downDir == _lastTapDir) && (Time.time - _lastTapTime <= doubleTapWindow);
            if (doubleTap)
            {
                // Prime run so user can tap twice then press/hold once more to run.
                _runPrimedDir = downDir;
                _runPrimedUntil = Time.time + Mathf.Max(0.05f, doubleTapWindow);
            }
            _lastTapDir = downDir;
            _lastTapTime = Time.time;
        }

        if (input.sqrMagnitude > 1f) input.Normalize();
        if (input.sqrMagnitude < (inputDeadzone * inputDeadzone)) input = Vector2.zero;
        if (blockingInteractionOpen || chargeHitReactionActive)
            input = Vector2.zero;
        if (ShouldSuppressLocomotionInputForAttack())
            input = Vector2.zero;

        bool isMoving = input.sqrMagnitude > 0.001f;

        Vector2Int holdDir = Vector2Int.zero;
        if (isMoving)
        {
            if (Mathf.Abs(input.x) >= Mathf.Abs(input.y))
                holdDir = new Vector2Int(input.x >= 0f ? 1 : -1, 0);
            else
                holdDir = new Vector2Int(0, input.y >= 0f ? 1 : -1);
        }

        if (_runPrimedDir != Vector2Int.zero)
        {
            bool primeExpired = Time.time > _runPrimedUntil;
            bool primedDirectionHeld = isMoving && holdDir == _runPrimedDir;
            if (primedDirectionHeld)
            {
                _runLatchWhileHeld = true;
                _runActiveDir = _runPrimedDir;
                _runPrimedDir = Vector2Int.zero;
                _runLatchReleaseAt = -1f;
            }
            else if (primeExpired)
            {
                _runPrimedDir = Vector2Int.zero;
            }
        }

        if (_runLatchWhileHeld && isMoving)
            _runLatchReleaseAt = Time.time + Mathf.Max(0f, runReleaseGraceSeconds);

        if (!isMoving)
        {
            if (!_runLatchWhileHeld)
            {
                _runActiveDir = Vector2Int.zero;
            }
            else
            {
                bool graceExpired = Time.time > _runLatchReleaseAt;
                if (graceExpired)
                {
                    _runLatchWhileHeld = false;
                    _runActiveDir = Vector2Int.zero;
                    _runLatchReleaseAt = -1f;
                }
            }
        }
        else if (_runLatchWhileHeld && _runActiveDir != Vector2Int.zero && holdDir != _runActiveDir)
        {
            if (!keepRunOnDirectionChange)
            {
                _runLatchWhileHeld = false;
                _runActiveDir = Vector2Int.zero;
                _runLatchReleaseAt = -1f;
            }
            else
            {
                _runActiveDir = holdDir;
            }
        }

        bool shiftRun = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        bool isRunning = isMoving && (shiftRun || _runLatchWhileHeld);

        bool canMoveThisFrame = true;
        // Movement
        if (isMoving)
        {
            Vector3 move = new Vector3(input.x, 0f, input.y);
            if (move.sqrMagnitude > 1f) move.Normalize();

            if (cameraTransform != null)
            {
                Vector3 forward = cameraTransform.forward; forward.y = 0f; forward.Normalize();
                Vector3 right = cameraTransform.right; right.y = 0f; right.Normalize();
                move = right * move.x + forward * move.z;
            }

            float staminaAccumulatorBeforeMove = _moveStaminaAccumulator;
            canMoveThisFrame = TryConsumeMovementStamina(Time.deltaTime, isRunning);
            if (!canMoveThisFrame && isRunning)
            {
                _moveStaminaAccumulator = staminaAccumulatorBeforeMove;
                _runLatchWhileHeld = false;
                _runActiveDir = Vector2Int.zero;
                _runLatchReleaseAt = -1f;
                isRunning = false;
                canMoveThisFrame = TryConsumeMovementStamina(Time.deltaTime, false);
            }

            if (canMoveThisFrame)
            {
                float globalMult = Managers.GameManager.GlobalSpeedMultiplier;
                float speed = (isRunning ? runSpeed : moveSpeed) * globalMult;
                Vector3 appliedMove = MoveWithMapCollision(move * (speed * Time.deltaTime));
                if (new Vector2(appliedMove.x, appliedMove.z).sqrMagnitude <= 0.000001f)
                    isMoving = false;

                if (move.sqrMagnitude > 0.0001f)
                {
                    Quaternion target = Quaternion.LookRotation(move, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, target, rotateSpeed * Time.deltaTime);
                }
            }
            else
            {
                isMoving = false;
                isRunning = false;
            }
        }

        if (!chargeHitReactionActive)
            ApplyProceduralAttackMotion();
        ApplyChargeHitKnockback();
        SnapToWalkableSurfaceIfNeeded();
        chargeHitReactionActive = IsChargeHitReactionActive();

        // Animator
        if (animator != null)
        {
            animator.applyRootMotion = false;

            // Stop transition rule:
            // - walk -> stop: keep current pose
            // - run  -> stop: reset to Idle start pose
            bool justStopped = _wasMoving && !isMoving;
            if (!chargeHitReactionActive && justStopped && _wasRunning && snapToWalkPoseWhenStopFromRun && HasState(animator, 0, idleStateName))
                animator.Play(idleStateName, 0, 0f);

            int attackLayer = GetLayerIndex(animator, "AttackUpper");

            // Fire attack trigger (primary path)
            if (routeAttackToAnimatorThisFrame)
            {
                StartAnimatorRoutedAttack(attackLayer);
                AttackDebugLog(
                    "Attack routed to animator state " +
                    $"layer={attackLayer} {BuildAttackRuntimeSnapshot()}");
            }

            // Keep attack animation playing fully even when locomotion is stopped.
            int attackQueryLayer = attackLayer >= 0 ? attackLayer : 0;
            bool hasAttackQueryLayer = attackQueryLayer >= 0 && attackQueryLayer < animator.layerCount;
            bool isAttackStateActive = hasAttackQueryLayer && IsStateActive(animator, attackQueryLayer, attackStateName);
            bool attackJustFinished = _wasAttackStateActive && !isAttackStateActive;
            bool isAttackTransitioning = hasAttackQueryLayer && animator.IsInTransition(attackQueryLayer);
            bool isDirectAttackActive = IsDirectAttackPlaying();

            if (_attackInputLocked && (isAttackStateActive || isAttackTransitioning || isDirectAttackActive))
                _attackStateSeenForCurrentLock = true;

            if (_attackInputLocked && _attackStateSeenForCurrentLock && attackJustFinished && !isDirectAttackActive)
            {
                AttackDebugLog("Attack lock released after state finished " + BuildAttackRuntimeSnapshot());
                _attackInputLocked = false;
                _attackStateSeenForCurrentLock = false;
            }
            else if (_attackInputLocked &&
                     !_attackStateSeenForCurrentLock &&
                     Time.time >= _attackLockMinUntil &&
                     !isAttackStateActive &&
                     !isAttackTransitioning &&
                     !isDirectAttackActive)
            {
                AttackDebugWarning("Attack lock released without ever observing the expected attack state " + BuildAttackRuntimeSnapshot());
                _attackInputLocked = false;
            }
            else if (_attackInputLocked && _attackStateSeenForCurrentLock && !isDirectAttackActive && !isAttackStateActive && !isAttackTransitioning)
            {
                AttackDebugLog("Attack lock released after transition cleared " + BuildAttackRuntimeSnapshot());
                _attackInputLocked = false;
                _attackStateSeenForCurrentLock = false;
            }

            if (!_attackInputLocked && !isDirectAttackActive && !isAttackStateActive && !isAttackTransitioning)
                ClearAttackContext();

            // Enable overlay layer only while attack is active/transitioning.
            if (attackLayer >= 0)
            {
                bool attackLayerActive =
                    routeAttackToAnimatorThisFrame ||
                    _attackTriggerPending ||
                    (_attackInputLocked && !isDirectAttackActive) ||
                    isAttackStateActive ||
                    animator.IsInTransition(attackLayer);
                animator.SetLayerWeight(attackLayer, attackLayerActive ? 1f : 0f);
            }

            // After attack ends, return to initial Idle pose when standing still.
            if (snapToWalkPoseWhenStopFromRun &&
                (attackJustFinished || (_wasAttackStateActive && !isDirectAttackActive && !isAttackStateActive)) &&
                !isMoving &&
                HasState(animator, 0, idleStateName))
                animator.Play(idleStateName, 0, 0f);

            if (!isMoving &&
                !routeAttackToAnimatorThisFrame &&
                !_attackInputLocked &&
                !_attackTriggerPending &&
                !isAttackStateActive &&
                !isAttackTransitioning &&
                !isDirectAttackActive &&
                !chargeHitReactionActive &&
                !freezePoseOnStop)
            {
                SampleStationaryIdlePose();
            }

            // Stop animation playback when there's no input and no active attack playback.
            bool shouldFreezeAnim =
                freezePoseOnStop &&
                !isMoving &&
                Time.time >= _animUnfreezeUntil &&
                !isAttackStateActive &&
                !isDirectAttackActive &&
                !chargeHitReactionActive;
            if (shouldFreezeAnim)
            {
                animator.speed = 0f;
            }
            else
            {
                bool attackPlaybackActive = routeAttackToAnimatorThisFrame || startDirectAttackThisFrame || isAttackStateActive || isAttackTransitioning || isDirectAttackActive;
                animator.speed = chargeHitReactionActive ? 1f : attackPlaybackActive ? GetEffectiveAttackAnimationSpeed() : 1f;
            }
            LogAttackRuntimeStateIfNeeded(attackLayer, isAttackStateActive, isAttackTransitioning, isDirectAttackActive);
            _wasAttackStateActive = isAttackStateActive || isDirectAttackActive;

            // Update locomotion params (if they exist)
            bool holdLocomotionStateWhileStopped =
                freezePoseOnStop &&
                !isMoving &&
                !routeAttackToAnimatorThisFrame &&
                !_attackInputLocked &&
                !_attackTriggerPending &&
                !isAttackStateActive &&
                !isAttackTransitioning &&
                !isDirectAttackActive &&
                !chargeHitReactionActive;
            if (!holdLocomotionStateWhileStopped)
            {
                if (HasParameter(animator, "IsWalking", AnimatorControllerParameterType.Bool))
                    animator.SetBool("IsWalking", isMoving && !isRunning);
                if (HasParameter(animator, "IsRunning", AnimatorControllerParameterType.Bool))
                    animator.SetBool("IsRunning", isRunning);
            }

            RestartLocomotionStateIfNeeded(isMoving, isRunning);
        }

        _wasMoving = isMoving;
        _wasRunning = isRunning;
        _authoritativePosition = transform.position;
        _authoritativeRotation = transform.rotation;
        RecordCloneReplayFrame(false);
    }

    void LateUpdate()
    {
        TryBindAnimator(false);
        if (_isDead)
        {
            UpdateProceduralDeathFall();
            return;
        }

        if (!lockAnimatedModelRoot || _animatedRoot == null)
            return;

        Vector3 p = _animatedRoot.localPosition;
        bool changed = false;

        if (lockAnimatedModelRootXZOnly)
        {
            if (Mathf.Abs(p.x - _animatedRootLocalPos.x) > modelRootLockTolerance)
            {
                p.x = _animatedRootLocalPos.x;
                changed = true;
            }

            if (Mathf.Abs(p.z - _animatedRootLocalPos.z) > modelRootLockTolerance)
            {
                p.z = _animatedRootLocalPos.z;
                changed = true;
            }
        }
        else
        {
            if ((p - _animatedRootLocalPos).sqrMagnitude > modelRootLockTolerance * modelRootLockTolerance)
            {
                p = _animatedRootLocalPos;
                changed = true;
            }
        }

        if (changed)
        {
            _animatedRoot.localPosition = p;
            _animatedRootLocalPos = p;
        }

        KeepAnimatedModelAboveControllerGroundIfNeeded();

        if (lockDriftBoneXZ && _driftBone == null && autoDetectDriftBone && !_driftDetectDone)
            TryAutoDetectDriftBone();

        if (lockDriftBoneXZ && _driftBone != null)
        {
            Vector3 dp = _driftBone.localPosition;
            bool driftChanged = false;

            if (Mathf.Abs(dp.x - _driftBoneLocalPos.x) > modelRootLockTolerance)
            {
                dp.x = _driftBoneLocalPos.x;
                driftChanged = true;
            }

            if (Mathf.Abs(dp.z - _driftBoneLocalPos.z) > modelRootLockTolerance)
            {
                dp.z = _driftBoneLocalPos.z;
                driftChanged = true;
            }

            if (driftChanged)
                _driftBone.localPosition = dp;

            if (compensateDriftBoneWorldOffset)
            {
                // Legacy world-space guard. Some imported locomotion clips animate hips
                // travel, and subtracting that from the model root can accumulate slide.
                Vector3 curLocal = transform.InverseTransformPoint(_driftBone.position);
                float lx = curLocal.x - _driftBonePlayerLocalPos.x;
                float lz = curLocal.z - _driftBonePlayerLocalPos.z;
                if (Mathf.Abs(lx) > modelRootLockTolerance || Mathf.Abs(lz) > modelRootLockTolerance)
                {
                    Vector3 worldDelta = transform.TransformVector(new Vector3(lx, 0f, lz));
                    _animatedRoot.position -= worldDelta;
                }
            }
        }

        if (lockPlayerTransformToController)
        {
            transform.SetPositionAndRotation(_authoritativePosition, _authoritativeRotation);
        }
    }

    private void KeepAnimatedModelAboveControllerGroundIfNeeded()
    {
        if (!keepAnimatedModelAboveControllerGround || _animatedRoot == null)
            return;
        if (_isDead || IsProceduralJumpMotionActive())
            return;
        if (!TryGetAnimatedModelBounds(_animatedRoot, out Bounds bounds))
            return;

        float offsetY = transform.position.y - bounds.min.y;
        if (!float.IsFinite(offsetY) || Mathf.Abs(offsetY) <= Mathf.Max(0f, modelGroundSnapTolerance))
            return;

        Vector3 worldDelta = Vector3.up * offsetY;
        Vector3 localDelta = _animatedRoot.parent != null
            ? _animatedRoot.parent.InverseTransformVector(worldDelta)
            : worldDelta;

        _animatedRoot.localPosition += localDelta;
        _animatedRootLocalPos = _animatedRoot.localPosition;
    }

    private static bool TryGetAnimatedModelBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        if (root == null)
            return false;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        bool initialized = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled)
                continue;

            if (!initialized)
            {
                bounds = renderer.bounds;
                initialized = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return initialized;
    }

    public void RefreshAnimatorBinding()
    {
        StopDirectAttackPlayback();
        animator = null;
        _animatedRoot = null;
        _driftBone = null;
        _bindCooldownFrames = 0;
        _attackOverrideController = null;
        _baseRuntimeAnimatorController = null;
        _defaultAttackStateClip = null;
        _defaultWalkStateClip = null;
        _lastAppliedOverrideClip = null;
        _lastAppliedWalkOverrideSourceClip = null;
        _lastAppliedWalkOverrideClip = null;
        _attackTriggerPending = false;
        _attackPendingWaitLogged = false;
        _attackTriggerPendingForClip = null;
        _attackTriggerPendingEntryId = string.Empty;
        TryBindAnimator(true);
    }

    private void TryBindAnimator(bool force)
    {
        if (!force)
        {
            if (_bindCooldownFrames > 0)
            {
                _bindCooldownFrames--;
                return;
            }
            _bindCooldownFrames = 15;
        }

        Animator found = GetComponentInChildren<Animator>(true);
        if (found == null)
        {
            if (!_warnedNoAnimator)
            {
                Debug.LogWarning("[PlayerMovement] Animator not found under Player. Waiting for runtime load.");
                _warnedNoAnimator = true;
            }
            return;
        }

        if (animator == found && _animatedRoot == found.transform)
            return;

        animator = found;
        animator.applyRootMotion = false;
        _initialAnimatorPoseSampled = false;
        _warnedNoAnimator = false;
        ResolveCombatLoadoutRuntime();
        EnsureAttackOverrideController();
        ApplyStageWalkClipOverride(_currentStageIsVillage || IsVillageStage());

        // Clear any stale triggers on (re)bind.
        if (HasParameter(animator, attackTriggerName, AnimatorControllerParameterType.Trigger))
            animator.ResetTrigger(attackTriggerName);

        SampleInitialAnimatorPose();

        _animatedRoot = animator.transform;
        _animatedRootLocalPos = _animatedRoot.localPosition;
        KeepAnimatedModelAboveControllerGroundIfNeeded();
        _animatedRootLocalPos = _animatedRoot.localPosition;

        _driftBone = null;
        _driftDetectDone = false;
        _driftDetectFrames = 0;
        BuildDriftCandidates();

        if (!lockDriftBoneXZ)
            return;

        if (animator.isHuman)
            _driftBone = animator.GetBoneTransform(HumanBodyBones.Hips);

        if (_driftBone == null && !string.IsNullOrEmpty(driftBoneNameHint))
            _driftBone = FindChildByNameContains(_animatedRoot, driftBoneNameHint);
        if (_driftBone == null)
            _driftBone = FindChildByNameContains(_animatedRoot, "hips");
        if (_driftBone == null)
            _driftBone = FindChildByNameContains(_animatedRoot, "pelvis");
        if (_driftBone == null)
            _driftBone = FindChildByNameContains(_animatedRoot, "armature");
        if (_driftBone == null)
            _driftBone = FindChildByNameContains(_animatedRoot, "root");

        if (_driftBone != null)
        {
            _driftBoneLocalPos = _driftBone.localPosition;
            _driftBonePlayerLocalPos = transform.InverseTransformPoint(_driftBone.position);
            _driftDetectDone = true;
            Debug.Log("[PlayerMovement] Bound animator '" + animator.name + "', drift bone='" + _driftBone.name + "'");
        }
        else
        {
            Debug.LogWarning("[PlayerMovement] Drift bone not resolved on bind. Runtime auto-detect will be used.");
        }
    }

    private void SampleInitialAnimatorPose()
    {
        if (_initialAnimatorPoseSampled || animator == null)
            return;

        int attackLayer = GetLayerIndex(animator, "AttackUpper");
        if (attackLayer >= 0)
            animator.SetLayerWeight(attackLayer, 0f);

        string initialState = string.Empty;
        if (!string.IsNullOrWhiteSpace(idleStateName) && HasState(animator, 0, idleStateName))
            initialState = idleStateName;
        else if (!string.IsNullOrWhiteSpace(walkStateName) && HasState(animator, 0, walkStateName))
            initialState = walkStateName;

        if (!string.IsNullOrEmpty(initialState))
        {
            animator.speed = 1f;
            float normalizedTime = string.Equals(initialState, idleStateName, StringComparison.Ordinal)
                ? Mathf.Clamp01(idlePoseNormalizedTime)
                : 0f;
            animator.Play(GetStateFullPath(animator, 0, initialState), 0, normalizedTime);
            animator.Update(0f);
        }

        _initialAnimatorPoseSampled = true;
    }

    private void SampleStationaryIdlePose()
    {
        if (animator == null || string.IsNullOrWhiteSpace(idleStateName) || !HasState(animator, 0, idleStateName))
            return;

        if (IsStateActive(animator, 0, idleStateName) && !animator.IsInTransition(0))
            return;

        animator.Play(GetStateFullPath(animator, 0, idleStateName), 0, Mathf.Clamp01(idlePoseNormalizedTime));
        animator.Update(0f);
    }

    private void BindHealthDeathEvent()
    {
        bool wantsDamageEvents = enableChargeHitReaction || interruptJumpAttackWhenDamaged;
        bool wantsDeathEvents = playDeathAnimationOnHealthDeath;
        if (!wantsDamageEvents && !wantsDeathEvents)
            return;

        if (health == null)
            health = GetComponent<Health>();
        if (health == null || _boundHealth == health)
            return;

        if (_boundHealth != null)
        {
            _boundHealth.OnDamageTakenDetailed -= HandleHealthDamageTakenDetailed;
            _boundHealth.OnDeath -= HandleHealthDeath;
        }

        _boundHealth = health;
        _boundHealth.OnDamageTakenDetailed += HandleHealthDamageTakenDetailed;
        if (wantsDeathEvents)
        {
            _boundHealth.DeactivateGameObjectOnDeath = false;
            _boundHealth.OnDeath += HandleHealthDeath;
            _isDead = _boundHealth.IsDead;
            _deathStateStarted = false;
            if (!_isDead)
                _deathFallPrepared = false;
        }
    }

    private void HandleHealthDamageTakenDetailed(int currentHealth, DamageLogContext context)
    {
        if (_isDead)
            return;

        if (context != null && context.IsChargeHit)
        {
            HandleChargeHitReaction(context);
            return;
        }

        if (!interruptJumpAttackWhenDamaged)
            return;
        if (!IsProceduralJumpMotionActive())
            return;

        InterruptProceduralJumpAttack();
    }

    private void HandleChargeHitReaction(DamageLogContext context)
    {
        if (!enableChargeHitReaction || ShouldIgnoreChargeHitReaction(context))
            return;

        CancelCurrentActionForChargeHit(context != null && context.forceVictimGrounded);

        Vector3 knockbackDirection = ResolveChargeHitDirection(context);
        float distance = context != null && context.hitReactionDistance > 0f
            ? context.hitReactionDistance
            : chargeHitKnockbackDistance;
        float duration = context != null && context.hitReactionDuration > 0f
            ? context.hitReactionDuration
            : chargeHitKnockbackDuration;

        StartChargeHitKnockback(knockbackDirection, distance, duration);
        PlayChargeHitReactionAnimation(duration);
    }

    private bool ShouldIgnoreChargeHitReaction(DamageLogContext context)
    {
        if (context == null || !context.IsChargeHit)
            return true;

        string activeEntryId = NormalizeAttackEntryId(_activeAttackEntryId);
        if (string.IsNullOrWhiteSpace(activeEntryId))
            return false;

        if (MatchesChargeHitResistKeyword(activeEntryId))
            return true;

        PlayerBaseActionDefinition baseAction = ResolveAssignedBaseAction(activeEntryId);
        if (MatchesChargeHitResistKeyword(baseAction != null ? baseAction.actionId : string.Empty) ||
            MatchesChargeHitResistKeyword(baseAction != null ? baseAction.displayName : string.Empty))
            return true;

        PlayerSkillDefinition formSkill = ResolveAssignedSkill(activeEntryId);
        if (SkillMatchesChargeHitResist(formSkill))
            return true;

        PlayerSkillDefinition bonusSkill = ResolveAssignedBonusSkill(activeEntryId);
        if (SkillMatchesChargeHitResist(bonusSkill))
            return true;

        PlayerSkillCombinationDefinition combination = ResolveAssignedCombination(activeEntryId);
        return MatchesChargeHitResistKeyword(combination != null ? combination.combinationId : string.Empty) ||
               MatchesChargeHitResistKeyword(combination != null ? combination.displayName : string.Empty) ||
               MatchesChargeHitResistKeyword(combination != null ? combination.resultDescription : string.Empty);
    }

    private bool SkillMatchesChargeHitResist(PlayerSkillDefinition skill)
    {
        if (skill == null)
            return false;

        return MatchesChargeHitResistKeyword(skill.skillId) ||
               MatchesChargeHitResistKeyword(skill.displayName) ||
               MatchesChargeHitResistKeyword(skill.activationCondition) ||
               MatchesChargeHitResistKeyword(skill.combinationEffectDescription);
    }

    private bool MatchesChargeHitResistKeyword(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || chargeHitResistSkillKeywords == null)
            return false;

        for (int i = 0; i < chargeHitResistSkillKeywords.Length; i++)
        {
            string keyword = chargeHitResistSkillKeywords[i];
            if (string.IsNullOrWhiteSpace(keyword))
                continue;
            if (value.IndexOf(keyword.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return false;
    }

    private Vector3 ResolveChargeHitDirection(DamageLogContext context)
    {
        Vector3 direction = context != null ? context.hitDirection : Vector3.zero;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f)
            direction = -transform.forward;
        direction.y = 0f;
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.back;
    }

    private void CancelCurrentActionForChargeHit(bool forceGrounded)
    {
        ClearBufferedAttack();
        _attackTriggerPending = false;
        _attackPendingWaitLogged = false;
        _attackTriggerPendingForClip = null;
        _attackTriggerPendingEntryId = string.Empty;
        _attackInputLocked = false;
        _attackStateSeenForCurrentLock = false;
        _attackLockMinUntil = -1f;
        _runLatchWhileHeld = false;
        _runPrimedDir = Vector2Int.zero;
        _runActiveDir = Vector2Int.zero;
        _runLatchReleaseAt = -1f;

        if (_activeAttackMotionType == PlayerBaseAttackType.Jump)
            InterruptProceduralJumpAttack();
        else if (forceGrounded)
            SnapToCurrentWalkableSurfaceIgnoringDistance();

        StopDirectAttackPlayback();
        ClearAttackContext();

        if (animator == null)
            return;

        if (HasParameter(animator, attackTriggerName, AnimatorControllerParameterType.Trigger))
            animator.ResetTrigger(attackTriggerName);

        int attackLayer = GetLayerIndex(animator, "AttackUpper");
        if (attackLayer >= 0)
            animator.SetLayerWeight(attackLayer, 0f);
    }

    private void StartChargeHitKnockback(Vector3 direction, float distance, float duration)
    {
        _chargeHitKnockbackDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : -transform.forward;
        _chargeHitKnockbackDirection.y = 0f;
        if (_chargeHitKnockbackDirection.sqrMagnitude <= 0.0001f)
            _chargeHitKnockbackDirection = Vector3.back;
        _chargeHitKnockbackDirection.Normalize();

        _chargeHitKnockbackRemainingDistance = Mathf.Max(0f, distance);
        _chargeHitKnockbackEndTime = Time.time + Mathf.Max(0.05f, duration);
        _chargeHitReactionUntil = Mathf.Max(
            _chargeHitReactionUntil,
            Time.time + Mathf.Max(chargeHitReactionLockSeconds, duration));
    }

    private void PlayChargeHitReactionAnimation(float fallbackDuration)
    {
        AnimationClip clip = ResolveChargeHitReactionClip();
        float lockSeconds = Mathf.Max(chargeHitReactionLockSeconds, fallbackDuration);

        if (animator != null)
        {
            animator.speed = 1f;
            if (!string.IsNullOrWhiteSpace(chargeHitReactionStateName) && HasState(animator, 0, chargeHitReactionStateName))
            {
                animator.Play(GetStateFullPath(animator, 0, chargeHitReactionStateName), 0, 0f);
                lockSeconds = Mathf.Max(lockSeconds, clip != null ? clip.length : 0f);
                _chargeHitReactionUntil = Mathf.Max(_chargeHitReactionUntil, Time.time + lockSeconds);
                return;
            }
        }

        if (clip == null)
            return;

        StartDirectAttackPlayback(clip, 1f, true);
        _chargeHitReactionUntil = Mathf.Max(_chargeHitReactionUntil, Time.time + Mathf.Max(lockSeconds, clip.length));
    }

    private AnimationClip ResolveChargeHitReactionClip()
    {
        if (chargeHitReactionClip != null)
            return chargeHitReactionClip;

        ResolveCombatLoadoutRuntime();
        if (combatLoadoutRuntime != null && combatLoadoutRuntime.ChargeHitClip != null)
            return combatLoadoutRuntime.ChargeHitClip;

        if (playerDefinitionRuntime != null && playerDefinitionRuntime.Definition != null)
            return playerDefinitionRuntime.Definition.ResolveAnimationClip(PlayerDefinition.AnimationChargeHit, playerDefinitionRuntime.EffectiveModelId);

        return null;
    }

    private bool IsChargeHitReactionActive()
    {
        return Time.time < _chargeHitReactionUntil ||
               _chargeHitKnockbackRemainingDistance > 0.001f ||
               (_directPlaybackIsChargeHitReaction && IsDirectAttackPlaying());
    }

    private void ApplyChargeHitKnockback()
    {
        if (_chargeHitKnockbackRemainingDistance <= 0.001f)
            return;

        float secondsLeft = Mathf.Max(0.001f, _chargeHitKnockbackEndTime - Time.time);
        float step = Mathf.Min(_chargeHitKnockbackRemainingDistance, (_chargeHitKnockbackRemainingDistance / secondsLeft) * Time.deltaTime);
        if (!float.IsFinite(step) || step <= 0.0001f)
        {
            _chargeHitKnockbackRemainingDistance = 0f;
            return;
        }

        Vector3 before = transform.position;
        Vector3 applied = MoveWithMapCollision(_chargeHitKnockbackDirection * step);
        Vector3 planarApplied = applied;
        planarApplied.y = 0f;
        _chargeHitKnockbackRemainingDistance = Mathf.Max(0f, _chargeHitKnockbackRemainingDistance - planarApplied.magnitude);

        if (planarApplied.sqrMagnitude <= 0.000001f || Time.time >= _chargeHitKnockbackEndTime)
            _chargeHitKnockbackRemainingDistance = 0f;

        if ((transform.position - before).sqrMagnitude > 0.000001f)
            _authoritativePosition = transform.position;
    }

    private void ClearChargeHitReactionState()
    {
        _chargeHitReactionUntil = -1f;
        _chargeHitKnockbackDirection = Vector3.zero;
        _chargeHitKnockbackRemainingDistance = 0f;
        _chargeHitKnockbackEndTime = -1f;
    }

    private void HandleHealthDeath()
    {
        if (_isDead)
            return;

        InterruptProceduralJumpAttack();
        ClearChargeHitReactionState();
        _isDead = true;
        _deathStateStarted = false;
        _attackInputLocked = false;
        _attackTriggerPending = false;
        _bufferedAttackQueued = false;
        _runLatchWhileHeld = false;
        _runPrimedDir = Vector2Int.zero;
        _runActiveDir = Vector2Int.zero;

        StopDirectAttackPlayback();
        ClearAttackContext();

        if (cc != null)
            cc.enabled = false;

        PlayDeathAnimation();
        PrepareProceduralDeathFall();

        if (deactivateAfterDeathAnimation && deactivateAfterDeathAnimationDelay > 0f)
            Invoke(nameof(DeactivateAfterDeathAnimation), deactivateAfterDeathAnimationDelay);
    }

    private void UpdateDeathAnimationState()
    {
        if (animator == null)
            return;

        animator.applyRootMotion = false;
        animator.speed = 1f;
        PlayDeathAnimation();
        UpdateProceduralDeathFall();
    }

    private void PlayDeathAnimation()
    {
        if (animator == null)
            TryBindAnimator(true);
        if (animator == null)
            return;

        int attackLayer = GetLayerIndex(animator, "AttackUpper");
        if (attackLayer >= 0)
            animator.SetLayerWeight(attackLayer, 0f);

        if (!string.IsNullOrWhiteSpace(deathBoolParameter) &&
            HasParameter(animator, deathBoolParameter, AnimatorControllerParameterType.Bool))
        {
            animator.SetBool(deathBoolParameter, true);
        }

        if (!_deathStateStarted &&
            !string.IsNullOrWhiteSpace(deathStateName) &&
            HasState(animator, 0, deathStateName))
        {
            animator.Play(GetStateFullPath(animator, 0, deathStateName), 0, 0f);
            _deathStateStarted = true;
        }
    }

    private void DeactivateAfterDeathAnimation()
    {
        gameObject.SetActive(false);
    }

    private void PrepareProceduralDeathFall()
    {
        if (!applyProceduralDeathFall)
            return;

        if (_deathFallPrepared)
            return;

        _deathVisualRoot = _animatedRoot != null ? _animatedRoot : (animator != null ? animator.transform : null);
        if (_deathVisualRoot == null)
            return;

        _deathStartLocalRotation = _deathVisualRoot.localRotation;
        _deathTargetLocalRotation = _deathStartLocalRotation * Quaternion.Euler(proceduralDeathFallEulerOffset);
        _deathStartLocalPosition = _deathVisualRoot.localPosition;
        _deathTargetLocalPosition = _deathStartLocalPosition + Vector3.down * proceduralDeathSinkDistance;
        _deathFallElapsed = 0f;
        _deathFallPrepared = true;
    }

    private void UpdateProceduralDeathFall()
    {
        if (!applyProceduralDeathFall || !_deathFallPrepared || _deathVisualRoot == null)
            return;

        _deathFallElapsed += Time.deltaTime;
        float duration = Mathf.Max(0.05f, proceduralDeathFallDuration);
        float t = Mathf.Clamp01(_deathFallElapsed / duration);
        float eased = 1f - Mathf.Pow(1f - t, 3f);
        _deathVisualRoot.localRotation = Quaternion.Slerp(_deathStartLocalRotation, _deathTargetLocalRotation, eased);
        _deathVisualRoot.localPosition = Vector3.Lerp(_deathStartLocalPosition, _deathTargetLocalPosition, eased);
    }

    private void BuildDriftCandidates()
    {
        if (_animatedRoot == null) return;

        var nodes = new System.Collections.Generic.List<Transform>(128);
        var positions = new System.Collections.Generic.List<Vector3>(128);
        var depths = new System.Collections.Generic.List<int>(128);

        var stack = new System.Collections.Generic.Stack<Transform>();
        stack.Push(_animatedRoot);

        while (stack.Count > 0)
        {
            var t = stack.Pop();
            for (int i = 0; i < t.childCount; i++)
                stack.Push(t.GetChild(i));

            if (t == _animatedRoot || t.childCount == 0)
                continue;

            nodes.Add(t);
            positions.Add(t.localPosition);
            depths.Add(GetDepthFrom(_animatedRoot, t));
        }

        _driftCandidates = nodes.ToArray();
        _driftCandidatesLocalPos = positions.ToArray();
        _driftCandidateDepth = depths.ToArray();
    }

    private void TryAutoDetectDriftBone()
    {
        _driftDetectFrames++;
        if (_driftDetectFrames > 240)
        {
            _driftDetectDone = true;
            return;
        }

        if (_driftCandidates == null || _driftCandidates.Length == 0) return;

        int bestIndex = -1;
        int bestDepth = int.MaxValue;
        float bestDelta = 0f;

        for (int i = 0; i < _driftCandidates.Length; i++)
        {
            var t = _driftCandidates[i];
            if (t == null) continue;

            Vector3 init = _driftCandidatesLocalPos[i];
            Vector3 cur = t.localPosition;
            float delta = Mathf.Abs(cur.x - init.x) + Mathf.Abs(cur.z - init.z);
            if (delta < autoDetectDriftThreshold) continue;

            int depth = _driftCandidateDepth[i];
            if (depth < bestDepth || (depth == bestDepth && delta > bestDelta))
            {
                bestIndex = i;
                bestDepth = depth;
                bestDelta = delta;
            }
        }

        if (bestIndex < 0) return;

        _driftBone = _driftCandidates[bestIndex];
        _driftBoneLocalPos = _driftCandidatesLocalPos[bestIndex];
        _driftBonePlayerLocalPos = transform.InverseTransformPoint(_driftBone.position);
        _driftDetectDone = true;
        Debug.Log("[PlayerMovement] Auto-selected drift bone: " + _driftBone.name + " (depth=" + bestDepth + ", delta=" + bestDelta.ToString("F4") + ")");
    }

    private static Transform FindChildByNameContains(Transform root, string needle)
    {
        if (root == null) return null;
        if (string.IsNullOrEmpty(needle)) return null;
        string needleLower = needle.ToLowerInvariant();
        var stack = new System.Collections.Generic.Stack<Transform>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var t = stack.Pop();
            if (t.name != null && t.name.ToLowerInvariant().Contains(needleLower)) return t;
            for (int i = 0; i < t.childCount; i++) stack.Push(t.GetChild(i));
        }
        return null;
    }

    private static int GetDepthFrom(Transform ancestor, Transform node)
    {
        int d = 0;
        Transform p = node;
        while (p != null && p != ancestor)
        {
            d++;
            p = p.parent;
        }
        return d;
    }

    private void AttackDebugLog(string message)
    {
        if (!enableAttackDebugLogs)
            return;

        Debug.Log($"[PlayerMovement][AttackDebug] {message}", this);
    }

    private void AttackDebugWarning(string message)
    {
        if (!enableAttackDebugLogs)
            return;

        Debug.LogWarning($"[PlayerMovement][AttackDebug] {message}", this);
    }

    private string BuildAttackRuntimeSnapshot()
    {
        if (animator == null)
            return "animator=<null>";

        int attackLayer = GetLayerIndex(animator, "AttackUpper");
        float weight = attackLayer >= 0 ? animator.GetLayerWeight(attackLayer) : -1f;
        bool inTransition = attackLayer >= 0 && animator.IsInTransition(attackLayer);
        AnimatorStateInfo current = attackLayer >= 0 ? animator.GetCurrentAnimatorStateInfo(attackLayer) : default;
        AnimatorStateInfo next = inTransition ? animator.GetNextAnimatorStateInfo(attackLayer) : default;

        return
            $"animator='{animator.name}' speed={animator.speed:F2} " +
            $"attackLayer={attackLayer} weight={weight:F2} inTransition={inTransition} " +
            $"current={DescribeStateInfo(current)} currentClip='{DescribeClipOnLayer(attackLayer, false)}' " +
            $"next={DescribeStateInfo(next)} nextClip='{DescribeClipOnLayer(attackLayer, true)}'";
    }

    private void LogAttackRuntimeStateIfNeeded(int attackLayer, bool isAttackStateActive, bool isAttackTransitioning, bool isDirectAttackActive)
    {
        if (!enableAttackDebugLogs || animator == null || attackLayer < 0 || attackLayer >= animator.layerCount)
            return;

        bool shouldObserve =
            _attackTriggerPending ||
            _attackInputLocked ||
            isAttackStateActive ||
            isAttackTransitioning ||
            isDirectAttackActive ||
            _wasAttackStateActive;

        if (!shouldObserve)
        {
            _lastLoggedAttackCurrentHash = int.MinValue;
            _lastLoggedAttackNextHash = int.MinValue;
            _lastLoggedAttackLayerWeight = -999f;
            _lastLoggedAttackTransition = false;
            _nextAttackDebugPollAt = -1f;
            return;
        }

        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(attackLayer);
        AnimatorStateInfo next = animator.IsInTransition(attackLayer) ? animator.GetNextAnimatorStateInfo(attackLayer) : default;
        float weight = animator.GetLayerWeight(attackLayer);

        bool changed =
            current.fullPathHash != _lastLoggedAttackCurrentHash ||
            next.fullPathHash != _lastLoggedAttackNextHash ||
            Mathf.Abs(weight - _lastLoggedAttackLayerWeight) > 0.001f ||
            isAttackTransitioning != _lastLoggedAttackTransition ||
            _nextAttackDebugPollAt < 0f ||
            Time.time >= _nextAttackDebugPollAt;

        if (!changed)
            return;

        _lastLoggedAttackCurrentHash = current.fullPathHash;
        _lastLoggedAttackNextHash = next.fullPathHash;
        _lastLoggedAttackLayerWeight = weight;
        _lastLoggedAttackTransition = isAttackTransitioning;
        _nextAttackDebugPollAt = Time.time + Mathf.Max(0.05f, attackDebugPollInterval);

        AttackDebugLog(
            "Runtime state " +
            $"locked={_attackInputLocked} seenState={_attackStateSeenForCurrentLock} pending={_attackTriggerPending} " +
            $"active={isAttackStateActive} transition={isAttackTransitioning} direct={isDirectAttackActive} " +
            $"{BuildAttackRuntimeSnapshot()}");
    }

    private static string DescribeStateInfo(AnimatorStateInfo stateInfo)
    {
        return $"short={stateInfo.shortNameHash} full={stateInfo.fullPathHash} norm={Mathf.Repeat(stateInfo.normalizedTime, 1f):F3} len={stateInfo.length:F3}";
    }

    private string DescribeClipOnLayer(int layer, bool next)
    {
        if (animator == null || layer < 0 || layer >= animator.layerCount)
            return "<none>";

        AnimatorClipInfo[] clips = next && animator.IsInTransition(layer)
            ? animator.GetNextAnimatorClipInfo(layer)
            : animator.GetCurrentAnimatorClipInfo(layer);

        if (clips == null || clips.Length == 0 || clips[0].clip == null)
            return "<none>";

        return clips[0].clip.name;
    }

    private static string DescribeClip(AnimationClip clip)
    {
        return clip == null ? "<null>" : $"'{clip.name}'({clip.length:F2}s)";
    }

    private string DescribeStamina()
    {
        return stamina == null ? "<null>" : $"{stamina.CurrentStamina}/{stamina.MaxStamina}";
    }

    private static bool HasParameter(Animator anim, string name, AnimatorControllerParameterType type)
    {
        if (anim == null) return false;
        foreach (var p in anim.parameters)
            if (p.name == name && p.type == type) return true;
        return false;
    }

    private static int GetLayerIndex(Animator anim, string layerName)
    {
        if (anim == null || string.IsNullOrEmpty(layerName)) return -1;
        for (int i = 0; i < anim.layerCount; i++)
        {
            if (anim.GetLayerName(i) == layerName) return i;
        }
        return -1;
    }

    private static bool HasState(Animator anim, int layer, string stateName)
    {
        if (anim == null || string.IsNullOrEmpty(stateName)) return false;
        if (layer < 0 || layer >= anim.layerCount) return false;
        string layerName = anim.GetLayerName(layer);
        int shortHash = Animator.StringToHash(stateName);
        int layerHash = Animator.StringToHash(layerName + "." + stateName);
        int nestedLayerHash = Animator.StringToHash(layerName + "." + layerName + "." + stateName);
        return anim.HasState(layer, shortHash) || anim.HasState(layer, layerHash) || anim.HasState(layer, nestedLayerHash);
    }

    private static bool IsStateActive(Animator anim, int layer, string stateName)
    {
        if (anim == null || string.IsNullOrEmpty(stateName)) return false;
        if (layer < 0 || layer >= anim.layerCount) return false;

        string layerName = anim.GetLayerName(layer);
        AnimatorStateInfo current = anim.GetCurrentAnimatorStateInfo(layer);
        if (MatchesStateName(current, layerName, stateName))
            return true;

        if (!anim.IsInTransition(layer)) return false;

        AnimatorStateInfo next = anim.GetNextAnimatorStateInfo(layer);
        return MatchesStateName(next, layerName, stateName);
    }

    private static bool MatchesStateName(AnimatorStateInfo stateInfo, string layerName, string stateName)
    {
        if (string.IsNullOrWhiteSpace(stateName))
            return false;

        if (stateInfo.IsName(stateName))
            return true;

        if (string.IsNullOrWhiteSpace(layerName))
            return false;

        if (stateInfo.IsName(layerName + "." + stateName))
            return true;

        return stateInfo.IsName(layerName + "." + layerName + "." + stateName);
    }

    private bool CanRouteAttackThroughAnimatorState()
    {
        if (animator == null)
            return false;

        if (HasParameter(animator, attackTriggerName, AnimatorControllerParameterType.Trigger))
            return true;

        if (!string.IsNullOrWhiteSpace(attackStateName))
        {
            int attackLayer = GetLayerIndex(animator, "AttackUpper");
            if (attackLayer >= 0 && HasState(animator, attackLayer, attackStateName))
                return true;
            if (HasState(animator, 0, attackStateName))
                return true;
        }

        return false;
    }

    private void StartAnimatorRoutedAttack(int attackLayer = -1)
    {
        if (animator == null)
            return;

        int resolvedAttackLayer = attackLayer >= 0 ? attackLayer : GetLayerIndex(animator, "AttackUpper");
        if (resolvedAttackLayer >= 0)
            animator.SetLayerWeight(resolvedAttackLayer, 1f);

        if (!string.IsNullOrWhiteSpace(attackStateName))
        {
            if (resolvedAttackLayer >= 0 && HasState(animator, resolvedAttackLayer, attackStateName))
            {
                animator.Play(GetStateFullPath(animator, resolvedAttackLayer, attackStateName), resolvedAttackLayer, 0f);
                return;
            }

            if (HasState(animator, 0, attackStateName))
            {
                animator.Play(GetStateFullPath(animator, 0, attackStateName), 0, 0f);
                return;
            }
        }

        if (HasParameter(animator, attackTriggerName, AnimatorControllerParameterType.Trigger))
        {
            animator.ResetTrigger(attackTriggerName);
            animator.SetTrigger(attackTriggerName);
        }
    }

    private static string GetStateFullPath(Animator anim, int layer, string stateName)
    {
        if (anim == null || layer < 0 || layer >= anim.layerCount || string.IsNullOrWhiteSpace(stateName))
            return stateName;

        string layerName = anim.GetLayerName(layer);
        string nestedPath = layerName + "." + layerName + "." + stateName;
        if (anim.HasState(layer, Animator.StringToHash(nestedPath)))
            return nestedPath;

        string scopedPath = layerName + "." + stateName;
        if (anim.HasState(layer, Animator.StringToHash(scopedPath)))
            return scopedPath;

        return stateName;
    }

    private void RestartLocomotionStateIfNeeded(bool isMoving, bool isRunning)
    {
        if (!restartLocomotionStateWhenClipEnds || animator == null || !isMoving)
            return;
        if (animator.speed <= 0f || animator.IsInTransition(0))
            return;

        string stateName = isRunning ? runStateName : walkStateName;
        if (string.IsNullOrWhiteSpace(stateName) || !IsStateActive(animator, 0, stateName))
            return;

        AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
        if (stateInfo.loop || IsCurrentLayerUsingLoopingClip(animator, 0))
            return;

        if (stateInfo.normalizedTime < locomotionLoopRestartNormalizedTime)
            return;

        float restartTime = Mathf.Repeat(stateInfo.normalizedTime, 1f);
        if (restartTime >= locomotionLoopRestartNormalizedTime)
            restartTime = 0f;

        animator.Play(GetStateFullPath(animator, 0, stateName), 0, restartTime);
    }

    private static bool IsCurrentLayerUsingLoopingClip(Animator anim, int layer)
    {
        if (anim == null || layer < 0 || layer >= anim.layerCount)
            return false;

        AnimatorClipInfo[] clipInfos = anim.GetCurrentAnimatorClipInfo(layer);
        for (int i = 0; i < clipInfos.Length; i++)
        {
            AnimationClip clip = clipInfos[i].clip;
            if (clip != null && clip.isLooping)
                return true;
        }

        return false;
    }

    private void ApplyStageWalkClipOverride(bool isVillageStage)
    {
        if (animator == null)
            return;

        EnsureAttackOverrideController();
        if (_attackOverrideController == null)
            return;

        AnimationClip source = ResolveDefaultWalkStateClip();
        if (source == null)
            return;

        AnimationClip target = ResolveWalkClipForStage(isVillageStage);
        if (target == null)
            target = source;

        if (_lastAppliedWalkOverrideSourceClip == source && _lastAppliedWalkOverrideClip == target)
            return;

        _attackOverrideController[source] = target;
        _lastAppliedWalkOverrideSourceClip = source;
        _lastAppliedWalkOverrideClip = target;
    }

    private AnimationClip ResolveWalkClipForStage(bool isVillageStage)
    {
        ResolveCombatLoadoutRuntime();

        if (isVillageStage)
        {
            AnimationClip villageWalk = combatLoadoutRuntime != null ? combatLoadoutRuntime.UnarmedWalkClip : null;
            if (villageWalk == null && playerDefinitionRuntime != null && playerDefinitionRuntime.Definition != null)
                villageWalk = playerDefinitionRuntime.Definition.UnarmedWalkClip;
            if (IsUsableLocomotionClip(villageWalk))
                return villageWalk;
        }

        AnimationClip normalWalk = combatLoadoutRuntime != null ? combatLoadoutRuntime.WalkClip : null;
        if (normalWalk == null && playerDefinitionRuntime != null && playerDefinitionRuntime.Definition != null)
            normalWalk = playerDefinitionRuntime.Definition.WalkClip;
        return normalWalk;
    }

    private static bool IsUsableLocomotionClip(AnimationClip clip)
    {
        if (clip == null || clip.empty || clip.length <= 0.05f)
            return false;

        return clip.isLooping;
    }

    private AnimationClip ResolveDefaultWalkStateClip()
    {
        if (_defaultWalkStateClip != null)
            return _defaultWalkStateClip;

        RuntimeAnimatorController controller = _baseRuntimeAnimatorController ?? (animator != null ? animator.runtimeAnimatorController : null);
        if (controller is AnimatorOverrideController existingOverride)
            controller = existingOverride.runtimeAnimatorController;

        _defaultWalkStateClip = FindControllerWalkClip(controller);
        return _defaultWalkStateClip;
    }

    private AnimationClip FindControllerWalkClip(RuntimeAnimatorController controller)
    {
        if (controller == null)
            return null;

        AnimationClip assignedWalk = combatLoadoutRuntime != null ? combatLoadoutRuntime.WalkClip : null;
        AnimationClip exactAssignedMatch = null;
        AnimationClip stateHintMatch = null;
        AnimationClip walkWordMatch = null;
        string stateHint = string.IsNullOrWhiteSpace(walkStateName) ? string.Empty : walkStateName.Trim().ToLowerInvariant();

        foreach (AnimationClip clip in controller.animationClips)
        {
            if (clip == null)
                continue;

            if (assignedWalk != null && clip == assignedWalk)
                exactAssignedMatch = clip;

            string clipName = clip.name != null ? clip.name.ToLowerInvariant() : string.Empty;
            if (stateHintMatch == null && !string.IsNullOrEmpty(stateHint) && clipName.Contains(stateHint))
                stateHintMatch = clip;
            if (walkWordMatch == null && clipName.Contains("walk"))
                walkWordMatch = clip;
        }

        return exactAssignedMatch ?? stateHintMatch ?? walkWordMatch;
    }

    public bool TryGetCurrentAttackTiming(out float normalized, out float activeStartNormalized, out float activeEndNormalized)
    {
        activeStartNormalized = _activeAttackNormalizedStart;
        activeEndNormalized = _activeAttackNormalizedEnd;

        if (_activeAttackMotionType == PlayerBaseAttackType.Jump &&
            TryGetProceduralAttackMotionNormalized(out normalized))
        {
            return true;
        }

        if (TryGetAnimatorAttackNormalizedTime(out normalized))
            return true;

        if (IsDirectAttackPlaying())
        {
            float duration = Mathf.Max(0.01f, _directAttackEndTime - _directAttackStartTime);
            normalized = Mathf.Clamp01((Time.time - _directAttackStartTime) / duration);
            return true;
        }

        normalized = 0f;
        return false;
    }

    private bool TryGetProceduralAttackMotionNormalized(out float normalized)
    {
        normalized = 0f;
        if (!_attackInputLocked || _activeAttackMotionDuration <= 0.01f || _activeAttackMotionStartTime < 0f)
            return false;

        normalized = Mathf.Clamp01((Time.time - _activeAttackMotionStartTime) / _activeAttackMotionDuration);
        return true;
    }

    public bool TryGetCurrentAttackHitProfile(out float hitDistance, out float hitRadius, out float forwardOffset)
    {
        hitDistance = Mathf.Max(0.1f, _activeAttackHitDistance);
        hitRadius = Mathf.Max(0.1f, _activeAttackHitRadius);
        forwardOffset = Mathf.Max(0f, _activeAttackForwardOffset);
        return IsCurrentAttackContextActive();
    }

    public float GetActiveAttackDamageMultiplier()
    {
        return IsCurrentAttackContextActive()
            ? Mathf.Max(0.05f, _activeAttackDamageMultiplier)
            : 1f;
    }

    private bool IsCurrentAttackContextActive()
    {
        if (string.IsNullOrWhiteSpace(_activeAttackEntryId))
            return false;

        return _attackInputLocked ||
               _attackTriggerPending ||
               IsDirectAttackPlaying() ||
               Time.time - LastAttackTime <= 0.2f;
    }

    private bool TryGetAnimatorAttackNormalizedTime(out float normalized)
    {
        normalized = 0f;
        if (animator == null || string.IsNullOrWhiteSpace(attackStateName))
            return false;

        int attackLayer = GetLayerIndex(animator, "AttackUpper");
        if (TryReadStateNormalizedOnLayer(animator, attackLayer, attackStateName, out normalized))
            return true;

        if (attackLayer != 0 && TryReadStateNormalizedOnLayer(animator, 0, attackStateName, out normalized))
            return true;

        return false;
    }

    private static bool TryReadStateNormalizedOnLayer(Animator anim, int layer, string stateName, out float normalized)
    {
        normalized = 0f;
        if (anim == null || layer < 0 || layer >= anim.layerCount || string.IsNullOrWhiteSpace(stateName))
            return false;

        string layerName = anim.GetLayerName(layer);
        AnimatorStateInfo current = anim.GetCurrentAnimatorStateInfo(layer);
        if (MatchesStateName(current, layerName, stateName))
        {
            normalized = Mathf.Repeat(current.normalizedTime, 1f);
            return true;
        }

        if (!anim.IsInTransition(layer))
            return false;

        AnimatorStateInfo next = anim.GetNextAnimatorStateInfo(layer);
        if (!MatchesStateName(next, layerName, stateName))
            return false;

        normalized = Mathf.Repeat(next.normalizedTime, 1f);
        return true;
    }

    private void ActivateAttackContext(string entryId)
    {
        _activeAttackEntryId = NormalizeAttackEntryId(entryId);
        ResolveAttackActiveWindow(_activeAttackEntryId, out _activeAttackNormalizedStart, out _activeAttackNormalizedEnd);
        AnimationClip activeAttackClip = ResolveAssignedAttackClip(_activeAttackEntryId);
        ConfigureAttackMotion(_activeAttackEntryId, activeAttackClip);
        ConfigureAttackHitProfile(_activeAttackEntryId);
        SpawnAttackEffectsForEntry(_activeAttackEntryId, transform);
        SpawnCloneAttackVisualsIfNeeded(_activeAttackEntryId, activeAttackClip);
    }

    public void SpawnAttackEffectsForEntry(string entryId, Transform owner)
    {
        Transform effectOwner = owner != null ? owner : transform;
        string normalized = NormalizeAttackEntryId(entryId);
        if (string.IsNullOrWhiteSpace(normalized))
            normalized = NormalizeAttackEntryId(ResolveAssignedEntryId(true));

        PlayerSkillCombinationDefinition combination = ResolveAssignedCombination(normalized);
        if (combination != null)
            SpawnAttackEffect(combination.attackEffect, effectOwner, combination.combinationId);

        PlayerBaseActionDefinition baseAction = ResolveAssignedBaseAction(normalized);
        if (baseAction != null)
            SpawnAttackEffect(baseAction.attackEffect, effectOwner, baseAction.actionId);

        PlayerSkillDefinition formSkill = ResolveAssignedSkill(normalized);
        if (formSkill != null)
            SpawnAttackEffect(formSkill.attackEffect, effectOwner, formSkill.skillId);

        PlayerSkillDefinition bonusSkill = ResolveAssignedBonusSkill(normalized);
        if (bonusSkill != null &&
            (formSkill == null || !string.Equals(formSkill.skillId, bonusSkill.skillId, StringComparison.OrdinalIgnoreCase)))
        {
            SpawnAttackEffect(bonusSkill.attackEffect, effectOwner, bonusSkill.skillId);
        }
    }

    private void SpawnAttackEffect(PlayerAttackEffectDefinition effect, Transform owner, string label)
    {
        if (effect == null || !effect.IsConfigured || owner == null)
            return;

        GameObject instance;
        if (effect.parentToAttacker)
        {
            instance = Instantiate(effect.prefab, owner, false);
            instance.transform.localPosition = effect.localPosition;
            instance.transform.localRotation = Quaternion.Euler(effect.localEuler);
        }
        else
        {
            Vector3 position = owner.TransformPoint(effect.localPosition);
            Quaternion rotation = owner.rotation * Quaternion.Euler(effect.localEuler);
            instance = Instantiate(effect.prefab, position, rotation);
        }

        instance.name = BuildAttackEffectInstanceName(effect.prefab, label);
        instance.transform.localScale = Vector3.Scale(instance.transform.localScale, effect.localScale);
        PlayParticleSystems(instance);

        float lifetime = ResolveAttackEffectLifetime(instance, effect.lifetimeSeconds);
        Destroy(instance, lifetime);
    }

    private static string BuildAttackEffectInstanceName(GameObject prefab, string label)
    {
        string prefabName = prefab != null && !string.IsNullOrWhiteSpace(prefab.name) ? prefab.name.Trim() : "AttackEffect";
        string suffix = string.IsNullOrWhiteSpace(label) ? string.Empty : "_" + label.Trim();
        return prefabName + suffix;
    }

    private static void PlayParticleSystems(GameObject root)
    {
        if (root == null)
            return;

        ParticleSystem[] particles = root.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particles.Length; i++)
        {
            ParticleSystem particle = particles[i];
            if (particle == null)
                continue;

            particle.gameObject.SetActive(true);
            particle.Clear(true);
            particle.Play(true);
        }
    }

    private static float ResolveAttackEffectLifetime(GameObject root, float configuredLifetime)
    {
        if (configuredLifetime > 0f)
            return Mathf.Max(0.05f, configuredLifetime);

        float lifetime = 0.85f;
        if (root == null)
            return lifetime;

        ParticleSystem[] particles = root.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particles.Length; i++)
        {
            ParticleSystem particle = particles[i];
            if (particle == null)
                continue;

            ParticleSystem.MainModule main = particle.main;
            float particleLifetime = main.duration +
                                     Mathf.Max(main.startLifetime.constant, main.startLifetime.constantMax) +
                                     Mathf.Max(main.startDelay.constant, main.startDelay.constantMax);
            lifetime = Mathf.Max(lifetime, particleLifetime);
        }

        return Mathf.Max(0.05f, lifetime);
    }

    private void ClearAttackContext()
    {
        if (cc != null && Mathf.Abs(_activeAttackMotionAppliedOffset.y) > 0.0001f)
            cc.Move(new Vector3(0f, -_activeAttackMotionAppliedOffset.y, 0f));

        _activeAttackEntryId = string.Empty;
        _activeAttackNormalizedStart = 0.35f;
        _activeAttackNormalizedEnd = 0.82f;
        _activeAttackMotionType = PlayerBaseAttackType.Melee;
        _activeAttackMotionTravelDistance = 0f;
        _activeAttackMotionJumpHeight = 0f;
        _activeAttackHitDistance = 2.2f;
        _activeAttackHitRadius = 1f;
        _activeAttackForwardOffset = 1.2f;
        _activeAttackDamageMultiplier = 1f;
        _activeAttackMotionStartTime = -1f;
        _activeAttackMotionDuration = -1f;
        _activeAttackMotionDirection = Vector3.forward;
        _activeAttackMotionAppliedOffset = Vector3.zero;
        _jumpLandingDamageReleased = false;
        _activeAttackSpinDegrees = 0f;
        _activeAttackStartRotation = Quaternion.identity;
    }

    private void ResolveAttackActiveWindow(string entryId, out float activeStartNormalized, out float activeEndNormalized)
    {
        activeStartNormalized = 0.35f;
        activeEndNormalized = 0.82f;

        PlayerBaseAttackType attackType = ResolveAssignedAttackRuntimeType(entryId);
        if (attackType == PlayerBaseAttackType.Melee && ResolveAssignedBaseAction(entryId) == null)
        {
            if (!string.IsNullOrWhiteSpace(entryId))
            {
                activeStartNormalized = 0.18f;
                activeEndNormalized = 0.92f;
            }
            return;
        }

        switch (attackType)
        {
            case PlayerBaseAttackType.Melee:
                activeStartNormalized = 0.35f;
                activeEndNormalized = 0.82f;
                break;
            case PlayerBaseAttackType.Charged:
                activeStartNormalized = 0.14f;
                activeEndNormalized = 0.78f;
                break;
            case PlayerBaseAttackType.Jump:
                activeStartNormalized = 0f;
                activeEndNormalized = Mathf.Max(activeStartNormalized, Mathf.Clamp01(jumpAttackLandingHitEndNormalized));
                break;
            case PlayerBaseAttackType.Dash:
                activeStartNormalized = 0.08f;
                activeEndNormalized = 0.95f;
                break;
            case PlayerBaseAttackType.Splash:
                activeStartNormalized = 0.10f;
                activeEndNormalized = 0.98f;
                break;
            case PlayerBaseAttackType.Spin:
                activeStartNormalized = 0.10f;
                activeEndNormalized = 0.98f;
                break;
            default:
                activeStartNormalized = 0.18f;
                activeEndNormalized = 0.92f;
                break;
        }
    }

    private PlayerBaseAttackType ResolveAssignedAttackRuntimeType(string entryId)
    {
        PlayerSkillDefinition formSkill = ResolveAssignedSkill(entryId);
        if (formSkill != null)
        {
            switch (formSkill.attackType)
            {
                case PlayerAttackType.Charge:
                    return PlayerBaseAttackType.Charged;
                case PlayerAttackType.Jump:
                    return PlayerBaseAttackType.Jump;
                case PlayerAttackType.Dash:
                    return PlayerBaseAttackType.Dash;
                case PlayerAttackType.Spin:
                    return PlayerBaseAttackType.Spin;
            }
        }

        PlayerBaseActionDefinition baseAction = ResolveAssignedBaseAction(entryId);
        return baseAction != null ? ResolveBaseActionAttackType(baseAction) : PlayerBaseAttackType.Melee;
    }

    private static PlayerBaseAttackType ResolveBaseActionAttackType(PlayerBaseActionDefinition baseAction)
    {
        if (baseAction == null)
            return PlayerBaseAttackType.Melee;

        if (baseAction.attackType != PlayerBaseAttackType.Melee)
            return baseAction.attackType;

        string normalizedActionId = string.IsNullOrWhiteSpace(baseAction.actionId) ? string.Empty : baseAction.actionId.Trim();
        if (normalizedActionId.IndexOf("dash", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return PlayerBaseAttackType.Dash;
        if (normalizedActionId.IndexOf("jump", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return PlayerBaseAttackType.Jump;
        if (normalizedActionId.IndexOf("spin", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return PlayerBaseAttackType.Spin;
        if (normalizedActionId.IndexOf("splash", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return PlayerBaseAttackType.Splash;
        if (normalizedActionId.IndexOf("charge", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            normalizedActionId.IndexOf("thrust", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return PlayerBaseAttackType.Charged;

        switch (baseAction.kind)
        {
            case PlayerBaseActionKind.Thrust:
                return PlayerBaseAttackType.Charged;
            case PlayerBaseActionKind.Jump:
                return PlayerBaseAttackType.Jump;
            case PlayerBaseActionKind.Dash:
                return PlayerBaseAttackType.Dash;
            case PlayerBaseActionKind.Spin:
                return PlayerBaseAttackType.Spin;
            default:
                return PlayerBaseAttackType.Melee;
        }
    }

    private PlayerSkillDefinition ResolveAssignedSkill(string entryId)
    {
        ResolveCombatLoadoutRuntime();

        if (TryResolveCombinationParts(entryId, out _, out string formSkillId, out _))
        {
            if (!string.IsNullOrWhiteSpace(formSkillId))
                return FindSkillRuntimeOrDefinition(formSkillId);
        }

        if (combatLoadoutRuntime != null)
        {
            PlayerSkillDefinition runtimeSkill = combatLoadoutRuntime.FindSkillById(entryId);
            if (runtimeSkill != null)
                return runtimeSkill;
        }

        return FindSkillInDefinition(entryId);
    }

    private PlayerSkillDefinition ResolveAssignedBonusSkill(string entryId)
    {
        if (TryResolveCombinationParts(entryId, out _, out _, out string bonusSkillId))
        {
            if (!string.IsNullOrWhiteSpace(bonusSkillId))
                return FindSkillRuntimeOrDefinition(bonusSkillId);
        }

        return null;
    }

    private void SpawnCloneAttackVisualsIfNeeded(string entryId, AnimationClip attackClip)
    {
        if (!showCloneFormVisuals)
            return;

        if (animator == null)
            TryBindAnimator(false);
        if (animator == null)
            return;

        PlayerSkillDefinition formSkill = ResolveAssignedSkill(entryId);
        if (!IsCloneFormSkill(formSkill))
            return;

        Transform sourceRoot = animator.transform;
        if (sourceRoot == null)
            return;

        float attackDuration = ResolveAttackPlaybackDuration(attackClip);
        Vector3 visualLocalPosition = transform.InverseTransformPoint(sourceRoot.position);
        Quaternion visualLocalRotation = Quaternion.Inverse(transform.rotation) * sourceRoot.rotation;
        int masteryLevel = ResolveCloneFormMasteryLevel();
        int cloneCount = ResolveCloneFormCount(masteryLevel);
        float cloneDamageMultiplier = _activeAttackDamageMultiplier * ResolveCloneFormDamageMultiplier(masteryLevel);

        for (int cloneIndex = 0; cloneIndex < cloneCount; cloneIndex++)
        {
            float replayDelay = ResolveCloneFormReplayDelay(cloneIndex);
            float lifetime = replayDelay + attackDuration + Mathf.Max(0f, cloneFormLifetimePadding);

            TryGetCloneReplayPose(Time.time - replayDelay, out Vector3 spawnPosition, out Quaternion spawnRotation);
            spawnPosition += spawnRotation * visualLocalPosition;
            spawnRotation *= visualLocalRotation;

            GameObject clone = Instantiate(sourceRoot.gameObject, spawnPosition, spawnRotation);
            clone.name = cloneCount > 1
                ? $"{sourceRoot.name}_CloneReplay_{cloneIndex + 1}"
                : $"{sourceRoot.name}_CloneReplay";
            clone.transform.localScale = sourceRoot.lossyScale;
            PrepareCloneAttackVisual(clone);

            PlayerAttackCloneGhost ghost = clone.AddComponent<PlayerAttackCloneGhost>();
            ghost.ConfigureReplay(
                this,
                replayDelay,
                lifetime,
                cloneFormTint,
                attackStateName,
                attackTriggerName,
                walkStateName,
                runStateName,
                idleStateName,
                GetEffectiveAttackAnimationSpeed(),
                visualLocalPosition,
                visualLocalRotation,
                _activeAttackEntryId,
                _activeAttackHitDistance,
                _activeAttackHitRadius,
                _activeAttackForwardOffset,
                cloneDamageMultiplier);
        }
    }

    private int ResolveCloneFormMasteryLevel()
    {
        if (_baseStatComponent == null)
            _baseStatComponent = GetComponent<BaseStatComponent>();
        BaseStatData stats = _baseStatComponent != null ? _baseStatComponent.RuntimeStats : null;
        if (stats == null)
            return 0;

        switch (cloneFormMasteryLevelStat)
        {
            case MasteryStatType.MagicDestruction:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryMagicDestructionPercent));
            case MasteryStatType.AttackSpeed:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryAttackSpeedPercent));
            case MasteryStatType.CriticalChance:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryCriticalChancePercent));
            case MasteryStatType.CriticalDamage:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryCriticalDamagePercent));
            case MasteryStatType.ArmorPenetration:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryArmorPenetrationPercent));
            case MasteryStatType.AreaSplash:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryAreaRangePercent));
            case MasteryStatType.MaxLifePercent:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryMaxLifePercent));
            case MasteryStatType.GuardBonus:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryDefenseFlat));
            case MasteryStatType.DodgeRate:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryEvasionPercent));
            case MasteryStatType.DamageReduction:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryToughnessPercent));
            case MasteryStatType.CooldownReduction:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryCooldownReductionPercent));
            case MasteryStatType.MoveSpeed:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryMoveSpeedPercent));
            case MasteryStatType.Luck:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryLuck));
            case MasteryStatType.VitalityRegen:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryVitalityRegenPerSecond));
            case MasteryStatType.PhysicalDestruction:
            default:
                return Mathf.RoundToInt(Mathf.Max(0f, stats.masteryPhysicalDestructionPercent));
        }
    }

    private int ResolveCloneFormCount(int masteryLevel)
    {
        int count = Mathf.Max(1, cloneFormBaseCount);
        int interval = Mathf.Max(1, cloneFormAdditionalCloneMasteryLevelInterval);
        int perInterval = Mathf.Max(1, cloneFormAdditionalClonesPerInterval);
        int level = Mathf.Max(0, masteryLevel);
        count += (level / interval) * perInterval;
        return Mathf.Clamp(count, 1, Mathf.Max(1, cloneFormMaxCount));
    }

    private float ResolveCloneFormDamageMultiplier(int masteryLevel)
    {
        float levelBonus = Mathf.Max(0, masteryLevel) * Mathf.Max(0f, cloneFormDamageMultiplierPerMasteryLevel);
        float multiplier = Mathf.Max(0.05f, cloneFormBaseDamageMultiplier) + levelBonus;
        return Mathf.Clamp(multiplier, 0.05f, Mathf.Max(0.05f, cloneFormMaxDamageMultiplier));
    }

    private float ResolveCloneFormReplayDelay(int cloneIndex)
    {
        float baseDelay = Mathf.Max(0f, cloneFormReplayDelaySeconds);
        float step = Mathf.Max(0f, cloneFormReplayDelayStepSeconds);
        return baseDelay + Mathf.Max(0, cloneIndex) * step;
    }

    private bool IsCloneFormSkill(PlayerSkillDefinition skill)
    {
        if (skill == null || string.IsNullOrWhiteSpace(skill.skillId))
            return false;

        string normalizedSkillId = skill.skillId.Trim();
        if (!string.IsNullOrWhiteSpace(cloneFormSkillId) &&
            string.Equals(normalizedSkillId, cloneFormSkillId.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return normalizedSkillId.IndexOf("clone", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void PrepareCloneAttackVisual(GameObject clone)
    {
        if (clone == null)
            return;

        foreach (MonoBehaviour behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true))
            DestroyRuntimeObject(behaviour);

        foreach (Collider cloneCollider in clone.GetComponentsInChildren<Collider>(true))
            cloneCollider.enabled = false;

        foreach (CharacterController controller in clone.GetComponentsInChildren<CharacterController>(true))
            controller.enabled = false;

        foreach (Rigidbody body in clone.GetComponentsInChildren<Rigidbody>(true))
        {
            body.isKinematic = true;
            body.detectCollisions = false;
        }

        foreach (AudioSource audioSource in clone.GetComponentsInChildren<AudioSource>(true))
            audioSource.enabled = false;
    }

    private void PlayAttackOnCloneAnimator(Animator cloneAnimator)
    {
        if (cloneAnimator == null)
            return;

        cloneAnimator.applyRootMotion = false;
        cloneAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        cloneAnimator.updateMode = animator != null ? animator.updateMode : cloneAnimator.updateMode;
        cloneAnimator.speed = GetEffectiveAttackAnimationSpeed();

        int attackLayer = GetLayerIndex(cloneAnimator, "AttackUpper");
        if (attackLayer >= 0)
            cloneAnimator.SetLayerWeight(attackLayer, 1f);

        if (!string.IsNullOrWhiteSpace(attackStateName))
        {
            if (attackLayer >= 0 && HasState(cloneAnimator, attackLayer, attackStateName))
            {
                cloneAnimator.Play(GetStateFullPath(cloneAnimator, attackLayer, attackStateName), attackLayer, 0f);
                cloneAnimator.Update(0f);
                return;
            }

            if (HasState(cloneAnimator, 0, attackStateName))
            {
                cloneAnimator.Play(GetStateFullPath(cloneAnimator, 0, attackStateName), 0, 0f);
                cloneAnimator.Update(0f);
                return;
            }
        }

        if (HasParameter(cloneAnimator, attackTriggerName, AnimatorControllerParameterType.Trigger))
        {
            cloneAnimator.ResetTrigger(attackTriggerName);
            cloneAnimator.SetTrigger(attackTriggerName);
            cloneAnimator.Update(0f);
        }
    }

    private static void DestroyRuntimeObject(UnityEngine.Object obj)
    {
        if (obj == null)
            return;

        if (Application.isPlaying)
            Destroy(obj);
        else
            DestroyImmediate(obj);
    }

    private void RecordCloneReplayFrame(bool force)
    {
        float now = Time.time;
        if (!force && _cloneReplayFrames.Count > 0)
        {
            CloneReplayFrame last = _cloneReplayFrames[_cloneReplayFrames.Count - 1];
            if (now - last.Time < 0.01f &&
                (transform.position - last.Position).sqrMagnitude < 0.000001f &&
                Quaternion.Angle(transform.rotation, last.Rotation) < 0.05f &&
                last.IsMoving == _wasMoving &&
                last.IsRunning == _wasRunning)
            {
                return;
            }
        }

        _cloneReplayFrames.Add(new CloneReplayFrame(now, transform.position, transform.rotation, _wasMoving, _wasRunning));

        int masteryLevel = ResolveCloneFormMasteryLevel();
        int cloneCount = ResolveCloneFormCount(masteryLevel);
        float maxReplayDelay = ResolveCloneFormReplayDelay(cloneCount - 1);
        float keepSeconds = Mathf.Max(1f, maxReplayDelay + cloneFormReplayHistorySeconds);
        float cutoff = now - keepSeconds;
        int removeCount = 0;
        while (removeCount < _cloneReplayFrames.Count - 1 && _cloneReplayFrames[removeCount + 1].Time < cutoff)
            removeCount++;
        if (removeCount > 0)
            _cloneReplayFrames.RemoveRange(0, removeCount);
    }

    public bool TryGetCloneReplayPose(float sampleTime, out Vector3 position, out Quaternion rotation)
    {
        bool found = TryGetCloneReplayFrame(sampleTime, out CloneReplayFrame frame);
        position = frame.Position;
        rotation = frame.Rotation;
        return found;
    }

    public bool TryGetCloneReplayFrame(float sampleTime, out CloneReplayFrame frame)
    {
        if (_cloneReplayFrames.Count == 0)
        {
            frame = new CloneReplayFrame(Time.time, transform.position, transform.rotation, _wasMoving, _wasRunning);
            return false;
        }

        if (sampleTime <= _cloneReplayFrames[0].Time)
        {
            frame = _cloneReplayFrames[0];
            return true;
        }

        int lastIndex = _cloneReplayFrames.Count - 1;
        if (sampleTime >= _cloneReplayFrames[lastIndex].Time)
        {
            frame = _cloneReplayFrames[lastIndex];
            return true;
        }

        for (int i = lastIndex; i > 0; i--)
        {
            CloneReplayFrame next = _cloneReplayFrames[i];
            CloneReplayFrame previous = _cloneReplayFrames[i - 1];
            if (previous.Time > sampleTime)
                continue;

            float t = Mathf.InverseLerp(previous.Time, next.Time, sampleTime);
            bool useNextState = t >= 0.5f;
            frame = new CloneReplayFrame(
                sampleTime,
                Vector3.Lerp(previous.Position, next.Position, t),
                Quaternion.Slerp(previous.Rotation, next.Rotation, t),
                useNextState ? next.IsMoving : previous.IsMoving,
                useNextState ? next.IsRunning : previous.IsRunning);
            return true;
        }

        frame = _cloneReplayFrames[0];
        return true;
    }

    public DamageLogContext BuildOutgoingDamageLogContext(int rawDamage = -1)
    {
        ResolveCombatLoadoutRuntime();

        string entryId = NormalizeAttackEntryId(_activeAttackEntryId);
        if (string.IsNullOrWhiteSpace(entryId))
            entryId = NormalizeAttackEntryId(ResolveAssignedEntryId(true));

        return BuildOutgoingDamageLogContextForEntry(entryId, rawDamage);
    }

    public DamageLogContext BuildOutgoingDamageLogContextForEntry(string entryId, int rawDamage = -1)
    {
        string normalizedEntryId = NormalizeAttackEntryId(entryId);
        if (string.IsNullOrWhiteSpace(normalizedEntryId))
            normalizedEntryId = NormalizeAttackEntryId(ResolveAssignedEntryId(true));

        return new DamageLogContext
        {
            attackerName = ResolvePlayerDisplayNameForLogs(),
            attackLabel = ResolveAttackLabelForLogs(normalizedEntryId),
            weaponName = ResolveWeaponLabelForLogs(),
            rawDamage = rawDamage
        };
    }

    public int ResolveAttackRawDamageForReplay(float damageMultiplier)
    {
        int baseDamage = 1;
        int weaponDamage = 0;

        PlayerWeaponRuntime weaponRuntime = GetComponent<PlayerWeaponRuntime>();
        if (weaponRuntime != null && weaponRuntime.HasEquippedWeapon)
            weaponDamage = Mathf.Max(0, weaponRuntime.RollAttackDamage());

        BaseStatComponent statComponent = GetComponent<BaseStatComponent>();
        if (statComponent != null && statComponent.RuntimeStats != null)
        {
            int statAttack = Mathf.Max(1, statComponent.RuntimeStats.GetEffectiveAttackPower());
            if (weaponDamage > 0)
                statAttack += weaponDamage;
            baseDamage = Mathf.Max(baseDamage, statAttack);
        }
        else
        {
            baseDamage = Mathf.Max(baseDamage, weaponDamage);
        }

        return Mathf.Max(1, Mathf.RoundToInt(baseDamage * Mathf.Max(0.05f, damageMultiplier)));
    }

    public bool TryGetActiveBonusSkill(out PlayerSkillDefinition skill)
    {
        string entryId = NormalizeAttackEntryId(_activeAttackEntryId);
        if (string.IsNullOrWhiteSpace(entryId))
        {
            skill = null;
            return false;
        }

        skill = ResolveAssignedBonusSkill(entryId);
        return skill != null;
    }

    private static bool IsPreferredDefaultBaseAction(PlayerBaseActionDefinition action)
    {
        return action != null && action.enabled && ResolveBaseActionAttackType(action) == PlayerBaseAttackType.Melee;
    }

    private string ResolvePlayerDisplayNameForLogs()
    {
        if (playerDefinitionRuntime == null)
            playerDefinitionRuntime = GetComponent<PlayerDefinitionRuntime>();

        if (playerDefinitionRuntime != null &&
            playerDefinitionRuntime.Definition != null &&
            !string.IsNullOrWhiteSpace(playerDefinitionRuntime.Definition.DisplayName))
        {
            return playerDefinitionRuntime.Definition.DisplayName.Trim();
        }

        BaseStatComponent statComponent = GetComponent<BaseStatComponent>();
        if (statComponent != null &&
            statComponent.RuntimeStats != null &&
            !string.IsNullOrWhiteSpace(statComponent.RuntimeStats.displayName))
        {
            return statComponent.RuntimeStats.displayName.Trim();
        }

        return string.IsNullOrWhiteSpace(gameObject.name) ? "Player" : gameObject.name.Trim();
    }

    private string ResolveAttackLabelForLogs(string entryId)
    {
        string normalized = NormalizeAttackEntryId(entryId);
        PlayerSkillCombinationDefinition combination = ResolveAssignedCombination(normalized);
        if (combination != null && !string.IsNullOrWhiteSpace(combination.displayName))
            return combination.displayName.Trim();

        List<string> labels = new List<string>();
        PlayerBaseActionDefinition baseAction = ResolveAssignedBaseAction(normalized);
        if (baseAction != null)
            labels.Add(GetDisplayLabel(baseAction.actionId, baseAction.displayName));

        PlayerSkillDefinition formSkill = ResolveAssignedSkill(normalized);
        if (formSkill != null)
            labels.Add(GetDisplayLabel(formSkill.skillId, formSkill.displayName));

        PlayerSkillDefinition bonusSkill = ResolveAssignedBonusSkill(normalized);
        if (bonusSkill != null &&
            !string.Equals(
                bonusSkill.skillId,
                formSkill != null ? formSkill.skillId : string.Empty,
                System.StringComparison.OrdinalIgnoreCase))
        {
            labels.Add(GetDisplayLabel(bonusSkill.skillId, bonusSkill.displayName));
        }

        if (labels.Count > 0)
            return string.Join(" + ", labels);

        return string.IsNullOrWhiteSpace(normalized) ? "기본 공격" : normalized;
    }

    private string ResolveWeaponLabelForLogs()
    {
        PlayerEquipmentLoadout equipmentLoadout = GetComponent<PlayerEquipmentLoadout>();
        string equippedItemId = equipmentLoadout != null ? equipmentLoadout.GetItemId(EquipmentSlot.RightArm) : string.Empty;

        ItemCatalog catalog = null;
        PlayerEquipmentStatRuntime equipmentStatRuntime = GetComponent<PlayerEquipmentStatRuntime>();
        if (equipmentStatRuntime != null)
            catalog = equipmentStatRuntime.ItemCatalog;
        if (catalog == null && playerDefinitionRuntime != null && playerDefinitionRuntime.Definition != null)
            catalog = playerDefinitionRuntime.Definition.ItemCatalog;

        if (!string.IsNullOrWhiteSpace(equippedItemId) &&
            catalog != null &&
            catalog.TryGetById(equippedItemId, out ItemCatalogEntry entry) &&
            entry != null)
        {
            return GetDisplayLabel(entry.itemId, entry.displayName);
        }

        PlayerWeaponRuntime weaponRuntime = GetComponent<PlayerWeaponRuntime>();
        if (weaponRuntime != null && !string.IsNullOrWhiteSpace(weaponRuntime.WeaponId))
            return weaponRuntime.WeaponId.Trim();

        return string.Empty;
    }

    private static string GetDisplayLabel(string id, string displayName)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
            return displayName.Trim();
        if (!string.IsNullOrWhiteSpace(id))
            return id.Trim();
        return string.Empty;
    }

    private static bool IsProceduralAttackMovementType(PlayerBaseAttackType attackType)
    {
        switch (attackType)
        {
            case PlayerBaseAttackType.Charged:
            case PlayerBaseAttackType.Jump:
            case PlayerBaseAttackType.Dash:
                return true;
            default:
                return false;
        }
    }

    private static bool HasProceduralAttackEffect(PlayerBaseAttackType attackType)
    {
        switch (attackType)
        {
            case PlayerBaseAttackType.Charged:
            case PlayerBaseAttackType.Jump:
            case PlayerBaseAttackType.Dash:
            case PlayerBaseAttackType.Spin:
                return true;
            default:
                return false;
        }
    }

    private void ConfigureAttackHitProfile(string entryId)
    {
        float hitDistance = 2.2f;
        float hitRadius = 1f;
        float damageMultiplier = 1f;

        PlayerBaseActionDefinition baseAction = ResolveAssignedBaseAction(entryId);
        PlayerBaseAttackType baseAttackType = PlayerBaseAttackType.Melee;
        if (baseAction != null)
        {
            baseAttackType = ResolveBaseActionAttackType(baseAction);
            float baseRange = Mathf.Max(0.5f, baseAction.range);
            float actionRadius = baseAction.areaRadius > 0f
                ? baseAction.areaRadius
                : Mathf.Max(0.75f, baseRange * 0.45f);

            hitDistance = Mathf.Max(hitDistance, baseRange);
            hitRadius = Mathf.Max(hitRadius, actionRadius);
            damageMultiplier *= Mathf.Max(0.05f, baseAction.damageMultiplier);

            if (baseAttackType == PlayerBaseAttackType.Splash || baseAttackType == PlayerBaseAttackType.Spin)
                hitRadius = Mathf.Max(hitRadius, baseRange * 0.72f);
        }

        PlayerSkillDefinition formSkill = ResolveAssignedSkill(entryId);
        if (formSkill != null)
            ApplySkillToAttackHitProfile(formSkill, true, ref hitDistance, ref hitRadius, ref damageMultiplier);

        PlayerSkillDefinition bonusSkill = ResolveAssignedBonusSkill(entryId);
        if (bonusSkill != null &&
            (formSkill == null || !string.Equals(formSkill.skillId, bonusSkill.skillId, StringComparison.OrdinalIgnoreCase)))
        {
            ApplySkillToAttackHitProfile(bonusSkill, false, ref hitDistance, ref hitRadius, ref damageMultiplier);
        }

        if (baseAttackType == PlayerBaseAttackType.Dash)
            hitDistance = Mathf.Max(hitDistance, _activeAttackMotionTravelDistance + hitRadius);

        _activeAttackHitDistance = Mathf.Clamp(hitDistance, 0.75f, 12f);
        _activeAttackHitRadius = Mathf.Clamp(hitRadius, 0.35f, 8f);
        _activeAttackForwardOffset = Mathf.Clamp(_activeAttackHitDistance * 0.45f, 0.35f, 2.6f);
        _activeAttackDamageMultiplier = Mathf.Clamp(damageMultiplier, 0.05f, 8f);
    }

    private static void ApplySkillToAttackHitProfile(
        PlayerSkillDefinition skill,
        bool isFormSkill,
        ref float hitDistance,
        ref float hitRadius,
        ref float damageMultiplier)
    {
        if (skill == null)
            return;

        float bonusRange = Mathf.Max(0f, skill.bonusRange);
        damageMultiplier *= Mathf.Max(0.05f, skill.bonusDamageMultiplier);

        switch (skill.attackType)
        {
            case PlayerAttackType.Charge:
                hitDistance = Mathf.Max(hitDistance + bonusRange, bonusRange + 2.4f);
                break;
            case PlayerAttackType.Jump:
                hitDistance = Mathf.Max(hitDistance, Mathf.Max(0f, skill.landingDistance) + hitRadius);
                hitRadius += bonusRange * 0.35f;
                break;
            case PlayerAttackType.Dash:
                hitDistance = Mathf.Max(hitDistance, Mathf.Max(0f, skill.dashDistance) + hitRadius);
                hitRadius += bonusRange * 0.25f;
                break;
            case PlayerAttackType.Spin:
            case PlayerAttackType.Magic:
                hitRadius += Mathf.Max(0.5f, bonusRange);
                break;
            default:
                if (isFormSkill)
                    hitRadius += bonusRange;
                else
                    hitRadius += bonusRange * 0.5f;
                hitDistance += bonusRange * 0.35f;
                break;
        }
    }

    private void ConfigureAttackMotion(string entryId, AnimationClip clip)
    {
        ResolveAttackMotionProfile(
            entryId,
            out _activeAttackMotionType,
            out _activeAttackMotionTravelDistance,
            out _activeAttackMotionJumpHeight,
            out _activeAttackSpinDegrees);
        _activeAttackMotionStartTime = Time.time;
        _activeAttackMotionDuration = ResolveAttackPlaybackDuration(clip);
        _activeAttackMotionAppliedOffset = Vector3.zero;
        _jumpLandingDamageReleased = false;
        _activeAttackStartRotation = transform.rotation;

        Vector3 forward = transform.forward;
        forward.y = 0f;
        _activeAttackMotionDirection = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
    }

    private void ResolveAttackMotionProfile(
        string entryId,
        out PlayerBaseAttackType attackType,
        out float travelDistance,
        out float jumpHeight,
        out float spinDegrees)
    {
        attackType = PlayerBaseAttackType.Melee;
        travelDistance = 0f;
        jumpHeight = 0f;
        spinDegrees = 0f;

        PlayerBaseActionDefinition baseAction = ResolveAssignedBaseAction(entryId);
        if (baseAction != null)
        {
            attackType = ResolveBaseActionAttackType(baseAction);
            switch (attackType)
            {
                case PlayerBaseAttackType.Charged:
                    travelDistance = Mathf.Max(baseAction.chargeDistance, baseAction.travelDistance);
                    break;
                case PlayerBaseAttackType.Jump:
                    travelDistance = Mathf.Max(baseAction.landingDistance, baseAction.travelDistance);
                    jumpHeight = Mathf.Max(0f, baseAction.jumpHeight);
                    break;
                case PlayerBaseAttackType.Dash:
                    travelDistance = Mathf.Max(baseAction.dashDistance, baseAction.travelDistance);
                    break;
                case PlayerBaseAttackType.Spin:
                    spinDegrees = Mathf.Max(0f, spinAttackRotationDegrees);
                    break;
            }
            return;
        }

        PlayerSkillDefinition skill = ResolveAssignedSkill(entryId);
        if (skill == null)
            return;

        switch (skill.attackType)
        {
            case PlayerAttackType.Charge:
                attackType = PlayerBaseAttackType.Charged;
                travelDistance = Mathf.Max(0f, skill.bonusRange);
                break;
            case PlayerAttackType.Jump:
                attackType = PlayerBaseAttackType.Jump;
                travelDistance = Mathf.Max(0f, skill.landingDistance);
                jumpHeight = Mathf.Max(0f, skill.jumpHeight);
                break;
            case PlayerAttackType.Dash:
                attackType = PlayerBaseAttackType.Dash;
                travelDistance = Mathf.Max(0f, skill.dashDistance);
                break;
            case PlayerAttackType.Spin:
                attackType = PlayerBaseAttackType.Spin;
                spinDegrees = Mathf.Max(0f, spinAttackRotationDegrees);
                break;
            default:
                attackType = PlayerBaseAttackType.Melee;
                break;
        }
    }

    private float ResolveAttackPlaybackDuration(AnimationClip clip)
    {
        AnimationClip resolvedClip = clip != null ? clip : ResolveAssignedAttackClip(_activeAttackEntryId);
        float baseDuration = resolvedClip != null ? resolvedClip.length : 0.45f;
        return Mathf.Max(0.05f, baseDuration / Mathf.Max(0.01f, GetEffectiveAttackAnimationSpeed()));
    }

    private bool ShouldSuppressLocomotionInputForAttack()
    {
        return (_attackInputLocked || _attackTriggerPending) &&
               IsProceduralAttackMovementType(_activeAttackMotionType) &&
               _activeAttackMotionDuration > 0.01f;
    }

    private static bool IsBlockingInteractionOpen()
    {
        return StorageUI.IsOpen || StagePortalSelectionUI.IsOpen;
    }

    private void ClearRunInputState()
    {
        _runLatchWhileHeld = false;
        _runPrimedDir = Vector2Int.zero;
        _runActiveDir = Vector2Int.zero;
        _runLatchReleaseAt = -1f;
    }

    private void ApplyProceduralAttackMotion()
    {
        if (cc == null ||
            !(_attackInputLocked || _attackTriggerPending) ||
            !HasProceduralAttackEffect(_activeAttackMotionType) ||
            _activeAttackMotionDuration <= 0.01f)
            return;

        float elapsed = Mathf.Max(0f, Time.time - _activeAttackMotionStartTime);
        float normalized = Mathf.Clamp01(elapsed / _activeAttackMotionDuration);

        float horizontal01;
        switch (_activeAttackMotionType)
        {
            case PlayerBaseAttackType.Dash:
                horizontal01 = 1f - Mathf.Pow(1f - normalized, 2f);
                break;
            case PlayerBaseAttackType.Jump:
                horizontal01 = Mathf.SmoothStep(0f, 1f, normalized);
                break;
            case PlayerBaseAttackType.Charged:
                horizontal01 = Mathf.SmoothStep(0f, 1f, normalized);
                break;
            default:
                horizontal01 = normalized;
                break;
        }

        Vector3 targetOffset = _activeAttackMotionDirection * (_activeAttackMotionTravelDistance * horizontal01);
        if (_activeAttackMotionType == PlayerBaseAttackType.Jump && _activeAttackMotionJumpHeight > 0f)
            targetOffset.y = Mathf.Sin(normalized * Mathf.PI) * _activeAttackMotionJumpHeight;

        Vector3 delta = targetOffset - _activeAttackMotionAppliedOffset;
        if (delta.sqrMagnitude > 0.0000001f)
            _activeAttackMotionAppliedOffset += MoveWithMapCollision(delta);
        TryReleaseJumpLandingDamage(normalized);

        if (_activeAttackMotionType == PlayerBaseAttackType.Spin && _activeAttackSpinDegrees > 0f)
        {
            float targetSpinDegrees = _activeAttackSpinDegrees * normalized;
            transform.rotation = _activeAttackStartRotation * Quaternion.Euler(0f, targetSpinDegrees, 0f);
        }
        else if (_activeAttackMotionDirection.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(_activeAttackMotionDirection, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, rotateSpeed * Time.deltaTime);
        }
    }

    private void TryReleaseJumpLandingDamage(float normalized)
    {
        if (_activeAttackMotionType != PlayerBaseAttackType.Jump || _jumpLandingDamageReleased)
            return;
        if (string.IsNullOrWhiteSpace(_activeAttackEntryId))
            return;
        if (normalized + 0.0001f < Mathf.Clamp01(jumpAttackLandingHitStartNormalized))
            return;

        _jumpLandingDamageReleased = true;
        RegisterPlayerAttackDamageSequence();
    }

    private static void RegisterPlayerAttackDamageSequence()
    {
        LastAttackSequence++;
        LastAttackTime = Time.time;
    }

    private static PlayerBaseActionDefinition FindPreferredBaseAction(System.Collections.Generic.IReadOnlyList<PlayerBaseActionDefinition> actions)
    {
        if (actions == null)
            return null;

        PlayerBaseActionDefinition firstEnabled = null;
        for (int i = 0; i < actions.Count; i++)
        {
            PlayerBaseActionDefinition action = actions[i];
            if (action == null || !action.enabled)
                continue;

            if (firstEnabled == null)
                firstEnabled = action;
            if (IsPreferredDefaultBaseAction(action))
                return action;
        }

        return firstEnabled;
    }

    private static string NormalizeAttackEntryId(string entryId)
    {
        return string.IsNullOrWhiteSpace(entryId) ? string.Empty : entryId.Trim();
    }

    private float GetEffectiveAttackAnimationSpeed()
    {
        float bonusPercent = Mathf.Max(0f, runtimeAttackSpeedPercent);
        float multiplier = 1f + bonusPercent * 0.01f;
        return Mathf.Clamp(Mathf.Max(0.1f, h_slashAnimationSpeed) * multiplier, 0.1f, 5f);
    }

    public bool IsLandingDamageOnlyAttackEntry(string entryId)
    {
        return ResolveAssignedAttackRuntimeType(entryId) == PlayerBaseAttackType.Jump;
    }

    public float GetAttackLandingHitDelaySeconds(string entryId)
    {
        AnimationClip clip = ResolveAssignedAttackClip(entryId);
        float duration = ResolveAttackPlaybackDuration(clip);
        float landingStart = Mathf.Clamp01(jumpAttackLandingHitStartNormalized);
        return Mathf.Max(0f, duration * landingStart);
    }

    public void ApplyStaminaRuntimeConfig(Combat.Stamina nextStamina, float walkCostPerSecond, float runCostPerSecond)
    {
        stamina = nextStamina;
        staminaWalkCostPerSecond = Mathf.Max(0f, walkCostPerSecond);
        staminaRunCostPerSecond = Mathf.Max(0f, runCostPerSecond);
        _moveStaminaAccumulator = 0f;
        if (stamina != null)
        {
            stamina.SetRegenDelay(0f);
            stamina.SetRuntimeRegenMultiplier(1f);
        }
    }

    private void SnapToWalkableSurfaceIfNeeded()
    {
        if (!snapToWalkableSurface || cc == null || IsProceduralJumpMotionActive())
            return;

        if (_mapGenerator == null)
            _mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();
        if (_mapGenerator == null)
            return;

        Vector3 current = transform.position;
        if (!TryFindNearbyWalkableSurface(current, out Vector3 snapped))
            return;

        float deltaY = snapped.y - current.y;
        if (!float.IsFinite(deltaY) || Mathf.Abs(deltaY) <= 0.001f)
            return;
        if (Mathf.Abs(deltaY) > Mathf.Max(0.01f, maxGroundSnapDistance))
            return;

        cc.Move(Vector3.up * deltaY);
        _authoritativePosition = transform.position;
    }

    private Vector3 MoveWithMapCollision(Vector3 delta)
    {
        if (cc == null || delta.sqrMagnitude <= 0.0000001f)
            return Vector3.zero;

        Vector3 applied = Vector3.zero;
        Vector3 horizontal = new Vector3(delta.x, 0f, delta.z);
        if (horizontal.sqrMagnitude > 0.0000001f)
            applied += MoveHorizontalWithMapCollision(horizontal);

        if (Mathf.Abs(delta.y) > 0.000001f)
        {
            Vector3 before = transform.position;
            cc.Move(new Vector3(0f, delta.y, 0f));
            applied += transform.position - before;
        }

        return applied;
    }

    private Vector3 MoveHorizontalWithMapCollision(Vector3 horizontal)
    {
        if (CanOccupyWalkablePosition(transform.position + horizontal))
            return MoveCharacterController(horizontal);

        Vector3 applied = Vector3.zero;
        Vector3 xOnly = new Vector3(horizontal.x, 0f, 0f);
        if (xOnly.sqrMagnitude > 0.0000001f && CanOccupyWalkablePosition(transform.position + xOnly))
            applied += MoveCharacterController(xOnly);

        Vector3 zOnly = new Vector3(0f, 0f, horizontal.z);
        if (zOnly.sqrMagnitude > 0.0000001f && CanOccupyWalkablePosition(transform.position + zOnly))
            applied += MoveCharacterController(zOnly);

        return applied;
    }

    private Vector3 MoveCharacterController(Vector3 delta)
    {
        Vector3 before = transform.position;
        cc.Move(delta);
        return transform.position - before;
    }

    private bool CanOccupyWalkablePosition(Vector3 worldPosition)
    {
        if (_mapGenerator == null)
            _mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();
        if (_mapGenerator == null)
            return true;

        if (!_mapGenerator.IsWalkableWorldPosition(worldPosition))
            return false;

        float radius = GetMapCollisionProbeRadius();
        if (radius <= 0.01f)
            return true;

        return _mapGenerator.IsWalkableWorldPosition(worldPosition + new Vector3(radius, 0f, 0f)) &&
               _mapGenerator.IsWalkableWorldPosition(worldPosition + new Vector3(-radius, 0f, 0f)) &&
               _mapGenerator.IsWalkableWorldPosition(worldPosition + new Vector3(0f, 0f, radius)) &&
               _mapGenerator.IsWalkableWorldPosition(worldPosition + new Vector3(0f, 0f, -radius));
    }

    private float GetMapCollisionProbeRadius()
    {
        if (cc == null)
            return 0f;

        return Mathf.Max(0f, cc.radius * 0.85f);
    }

    private bool TryFindNearbyWalkableSurface(Vector3 origin, out Vector3 snapped)
    {
        float sampleRadius = GetGroundSnapSampleRadius();

        if (_mapGenerator != null && _mapGenerator.TryGetGameplaySurfacePosition(origin, sampleRadius, out snapped))
            return true;

        float step = Mathf.Max(0.1f, groundSnapStep);
        int maxCells = Mathf.Max(0, groundSnapSearchRadiusCells);

        for (int r = 1; r <= maxCells; r++)
        {
            float distance = r * step;
            Vector3[] probes =
            {
                origin + new Vector3(distance, 0f, 0f),
                origin + new Vector3(-distance, 0f, 0f),
                origin + new Vector3(0f, 0f, distance),
                origin + new Vector3(0f, 0f, -distance),
                origin + new Vector3(distance, 0f, distance),
                origin + new Vector3(distance, 0f, -distance),
                origin + new Vector3(-distance, 0f, distance),
                origin + new Vector3(-distance, 0f, -distance)
            };

            for (int i = 0; i < probes.Length; i++)
            {
                if (_mapGenerator != null && _mapGenerator.TryGetGameplaySurfacePosition(probes[i], sampleRadius, out snapped))
                    return true;
            }
        }

        snapped = origin;
        return false;
    }

    private float GetGroundSnapSampleRadius()
    {
        float controllerRadius = cc != null ? Mathf.Max(0f, cc.radius) : 0f;
        return Mathf.Max(0f, groundSnapSampleRadius, controllerRadius * Mathf.Max(0f, groundSnapSampleRadiusFromController));
    }

    private bool IsProceduralJumpMotionActive()
    {
        if (!_attackInputLocked || _activeAttackMotionType != PlayerBaseAttackType.Jump || _activeAttackMotionDuration <= 0.01f)
            return false;

        return Time.time < (_activeAttackMotionStartTime + _activeAttackMotionDuration);
    }

    private void InterruptProceduralJumpAttack()
    {
        if (_activeAttackMotionType != PlayerBaseAttackType.Jump)
            return;

        _activeAttackMotionAppliedOffset = Vector3.zero;
        _activeAttackMotionStartTime = -1f;
        _activeAttackMotionDuration = -1f;
        _activeAttackMotionTravelDistance = 0f;
        _activeAttackMotionJumpHeight = 0f;
        _jumpLandingDamageReleased = true;

        SnapToCurrentWalkableSurfaceIgnoringDistance();

        _attackInputLocked = false;
        _attackStateSeenForCurrentLock = false;
        _attackTriggerPending = false;
        _attackPendingWaitLogged = false;
        _attackTriggerPendingForClip = null;
        _attackTriggerPendingEntryId = string.Empty;
        _animUnfreezeUntil = Time.time;
        StopDirectAttackPlayback();

        if (animator != null)
        {
            int attackLayer = GetLayerIndex(animator, "AttackUpper");
            if (attackLayer >= 0)
                animator.SetLayerWeight(attackLayer, 0f);
            if (HasParameter(animator, attackTriggerName, AnimatorControllerParameterType.Trigger))
                animator.ResetTrigger(attackTriggerName);
            if (!_isDead && !string.IsNullOrWhiteSpace(idleStateName) && HasState(animator, 0, idleStateName))
                animator.Play(GetStateFullPath(animator, 0, idleStateName), 0, Mathf.Clamp01(idlePoseNormalizedTime));
        }

        ClearAttackContext();
    }

    private void SnapToCurrentWalkableSurfaceIgnoringDistance()
    {
        if (_mapGenerator == null)
            _mapGenerator = FindFirstObjectByType<AdaptiveMapGenerator>();
        if (_mapGenerator == null)
            return;

        Vector3 current = transform.position;
        if (!TryFindNearbyWalkableSurface(current, out Vector3 snapped))
            return;

        float deltaY = snapped.y - current.y;
        if (!float.IsFinite(deltaY) || Mathf.Abs(deltaY) <= 0.001f)
            return;

        if (cc != null && cc.enabled)
            cc.Move(Vector3.up * deltaY);
        else
            transform.position = new Vector3(current.x, snapped.y, current.z);

        _authoritativePosition = transform.position;
    }

    public void SetAttackKeys(KeyCode nextPrimaryAttackKey, KeyCode nextSecondaryAttackKey)
    {
        primaryAttackKey = nextPrimaryAttackKey;
        secondaryAttackKey = nextSecondaryAttackKey;
    }

    private bool TryConsumeAttackStamina(int cost)
    {
        if (stamina == null)
            return true;

        cost = Mathf.Max(0, cost);
        if (cost <= 0)
            return true;

        return stamina.TryConsume(cost, false);
    }

    private bool TryGetAttackCooldownRemaining(string entryId, out float remaining)
    {
        remaining = 0f;
        string cooldownKey = ResolveAttackCooldownKey(entryId);
        if (string.IsNullOrEmpty(cooldownKey))
            return false;

        if (!_attackCooldownReadyTimes.TryGetValue(cooldownKey, out float readyAt))
            return false;

        remaining = readyAt - Time.time;
        if (remaining <= 0f)
        {
            _attackCooldownReadyTimes.Remove(cooldownKey);
            remaining = 0f;
            return false;
        }

        return true;
    }

    private void StartAttackCooldown(string entryId)
    {
        string cooldownKey = ResolveAttackCooldownKey(entryId);
        if (string.IsNullOrEmpty(cooldownKey))
            return;

        float cooldown = ResolveAssignedAttackCooldownSeconds(entryId);
        if (cooldown <= 0f)
            return;

        _attackCooldownReadyTimes[cooldownKey] = Time.time + cooldown;
    }

    private float ResolveAssignedAttackCooldownSeconds(string entryId)
    {
        PlayerBaseActionDefinition baseAction = ResolveAssignedBaseAction(entryId);
        float cooldown = baseAction != null ? Mathf.Max(0f, baseAction.cooldownSeconds) : 0.4f;

        PlayerSkillDefinition formSkill = ResolveAssignedSkill(entryId);
        if (formSkill != null)
        {
            switch (formSkill.attackType)
            {
                case PlayerAttackType.Charge:
                case PlayerAttackType.Jump:
                    cooldown = Mathf.Max(cooldown, 0.65f);
                    break;
                case PlayerAttackType.Dash:
                case PlayerAttackType.Spin:
                    cooldown = Mathf.Max(cooldown, 0.5f);
                    break;
            }
        }

        return cooldown / Mathf.Max(0.1f, GetEffectiveAttackAnimationSpeed());
    }

    private string ResolveAttackCooldownKey(string entryId)
    {
        string normalized = NormalizeAttackEntryId(entryId);
        if (!string.IsNullOrEmpty(normalized))
            return normalized;

        PlayerBaseActionDefinition baseAction = ResolveAssignedBaseAction(normalized);
        if (baseAction != null && !string.IsNullOrWhiteSpace(baseAction.actionId))
            return baseAction.actionId.Trim();

        return "default";
    }

    private bool TryConsumeMovementStamina(float deltaTime, bool isRunning)
    {
        if (stamina == null)
            return true;

        float costPerSecond = Mathf.Max(0f, isRunning ? staminaRunCostPerSecond : staminaWalkCostPerSecond);
        if (costPerSecond <= 0f)
            return true;

        _moveStaminaAccumulator += Mathf.Max(0f, deltaTime) * costPerSecond;
        while (_moveStaminaAccumulator >= 1f)
        {
            if (!stamina.TryConsume(1, false))
            {
                _moveStaminaAccumulator = Mathf.Min(_moveStaminaAccumulator, 1f);
                return false;
            }

            _moveStaminaAccumulator -= 1f;
        }

        return true;
    }

    private void ResolveCombatLoadoutRuntime()
    {
        if (combatLoadoutRuntime == null)
            combatLoadoutRuntime = GetComponent<PlayerCombatLoadoutRuntime>();
        if (playerDefinitionRuntime == null)
            playerDefinitionRuntime = GetComponent<PlayerDefinitionRuntime>();

        if (combatLoadoutRuntime == null)
            combatLoadoutRuntime = GetComponent<PlayerCombatLoadoutRuntime>();
        if (combatLoadoutRuntime == null)
            combatLoadoutRuntime = gameObject.AddComponent<PlayerCombatLoadoutRuntime>();

        if (combatLoadoutRuntime != null &&
            playerDefinitionRuntime != null &&
            playerDefinitionRuntime.Definition != null &&
            (combatLoadoutRuntime.BaseActions == null || combatLoadoutRuntime.BaseActions.Count == 0))
        {
            combatLoadoutRuntime.ApplyDefinition(playerDefinitionRuntime.Definition);
        }
    }

    private string ResolveRequestedAttackEntryId(bool primaryAttackDown, bool secondaryAttackDown, bool composerUseRequested, bool fallbackAttackPressed)
    {
        ResolveCombatLoadoutRuntime();
        string primaryAssignedId = ResolveAssignedEntryId(true);
        string secondaryAssignedId = ResolveAssignedEntryId(false);
        string composerAssignedId = ResolveComposerAssignedEntryId();

        if (primaryAttackDown)
            return primaryAssignedId;
        if (composerUseRequested)
            return composerAssignedId;
        if (secondaryAttackDown)
            return secondaryAssignedId;
        if (fallbackAttackPressed)
            return primaryAssignedId;

        return primaryAssignedId;
    }

    private AnimationClip ResolveAssignedAttackClip(string entryId)
    {
        ResolveCombatLoadoutRuntime();

        if (TryResolveCombinationParts(entryId, out string baseActionId, out string formSkillId, out _))
        {
            PlayerSkillDefinition formSkill = FindSkillRuntimeOrDefinition(formSkillId);
            if (formSkill != null && formSkill.animationClip != null)
                return formSkill.animationClip;

            PlayerBaseActionDefinition combinationBaseAction = FindBaseActionRuntimeOrDefinition(baseActionId);
            if (combinationBaseAction != null && combinationBaseAction.animationClip != null)
                return combinationBaseAction.animationClip;
        }

        PlayerBaseActionDefinition baseAction = ResolveAssignedBaseAction(entryId);
        if (baseAction != null)
            return baseAction.animationClip != null ? baseAction.animationClip : ResolveDefaultAttackStateClip();

        if (combatLoadoutRuntime != null)
        {
            PlayerSkillDefinition skill = combatLoadoutRuntime.FindSkillById(entryId);
            if (skill != null && skill.animationClip != null)
                return skill.animationClip;
        }

        PlayerSkillDefinition definitionSkill = FindSkillInDefinition(entryId);
        if (definitionSkill != null && definitionSkill.animationClip != null)
            return definitionSkill.animationClip;

        return ResolveDefaultAttackStateClip();
    }

    private int ResolveAssignedAttackStaminaCost(string entryId)
    {
        PlayerBaseActionDefinition baseAction = ResolveAssignedBaseAction(entryId);
        if (baseAction != null)
            return Mathf.Max(0, baseAction.staminaCost);
        return 0;
    }

    private PlayerBaseActionDefinition ResolveAssignedBaseAction(string entryId)
    {
        ResolveCombatLoadoutRuntime();

        if (TryResolveCombinationParts(entryId, out string baseActionId, out _, out _))
            return FindBaseActionRuntimeOrDefinition(baseActionId);

        bool hasSpecificEntry = !string.IsNullOrWhiteSpace(entryId);

        if (combatLoadoutRuntime == null)
        {
            if (hasSpecificEntry)
                return FindBaseActionInDefinition(entryId);
            return FindDefaultBaseActionFromDefinition();
        }

        if (hasSpecificEntry)
        {
            PlayerBaseActionDefinition explicitAction = combatLoadoutRuntime.FindBaseActionById(entryId);
            if (explicitAction != null)
                return explicitAction;

            PlayerBaseActionDefinition definitionAction = FindBaseActionInDefinition(entryId);
            if (definitionAction != null)
                return definitionAction;

            // entryId가 지정됐지만 base action에 없음 → 스킬일 수 있으므로 null 반환
            return null;
        }

        var actions = combatLoadoutRuntime.BaseActions;
        if (actions == null)
            return FindDefaultBaseActionFromDefinition();
        return FindPreferredBaseAction(actions) ?? FindDefaultBaseActionFromDefinition();
    }

    private void EnsureAttackOverrideController()
    {
        if (animator == null)
            return;

        RuntimeAnimatorController currentController = animator.runtimeAnimatorController;
        if (currentController == null)
        {
            _attackOverrideController = null;
            _baseRuntimeAnimatorController = null;
            _defaultAttackStateClip = null;
            _defaultWalkStateClip = null;
            _lastAppliedWalkOverrideSourceClip = null;
            _lastAppliedWalkOverrideClip = null;
            return;
        }

        RuntimeAnimatorController nextBaseController = currentController is AnimatorOverrideController existingOverride
            ? existingOverride.runtimeAnimatorController
            : currentController;

        if (_attackOverrideController == null || _baseRuntimeAnimatorController != nextBaseController)
        {
            _baseRuntimeAnimatorController = nextBaseController;
            _attackOverrideController = new AnimatorOverrideController(nextBaseController);
            animator.runtimeAnimatorController = _attackOverrideController;
            _lastAppliedOverrideClip = null; // 컨트롤러 재생성 시 캐시 초기화
            _defaultWalkStateClip = null;
            _lastAppliedWalkOverrideSourceClip = null;
            _lastAppliedWalkOverrideClip = null;
        }
        else if (animator.runtimeAnimatorController != _attackOverrideController)
        {
            animator.runtimeAnimatorController = _attackOverrideController;
        }

        _defaultAttackStateClip = ResolveDefaultAttackStateClip();
        if (_defaultAttackStateClip != null && _lastAppliedOverrideClip == null)
        {
            _attackOverrideController[_defaultAttackStateClip] = _defaultAttackStateClip;
            _lastAppliedOverrideClip = _defaultAttackStateClip;
        }
    }

    private AnimationClip ResolveDefaultAttackStateClip()
    {
        ResolveCombatLoadoutRuntime();
        RuntimeAnimatorController controller = _baseRuntimeAnimatorController ?? (animator != null ? animator.runtimeAnimatorController : null);
        AnimationClip controllerAttackClip = FindControllerAttackClip(controller);
        if (controllerAttackClip != null)
            return controllerAttackClip;

        if (combatLoadoutRuntime != null && combatLoadoutRuntime.BaseActions != null)
        {
            PlayerBaseActionDefinition runtimeDefaultAction = FindPreferredBaseAction(combatLoadoutRuntime.BaseActions);
            if (runtimeDefaultAction != null && runtimeDefaultAction.animationClip != null)
                return runtimeDefaultAction.animationClip;
        }

        PlayerBaseActionDefinition definitionAction = FindDefaultBaseActionFromDefinition();
        if (definitionAction != null && definitionAction.animationClip != null)
            return definitionAction.animationClip;

        return null;
    }

    private PlayerBaseActionDefinition FindBaseActionInDefinition(string entryId)
    {
        ResolveCombatLoadoutRuntime();
        if (playerDefinitionRuntime == null || playerDefinitionRuntime.Definition == null || playerDefinitionRuntime.Definition.BaseActions == null)
            return null;

        string normalized = string.IsNullOrWhiteSpace(entryId) ? string.Empty : entryId.Trim();
        if (string.IsNullOrEmpty(normalized))
            return null;

        var actions = playerDefinitionRuntime.Definition.BaseActions;
        for (int i = 0; i < actions.Count; i++)
        {
            PlayerBaseActionDefinition action = actions[i];
            if (action == null || !action.enabled || string.IsNullOrWhiteSpace(action.actionId))
                continue;

            if (string.Equals(action.actionId.Trim(), normalized, System.StringComparison.OrdinalIgnoreCase))
                return action;
        }

        return null;
    }

    private PlayerBaseActionDefinition FindBaseActionRuntimeOrDefinition(string actionId)
    {
        ResolveCombatLoadoutRuntime();

        if (combatLoadoutRuntime != null)
        {
            PlayerBaseActionDefinition runtimeAction = combatLoadoutRuntime.FindBaseActionById(actionId);
            if (runtimeAction != null)
                return runtimeAction;
        }

        return FindBaseActionInDefinition(actionId);
    }

    private PlayerSkillDefinition FindSkillInDefinition(string entryId)
    {
        ResolveCombatLoadoutRuntime();
        if (playerDefinitionRuntime == null || playerDefinitionRuntime.Definition == null || playerDefinitionRuntime.Definition.Skills == null)
            return null;

        string normalized = string.IsNullOrWhiteSpace(entryId) ? string.Empty : entryId.Trim();
        if (string.IsNullOrEmpty(normalized))
            return null;

        var skills = playerDefinitionRuntime.Definition.Skills;
        for (int i = 0; i < skills.Count; i++)
        {
            PlayerSkillDefinition skill = skills[i];
            if (skill == null || string.IsNullOrWhiteSpace(skill.skillId))
                continue;

            if (string.Equals(skill.skillId.Trim(), normalized, System.StringComparison.OrdinalIgnoreCase))
                return skill;
        }

        return null;
    }

    private PlayerSkillDefinition FindSkillRuntimeOrDefinition(string skillId)
    {
        ResolveCombatLoadoutRuntime();

        if (combatLoadoutRuntime != null)
        {
            PlayerSkillDefinition runtimeSkill = combatLoadoutRuntime.FindSkillById(skillId);
            if (runtimeSkill != null)
                return runtimeSkill;
        }

        return FindSkillInDefinition(skillId);
    }

    private PlayerSkillCombinationDefinition ResolveAssignedCombination(string entryId)
    {
        ResolveCombatLoadoutRuntime();

        if (combatLoadoutRuntime != null)
        {
            PlayerSkillCombinationDefinition runtimeCombination = combatLoadoutRuntime.FindCombinationById(entryId);
            if (runtimeCombination != null)
                return runtimeCombination;
        }

        return FindCombinationInDefinition(entryId);
    }

    private bool TryResolveCombinationParts(string entryId, out string baseActionId, out string formSkillId, out string bonusSkillId)
    {
        baseActionId = string.Empty;
        formSkillId = string.Empty;
        bonusSkillId = string.Empty;

        if (PlayerDefinition.TryParseRuntimeCombinationId(entryId, out baseActionId, out formSkillId, out bonusSkillId))
            return true;

        PlayerSkillCombinationDefinition preset = ResolveAssignedCombination(entryId);
        if (preset == null)
            return false;

        baseActionId = NormalizeAttackEntryId(preset.baseActionId);
        formSkillId = NormalizeAttackEntryId(preset.formSkillId);
        bonusSkillId = NormalizeAttackEntryId(preset.bonusSkillId);
        return !string.IsNullOrEmpty(baseActionId);
    }

    private PlayerSkillCombinationDefinition FindCombinationInDefinition(string entryId)
    {
        ResolveCombatLoadoutRuntime();
        if (playerDefinitionRuntime == null || playerDefinitionRuntime.Definition == null || playerDefinitionRuntime.Definition.SkillCombinations == null)
            return null;

        string normalized = string.IsNullOrWhiteSpace(entryId) ? string.Empty : entryId.Trim();
        if (string.IsNullOrEmpty(normalized))
            return null;

        var combinations = playerDefinitionRuntime.Definition.SkillCombinations;
        for (int i = 0; i < combinations.Count; i++)
        {
            PlayerSkillCombinationDefinition combination = combinations[i];
            if (combination == null || string.IsNullOrWhiteSpace(combination.combinationId))
                continue;

            if (string.Equals(combination.combinationId.Trim(), normalized, System.StringComparison.OrdinalIgnoreCase))
                return combination;
        }

        return null;
    }

    private string ResolveAssignedEntryId(bool primarySlot)
    {
        ResolveCombatLoadoutRuntime();

        string directAssignedId = primarySlot ? primaryAssignedAttackEntryId : secondaryAssignedAttackEntryId;
        if (!string.IsNullOrWhiteSpace(directAssignedId))
            return directAssignedId.Trim();

        string runtimeAssignedId = string.Empty;
        if (combatLoadoutRuntime != null)
            runtimeAssignedId = primarySlot ? combatLoadoutRuntime.PrimaryAssignedSkillId : combatLoadoutRuntime.SecondaryAssignedSkillId;

        if (!string.IsNullOrWhiteSpace(runtimeAssignedId))
            return runtimeAssignedId.Trim();

        string prefsAssignedId = LoadAssignedEntryIdFromPrefs(primarySlot);
        if (!string.IsNullOrWhiteSpace(prefsAssignedId))
            return prefsAssignedId.Trim();

        return string.Empty;
    }

    private string ResolveComposerAssignedEntryId()
    {
        if (!string.IsNullOrWhiteSpace(composerAssignedAttackEntryId))
            return composerAssignedAttackEntryId.Trim();

        string prefsAssignedId = LoadAssignedEntryIdFromPrefs(".skillSlot.composer");
        if (!string.IsNullOrWhiteSpace(prefsAssignedId))
            return prefsAssignedId.Trim();

        string defaultComposerId = ResolveDefaultComposerEntryId();
        if (!string.IsNullOrWhiteSpace(defaultComposerId))
        {
            composerAssignedAttackEntryId = defaultComposerId;
            return defaultComposerId;
        }

        return string.Empty;
    }

    private string ResolveDefaultComposerEntryId()
    {
        string baseActionId = ResolveDefaultComposerBaseActionId();
        if (string.IsNullOrWhiteSpace(baseActionId))
            return string.Empty;

        string formSkillId = ResolveDefaultComposerSkillId(PlayerSkillCategory.FormChange);
        string bonusSkillId = ResolveDefaultComposerSkillId(PlayerSkillCategory.BonusDamage);
        if (string.IsNullOrWhiteSpace(formSkillId) && string.IsNullOrWhiteSpace(bonusSkillId))
            return baseActionId.Trim();

        return PlayerDefinition.BuildRuntimeCombinationId(baseActionId, formSkillId, bonusSkillId);
    }

    private string ResolveDefaultComposerBaseActionId()
    {
        ResolveCombatLoadoutRuntime();

        PlayerBaseActionDefinition action = null;
        if (combatLoadoutRuntime != null && combatLoadoutRuntime.BaseActions != null)
            action = FindPreferredBaseAction(combatLoadoutRuntime.BaseActions);
        if (action == null)
            action = FindDefaultBaseActionFromDefinition();

        return action != null && !string.IsNullOrWhiteSpace(action.actionId) ? action.actionId.Trim() : string.Empty;
    }

    private string ResolveDefaultComposerSkillId(PlayerSkillCategory category)
    {
        ResolveCombatLoadoutRuntime();

        string runtimeSkillId = FindFirstEnabledSkillId(combatLoadoutRuntime != null ? combatLoadoutRuntime.Skills : null, category);
        if (!string.IsNullOrWhiteSpace(runtimeSkillId))
            return runtimeSkillId;

        if (playerDefinitionRuntime != null && playerDefinitionRuntime.Definition != null)
            return FindFirstEnabledSkillId(playerDefinitionRuntime.Definition.Skills, category);

        return string.Empty;
    }

    private static string FindFirstEnabledSkillId(System.Collections.Generic.IReadOnlyList<PlayerSkillDefinition> skills, PlayerSkillCategory category)
    {
        if (skills == null)
            return string.Empty;

        for (int i = 0; i < skills.Count; i++)
        {
            PlayerSkillDefinition skill = skills[i];
            if (skill == null || !skill.enabledByDefault || skill.skillCategory != category || string.IsNullOrWhiteSpace(skill.skillId))
                continue;

            return skill.skillId.Trim();
        }

        return string.Empty;
    }

    private string LoadAssignedEntryIdFromPrefs(bool primarySlot)
    {
        string suffix = primarySlot ? ".skillSlot.primary" : ".skillSlot.secondary";
        return LoadAssignedEntryIdFromPrefs(suffix);
    }

    private string LoadAssignedEntryIdFromPrefs(string suffix)
    {
        ResolveCombatLoadoutRuntime();

        string playerKey = string.Empty;
        if (playerDefinitionRuntime != null && playerDefinitionRuntime.Definition != null && !string.IsNullOrWhiteSpace(playerDefinitionRuntime.Definition.PlayerId))
            playerKey = playerDefinitionRuntime.Definition.PlayerId.Trim();
        else if (!string.IsNullOrWhiteSpace(gameObject.name))
            playerKey = gameObject.name.Trim();

        if (string.IsNullOrWhiteSpace(playerKey))
            return string.Empty;

        return PlayerPrefs.GetString($"samsara.{playerKey}{suffix}", string.Empty);
    }

    private void LoadAssignedAttackEntriesFromPrefs()
    {
        primaryAssignedAttackEntryId = LoadAssignedEntryIdFromPrefs(true);
        secondaryAssignedAttackEntryId = LoadAssignedEntryIdFromPrefs(false);
        composerAssignedAttackEntryId = LoadAssignedEntryIdFromPrefs(".skillSlot.composer");
    }

    public void SetAssignedAttackEntries(string nextPrimaryAssignedEntryId, string nextSecondaryAssignedEntryId)
    {
        primaryAssignedAttackEntryId = string.IsNullOrWhiteSpace(nextPrimaryAssignedEntryId) ? string.Empty : nextPrimaryAssignedEntryId.Trim();
        secondaryAssignedAttackEntryId = string.IsNullOrWhiteSpace(nextSecondaryAssignedEntryId) ? string.Empty : nextSecondaryAssignedEntryId.Trim();
        AttackDebugLog(
            "Assigned entries synced " +
            $"N='{NormalizeAttackEntryId(primaryAssignedAttackEntryId)}' M='{NormalizeAttackEntryId(secondaryAssignedAttackEntryId)}'");
    }

    public void SetComposerAttackEntry(string nextComposerAssignedEntryId)
    {
        composerAssignedAttackEntryId = string.IsNullOrWhiteSpace(nextComposerAssignedEntryId) ? string.Empty : nextComposerAssignedEntryId.Trim();
        AttackDebugLog($"Composer entry synced ','='{NormalizeAttackEntryId(composerAssignedAttackEntryId)}'");
    }

    private void QueueBufferedAttack(string entryId)
    {
        if (bufferedAttackWindowSeconds <= 0f)
            return;

        _bufferedAttackQueued = true;
        _bufferedAttackEntryId = NormalizeAttackEntryId(entryId);
        _bufferedAttackExpireAt = Time.time + bufferedAttackWindowSeconds;
        AttackDebugLog(
            "Attack buffered " +
            $"entry='{_bufferedAttackEntryId}' expiresAt={_bufferedAttackExpireAt:F3} {BuildAttackRuntimeSnapshot()}");
    }

    private bool TryConsumeBufferedAttack(out string entryId)
    {
        entryId = string.Empty;
        if (!_bufferedAttackQueued)
            return false;

        if (Time.time > _bufferedAttackExpireAt)
        {
            AttackDebugLog(
                "Buffered attack expired " +
                $"entry='{_bufferedAttackEntryId}' expiredAt={_bufferedAttackExpireAt:F3}");
            ClearBufferedAttack();
            return false;
        }

        entryId = _bufferedAttackEntryId;
        AttackDebugLog(
            "Buffered attack consumed " +
            $"entry='{entryId}' expiresAt={_bufferedAttackExpireAt:F3}");
        ClearBufferedAttack();
        return true;
    }

    private void ExpireBufferedAttackIfNeeded()
    {
        if (_bufferedAttackQueued && Time.time > _bufferedAttackExpireAt)
        {
            AttackDebugLog(
                "Buffered attack dropped before consume " +
                $"entry='{_bufferedAttackEntryId}' expiredAt={_bufferedAttackExpireAt:F3}");
            ClearBufferedAttack();
        }
    }

    private void ClearBufferedAttack()
    {
        _bufferedAttackQueued = false;
        _bufferedAttackEntryId = string.Empty;
        _bufferedAttackExpireAt = -1f;
    }

    private bool ShouldUseDirectAttackPlayback(AnimationClip clip)
    {
        if (!preferDirectAttackClipPlayback || clip == null)
            return false;

        return false;
    }

    private void StartDirectAttackPlayback(AnimationClip clip)
    {
        StartDirectAttackPlayback(clip, GetEffectiveAttackAnimationSpeed(), false);
    }

    private void StartDirectAttackPlayback(AnimationClip clip, float playbackSpeed, bool chargeHitReaction)
    {
        if (animator == null || clip == null)
            return;

        StopDirectAttackPlayback();

        _controllerBeforeDirectAttackPlayback = animator.runtimeAnimatorController;
        if (_controllerBeforeDirectAttackPlayback != null)
            animator.runtimeAnimatorController = null;

        _directAttackGraph = PlayableGraph.Create($"{name}_PlayerAttackGraph");
        _directAttackOutput = AnimationPlayableOutput.Create(
            _directAttackGraph,
            chargeHitReaction ? "PlayerChargeHit" : "PlayerAttack",
            animator);
        _directAttackPlayable = AnimationClipPlayable.Create(_directAttackGraph, clip);
        _directAttackPlayable.SetApplyFootIK(false);
        _directAttackPlayable.SetApplyPlayableIK(false);
        float safePlaybackSpeed = Mathf.Max(0.01f, playbackSpeed);
        _directAttackPlayable.SetSpeed(safePlaybackSpeed);
        _directAttackOutput.SetSourcePlayable(_directAttackPlayable);
        _directAttackGraph.Play();

        _activeDirectAttackClip = clip;
        _directPlaybackIsChargeHitReaction = chargeHitReaction;
        _directAttackStartTime = Time.time;
        _directAttackEndTime = Time.time + (clip.length / safePlaybackSpeed);
    }

    private void FlushPendingAttackTrigger()
    {
        if (!_attackTriggerPending || animator == null)
            return;
        if (_attackInputLocked)
        {
            if (!_attackPendingWaitLogged)
            {
                _attackPendingWaitLogged = true;
                AttackDebugLog("Pending attack waiting because attack lock is still active " + BuildAttackRuntimeSnapshot());
            }
            return; // 아직 이전 공격 중이면 대기
        }

        _attackTriggerPending = false;
        _attackPendingWaitLogged = false;
        // override가 이미 설정되어 있으므로 trigger만 발사
        int attackLayer = GetLayerIndex(animator, "AttackUpper");
        StartAnimatorRoutedAttack(attackLayer);
        AttackDebugLog(
            "Pending attack routed to animator state " +
            $"entry='{_attackTriggerPendingEntryId}' clip={DescribeClip(_attackTriggerPendingForClip)} layer={attackLayer} {BuildAttackRuntimeSnapshot()}");

        _attackInputLocked = true;
        _attackStateSeenForCurrentLock = false;
        _attackLockMinUntil = Time.time + 0.05f;
        _animUnfreezeUntil = Time.time + Mathf.Max(0.01f, attackUnfreezeSeconds);
        if (!IsLandingDamageOnlyAttackEntry(_attackTriggerPendingEntryId))
            RegisterPlayerAttackDamageSequence();
        _attackTriggerPendingForClip = null;
        ActivateAttackContext(_attackTriggerPendingEntryId);
        _attackTriggerPendingEntryId = string.Empty;
    }

    private void UpdateDirectAttackPlayback()
    {
        if (!IsDirectAttackPlaying())
            return;

        if (Time.time >= _directAttackEndTime)
            StopDirectAttackPlayback();
    }

    private bool IsDirectAttackPlaying()
    {
        return _directAttackGraph.IsValid() && _directAttackGraph.IsPlaying() && _activeDirectAttackClip != null;
    }

    private void StopDirectAttackPlayback()
    {
        if (_directAttackGraph.IsValid())
            _directAttackGraph.Destroy();

        if (animator != null && animator.runtimeAnimatorController == null && _controllerBeforeDirectAttackPlayback != null)
            animator.runtimeAnimatorController = _controllerBeforeDirectAttackPlayback;

        _directAttackGraph = default;
        _directAttackOutput = default;
        _directAttackPlayable = default;
        _activeDirectAttackClip = null;
        _controllerBeforeDirectAttackPlayback = null;
        _directAttackStartTime = -1f;
        _directAttackEndTime = -1f;
        _directPlaybackIsChargeHitReaction = false;
    }

    private PlayerBaseActionDefinition FindDefaultBaseActionFromDefinition()
    {
        ResolveCombatLoadoutRuntime();
        if (playerDefinitionRuntime == null || playerDefinitionRuntime.Definition == null || playerDefinitionRuntime.Definition.BaseActions == null)
            return null;

        var actions = playerDefinitionRuntime.Definition.BaseActions;
        return FindPreferredBaseAction(actions);
    }

    // clip이 바뀌었으면 override 설정 후 true 반환 (상태머신 리셋 발생 가능).
    // 같은 clip이면 false 반환 (리셋 없음).
    private bool ApplyAttackClipOverride(AnimationClip clip)
    {
        EnsureAttackOverrideController();
        if (_attackOverrideController == null || _defaultAttackStateClip == null)
        {
            AttackDebugWarning(
                "Attack clip override skipped because override controller or default attack clip is missing " +
                $"defaultClip={DescribeClip(_defaultAttackStateClip)} targetClip={DescribeClip(clip)}");
            return false;
        }

        AnimationClip target = clip != null ? clip : _defaultAttackStateClip;
        if (_lastAppliedOverrideClip == target)
        {
            AttackDebugLog(
                "Attack clip override unchanged " +
                $"defaultClip={DescribeClip(_defaultAttackStateClip)} targetClip={DescribeClip(target)}");
            return false; // 변경 없음 — 리셋 스킵
        }

        _attackOverrideController[_defaultAttackStateClip] = target;
        _lastAppliedOverrideClip = target;
        AttackDebugLog(
            "Attack clip override applied " +
            $"defaultClip={DescribeClip(_defaultAttackStateClip)} targetClip={DescribeClip(target)}");
        return true; // override 변경됨 — 상태머신 리셋 발생
    }

    private AnimationClip FindControllerAttackClip(RuntimeAnimatorController controller)
    {
        if (controller == null)
            return null;

        AnimationClip attackStateClip = null;
        AnimationClip triggerMatchClip = null;
        AnimationClip slashMatchClip = null;
        AnimationClip attackWordClip = null;

        string attackStateHint = string.IsNullOrWhiteSpace(attackStateName) ? string.Empty : attackStateName.ToLowerInvariant();
        string triggerHint = string.IsNullOrWhiteSpace(attackTriggerName) ? string.Empty : attackTriggerName.ToLowerInvariant();

        foreach (AnimationClip clip in controller.animationClips)
        {
            if (clip == null)
                continue;

            string clipName = clip.name != null ? clip.name.ToLowerInvariant() : string.Empty;
            if (attackStateClip == null && !string.IsNullOrEmpty(attackStateHint) && clipName.Contains(attackStateHint))
                attackStateClip = clip;
            if (triggerMatchClip == null && !string.IsNullOrEmpty(triggerHint) && clipName.Contains(triggerHint))
                triggerMatchClip = clip;
            if (slashMatchClip == null && clipName.Contains("slash"))
                slashMatchClip = clip;
            if (attackWordClip == null && clipName.Contains("attack"))
                attackWordClip = clip;
        }

        return attackStateClip ?? triggerMatchClip ?? slashMatchClip ?? attackWordClip;
    }

    private void OnDisable()
    {
        StageManager.OnStageLoaded -= HandleStageLoaded;
        if (_weaponRuntime != null)
            _weaponRuntime.SetWeaponVisualSuppressed(false);
        CancelInvoke(nameof(DeactivateAfterDeathAnimation));
        if (_boundHealth != null)
        {
            _boundHealth.OnDamageTakenDetailed -= HandleHealthDamageTakenDetailed;
            _boundHealth.OnDeath -= HandleHealthDeath;
            _boundHealth = null;
        }
        StopDirectAttackPlayback();
        ClearChargeHitReactionState();
        ClearAttackContext();
    }
}
