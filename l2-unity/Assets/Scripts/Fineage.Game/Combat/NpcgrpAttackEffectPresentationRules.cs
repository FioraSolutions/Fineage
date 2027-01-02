/// <summary>
/// Shared npcgrp <c>attack_effect</c> presentation (mob aggro puff) rules used by combat stance VFX and EditMode tests.
/// </summary>
public static class NpcgrpAttackEffectPresentationRules
{
    public static EffectAttachmentPoint AttachmentPoint { get; } = EffectAttachmentPoint.TargetOverHead;

    public static bool TryParseLineageEffectClass(string attackEffectField, out string shortClass)
    {
        shortClass = null;
        if (string.IsNullOrWhiteSpace(attackEffectField))
            return false;

        int dot = attackEffectField.LastIndexOf('.');
        shortClass = dot >= 0 && dot < attackEffectField.Length - 1
            ? attackEffectField.Substring(dot + 1)
            : attackEffectField;
        return !string.IsNullOrWhiteSpace(shortClass);
    }
}