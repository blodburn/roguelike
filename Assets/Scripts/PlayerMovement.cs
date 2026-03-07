using UnityEngine;
using UnityEngine.Serialization;
using InputSystem;
using Player;
using UI;

/// <summary>
/// Minimal movement controller for the Player root.
/// - Uses CharacterController for stable collision.
/// - Keyboard (WASD/Arrows) + optional InputReader.Instance.MovementInput.
/// - Double-tap (same direction) to run while held.
/// - Freeze pose on stop (no Idle transitions required).
/// - Attack: press N to trigger "h_slash".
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
    public bool snapToWalkPoseWhenStopFromRun = true;

    [Tooltip("Animator state name for walk pose snapping (must match state name in Animator).")]
    public string walkStateName = "yacha_walk";

    [Tooltip("Animator state name for run detection (must match state name in Animator).")]
    public string runStateName = "yacha_run";

    [Tooltip("Animator idle state name used when stopping (must match state name in Animator).")]
    public string idleStateName = "Idle";

    [Header("h_slash")]
    public KeyCode attackKey = KeyCode.N;
    [Tooltip("Allow InputReader attack (Space/Mouse) as fallback trigger.")]
    public bool useInputReaderAttackFallback = true;

    [Tooltip("Animator Trigger name used by AnyState -> attack transition.")]
    public string attackTriggerName = "h_slash";

    [Tooltip("Animator state name of the attack animation.")]
    public string attackStateName = "yacha_h_slash";

    [Tooltip("Legacy option kept for inspector compatibility.")]
    public float attackUnfreezeSeconds = 0.15f;

    [FormerlySerializedAs("attackAnimationSpeed")]
    [Min(0.1f)]
    [Tooltip("Playback speed multiplier while h_slash animation is active.")]
    public float h_slashAnimationSpeed = 1.35f;
    [Tooltip("Applied from PlayerStatRuntime. 0 means no bonus.")]
    public float runtimeAttackSpeedPercent = 0f;

    [Header("Camera-relative movement")]
    public Transform cameraTransform;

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
    public bool lockAnimatedModelRootXZOnly = true;

    [Tooltip("Minimum local-space delta before applying lock.")]
    public float modelRootLockTolerance = 0.0001f;

    [Tooltip("Optional animated bone name hint to lock local XZ drift (e.g. Hips, Armature).")]
    public string driftBoneNameHint = "Hips";

    [Tooltip("If true, lock the hinted drift bone local XZ as well.")]
    public bool lockDriftBoneXZ = true;

    [Tooltip("If drift bone is not found by humanoid/hint, detect the most likely moving parent bone at runtime.")]
    public bool autoDetectDriftBone = true;

    [Tooltip("Minimum local XZ drift required for runtime drift-bone auto detection.")]
    public float autoDetectDriftThreshold = 0.0003f;

    private Animator animator;
    private CharacterController cc;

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

    private float _animUnfreezeUntil = -1f;
    private bool _wasMoving = false;
    private bool _wasRunning = false;
    private bool _wasAttackStateActive = false;
    private bool _attackInputLocked = false;
    private bool _attackStateSeenForCurrentLock = false;
    private float _attackLockMinUntil = -1f;
    private Vector3 _authoritativePosition;
    private Quaternion _authoritativeRotation;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (autoEnsurePlayerStatRuntime && GetComponent<PlayerStatRuntime>() == null)
            gameObject.AddComponent<PlayerStatRuntime>();
        TryBindAnimator(true);
        _authoritativePosition = transform.position;
        _authoritativeRotation = transform.rotation;

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

    }

    void Update()
    {
        TryBindAnimator(false);

        bool attackHeld = Input.GetKey(attackKey);
        bool keyboardAttackPressed = Input.GetKeyDown(attackKey) || (!_prevAttackHeld && attackHeld);
        _prevAttackHeld = attackHeld;

        bool fallbackAttackHeld = false;
        bool fallbackAttackPressed = false;
        if (useInputReaderAttackFallback && InputReader.Instance != null)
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

        bool rawAttackPressed = keyboardAttackPressed || fallbackAttackPressed;

        // Ignore new attack input while an attack animation is active/in transition.
        bool attackPressed = rawAttackPressed && !_attackInputLocked;

        if (attackPressed)
        {
            _attackInputLocked = true;
            _attackStateSeenForCurrentLock = false;
            _attackLockMinUntil = Time.time + 0.05f;
            _animUnfreezeUntil = Time.time + Mathf.Max(0.01f, attackUnfreezeSeconds);
            LastAttackSequence++;
            LastAttackTime = Time.time;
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

        if (downDir != Vector2Int.zero)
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

            float speed = isRunning ? runSpeed : moveSpeed;
            cc.Move(move * (speed * Time.deltaTime));

            if (move.sqrMagnitude > 0.0001f)
            {
                Quaternion target = Quaternion.LookRotation(move, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, rotateSpeed * Time.deltaTime);
            }
        }

        // Animator
        if (animator != null)
        {
            animator.applyRootMotion = false;

            // Stop transition rule:
            // - walk -> stop: keep current pose
            // - run  -> stop: reset to Idle start pose
            bool justStopped = _wasMoving && !isMoving;
            if (justStopped && _wasRunning && HasState(animator, 0, idleStateName))
                animator.Play(idleStateName, 0, 0f);

            int attackLayer = GetLayerIndex(animator, "AttackUpper");

            // Fire attack trigger (primary path)
            bool hasAttackTrigger = HasParameter(animator, attackTriggerName, AnimatorControllerParameterType.Trigger);
            if (attackPressed && hasAttackTrigger)
            {
                animator.ResetTrigger(attackTriggerName);
                animator.SetTrigger(attackTriggerName);
            }

            // Fallback: only if trigger param is missing.
            if (attackPressed && !hasAttackTrigger && !string.IsNullOrEmpty(attackStateName))
            {
                if (attackLayer >= 0)
                    animator.Play(attackStateName, attackLayer, 0f);
                else
                    animator.Play(attackStateName, 0, 0f);
            }

            // Keep attack animation playing fully even when locomotion is stopped.
            int attackQueryLayer = attackLayer >= 0 ? attackLayer : 0;
            bool isAttackStateActive = IsStateActive(animator, attackQueryLayer, attackStateName);
            bool attackJustFinished = _wasAttackStateActive && !isAttackStateActive;
            bool isAttackTransitioning = animator.IsInTransition(attackQueryLayer);

            if (_attackInputLocked && (isAttackStateActive || isAttackTransitioning))
                _attackStateSeenForCurrentLock = true;

            if (_attackInputLocked && _attackStateSeenForCurrentLock && attackJustFinished)
            {
                _attackInputLocked = false;
                _attackStateSeenForCurrentLock = false;
            }
            else if (_attackInputLocked &&
                     !_attackStateSeenForCurrentLock &&
                     Time.time >= _attackLockMinUntil &&
                     !isAttackStateActive &&
                     !isAttackTransitioning)
            {
                _attackInputLocked = false;
            }

            // Enable overlay layer only while attack is active/transitioning.
            if (attackLayer >= 0)
            {
                bool attackLayerActive = attackPressed || isAttackStateActive || animator.IsInTransition(attackLayer);
                animator.SetLayerWeight(attackLayer, attackLayerActive ? 1f : 0f);
            }

            // After attack ends, return to initial Idle pose when standing still.
            if (attackJustFinished && !isMoving && HasState(animator, 0, idleStateName))
                animator.Play(idleStateName, 0, 0f);

            // Stop animation playback when there's no input and no active attack playback.
            bool shouldFreezeAnim =
                freezePoseOnStop &&
                !isMoving &&
                Time.time >= _animUnfreezeUntil &&
                !isAttackStateActive;
            if (shouldFreezeAnim)
            {
                animator.speed = 0f;
            }
            else
            {
                bool attackPlaybackActive = attackPressed || isAttackStateActive || animator.IsInTransition(attackQueryLayer);
                animator.speed = attackPlaybackActive ? GetEffectiveAttackAnimationSpeed() : 1f;
            }
            _wasAttackStateActive = isAttackStateActive;

            // Update locomotion params (if they exist)
            if (HasParameter(animator, "IsWalking", AnimatorControllerParameterType.Bool))
                animator.SetBool("IsWalking", isMoving && !isRunning);
            if (HasParameter(animator, "IsRunning", AnimatorControllerParameterType.Bool))
                animator.SetBool("IsRunning", isRunning);
        }

        _wasMoving = isMoving;
        _wasRunning = isRunning;
        _authoritativePosition = transform.position;
        _authoritativeRotation = transform.rotation;
    }

    void LateUpdate()
    {
        TryBindAnimator(false);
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
            _animatedRoot.localPosition = p;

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

            // Final world-space guard: keep drift bone fixed to its original player-local XZ.
            Vector3 curLocal = transform.InverseTransformPoint(_driftBone.position);
            float lx = curLocal.x - _driftBonePlayerLocalPos.x;
            float lz = curLocal.z - _driftBonePlayerLocalPos.z;
            if (Mathf.Abs(lx) > modelRootLockTolerance || Mathf.Abs(lz) > modelRootLockTolerance)
            {
                Vector3 worldDelta = transform.TransformVector(new Vector3(lx, 0f, lz));
                _animatedRoot.position -= worldDelta;
            }
        }

        if (lockPlayerTransformToController)
        {
            transform.SetPositionAndRotation(_authoritativePosition, _authoritativeRotation);
        }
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
        _warnedNoAnimator = false;

        // Clear any stale triggers on (re)bind.
        if (HasParameter(animator, attackTriggerName, AnimatorControllerParameterType.Trigger))
            animator.ResetTrigger(attackTriggerName);

        _animatedRoot = animator.transform;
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
        int shortHash = Animator.StringToHash(stateName);
        int fullHash = Animator.StringToHash("Base Layer." + stateName);
        return anim.HasState(layer, shortHash) || anim.HasState(layer, fullHash);
    }

    private static bool IsStateActive(Animator anim, int layer, string stateName)
    {
        if (anim == null || string.IsNullOrEmpty(stateName)) return false;
        if (layer < 0 || layer >= anim.layerCount) return false;

        string layerName = anim.GetLayerName(layer);
        int shortHash = Animator.StringToHash(stateName);
        int fullHash = Animator.StringToHash(layerName + "." + stateName);

        AnimatorStateInfo current = anim.GetCurrentAnimatorStateInfo(layer);
        if (current.shortNameHash == shortHash || current.fullPathHash == fullHash)
            return true;

        if (!anim.IsInTransition(layer)) return false;

        AnimatorStateInfo next = anim.GetNextAnimatorStateInfo(layer);
        return next.shortNameHash == shortHash || next.fullPathHash == fullHash;
    }

    private float GetEffectiveAttackAnimationSpeed()
    {
        float bonusPercent = Mathf.Max(0f, runtimeAttackSpeedPercent);
        float multiplier = 1f + bonusPercent * 0.01f;
        return Mathf.Clamp(Mathf.Max(0.1f, h_slashAnimationSpeed) * multiplier, 0.1f, 5f);
    }
}
