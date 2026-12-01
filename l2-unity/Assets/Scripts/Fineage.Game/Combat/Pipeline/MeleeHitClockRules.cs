using System.Collections.Generic;

/// <summary>
/// [agent 1] Pure rules of the melee hit clock. The hit is released by the playing clip's AnimNotify_AttackShot
/// (Engine.u/AnimNotify_AttackShot.uc), never by a timer; a clip that cannot release one is a data error.
/// </summary>
public static class MeleeHitClockRules
{
    public const string AttackShotClass = "AnimNotify_AttackShot";

    /// <summary>
    /// A sequence classified Attack whose notify rows contain no AttackShot cannot release a booked hit.
    /// (81 of 1262 atk/spatk sequences in anim-sequence-notifies.tsv: skill clips and a few bosses.)
    /// </summary>
    public static bool AttackClipLacksShot(string sequence, IReadOnlyList<string> notifyClassNames)
    {
        if (CombatSequenceClassifier.Classify(sequence) != CombatSequenceKind.Attack)
            return false;
        if (notifyClassNames == null)
            return true;
        for (int i = 0; i < notifyClassNames.Count; i++)
        {
            if (notifyClassNames[i] == AttackShotClass)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Mobius keeps the soulshot charge on a miss (the row still carries the USESS bit because the swing was charged).
    /// A miss row neither plays the consume flash nor changes the attacker's charged state.
    /// </summary>
    public static bool MissRowTouchesSoulshot(bool miss) => !miss;
}
