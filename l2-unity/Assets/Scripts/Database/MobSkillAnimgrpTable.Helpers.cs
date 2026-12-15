using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed partial class MobSkillAnimgrpTable
{
    public bool TryGetSequence(int npcId, int skillId, out string sequence)
    {
        return _sequences.TryGetValue(Key(npcId, skillId), out sequence);
    }

    /// <summary>
    /// The one rule for "the retail row names a body sequence": a row exists and its seq_name is not empty
    /// (retail rows with an empty seq_name, e.g. npc 31863 skills 4262-4266, author no body animation).
    /// </summary>
    public bool NamesBodySequence(int npcId, int skillId, out string sequence)
    {
        return TryGetSequence(npcId, skillId, out sequence) && !string.IsNullOrWhiteSpace(sequence);
    }

    private static long Key(int npcId, int skillId)
    {
        return ((long)(uint)npcId << 32) | (uint)skillId;
    }
}
