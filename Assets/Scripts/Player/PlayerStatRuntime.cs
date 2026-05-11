using Combat;
using Core.Stats;
using UnityEngine;
using UnityEngine.Serialization;
using UI;

namespace Player
{
    [AddComponentMenu("SAMSARA/Player/Player Stat Runtime")]
    [DisallowMultipleComponent]
    public class PlayerStatRuntime : MonoBehaviour
    {
        [Header("Base Stat")]
        [SerializeField] private string baseStatKeyId = "player_yacha";
        [SerializeField] private bool loadAndApplyOnAwake = true;
        [SerializeField] private bool applyCurrentStatsOnEnable = true;
        [SerializeField] private bool healToFullWhenApplied = true;

        [Header("Base Stat Loader")]
        [SerializeField] private BaseStatSourceMode sourceMode = BaseStatSourceMode.JsonFileByKeyId;
        [SerializeField] private string resourcesKeyedFolderPath = "Data/Stats";
        [SerializeField] private BaseStatJsonLoader baseStatLoader;
        [SerializeField] private BaseStatComponent baseStatComponent;

        [Header("Apply To Player")]
        [SerializeField] private global::PlayerMovement playerMovement;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private bool applyMoveSpeed = true;
        [SerializeField] private bool applyRunSpeed = true;
        [SerializeField] private bool applyAttackSpeed = true;
        [SerializeField] private bool preserveCurrentRunSpeedRatio = true;
        [SerializeField, Min(1f)] private float runSpeedMultiplier = 2f;
        [SerializeField] private Health health;
        [SerializeField] private bool autoAddHealthIfMissing = true;
        [SerializeField] private Stamina stamina;
        [SerializeField] private bool autoAddStaminaIfMissing = true;
        [FormerlySerializedAs("objectHpBarController")]
        [SerializeField] private UIUXController uiuxController;
        [FormerlySerializedAs("autoAddObjectHpBarControllerIfMissing")]
        [SerializeField] private bool autoAddUIUXControllerIfMissing = true;

        [Header("Debug")]
        [SerializeField] private bool logApply;
        [SerializeField] private int appliedHealth;
        [SerializeField] private int appliedMana;
        [SerializeField] private int appliedStamina;
        [SerializeField] private int appliedAttack;
        [SerializeField] private int appliedDefense;
        [SerializeField] private float appliedMoveSpeed;
        [SerializeField] private float appliedRunSpeed;
        [SerializeField] private float appliedHitRatePercent;
        [SerializeField] private float appliedCriticalChancePercent;
        [SerializeField] private float appliedCriticalDamagePercent;
        [SerializeField] private float appliedAttackSpeedPercent;
        [SerializeField] private float appliedCooldownReductionPercent;
        [SerializeField] private float appliedLuck;
        [SerializeField] private float appliedStaminaRegenPerSecond;

        private bool _subscribed;
        private bool _hasRunRatio;
        private float _runRatio = 2f;

        private void Awake()
        {
            EnsureReferences();
            SubscribeToBaseStat();

            if (loadAndApplyOnAwake)
                ReloadAndApply();
        }

        private void OnEnable()
        {
            EnsureReferences();
            SubscribeToBaseStat();

            if (applyCurrentStatsOnEnable)
                ApplyFromBaseStats(healToFullWhenApplied);
        }

        private void OnDisable()
        {
            UnsubscribeFromBaseStat();
        }

        [ContextMenu("Reload Base Stats And Apply")]
        public void ReloadAndApply()
        {
            EnsureReferences();
            ConfigureLoader();

            if (baseStatLoader != null)
                baseStatLoader.TryLoad();

            ApplyFromBaseStats(healToFullWhenApplied);
        }

        private void EnsureReferences()
        {
            if (baseStatComponent == null)
                baseStatComponent = GetComponent<BaseStatComponent>();
            if (baseStatComponent == null)
                baseStatComponent = gameObject.AddComponent<BaseStatComponent>();

            if (baseStatLoader == null)
                baseStatLoader = GetComponent<BaseStatJsonLoader>();
            if (baseStatLoader == null)
                baseStatLoader = gameObject.AddComponent<BaseStatJsonLoader>();

            if (playerMovement == null)
                playerMovement = GetComponent<global::PlayerMovement>();
            if (playerController == null)
                playerController = GetComponent<PlayerController>();

            if (health == null)
                health = GetComponent<Health>();
            if (health == null && autoAddHealthIfMissing)
                health = gameObject.AddComponent<Health>();

            if (stamina == null)
                stamina = GetComponent<Stamina>();
            if (stamina == null && autoAddStaminaIfMissing)
                stamina = gameObject.AddComponent<Stamina>();

            if (uiuxController == null)
                uiuxController = GetComponent<UIUXController>();
            if (uiuxController == null && autoAddUIUXControllerIfMissing)
                uiuxController = gameObject.AddComponent<UIUXController>();

            ConfigureLoader();
            CaptureRunRatioIfNeeded();
        }

        private void ConfigureLoader()
        {
            if (baseStatLoader == null)
                return;

            baseStatLoader.SetTarget(baseStatComponent);
            baseStatLoader.KeyId = string.IsNullOrWhiteSpace(baseStatKeyId) ? "player_yacha" : baseStatKeyId.Trim();
            baseStatLoader.SourceMode = sourceMode;
            baseStatLoader.ResourcesKeyedFolderPath = string.IsNullOrWhiteSpace(resourcesKeyedFolderPath) ? "Data/Stats" : resourcesKeyedFolderPath.Trim();
            baseStatLoader.LoadOnAwake = false;
        }

