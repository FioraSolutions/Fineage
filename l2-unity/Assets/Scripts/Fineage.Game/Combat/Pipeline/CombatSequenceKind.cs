using System;

public enum CombatSequenceKind
{
    Other = 0,
    Attack = 1,
    Death = 2,
    Rebirth = 3,
}

/// <summary>Which combat phase an animation sequence belongs to (by its ukx name). One-shot rules hang off this.</summary>
public static class CombatSequenceClassifier
{
    public static CombatSequenceKind Classify(string sequence)
    {
        if (string.IsNullOrEmpty(sequence))
            return CombatSequenceKind.Other;
        if (StartsWith(sequence, "death"))
            return CombatSequenceKind.Death;
        if (StartsWith(sequence, "rebirth"))
            return CombatSequenceKind.Rebirth;
        if (StartsWith(sequence, "atk") && !StartsWith(sequence, "atkwait"))
            return CombatSequenceKind.Attack;
        if (StartsWith(sequence, "spatk"))
            return CombatSequenceKind.Attack;
        return CombatSequenceKind.Other;
    }

    static bool StartsWith(string s, string prefix) =>
        s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Pawn attack voice by weapon class. The class comes from the swing sequence (Atk01_1HS_FFighter, Atk02_2HS_..., Atk01_Pole_...);
/// a soulshot swing uses the Special bank (FHFighter_1H_S_Atk_*). A sequence with no weapon class (NPC) uses the plain Atk bank.
/// </summary>
public static class AttackVoiceSelector
{
    public static CharacterSoundEvent Resolve(string sequence, bool soulshot)
    {
        string s = sequence ?? string.Empty;
        if (Contains(s, "_2HS") || Contains(s, "_2H"))
            return soulshot ? CharacterSoundEvent.Atk_2H_S : CharacterSoundEvent.Atk_2H;
        if (Contains(s, "_Pole"))
            return soulshot ? CharacterSoundEvent.Atk_Pole_S : CharacterSoundEvent.Atk_Pole;
        if (Contains(s, "_1HS") || Contains(s, "_1H") || Contains(s, "_Dual") || Contains(s, "_Hand"))
            return soulshot ? CharacterSoundEvent.Atk_1H_S : CharacterSoundEvent.Atk_1H;
        return CharacterSoundEvent.Atk;
    }

    static bool Contains(string s, string part) =>
        s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
}
