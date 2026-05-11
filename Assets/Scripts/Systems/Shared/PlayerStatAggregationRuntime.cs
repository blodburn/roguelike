using System;
using System.Collections.Generic;
using Core.Stats;
using UnityEngine;

namespace Systems.Shared
{
    [AddComponentMenu("SAMSARA/Systems/Player Stat Aggregation Runtime")]
    [DisallowMultipleComponent]
    public class PlayerStatAggregationRuntime : MonoBehaviour
    {
        [SerializeField] private BaseStatComponent baseStatComponent;
        [SerializeField] private BaseStatData baseStatsTemplate;
        [SerializeField] private bool captureCurrentStatsAsBaseOnAwake = true;
        [SerializeField] private bool rebuildOnAwake = true;
        [SerializeField] private bool includeModifierSourcesOnChildren = true;
        [SerializeField] private List<MonoBehaviour> explicitModifierSources = new List<MonoBehaviour>();
        [SerializeField] private bool logAppliedSources;

        private BaseStatData _capturedBaseStats;
        private readonly List<IRuntimeModifierSource> _runtimeSources = new List<IRuntimeModifierSource>();
        private readonly List<RuntimeModifierSet> _modifierBuffer = new List<RuntimeModifierSet>();
        private bool _isInitialized;

        public IReadOnlyList<IRuntimeModifierSource> RuntimeSources => _runtimeSources;
        public bool IsInitialized => _isInitialized;

        public bool TryGetBaseStatsClone(out BaseStatData baseStats)
        {
            baseStats = ResolveBaseStats();
            return baseStats != null;
        }

        private void Awake()
        {
            ResolveReferences();

            if (captureCurrentStatsAsBaseOnAwake)
                CaptureCurrentStatsAsBase();

            if (rebuildOnAwake)
                RebuildStats();

            _isInitialized = true;
        }

        public void CaptureCurrentStatsAsBase()
        {
            ResolveReferences();
            if (baseStatsTemplate != null)
            {
                _capturedBaseStats = baseStatsTemplate.Clone();
                return;
            }

            if (baseStatComponent != null && baseStatComponent.RuntimeStats != null)
                _capturedBaseStats = baseStatComponent.RuntimeStats.Clone();
        }

        [ContextMenu("Rebuild Aggregated Stats")]
        public void RebuildStats()
        {
            ResolveReferences();
            RefreshModifierSources();

            BaseStatData effective = ResolveBaseStats();
            if (effective == null)
                return;

            _modifierBuffer.Clear();
            for (int i = 0; i < _runtimeSources.Count; i++)
            {
                IRuntimeModifierSource source = _runtimeSources[i];
                if (source == null || !source.IsModifierSourceEnabled)
                    continue;

                if (!source.TryBuildRuntimeModifierSet(out RuntimeModifierSet modifierSet) || modifierSet == null || !modifierSet.enabled)
                    continue;

                _modifierBuffer.Add(modifierSet.Clone());
            }

            _modifierBuffer.Sort(CompareModifierSet);
            for (int i = 0; i < _modifierBuffer.Count; i++)
            {
                RuntimeModifierSet modifierSet = _modifierBuffer[i];
                if (modifierSet.bonuses == null)
                    continue;

                modifierSet.bonuses.ApplyTo(effective);
            }

            effective.Normalize();
            if (baseStatComponent != null)
                baseStatComponent.Apply(effective);

            if (logAppliedSources)
                Debug.Log($"[PlayerStatAggregationRuntime] Applied {_modifierBuffer.Count} modifier sets on {name}.", this);
        }

        public void RefreshModifierSources()
        {
            _runtimeSources.Clear();
            HashSet<MonoBehaviour> visited = new HashSet<MonoBehaviour>();

            for (int i = 0; i < explicitModifierSources.Count; i++)
                TryAddSource(explicitModifierSources[i], visited);

            if (!includeModifierSourcesOnChildren)
                return;

            MonoBehaviour[] attachedBehaviours = GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < attachedBehaviours.Length; i++)
                TryAddSource(attachedBehaviours[i], visited);
        }

        private BaseStatData ResolveBaseStats()
        {
            if (baseStatsTemplate != null)
                return baseStatsTemplate.Clone();

            if (_capturedBaseStats != null)
                return _capturedBaseStats.Clone();

            if (baseStatComponent != null && baseStatComponent.RuntimeStats != null)
                return baseStatComponent.RuntimeStats.Clone();

            return null;
        }

        private void TryAddSource(MonoBehaviour behaviour, HashSet<MonoBehaviour> visited)
        {
            if (behaviour == null || !visited.Add(behaviour))
                return;

            if (ReferenceEquals(behaviour, this))
                return;

            if (behaviour is IRuntimeModifierSource runtimeSource)
                _runtimeSources.Add(runtimeSource);
        }

        private void ResolveReferences()
        {
            if (baseStatComponent == null)
                baseStatComponent = GetComponent<BaseStatComponent>();
        }

        private static int CompareModifierSet(RuntimeModifierSet a, RuntimeModifierSet b)
        {
            if (ReferenceEquals(a, b))
                return 0;
            if (a == null)
                return 1;
            if (b == null)
                return -1;

            int priorityCompare = a.priority.CompareTo(b.priority);
            if (priorityCompare != 0)
                return priorityCompare;

            return string.Compare(a.sourceId, b.sourceId, StringComparison.OrdinalIgnoreCase);
        }
    }
}
