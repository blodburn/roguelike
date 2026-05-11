namespace Systems.Shared
{
    public interface IRuntimeModifierSource
    {
        string ModifierSourceId { get; }
        int ModifierPriority { get; }
        bool IsModifierSourceEnabled { get; }

        bool TryBuildRuntimeModifierSet(out RuntimeModifierSet modifierSet);
    }
}
