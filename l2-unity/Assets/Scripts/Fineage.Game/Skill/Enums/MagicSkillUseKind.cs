/// <summary>Local presentation class for Interlude <c>MagicSkillUse</c> (charge / potion / cast).</summary>
public enum MagicSkillUseKind
{
    /// <summary>A DTO nobody classified yet (default value); reading <see cref="MagicSkillUseDto.Kind"/> in this state throws.</summary>
    Unclassified = 0,
    Charge,
    Potion,
    Cast,
    Presentation,
    /// <summary>Interlude toggle (skillgrp operate_type 3): no animation, cast bar, cast art or hero voice.</summary>
    Toggle,
}
