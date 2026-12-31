/// <summary>Which skillsoundgrp phase a weapon-charge sound belongs to (cast vs shot consume).</summary>
public enum WeaponChargeAudioPhase
{
    /// <summary>MagicSkillUse charge: SkillSoundGrp cast token at activation only.</summary>
    Activation,
    /// <summary>Melee / physical skill swing consume: SkillSoundGrp shot on Attack row hit.</summary>
    MeleeImpactConsume,
    /// <summary>Spiritshot charged magic cast release: SkillSoundGrp shot once per cast (not per AoE row).</summary>
    MagicSpiritConsume,
}