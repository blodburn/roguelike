using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "SAMSARA/NPC/NPC Definition", fileName = "NpcDefinition_")]
public class NpcDefinition : ScriptableObject
{
    [SerializeField] private string npcId = "npc_01";
    [SerializeField] private string displayName = "NPC 01";
    [SerializeField] private Sprite portraitSprite;
    [SerializeField] private Texture2D portraitTexture;
    [SerializeField] private List<string> aliases = new List<string>();
    [TextArea(2, 6)]
    [SerializeField] private string notes = string.Empty;

    public string NpcId => npcId;
    public string DisplayName => displayName;
    public Sprite PortraitSprite => portraitSprite;
    public Texture2D PortraitTexture => portraitTexture;
    public IReadOnlyList<string> Aliases => aliases;
    public string Notes => notes;

    public void SetIdentity(string nextNpcId, string nextDisplayName)
    {
        npcId = string.IsNullOrWhiteSpace(nextNpcId) ? "npc" : nextNpcId.Trim();
        displayName = string.IsNullOrWhiteSpace(nextDisplayName) ? npcId : nextDisplayName.Trim();
    }

    public void SetPortrait(Sprite nextPortraitSprite, Texture2D nextPortraitTexture)
    {
        portraitSprite = nextPortraitSprite;
        portraitTexture = nextPortraitTexture;
    }

    public void SetNotes(string nextNotes)
    {
        notes = string.IsNullOrWhiteSpace(nextNotes) ? string.Empty : nextNotes.Trim();
    }

    public bool MatchesToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return false;

        string normalized = token.Trim();
        if (string.Equals(npcId, normalized, StringComparison.OrdinalIgnoreCase))
            return true;
        if (string.Equals(displayName, normalized, StringComparison.OrdinalIgnoreCase))
            return true;

        for (int i = 0; i < aliases.Count; i++)
        {
            if (string.Equals(aliases[i], normalized, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private void OnValidate()
    {
        npcId = string.IsNullOrWhiteSpace(npcId) ? "npc" : npcId.Trim();
        displayName = string.IsNullOrWhiteSpace(displayName) ? npcId : displayName.Trim();
        notes = string.IsNullOrWhiteSpace(notes) ? string.Empty : notes.Trim();

        if (aliases == null)
            aliases = new List<string>();

        for (int i = aliases.Count - 1; i >= 0; i--)
        {
            string alias = aliases[i];
            if (string.IsNullOrWhiteSpace(alias))
            {
                aliases.RemoveAt(i);
                continue;
            }

            aliases[i] = alias.Trim();
        }
    }
}