        private void SubscribeToBaseStat()
        {
            if (_subscribed || baseStatComponent == null)
                return;

            baseStatComponent.OnStatsApplied += HandleBaseStatsApplied;
            _subscribed = true;
        }

        private void UnsubscribeFromBaseStat()
        {
            if (!_subscribed || baseStatComponent == null)
                return;

            baseStatComponent.OnStatsApplied -= HandleBaseStatsApplied;
            _subscribed = false;
        }

        private void HandleBaseStatsApplied(BaseStatData _)
        {
            ApplyFromBaseStats(healToFullWhenApplied);
        }

        private void ApplyFromBaseStats(bool healToFull)
        {
            if (baseStatComponent == null || baseStatComponent.RuntimeStats == null)
                return;

            BaseStatData stats = baseStatComponent.RuntimeStats;
            appliedHealth = stats.GetEffectiveMaxHealth();
            appliedMana = stats.GetEffectiveMana();
            appliedStamina = stats.GetEffectiveMaxStamina();
            appliedAttack = stats.GetEffectiveAttackPower();
            appliedDefense = stats.GetEffectiveDefense();
            appliedHitRatePercent = stats.GetEffectiveHitRatePercent();
            appliedCriticalChancePercent = stats.GetEffectiveCriticalChancePercent();
            appliedCriticalDamagePercent = stats.GetEffectiveCriticalDamagePercent();
            appliedAttackSpeedPercent = stats.GetEffectiveAttackSpeedPercent();
            appliedCooldownReductionPercent = stats.GetEffectiveCooldownReductionPercent();
            appliedLuck = stats.GetEffectiveLuck();
            appliedStaminaRegenPerSecond = stats.GetEffectiveVitalityRegenPerSecond();

            float effectiveMoveSpeed = stats.GetEffectiveMoveSpeed();
            float runRatio = preserveCurrentRunSpeedRatio
                ? Mathf.Max(1f, _runRatio)
                : Mathf.Max(1f, runSpeedMultiplier);

            if (playerMovement != null && applyMoveSpeed && effectiveMoveSpeed > 0f)
            {
                float newMoveSpeed = Mathf.Max(0.1f, effectiveMoveSpeed);
                playerMovement.moveSpeed = newMoveSpeed;

                if (applyRunSpeed)
                {
                    playerMovement.runSpeed = Mathf.Max(newMoveSpeed, newMoveSpeed * runRatio);
                }
            }

            if (playerController != null && applyMoveSpeed && effectiveMoveSpeed > 0f)
            {
                float newMoveSpeed = Mathf.Max(0.1f, effectiveMoveSpeed);
                playerController.MoveSpeed = newMoveSpeed;
                if (applyRunSpeed)
                    playerController.RunSpeedMultiplier = runRatio;
            }

            if (playerMovement != null && applyAttackSpeed)
                playerMovement.runtimeAttackSpeedPercent = Mathf.Max(0f, appliedAttackSpeedPercent);

            if (health != null && appliedHealth > 0)
                health.SetMaxHealth(appliedHealth, healToFull);
            if (stamina != null)
            {
                stamina.SetMaxStamina(appliedStamina, healToFull);
                stamina.SetRegenPerSecond(appliedStaminaRegenPerSecond);
            }

            ConfigurePlayerObjectBars();

            if (playerMovement != null)
            {
                appliedMoveSpeed = playerMovement.moveSpeed;
                appliedRunSpeed = playerMovement.runSpeed;
            }
            else if (playerController != null)
            {
                appliedMoveSpeed = playerController.MoveSpeed;
                appliedRunSpeed = playerController.MoveSpeed * playerController.RunSpeedMultiplier;
            }
            else
            {
                appliedMoveSpeed = 0f;
                appliedRunSpeed = 0f;
            }

            if (logApply)
            {
                Debug.Log(
                    $"[PlayerStatRuntime] Applied key={stats.keyId}, hp={appliedHealth}, mp={appliedMana}, st={appliedStamina}, stRegen={appliedStaminaRegenPerSecond:F2}/s, atk={appliedAttack}, def={appliedDefense}, hit={appliedHitRatePercent:F2}%, crit={appliedCriticalChancePercent:F2}%, atkSpd={appliedAttackSpeedPercent:F2}%, move={appliedMoveSpeed:F2}, run={appliedRunSpeed:F2}",
                    this);
            }
        }

        private void ConfigurePlayerObjectBars()
        {
            if (uiuxController == null)
                return;

            uiuxController.SetBindings(health, stamina, transform);
            uiuxController.SetBarVisibility(false, true);
            uiuxController.RefreshImmediate();
        }

        private void CaptureRunRatioIfNeeded()
        {
            if (_hasRunRatio)
                return;

            if (playerMovement != null)
            {
                float baseMove = Mathf.Max(0.01f, playerMovement.moveSpeed);
                _runRatio = Mathf.Max(1f, playerMovement.runSpeed / baseMove);
                _hasRunRatio = true;
                return;
            }

            if (playerController != null)
            {
                _runRatio = Mathf.Max(1f, playerController.RunSpeedMultiplier);
                _hasRunRatio = true;
                return;
            }

            _hasRunRatio = true;
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(baseStatKeyId))
                baseStatKeyId = "player_yacha";
            if (string.IsNullOrWhiteSpace(resourcesKeyedFolderPath))
                resourcesKeyedFolderPath = "Data/Stats";
            runSpeedMultiplier = Mathf.Max(1f, runSpeedMultiplier);
        }
    }
}
