using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Enemy
{
    [DisallowMultipleComponent]
    public class EnemyAnimationBridge : MonoBehaviour
    {
        [Header("Animator")]
        [SerializeField] private Animator animator;
        [SerializeField] private bool autoResolveAnimator = true;
        [SerializeField] private bool preferDirectClipPlayback = false;

        [Header("Parameters")]
        [SerializeField] private string movingBoolParameter = "IsMoving";
        [SerializeField] private string runningBoolParameter = "IsRunning";
        [SerializeField] private string deadBoolParameter = "IsDead";
        [SerializeField] private string attackTriggerParameter = "Attack";
        [SerializeField] private string attackVariantIntParameter = "AttackVariant";
        [SerializeField] private string moveSpeedFloatParameter = "MoveSpeed";
        [SerializeField, Min(1)] private int attackVariantCount = 1;

        [Header("Clips")]
        [SerializeField] private AnimationClip idleClip;
        [SerializeField] private AnimationClip walkClip;
        [SerializeField] private AnimationClip runClip;
        [SerializeField] private List<AnimationClip> attackClips = new List<AnimationClip>();
        [SerializeField] private AnimationClip deathClip;

        [Header("Sounds")]
        [SerializeField] private AudioClip idleSoundClip;
        [SerializeField] private AudioClip walkSoundClip;
        [SerializeField] private AudioClip runSoundClip;
        [SerializeField] private List<AudioClip> attackSoundClips = new List<AudioClip>();
        [SerializeField] private AudioClip deathSoundClip;

        private readonly Dictionary<string, AnimatorControllerParameterType> _paramTypes =
            new Dictionary<string, AnimatorControllerParameterType>();

        private bool _resolved;
        private bool _isMoving;
        private bool _isRunning;
        private bool _isDead;
        private float _moveSpeedValue;
        private float _actionEndTime;
        private bool _holdActionPose;
        private AnimationClip _currentActionClip;
        private AnimationClip _currentOverlayActionClip;
        private bool _animatorActionSpeedOverrideActive;
        private float _animatorActionRestoreTime;
        private PlayableGraph _graph;
        private AnimationLayerMixerPlayable _rootMixer;
        private AnimationMixerPlayable _locomotionMixer;
        private AnimationClipPlayable _idlePlayable;
        private AnimationClipPlayable _walkPlayable;
        private AnimationClipPlayable _runPlayable;
        private AnimationClipPlayable _actionPlayable;
        private AnimationClipPlayable _overlayActionPlayable;
        private AnimationPlayableOutput _output;
        private bool _directPlaybackActive;
        private int _activeLocomotionInput = -1;
        private RuntimeAnimatorController _controllerBeforeDirectPlayback;
        private float _overlayActionEndTime;
        private AvatarMask _upperBodyAvatarMask;

        private AudioSource _audioSource;
        private bool _soundTrackMoving;
        private bool _soundTrackRunning;

        public void SetAnimatorReference(Animator targetAnimator)
        {
            if (animator != targetAnimator)
                DestroyDirectPlaybackGraph();

            animator = targetAnimator;
            _resolved = false;
            EnsureDefaultConfiguration();
            ResolveAnimatorIfNeeded();
            RestoreAnimatorControllerIfNeeded();
        }

        public void SetPreferDirectClipPlayback(bool value)
        {
            if (preferDirectClipPlayback == value)
                return;

            preferDirectClipPlayback = value;
            if (!preferDirectClipPlayback)
            {
                DestroyDirectPlaybackGraph();
                RestoreAnimatorControllerIfNeeded();
            }
        }

        public void SetMoving(bool value)
        {
            if (!_soundTrackMoving && value)
                PlaySound(walkSoundClip);
            else if (_soundTrackMoving && !value)
                PlaySound(idleSoundClip);
            _soundTrackMoving = value;
            if (!value)
                _soundTrackRunning = false;

            ResolveAnimatorIfNeeded();
            if (TryUseDirectClipPlayback())
            {
                _isMoving = value;
                if (!value)
                    _isRunning = false;
                UpdateLocomotionPlayback();
                return;
            }

            if (!HasParameter(movingBoolParameter, AnimatorControllerParameterType.Bool))
                return;

            animator.SetBool(movingBoolParameter, value);
            if (!value)
                SetRunning(false);
        }

        public void SetRunning(bool value)
        {
            if (!_soundTrackRunning && value && _soundTrackMoving)
                PlaySound(runSoundClip);
            _soundTrackRunning = value;

            ResolveAnimatorIfNeeded();
            if (TryUseDirectClipPlayback())
            {
                _isRunning = value;
                UpdateLocomotionPlayback();
                return;
            }

            if (!HasParameter(runningBoolParameter, AnimatorControllerParameterType.Bool))
                return;

            animator.SetBool(runningBoolParameter, value);
        }

        public void SetDead(bool value)
        {
            if (value)
                PlaySound(deathSoundClip);

            ResolveAnimatorIfNeeded();
            if (TryUseDirectClipPlayback())
            {
                _isDead = value;
                if (value)
                    PlayActionClip(deathClip, holdLastFrame: true);
                else
                {
                    StopOverlayActionPlayback();
                    StopActionPlayback();
                    UpdateLocomotionPlayback();
                }
                return;
            }

            if (!HasParameter(deadBoolParameter, AnimatorControllerParameterType.Bool))
                return;

            animator.SetBool(deadBoolParameter, value);
        }

        public void TriggerAttack()
        {
            TriggerAttack(-1, 1f, EnemyAttackKind.Melee);
        }

        public void TriggerAttack(int variantIndex)
        {
            TriggerAttack(variantIndex, 1f, EnemyAttackKind.Melee);
        }

        public void TriggerAttack(int variantIndex, float speedMultiplier)
        {
            TriggerAttack(variantIndex, speedMultiplier, EnemyAttackKind.Melee);
        }

        public void TriggerAttack(int variantIndex, float speedMultiplier, EnemyAttackKind attackKind)
        {
            ResolveAnimatorIfNeeded();
            if (TryUseDirectClipPlayback())
            {
                int directVariantCount = Mathf.Max(1, attackVariantCount);
                int directResolvedVariant = variantIndex;
                if (directResolvedVariant < 0)
                    directResolvedVariant = directVariantCount > 1 ? Random.Range(0, directVariantCount) : 0;
                directResolvedVariant = Mathf.Clamp(directResolvedVariant, 0, directVariantCount - 1);
                AnimationClip clip = ResolveAttackClip(directResolvedVariant);
                if (clip != null)
                {
                    float resolvedSpeedMultiplier = Mathf.Max(0.01f, speedMultiplier);
                    if (ShouldUseUpperBodyOverlay(attackKind))
                        PlayOverlayActionClip(clip, resolvedSpeedMultiplier);
                    else
                        PlayActionClip(clip, holdLastFrame: false, resolvedSpeedMultiplier);
                }
                PlaySound(ResolveAttackSoundClip(directResolvedVariant));
                return;
            }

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

            if (animator != null)
            {
                float resolvedSpeedMultiplier = Mathf.Max(0.01f, speedMultiplier);
                animator.speed = resolvedSpeedMultiplier;
                _animatorActionSpeedOverrideActive = true;
                AnimationClip clip = ResolveAttackClip(resolvedVariant);
                float clipLength = clip != null ? Mathf.Max(0.05f, clip.length / resolvedSpeedMultiplier) : 0.4f;
                _animatorActionRestoreTime = Time.time + clipLength;
            }

            animator.ResetTrigger(attackTriggerParameter);
            animator.SetTrigger(attackTriggerParameter);
            PlaySound(ResolveAttackSoundClip(resolvedVariant));
        }

        public int AttackVariantCount => Mathf.Max(1, attackVariantCount);

        public bool HasIdleClip => idleClip != null;
        public bool HasWalkClip => walkClip != null;
        public bool HasRunClip => runClip != null;
        public bool HasDeathClip => deathClip != null;
        public float DeathClipDuration => deathClip != null ? Mathf.Max(0.05f, deathClip.length) : 0f;
        public bool HasLocomotionClips => idleClip != null || walkClip != null || runClip != null;
        public bool HasAttackClips
        {
            get
            {
                if (attackClips == null)
                    return false;

                for (int i = 0; i < attackClips.Count; i++)
                {
                    if (attackClips[i] != null)
                        return true;
                }

                return false;
            }
        }

        public bool HasAnyConfiguredClips => HasLocomotionClips || HasAttackClips || HasDeathClip;
        public bool PreferDirectClipPlayback => preferDirectClipPlayback;

        public float GetAttackClipDuration(int variantIndex, float speedMultiplier = 1f)
        {
            AnimationClip clip = ResolveAttackClip(variantIndex);
            if (clip == null)
                return 0f;

            return Mathf.Max(0.05f, clip.length / Mathf.Max(0.01f, speedMultiplier));
        }

        public bool HasAttackClipVariant(int variantIndex)
        {
            if (attackClips == null || variantIndex < 0 || variantIndex >= attackClips.Count)
                return false;

            return attackClips[variantIndex] != null;
        }

        public Animator RuntimeAnimator
        {
            get
            {
                ResolveAnimatorIfNeeded();
                return animator;
            }
        }

        public void SetAttackVariantCount(int count)
        {
            attackVariantCount = Mathf.Max(1, count);
        }

        public void ConfigureClips(
            AnimationClip idle,
            AnimationClip walk,
            AnimationClip run,
            IReadOnlyList<AnimationClip> attacks,
            AnimationClip death)
        {
            EnsureDefaultConfiguration();

            // Keep the serialized/user-selected mode. Runtime configuration
            // should not silently override playback mode based on transient
            // Animator state, otherwise imported monsters can appear to ignore
            // their configured controller/clips and fall back unpredictably.

            idleClip = idle;
            walkClip = walk;
            runClip = run;
            deathClip = death;

            if (attackClips == null)
                attackClips = new List<AnimationClip>();
            else
                attackClips.Clear();

            if (attacks != null)
            {
                for (int i = 0; i < attacks.Count; i++)
                {
                    if (attacks[i] != null)
                        attackClips.Add(attacks[i]);
                }
            }

            attackVariantCount = Mathf.Max(1, attackClips.Count);
            if (Application.isPlaying)
            {
                if (preferDirectClipPlayback)
                {
                    DestroyDirectPlaybackGraph();
                    RebuildDirectPlaybackGraph();
                }
                else
                {
                    DestroyDirectPlaybackGraph();
                    RestoreAnimatorControllerIfNeeded();
                }
            }
        }

        public void SetApplyRootMotion(bool value)
        {
            ResolveAnimatorIfNeeded();
            if (animator == null)
                return;

            animator.applyRootMotion = value;
        }

        public void SetMoveSpeed(float value)
        {
            ResolveAnimatorIfNeeded();
            _moveSpeedValue = Mathf.Max(0f, value);
            if (TryUseDirectClipPlayback())
            {
                UpdateLocomotionPlayback();
                return;
            }

            if (!HasParameter(moveSpeedFloatParameter, AnimatorControllerParameterType.Float))
                return;

            animator.SetFloat(moveSpeedFloatParameter, value);
        }

        public void ConfigureSounds(
            AudioClip idle,
            AudioClip walk,
            AudioClip run,
            IReadOnlyList<AudioClip> attacks,
            AudioClip death)
        {
            idleSoundClip = idle;
            walkSoundClip = walk;
            runSoundClip = run;
            deathSoundClip = death;

            if (attackSoundClips == null)
                attackSoundClips = new List<AudioClip>();
            else
                attackSoundClips.Clear();

            if (attacks != null)
                for (int i = 0; i < attacks.Count; i++)
                    attackSoundClips.Add(attacks[i]);

            Debug.Log($"[EnemyAnimationBridge] ConfigureSounds on {name}: idle={idle?.name ?? "NULL"}, walk={walk?.name ?? "NULL"}, run={run?.name ?? "NULL"}, attackCount={attacks?.Count ?? 0}, death={death?.name ?? "NULL"}");
        }

        private void Awake()
        {
            EnsureDefaultConfiguration();
            EnsureAudioSource();
            ResolveAnimatorIfNeeded();
            if (Application.isPlaying && preferDirectClipPlayback)
                RebuildDirectPlaybackGraph();
            else
                RestoreAnimatorControllerIfNeeded();

            DisableRootMotionIfPossible();
        }

        private void OnEnable()
        {
            EnsureDefaultConfiguration();
            EnsureAudioSource();
            ResolveAnimatorIfNeeded();
            if (Application.isPlaying && preferDirectClipPlayback)
                RebuildDirectPlaybackGraph();
            else
                RestoreAnimatorControllerIfNeeded();

            DisableRootMotionIfPossible();
        }

        private void OnValidate()
        {
            EnsureDefaultConfiguration();
        }

        private void Update()
        {
            if (_animatorActionSpeedOverrideActive && Time.time >= _animatorActionRestoreTime)
            {
                if (animator != null)
                    animator.speed = 1f;
                _animatorActionSpeedOverrideActive = false;
                _animatorActionRestoreTime = 0f;
            }

            if (!_directPlaybackActive)
                return;

            if (_isDead)
                return;

            if (_currentActionClip != null && !_holdActionPose && Time.time >= _actionEndTime)
                StopActionPlayback();
            if (_currentOverlayActionClip != null && Time.time >= _overlayActionEndTime)
                StopOverlayActionPlayback();

            if (_currentActionClip == null)
                UpdateLocomotionPlayback();
        }

        private void OnDisable()
        {
            DestroyDirectPlaybackGraph();
        }

        private void OnDestroy()
        {
            DestroyDirectPlaybackGraph();
        }

        private void EnsureDefaultConfiguration()
        {
            if (string.IsNullOrWhiteSpace(movingBoolParameter))
                movingBoolParameter = "IsMoving";
            if (string.IsNullOrWhiteSpace(runningBoolParameter))
                runningBoolParameter = "IsRunning";
            if (string.IsNullOrWhiteSpace(deadBoolParameter))
                deadBoolParameter = "IsDead";
            if (string.IsNullOrWhiteSpace(attackTriggerParameter))
                attackTriggerParameter = "Attack";
            if (string.IsNullOrWhiteSpace(attackVariantIntParameter))
                attackVariantIntParameter = "AttackVariant";
            if (string.IsNullOrWhiteSpace(moveSpeedFloatParameter))
                moveSpeedFloatParameter = "MoveSpeed";
            if (attackVariantCount <= 0)
                attackVariantCount = 1;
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
            if (animator != null && animator.runtimeAnimatorController != null)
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

        private bool TryUseDirectClipPlayback()
        {
            if (!preferDirectClipPlayback)
                return false;
            if (!Application.isPlaying)
                return false;

            RebuildDirectPlaybackGraph();
            return _directPlaybackActive;
        }

        private bool HasAnyDirectClip()
        {
            if (idleClip != null || walkClip != null || runClip != null || deathClip != null)
                return true;
            if (attackClips == null)
                return false;

            for (int i = 0; i < attackClips.Count; i++)
            {
                if (attackClips[i] != null)
                    return true;
            }

            return false;
        }

        private void RebuildDirectPlaybackGraph()
        {
            ResolveAnimatorIfNeeded();
            if (animator == null || !HasAnyDirectClip())
            {
                DestroyDirectPlaybackGraph();
                return;
            }
            if (!preferDirectClipPlayback)
                return;

            if (_directPlaybackActive)
                return;

            DestroyDirectPlaybackGraph();

            _graph = PlayableGraph.Create($"{name}_EnemyAnimBridge");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

            _output = AnimationPlayableOutput.Create(_graph, "Animation", animator);
            _rootMixer = AnimationLayerMixerPlayable.Create(_graph, 3);
            _locomotionMixer = AnimationMixerPlayable.Create(_graph, 3, true);

            _idlePlayable = CreateClipPlayable(_graph, idleClip);
            _walkPlayable = CreateClipPlayable(_graph, walkClip);
            _runPlayable = CreateClipPlayable(_graph, runClip);

            ConnectLocomotionInput(_idlePlayable, 0);
            ConnectLocomotionInput(_walkPlayable, 1);
            ConnectLocomotionInput(_runPlayable, 2);

            _graph.Connect(_locomotionMixer, 0, _rootMixer, 0);
            _rootMixer.SetInputWeight(0, 1f);
            _rootMixer.SetInputWeight(1, 0f);
            _rootMixer.SetInputWeight(2, 0f);

            _upperBodyAvatarMask = BuildUpperBodyAvatarMask(animator);
            if (_upperBodyAvatarMask != null)
                _rootMixer.SetLayerMaskFromAvatarMask(1, _upperBodyAvatarMask);

            _output.SetSourcePlayable(_rootMixer);
            animator.applyRootMotion = false;
            if (animator.runtimeAnimatorController != null)
                _controllerBeforeDirectPlayback = animator.runtimeAnimatorController;
            animator.runtimeAnimatorController = null;
            animator.Rebind();
            _graph.Play();
            _directPlaybackActive = true;
            _activeLocomotionInput = -1;
            _currentActionClip = null;
            _currentOverlayActionClip = null;
            _holdActionPose = false;
            _overlayActionEndTime = 0f;
            UpdateLocomotionPlayback();
        }

        private void RestoreAnimatorControllerIfNeeded()
        {
            ResolveAnimatorIfNeeded();
            if (animator == null)
                return;
            if (animator.runtimeAnimatorController != null)
                return;
            if (_controllerBeforeDirectPlayback == null)
                return;

            animator.runtimeAnimatorController = _controllerBeforeDirectPlayback;
            animator.Rebind();
            _resolved = false;
            ResolveAnimatorIfNeeded();
            DisableRootMotionIfPossible();
        }

        private void DisableRootMotionIfPossible()
        {
            if (animator == null)
                return;

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        private void DestroyDirectPlaybackGraph()
        {
            if (_graph.IsValid())
                _graph.Destroy();

            _directPlaybackActive = false;
            _currentActionClip = null;
            _holdActionPose = false;
            _actionEndTime = 0f;
            _idlePlayable = default;
            _walkPlayable = default;
            _runPlayable = default;
            _actionPlayable = default;
            _overlayActionPlayable = default;
            _rootMixer = default;
            _locomotionMixer = default;
            _currentOverlayActionClip = null;
            _overlayActionEndTime = 0f;
            _upperBodyAvatarMask = null;
            _activeLocomotionInput = -1;
        }

        private static AnimationClipPlayable CreateClipPlayable(PlayableGraph graph, AnimationClip clip)
        {
            if (clip == null)
                return default;

            AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, clip);
            return playable;
        }

        private void ConnectLocomotionInput(AnimationClipPlayable playable, int inputIndex)
        {
            if (!playable.IsValid())
                return;

            _graph.Connect(playable, 0, _locomotionMixer, inputIndex);
            _locomotionMixer.SetInputWeight(inputIndex, 0f);
        }

        private void UpdateLocomotionPlayback()
        {
            if (!_directPlaybackActive || _isDead)
                return;
            if (_currentActionClip != null)
                return;

            bool useRun = _isMoving && _isRunning && runClip != null;
            bool useWalk = _isMoving && !useRun && walkClip != null;
            bool useIdle = !useWalk && !useRun && idleClip != null;
            int activeLocomotionInput = useRun ? 2 : useWalk ? 1 : useIdle ? 0 : -1;

            _rootMixer.SetInputWeight(0, 1f);
            _rootMixer.SetInputWeight(1, 0f);
            _locomotionMixer.SetInputWeight(0, useIdle ? 1f : 0f);
            _locomotionMixer.SetInputWeight(1, useWalk ? 1f : 0f);
            _locomotionMixer.SetInputWeight(2, useRun ? 1f : 0f);

            if (_walkPlayable.IsValid())
                _walkPlayable.SetSpeed(CalculateLocomotionPlaybackSpeed(false));
            if (_runPlayable.IsValid())
                _runPlayable.SetSpeed(CalculateLocomotionPlaybackSpeed(true));

            if (activeLocomotionInput != _activeLocomotionInput)
            {
                ResetLocomotionPlayableTime(activeLocomotionInput);
                _activeLocomotionInput = activeLocomotionInput;
            }

            MaintainLocomotionLoop(activeLocomotionInput);
        }

        private bool ShouldUseUpperBodyOverlay(EnemyAttackKind attackKind)
        {
            if (!_directPlaybackActive || _upperBodyAvatarMask == null)
                return false;
            if (!HasLocomotionClips)
                return false;

            return attackKind == EnemyAttackKind.Ranged || attackKind == EnemyAttackKind.Magic;
        }

        private float CalculateLocomotionPlaybackSpeed(bool running)
        {
            float baseline = running ? 4.5f : 2.6f;
            if (_moveSpeedValue <= 0.01f)
                return 1f;
            return Mathf.Clamp(_moveSpeedValue / baseline, 0.6f, 2.2f);
        }

        private AnimationClip ResolveAttackClip(int variantIndex)
        {
            if (attackClips == null || attackClips.Count == 0)
                return null;

            int validCount = 0;
            for (int i = 0; i < attackClips.Count; i++)
            {
                if (attackClips[i] != null)
                    validCount++;
            }

            if (validCount <= 0)
                return null;

            int safeIndex = Mathf.Clamp(variantIndex, 0, attackClips.Count - 1);
            if (attackClips[safeIndex] != null)
                return attackClips[safeIndex];

            for (int i = 0; i < attackClips.Count; i++)
            {
                if (attackClips[i] != null)
                    return attackClips[i];
            }

            return null;
        }

        private void ResetLocomotionPlayableTime(int inputIndex)
        {
            switch (inputIndex)
            {
                case 0:
                    ResetPlayableTime(_idlePlayable);
                    break;
                case 1:
                    ResetPlayableTime(_walkPlayable);
                    break;
                case 2:
                    ResetPlayableTime(_runPlayable);
                    break;
            }
        }

        private void MaintainLocomotionLoop(int inputIndex)
        {
            switch (inputIndex)
            {
                case 0:
                    MaintainPlayableLoop(_idlePlayable, idleClip);
                    break;
                case 1:
                    MaintainPlayableLoop(_walkPlayable, walkClip);
                    break;
                case 2:
                    MaintainPlayableLoop(_runPlayable, runClip);
                    break;
            }
        }

        private static void ResetPlayableTime(AnimationClipPlayable playable)
        {
            if (!playable.IsValid())
                return;

            playable.SetTime(0d);
            playable.SetDone(false);
        }

        private static void MaintainPlayableLoop(AnimationClipPlayable playable, AnimationClip clip)
        {
            if (!playable.IsValid() || clip == null)
                return;

            double clipLength = Mathf.Max(0.05f, clip.length);
            double currentTime = playable.GetTime();
            if (double.IsNaN(currentTime) || double.IsInfinity(currentTime))
            {
                playable.SetTime(0d);
                playable.SetDone(false);
                return;
            }

            if (currentTime < clipLength)
                return;

            playable.SetTime(currentTime % clipLength);
            playable.SetDone(false);
        }

        private void PlayActionClip(AnimationClip clip, bool holdLastFrame, float speedMultiplier = 1f)
        {
            if (!_directPlaybackActive || clip == null)
                return;

            StopOverlayActionPlayback();

            if (_actionPlayable.IsValid())
            {
                _rootMixer.DisconnectInput(2);
                _graph.DestroySubgraph(_actionPlayable);
                _actionPlayable = default;
            }

            _actionPlayable = AnimationClipPlayable.Create(_graph, clip);
            _graph.Connect(_actionPlayable, 0, _rootMixer, 2);
            _rootMixer.SetInputWeight(0, 0f);
            _rootMixer.SetInputWeight(1, 0f);
            _rootMixer.SetInputWeight(2, 1f);
            _actionPlayable.SetSpeed(Mathf.Max(0.01f, speedMultiplier));
            _currentActionClip = clip;
            _holdActionPose = holdLastFrame;
            _actionEndTime = Time.time + Mathf.Max(0.05f, clip.length / Mathf.Max(0.01f, speedMultiplier));
        }

        private void StopActionPlayback()
        {
            if (_actionPlayable.IsValid())
            {
                _rootMixer.DisconnectInput(2);
                _graph.DestroySubgraph(_actionPlayable);
                _actionPlayable = default;
            }

            _currentActionClip = null;
            _holdActionPose = false;
            _actionEndTime = 0f;
            if (animator != null)
                animator.speed = 1f;
            _animatorActionSpeedOverrideActive = false;
            _animatorActionRestoreTime = 0f;
            UpdateLocomotionPlayback();
        }

        private void PlayOverlayActionClip(AnimationClip clip, float speedMultiplier)
        {
            if (!_directPlaybackActive || clip == null)
                return;

            if (_overlayActionPlayable.IsValid())
            {
                _rootMixer.DisconnectInput(1);
                _graph.DestroySubgraph(_overlayActionPlayable);
                _overlayActionPlayable = default;
            }

            _overlayActionPlayable = AnimationClipPlayable.Create(_graph, clip);
            _graph.Connect(_overlayActionPlayable, 0, _rootMixer, 1);
            _rootMixer.SetInputWeight(0, 1f);
            _rootMixer.SetInputWeight(1, 1f);
            _rootMixer.SetInputWeight(2, 0f);
            _overlayActionPlayable.SetSpeed(Mathf.Max(0.01f, speedMultiplier));
            _currentOverlayActionClip = clip;
            _overlayActionEndTime = Time.time + Mathf.Max(0.05f, clip.length / Mathf.Max(0.01f, speedMultiplier));
        }

        private void StopOverlayActionPlayback()
        {
            if (_overlayActionPlayable.IsValid())
            {
                _rootMixer.DisconnectInput(1);
                _graph.DestroySubgraph(_overlayActionPlayable);
                _overlayActionPlayable = default;
            }

            _currentOverlayActionClip = null;
            _overlayActionEndTime = 0f;
            if (_currentActionClip == null)
                UpdateLocomotionPlayback();
        }

        private bool HasParameter(string name, AnimatorControllerParameterType expectedType)
        {
            if (animator == null || string.IsNullOrWhiteSpace(name))
                return false;

            if (!_paramTypes.TryGetValue(name, out AnimatorControllerParameterType actualType))
                return false;

            return actualType == expectedType;
        }

        private AudioClip ResolveAttackSoundClip(int variantIndex)
        {
            if (attackSoundClips == null || attackSoundClips.Count == 0)
                return null;
            int idx = Mathf.Clamp(variantIndex, 0, attackSoundClips.Count - 1);
            return attackSoundClips[idx];
        }

        private void EnsureAudioSource()
        {
            if (_audioSource != null)
                return;
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
                _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 1f;
            _audioSource.rolloffMode = AudioRolloffMode.Linear;
            _audioSource.minDistance = 1f;
            _audioSource.maxDistance = 20f;
        }

        private void PlaySound(AudioClip clip)
        {
            if (clip == null)
                return;

            EnsureAudioSource();
            if (_audioSource == null)
            {
                Debug.LogWarning($"[EnemyAnimationBridge] PlaySound on {name}: AudioSource is NULL");
                return;
            }
            Debug.Log($"[EnemyAnimationBridge] PlaySound on {name}: playing '{clip.name}', vol={_audioSource.volume}, mute={_audioSource.mute}, spatialBlend={_audioSource.spatialBlend}");
            _audioSource.PlayOneShot(clip);
        }

        private static AvatarMask BuildUpperBodyAvatarMask(Animator targetAnimator)
        {
            if (targetAnimator == null)
                return null;

            AvatarMask mask = new AvatarMask();
            if (targetAnimator.isHuman)
            {
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, false);
                mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, false);
                return mask;
            }

            Transform root = targetAnimator.transform;
            mask.AddTransformPath(root, true);
            bool anyActive = false;
            for (int i = 0; i < mask.transformCount; i++)
            {
                string path = mask.GetTransformPath(i).ToLowerInvariant();
                bool isLeg =
                    path.Contains("hip") ||
                    path.Contains("pelvis") ||
                    path.Contains("thigh") ||
                    path.Contains("upleg") ||
                    path.Contains("leg") ||
                    path.Contains("calf") ||
                    path.Contains("knee") ||
                    path.Contains("foot") ||
                    path.Contains("toe");
                bool isUpper =
                    path.Contains("spine") ||
                    path.Contains("chest") ||
                    path.Contains("neck") ||
                    path.Contains("head") ||
                    path.Contains("shoulder") ||
                    path.Contains("clav") ||
                    path.Contains("arm") ||
                    path.Contains("forearm") ||
                    path.Contains("hand") ||
                    path.Contains("finger");

                bool active = isUpper && !isLeg;
                mask.SetTransformActive(i, active);
                anyActive |= active;
            }

            return anyActive ? mask : null;
        }
    }
}
