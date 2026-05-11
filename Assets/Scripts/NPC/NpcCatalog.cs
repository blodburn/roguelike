using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "SAMSARA/NPC/NPC Catalog", fileName = "NpcCatalog")]
public class NpcCatalog : ScriptableObject
{
    [SerializeField] private List<NpcDefinition> npcs = new List<NpcDefinition>();

    public IReadOnlyList<NpcDefinition> Npcs => npcs;
    public int Count => npcs.Count;

    public NpcDefinition GetAt(int index)
    {
        if (index < 0 || index >= npcs.Count)
            return null;

        return npcs[index];
    }

    public NpcDefinition GetById(string npcId)
    {
        if (string.IsNullOrWhiteSpace(npcId))
            return null;

        string key = npcId.Trim();
        for (int i = 0; i < npcs.Count; i++)
        {
            NpcDefinition definition = npcs[i];
            if (definition == null)
                continue;
            if (string.Equals(definition.NpcId, key, StringComparison.OrdinalIgnoreCase))
                return definition;
        }

        return null;
    }

    public NpcDefinition Resolve(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        string key = token.Trim();
        for (int i = 0; i < npcs.Count; i++)
        {
            NpcDefinition definition = npcs[i];
            if (definition == null)
                continue;
            if (definition.MatchesToken(key))
                return definition;
        }

        return null;
    }

    private void OnValidate()
    {
        if (npcs == null)
            npcs = new List<NpcDefinition>();

        for (int i = npcs.Count - 1; i >= 0; i--)
        {
            if (npcs[i] == null)
                npcs.RemoveAt(i);
        }
    }
}
