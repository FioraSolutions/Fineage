using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mobius CT0 Interlude <c>abnormalVisualEffect</c> → client pose policy.
/// Source: Interlude <c>Engine.dll</c> <c>FNAbnormalStat_*</c> + Mobius <c>AbnormalVisualEffect.java</c>.
/// </summary>
public enum AbnormalPoseKind
{
    None = 0,
    /// <summary>Interlude wait / atkwait — Sleep, Stun, GhostStun, FloatingRoot, DanceRoot, Seizure.</summary>
    Idle = 1,
    /// <summary>Freeze current skeleton frame + stone tint — Anchor / Medusa (FLESH_STONE).</summary>
    Petrify = 2,
    /// <summary>Freeze current skeleton frame — FREEZING (pose rule kept; no persistent Interlude AVE emitter/tint).</summary>
    Freeze = 3,
    /// <summary>Freeze current skeleton frame without stone tint — Hold Undead / Paralysis (PARALYZE).</summary>
    Paralyze = 4,
}

/// <summary>Where an abnormal visual effect attaches on a creature.</summary>
public enum AbnormalVisualAttachPoint
{
    None = 0,
    /// <summary>Attached to entity root (Interlude AttachToBone idx 0).</summary>
    PawnRoot = 1,
    /// <summary>Attached to per-mesh <c>e_bone</c> alias (Interlude USkeletalMeshInstance::GetAliasesTagBoneName).</summary>
    EffectBoneAlias = 2,
    /// <summary>Spawned at entity feet (Fineage pawn root is already at feet, y = 0).</summary>
    Feet = 3,
}

/// <summary>Playback lifecycle of an Interlude abnormal visual effect prefab.</summary>
public enum AbnormalVisualPlayback
{
    None = 0,
    /// <summary>Continuous looping emitters (RespawnDeadParticles=True) kept alive while flag is set.</summary>
    Loop = 1,
    /// <summary>Burst emitter (RespawnDeadParticles=False) re-triggered every 3.0 s while flag is set.</summary>
    PeriodicBurst = 2,
    /// <summary>Single burst (RespawnDeadParticles=False) played once while flag stays set.</summary>
    OneShot = 3,
    /// <summary>
    /// UE2 AutoReset=True emitter without AutoDestroy (FloatingRoot mb_frintessa_trance_a_tc):
    /// the whole emitter restarts once its particles have died, looping while the flag stays set.
    /// </summary>
    AutoResetLoop = 4,
}

/// <summary>Interlude <c>Engine.dll</c> <c>SetSizeScale</c> formula for an abnormal visual effect.</summary>
public enum AbnormalVisualScaleRule
{
    None = 0,
    /// <summary>Interlude ROOT / FLOATING_ROOT / SEIZURE: <c>CollisionRadius(UU) / 9.0</c> (0x104b38f8, 0x104b4fdd, 0x104b17e9).</summary>
    RadiusOver9 = 1,
    /// <summary>Interlude DOT_BLEEDING / FIRE / WATER / WIND: <c>max(1.0, sqrt(CollisionRadius(UU) * CollisionHeight(UU)) / sqrt(207.0))</c> (0x104af437..0x104af48c).</summary>
    CollisionRadiusHeightSqrt207 = 2,
}

/// <summary>Visual presentation mode for an Interlude abnormal visual effect bit.</summary>
public enum AbnormalVisualKind
{
    None = 0,
    Prefab = 1,
    MaterialTintAndFreeze = 2,
    FreezeOnly = 3,
    StealthFade = 4,
    HeadScale = 5,
    BodyScale = 6,
    MaterialTint = 7,
}

/// <summary>
/// Official Interlude / Mobius CT0 <c>AbnormalVisualEffect</c> bitmask.
/// Bits 0..31 match <c>AbnormalVisualEffect.getMask()</c> (normal type=0) and Interlude
/// <c>Engine.dll</c> <c>Pawn.AbnormalVisualEffectType</c> 1-to-1.
/// Bit 32+ carry special (type=1) Interlude visual effects such as <c>INVINCIBILITY</c>.
/// </summary>
[Flags]
public enum AbnormalAveFlags : ulong
{
    None = 0UL,
    DotBleeding = 0x00000001UL,
    DotPoison = 0x00000002UL,
    DotFire = 0x00000004UL,
    DotWater = 0x00000008UL,
    DotWind = 0x00000010UL,
    DotSoil = 0x00000020UL,
    Stun = 0x00000040UL,
    Sleep = 0x00000080UL,
    Silence = 0x00000100UL,
    Root = 0x00000200UL,
    Paralyze = 0x00000400UL,
    FleshStone = 0x00000800UL,
    DotMp = 0x00001000UL,
    BigHead = 0x00002000UL,
    DotFireArea = 0x00004000UL,
    ChangeTexture = 0x00008000UL,
    BigBody = 0x00010000UL,
    FloatingRoot = 0x00020000UL,
    DanceRoot = 0x00040000UL,
    GhostStun = 0x00080000UL,
    Stealth = 0x00100000UL,
    Seizure1 = 0x00200000UL,
    Seizure2 = 0x00400000UL,
    MagicSquare = 0x00800000UL,
    Freezing = 0x01000000UL,
    Shake = 0x02000000UL,
    Blind = 0x04000000UL,
    UltimateDefence = 0x08000000UL,
    TurnFlee = 0x80000000UL,
    /// <summary>Mobius special (type=1) mask 0x000001 — Sonic Barrier, Force Barrier, Celestial Shield.</summary>
    Invincibility = 1UL << 32,
}

/// <summary>Immutable descriptor mapping one Interlude abnormal visual effect bit to its client asset/behavior.</summary>
public readonly struct AbnormalVisualDescriptor
{
    public readonly AbnormalAveFlags Flag;
    public readonly string InterludeName;
    public readonly uint NormalBitMask;
    public readonly uint SpecialBitMask;
    public readonly AbnormalVisualKind Kind;
    public readonly string ResourcePath;
    public readonly AbnormalVisualAttachPoint AttachPoint;
    public readonly AbnormalVisualPlayback Playback;
    public readonly AbnormalVisualScaleRule ScaleRule;
    public readonly float PeriodicIntervalSeconds;
    public readonly bool HasTint;
    public readonly Color TintColor;
    public readonly string SourceReference;
    /// <summary>UE2 actor-level bRotEmitter RotPerSecond converted to Unity euler degrees/second (zero when the emitter does not spin).</summary>
    public readonly Vector3 EmitterRotationDegreesPerSecond;

    public AbnormalVisualDescriptor(
        AbnormalAveFlags flag,
        string interludeName,
        uint normalBitMask,
        uint specialBitMask,
        AbnormalVisualKind kind,
        string resourcePath,
        AbnormalVisualAttachPoint attachPoint,
        AbnormalVisualPlayback playback,
        AbnormalVisualScaleRule scaleRule,
        float periodicIntervalSeconds,
        bool hasTint,
        Color tintColor,
        string sourceReference,
        Vector3 emitterRotationDegreesPerSecond = default)
    {
        Flag = flag;
        InterludeName = interludeName;
        NormalBitMask = normalBitMask;
        SpecialBitMask = specialBitMask;
        Kind = kind;
        ResourcePath = resourcePath;
        AttachPoint = attachPoint;
        Playback = playback;
        ScaleRule = scaleRule;
        PeriodicIntervalSeconds = periodicIntervalSeconds;
        HasTint = hasTint;
        TintColor = tintColor;
        SourceReference = sourceReference;
        EmitterRotationDegreesPerSecond = emitterRotationDegreesPerSecond;
    }
}

/// <summary>
/// Authoritative Interlude abnormal visual effect table mapping every Mobius CT0 / Engine.dll AVE bit
/// to original baked <c>LineageEffect.a_u00X_a</c> assets, attachment aliases, scale rules, tints, and pose rules.
/// </summary>
public static class AbnormalVisualCatalog
{
    public const float DefaultPeriodicBurstIntervalSeconds = 3.0f;
    /// <summary>mb_frintessa_trance_a_tc Spirit meshes: LifetimeRange=(Min=10,Max=10); AutoReset restarts after they die.</summary>
    public const float FloatingRootAutoResetIntervalSeconds = 10.0f;
    public const float InterludeStandardCollisionRadiusUu = 9.0f;
    public const float InterludeBleedingRefAreaUu2 = 207.0f; // 9 UU * 23 UU (MFighter)

    public const string PoisonPrefabPath = "Data/Effects/ave/a_u000_a/a_u000_a/a_u000_a";
    public const string BleedingPrefabPath = "Data/Effects/ave/a_u001_a/a_u001_a/a_u001_a";
    public const string StunPrefabPath = "Data/Effects/ave/a_u002_a/a_u002_a/a_u002_a";
    public const string SleepPrefabPath = "Data/Effects/ave/a_u004_a/a_u004_a/a_u004_a";
    public const string SilencePrefabPath = "Data/Effects/ave/a_u005_a/a_u005_a/a_u005_a";
    public const string RootPrefabPath = "Data/Effects/ave/a_u006_a/a_u006_a/a_u006_a";
    public const string FloatingRootPrefabPath = "Data/Effects/ave/mb_frintessa_trance_a_tc/mb_frintessa_trance_a_tc/mb_frintessa_trance_a_tc";
    public const string UltimateDefenceTaPrefabPath =
        "Data/Effects/s_u612_ca_a_v110/mo_ultimate_defence_ta/mo_ultimate_defence_ta";

    /// <summary>mo_ultimate_defence_ta.uc max <c>LifetimeRange</c> (MeshEmitter38 0.35 s).</summary>
    public const float UltimateDefenceTaBurstIntervalSeconds = 0.35f;

    public static readonly Color StoneTintColor = new Color(0.55f, 0.55f, 0.58f, 1f);
    public static readonly Color BlindTintColor = new Color(0.42f, 0.42f, 0.48f, 1f);
    public static readonly Color ChangeTextureTintColor = new Color(0.85f, 0.78f, 0.62f, 1f);

    /// <summary>Playback modes that re-trigger the same instance on a timer while the flag stays set.</summary>
    public static bool IsTimedReplay(AbnormalVisualPlayback playback) =>
        playback == AbnormalVisualPlayback.PeriodicBurst || playback == AbnormalVisualPlayback.AutoResetLoop;

    public static readonly AbnormalVisualDescriptor[] AllDescriptors =
    {
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotBleeding, "DOT_BLEEDING", 0x00000001u, 0u,
            AbnormalVisualKind.Prefab, BleedingPrefabPath, AbnormalVisualAttachPoint.PawnRoot,
            AbnormalVisualPlayback.PeriodicBurst, AbnormalVisualScaleRule.CollisionRadiusHeightSqrt207,
            DefaultPeriodicBurstIntervalSeconds, false, Color.white,
            "Engine.dll FNAbnormalStat_BLEEDING (0x104af2a0) / LineageEffect.a_u001_a",
            VectorUtils.ConvertRotToUnity(new Vector3(0f, 10000f, 0f))),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotPoison, "DOT_POISON", 0x00000002u, 0u,
            AbnormalVisualKind.Prefab, PoisonPrefabPath, AbnormalVisualAttachPoint.EffectBoneAlias,
            AbnormalVisualPlayback.PeriodicBurst, AbnormalVisualScaleRule.None,
            DefaultPeriodicBurstIntervalSeconds, false, Color.white,
            "Engine.dll FNAbnormalStat_POISON (0x104b2540) / LineageEffect.a_u000_a"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotFire, "DOT_FIRE", 0x00000004u, 0u,
            AbnormalVisualKind.Prefab, BleedingPrefabPath, AbnormalVisualAttachPoint.PawnRoot,
            AbnormalVisualPlayback.PeriodicBurst, AbnormalVisualScaleRule.CollisionRadiusHeightSqrt207,
            DefaultPeriodicBurstIntervalSeconds, false, Color.white,
            "Engine.dll FNAbnormalStat_FIRE (0x104af7b0) / LineageEffect.a_u001_a",
            VectorUtils.ConvertRotToUnity(new Vector3(0f, 10000f, 0f))),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotWater, "DOT_WATER", 0x00000008u, 0u,
            AbnormalVisualKind.Prefab, BleedingPrefabPath, AbnormalVisualAttachPoint.PawnRoot,
            AbnormalVisualPlayback.PeriodicBurst, AbnormalVisualScaleRule.CollisionRadiusHeightSqrt207,
            DefaultPeriodicBurstIntervalSeconds, false, Color.white,
            "Engine.dll FNAbnormalStat_WATER (0x104afcc0) / LineageEffect.a_u001_a",
            VectorUtils.ConvertRotToUnity(new Vector3(0f, 10000f, 0f))),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotWind, "DOT_WIND", 0x00000010u, 0u,
            AbnormalVisualKind.Prefab, BleedingPrefabPath, AbnormalVisualAttachPoint.PawnRoot,
            AbnormalVisualPlayback.PeriodicBurst, AbnormalVisualScaleRule.CollisionRadiusHeightSqrt207,
            DefaultPeriodicBurstIntervalSeconds, false, Color.white,
            "Engine.dll FNAbnormalStat_WIND (0x104b01d0) / LineageEffect.a_u001_a",
            VectorUtils.ConvertRotToUnity(new Vector3(0f, 10000f, 0f))),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotSoil, "DOT_SOIL", 0x00000020u, 0u,
            AbnormalVisualKind.None, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_SOIL (0x104b06e0) / LineageEffect.a_u008_a (deferred)"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Stun, "STUN", 0x00000040u, 0u,
            AbnormalVisualKind.Prefab, StunPrefabPath, AbnormalVisualAttachPoint.EffectBoneAlias,
            AbnormalVisualPlayback.Loop, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_STUN (0x104b2c20) / LineageEffect.a_u002_a",
            VectorUtils.ConvertRotToUnity(new Vector3(0f, -8000f, 0f))),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Sleep, "SLEEP", 0x00000080u, 0u,
            AbnormalVisualKind.Prefab, SleepPrefabPath, AbnormalVisualAttachPoint.EffectBoneAlias,
            AbnormalVisualPlayback.Loop, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_SLEEP (0x104b2fd0) / LineageEffect.a_u004_a"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Silence, "SILENCE", 0x00000100u, 0u,
            AbnormalVisualKind.Prefab, SilencePrefabPath, AbnormalVisualAttachPoint.EffectBoneAlias,
            AbnormalVisualPlayback.Loop, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_SILENCE (0x104b3380) / LineageEffect.a_u005_a",
            VectorUtils.ConvertRotToUnity(new Vector3(0f, 1500f, 0f))),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Root, "ROOT", 0x00000200u, 0u,
            AbnormalVisualKind.Prefab, RootPrefabPath, AbnormalVisualAttachPoint.Feet,
            AbnormalVisualPlayback.Loop, AbnormalVisualScaleRule.RadiusOver9,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_ROOT (0x104b3730) / LineageEffect.a_u006_a"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Paralyze, "PARALYZE", 0x00000400u, 0u,
            AbnormalVisualKind.FreezeOnly, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_PARALYZE (0x104b0cb0) / pose freeze only, no emitter"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.FleshStone, "FLESH_STONE", 0x00000800u, 0u,
            AbnormalVisualKind.MaterialTintAndFreeze, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, true, StoneTintColor,
            "Engine.dll FNAbnormalStat_FLESH_STONE (0x104b0d80) / stone material ramp + freeze"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotMp, "DOT_MP", 0x00001000u, 0u,
            AbnormalVisualKind.None, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_DOT_MP (0x103392b0) / no emitter in Interlude"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.BigHead, "BIG_HEAD", 0x00002000u, 0u,
            AbnormalVisualKind.HeadScale, string.Empty, AbnormalVisualAttachPoint.EffectBoneAlias,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_BIG_HEAD (0x104b3c80) / head bone scale"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotFireArea, "DOT_FIRE_AREA", 0x00004000u, 0u,
            AbnormalVisualKind.None, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_FIRE_AREA (0x104b3eb0) / LineageEffect.a_u007_a (deferred)"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.ChangeTexture, "CHANGE_TEXTURE", 0x00008000u, 0u,
            AbnormalVisualKind.MaterialTint, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, true, ChangeTextureTintColor,
            "Engine.dll FNAbnormalStat_CHANGE_TEXTURE (0x104b1310) / material tint"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.BigBody, "BIG_BODY", 0x00010000u, 0u,
            AbnormalVisualKind.BodyScale, string.Empty, AbnormalVisualAttachPoint.PawnRoot,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_BIG_BODY (0x104b4ab0) / body scale"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.FloatingRoot, "FLOATING_ROOT", 0x00020000u, 0u,
            AbnormalVisualKind.Prefab, FloatingRootPrefabPath, AbnormalVisualAttachPoint.Feet,
            AbnormalVisualPlayback.AutoResetLoop, AbnormalVisualScaleRule.RadiusOver9,
            FloatingRootAutoResetIntervalSeconds, false, Color.white,
            "Engine.dll FNAbnormalStat_FLOATING_ROOT (0x104b4e50) / LineageEffect.mb_frintessa_trance_a_tc (RespawnDeadParticles=False, AutoReset=True)"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DanceRoot, "DANCE_ROOT", 0x00040000u, 0u,
            AbnormalVisualKind.Prefab, StunPrefabPath, AbnormalVisualAttachPoint.EffectBoneAlias,
            AbnormalVisualPlayback.Loop, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_DANCE_ROOT (0x104b50d0) / LineageEffect.a_u002_a",
            VectorUtils.ConvertRotToUnity(new Vector3(0f, -8000f, 0f))),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.GhostStun, "GHOST_STUN", 0x00080000u, 0u,
            AbnormalVisualKind.None, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_GHOST_STUN (0x104b5490) / LineageEffect.a_u002_a + mb_frintessa_ghost_clamp_cs (explicitly deferred)"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Stealth, "STEALTH", 0x00100000u, 0u,
            AbnormalVisualKind.StealthFade, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_STEALTH (0x104b13d0) / alpha modifier"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Seizure1, "SEIZURE1", 0x00200000u, 0u,
            AbnormalVisualKind.None, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.RadiusOver9,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_SEIZURE1 (0x104b1620) / LineageEffect.s_u805_ta (deferred)"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Seizure2, "SEIZURE2", 0x00400000u, 0u,
            AbnormalVisualKind.None, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.RadiusOver9,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_SEIZURE2 (0x104b18d0) / LineageEffect.s_u805_ta (deferred)"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.MagicSquare, "MAGIC_SQUARE", 0x00800000u, 0u,
            AbnormalVisualKind.None, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Engine.dll FNAbnormalStat_MAGIC_SQUARE (0x104b1b80) / LineageEffect.m_u020_long_ta (deferred)"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Freezing, "FREEZING", 0x01000000u, 0u,
            AbnormalVisualKind.FreezeOnly, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Interlude Engine.dll has no FNAbnormalStat_FREEZING emitter/tint; pose freeze rule kept"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Shake, "SHAKE", 0x02000000u, 0u,
            AbnormalVisualKind.None, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Interlude Engine.dll has no FNAbnormalStat_SHAKE persistent AVE"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Blind, "BLIND", 0x04000000u, 0u,
            AbnormalVisualKind.MaterialTint, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, true, BlindTintColor,
            "Mobius AbnormalVisualEffect.BLIND (0x04000000) / darken tint"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.UltimateDefence, "ULTIMATE_DEFENCE", 0x08000000u, 0u,
            AbnormalVisualKind.Prefab, UltimateDefenceTaPrefabPath, AbnormalVisualAttachPoint.PawnRoot,
            AbnormalVisualPlayback.PeriodicBurst, AbnormalVisualScaleRule.None,
            UltimateDefenceTaBurstIntervalSeconds, false, Color.white,
            "Mobius AbnormalVisualEffect.ULTIMATE_DEFENCE (0x08000000) / LineageEffect.mo_ultimate_defence_ta (skill 110 shot, AttachOn=9)"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.TurnFlee, "TURN_FLEE", 0x80000000u, 0u,
            AbnormalVisualKind.None, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Interlude Engine.dll has no FNAbnormalStat_TURN_FLEE persistent AVE (Fear removed for Interlude parity)"),

        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Invincibility, "INVINCIBILITY", 0u, 0x00000001u,
            AbnormalVisualKind.None, string.Empty, AbnormalVisualAttachPoint.None,
            AbnormalVisualPlayback.None, AbnormalVisualScaleRule.None,
            0f, false, Color.white,
            "Interlude Engine.dll has no persistent INVINCIBILITY AVE class"),
    };

    static readonly Dictionary<AbnormalAveFlags, AbnormalVisualDescriptor> ByFlag;
    static readonly Dictionary<string, AbnormalAveFlags> ByName;
    static readonly uint KnownNormalMask;
    static readonly uint KnownSpecialMask;

    /// <summary>Mobius skills with <c>abnormalVisualEffect=FLESH_STONE</c> (Anchor, Medusa, Lightning Strike, petrify scrolls, …).</summary>
    static readonly HashSet<int> FleshStoneSkillIds = new HashSet<int>
    {
        279, 367, 1170, 2239, 3089, 3102, 3117, 3193, 4111, 4383, 4515, 4578, 4616, 5172,
    };

    static AbnormalVisualCatalog()
    {
        ByFlag = new Dictionary<AbnormalAveFlags, AbnormalVisualDescriptor>(AllDescriptors.Length);
        ByName = new Dictionary<string, AbnormalAveFlags>(StringComparer.OrdinalIgnoreCase);
        uint knownNormal = 0u;
        uint knownSpecial = 0u;

        for (int i = 0; i < AllDescriptors.Length; i++)
        {
            AbnormalVisualDescriptor d = AllDescriptors[i];
            ByFlag[d.Flag] = d;
            ByName[d.InterludeName] = d.Flag;
            ByName["AVE_" + d.InterludeName] = d.Flag;
            knownNormal |= d.NormalBitMask;
            knownSpecial |= d.SpecialBitMask;
        }

        // Common Interlude/Mobius aliases.
        ByName["BLEEDING"] = AbnormalAveFlags.DotBleeding;
        ByName["POISON"] = AbnormalAveFlags.DotPoison;
        ByName["BIGHEAD"] = AbnormalAveFlags.BigHead;
        ByName["BIGBODY"] = AbnormalAveFlags.BigBody;
        ByName["HOLD"] = AbnormalAveFlags.Root;
        ByName["FEAR"] = AbnormalAveFlags.TurnFlee;
        ByName["FREEZE"] = AbnormalAveFlags.Freezing;
        ByName["PETRIFY"] = AbnormalAveFlags.FleshStone;
        ByName["TURN_STONE"] = AbnormalAveFlags.FleshStone;
        ByName["ULTIMATE_DEFENSE"] = AbnormalAveFlags.UltimateDefence;

        KnownNormalMask = knownNormal;
        KnownSpecialMask = knownSpecial;
    }

    /// <summary>
    /// Computes the uniform effect scale for <paramref name="rule"/> from <paramref name="appearance"/>,
    /// normalizing both UU (player packets/templates) and metre (NpcgrpTable) collision fields into UU first.
    /// </summary>
    public static float ComputeEffectScale(AbnormalVisualScaleRule rule, Appearance appearance)
    {
        if (rule == AbnormalVisualScaleRule.None || appearance == null)
            return 1.0f;

        float radiusMeters = PlayerPawnCollisionApply.CollisionRadiusToUnityMeters(appearance.CollisionRadius);
        float radiusUu = radiusMeters * L2WorldUnits.UuPerMeter;

        switch (rule)
        {
            case AbnormalVisualScaleRule.RadiusOver9:
                return radiusUu > 0.0001f ? radiusUu / InterludeStandardCollisionRadiusUu : 1.0f;

            case AbnormalVisualScaleRule.CollisionRadiusHeightSqrt207:
            {
                float heightMeters = L2NameplateAnchor.CollisionHeightToUnityMeters(appearance.CollisionHeight);
                float heightUu = heightMeters * L2WorldUnits.UuPerMeter;
                if (radiusUu <= 0.0001f || heightUu <= 0.0001f)
                    return 1.0f;
                float ratio = Mathf.Sqrt(radiusUu * heightUu) / Mathf.Sqrt(InterludeBleedingRefAreaUu2);
                return ratio > 1.0f ? ratio : 1.0f;
            }

            default:
                return 1.0f;
        }
    }

    public static bool TryGetDescriptor(AbnormalAveFlags singleBit, out AbnormalVisualDescriptor descriptor)
    {
        return ByFlag.TryGetValue(singleBit, out descriptor);
    }

    /// <summary>Returns the descriptor for a single mapped flag or throws naming the unmapped bit.</summary>
    public static AbnormalVisualDescriptor GetDescriptorOrThrow(AbnormalAveFlags singleBit)
    {
        if (ByFlag.TryGetValue(singleBit, out AbnormalVisualDescriptor d))
            return d;
        throw new KeyNotFoundException(
            "Unmapped Interlude abnormal visual effect bit: 0x" + ((ulong)singleBit).ToString("X16") + " (" + singleBit + ").");
    }

    public static AbnormalAveFlags DecodeMask(uint normalMask, uint specialMask = 0u)
    {
        AbnormalAveFlags flags = DecodeMaskLenient(normalMask, specialMask, out uint unknownNormal, out uint unknownSpecial);
        if (unknownNormal != 0u || unknownSpecial != 0u)
        {
            throw new ArgumentOutOfRangeException(
                unknownNormal != 0u ? nameof(normalMask) : nameof(specialMask),
                "Unmapped Interlude abnormal visual effect bit(s): normal=0x"
                + unknownNormal.ToString("X8") + ", special=0x" + unknownSpecial.ToString("X8") + ".");
        }
        return flags;
    }

    public static AbnormalAveFlags DecodeMaskLenient(
        uint normalMask,
        uint specialMask,
        out uint unknownNormalBits,
        out uint unknownSpecialBits)
    {
        unknownNormalBits = normalMask & ~KnownNormalMask;
        unknownSpecialBits = specialMask & ~KnownSpecialMask;

        AbnormalAveFlags flags = AbnormalAveFlags.None;
        uint knownNormal = normalMask & KnownNormalMask;
        if (knownNormal != 0u)
            flags |= (AbnormalAveFlags)knownNormal;

        if ((specialMask & 0x00000001u) != 0u)
            flags |= AbnormalAveFlags.Invincibility;

        return flags;
    }

    public static List<AbnormalVisualDescriptor> ResolveDescriptors(uint normalMask, uint specialMask = 0u)
    {
        AbnormalAveFlags flags = DecodeMask(normalMask, specialMask);
        var result = new List<AbnormalVisualDescriptor>();
        for (int i = 0; i < AllDescriptors.Length; i++)
        {
            if ((flags & AllDescriptors[i].Flag) != 0)
                result.Add(AllDescriptors[i]);
        }
        return result;
    }

    /// <summary>Parses a Mobius <c>abnormalVisualEffect</c> name (or comma-separated list) into flags.</summary>
    public static AbnormalAveFlags ParseVisualName(string visual)
    {
        if (string.IsNullOrWhiteSpace(visual))
            return AbnormalAveFlags.None;

        string trimmed = visual.Trim();
        if (trimmed.Equals("NONE", StringComparison.OrdinalIgnoreCase))
            return AbnormalAveFlags.None;

        if (ByName.TryGetValue(trimmed, out AbnormalAveFlags single))
            return single;

        if (trimmed.IndexOf(',') < 0)
            return AbnormalAveFlags.None;

        AbnormalAveFlags combined = AbnormalAveFlags.None;
        string[] parts = trimmed.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string token = parts[i].Trim();
            if (token.Length > 0 && ByName.TryGetValue(token, out AbnormalAveFlags parsed))
                combined |= parsed;
        }
        return combined;
    }

    public static AbnormalAveFlags ResolveFlags(IList<EffectHolder> effects)
    {
        AbnormalAveFlags flags = AbnormalAveFlags.None;
        if (effects == null)
            return flags;
        for (int i = 0; i < effects.Count; i++)
        {
            EffectHolder e = effects[i];
            if (e == null)
                continue;
            flags |= FlagFor(e);
        }
        return flags;
    }

    public static AbnormalAveFlags ResolveFlags(
        uint normalMask,
        uint specialMask,
        IList<EffectHolder> effects,
        out uint unknownNormalBits,
        out uint unknownSpecialBits)
    {
        AbnormalAveFlags fromMask = DecodeMaskLenient(normalMask, specialMask, out unknownNormalBits, out unknownSpecialBits);
        AbnormalAveFlags fromEffects = ResolveFlags(effects);
        return fromMask | fromEffects;
    }

    public static AbnormalPoseKind ResolvePose(AbnormalAveFlags flags)
    {
        // Priority: Petrify (stone + freeze) > Freeze > Paralyze (freeze) > Idle (wait/atkwait).
        if ((flags & AbnormalAveFlags.FleshStone) != 0)
            return AbnormalPoseKind.Petrify;
        if ((flags & AbnormalAveFlags.Freezing) != 0)
            return AbnormalPoseKind.Freeze;
        if ((flags & AbnormalAveFlags.Paralyze) != 0)
            return AbnormalPoseKind.Paralyze;
        if ((flags & (AbnormalAveFlags.Sleep
            | AbnormalAveFlags.Stun
            | AbnormalAveFlags.GhostStun
            | AbnormalAveFlags.FloatingRoot
            | AbnormalAveFlags.DanceRoot
            | AbnormalAveFlags.Seizure1
            | AbnormalAveFlags.Seizure2)) != 0)
            return AbnormalPoseKind.Idle;
        return AbnormalPoseKind.None;
    }

    /// <summary>Returns the highest-priority material tint for the active flags, if any.</summary>
    public static bool TryResolveTint(AbnormalAveFlags flags, out Color tint)
    {
        if ((flags & AbnormalAveFlags.FleshStone) != 0)
        {
            tint = StoneTintColor;
            return true;
        }
        if ((flags & AbnormalAveFlags.Blind) != 0)
        {
            tint = BlindTintColor;
            return true;
        }
        if ((flags & AbnormalAveFlags.ChangeTexture) != 0)
        {
            tint = ChangeTextureTintColor;
            return true;
        }
        tint = Color.white;
        return false;
    }

    static AbnormalAveFlags FlagFor(EffectHolder e)
    {
        // Server-supplied Visual field is authoritative when present.
        if (!string.IsNullOrWhiteSpace(e.Visual))
            return ParseVisualName(e.Visual);

        if (FleshStoneSkillIds.Contains(e.Id))
            return AbnormalAveFlags.FleshStone;

        string slot = e.Slot;
        if (!string.IsNullOrEmpty(slot))
        {
            if (slot.Equals("STEALTH", StringComparison.OrdinalIgnoreCase)
                || slot.Equals("DANCE_OF_SHADOW", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.Stealth;
            if (slot.Equals("TURN_STONE", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.FleshStone;
            if (slot.Equals("SLEEP", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.Sleep;
            if (slot.Equals("STUN", StringComparison.OrdinalIgnoreCase)
                || slot.Equals("POSSESSION", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.Stun;
            if (slot.StartsWith("ROOT", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.Root;
            if (slot.Equals("FORCE_MEDITATION", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.FloatingRoot;
            if (slot.Equals("PARALYZE", StringComparison.OrdinalIgnoreCase)
                || slot.Equals("ANESTHESIA", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.Paralyze;
            if (slot.Equals("POISON", StringComparison.OrdinalIgnoreCase)
                || slot.Equals("DOT_POISON", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.DotPoison;
            if (slot.Equals("BLEEDING", StringComparison.OrdinalIgnoreCase)
                || slot.Equals("DOT_BLEEDING", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.DotBleeding;
            if (slot.StartsWith("SILENCE", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.Silence;
            if (slot.Equals("TURN_FLEE", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.TurnFlee;
            if (slot.Equals("BIG_HEAD", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.BigHead;
            if (slot.Equals("INVINCIBILITY", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.Invincibility;
            if (slot.Equals("PD_UP_SPECIAL", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.UltimateDefence;
            if (slot.Equals("DOT_MP", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.DotMp;
            if (slot.Equals("FREEZING", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.Freezing;
            return AbnormalAveFlags.None;
        }

        // Legacy snapshots without Visual or Slot — known control / DoT skills only.
        switch (e.Id)
        {
            case 96:
            case 223:
                return AbnormalAveFlags.DotBleeding;
            case 129:
            case 1167:
            case 1168:
            case 4036:
            case 703:
                return AbnormalAveFlags.DotPoison;
            case 48:
            case 92:
            case 100:
            case 101:
                return AbnormalAveFlags.Stun;
            case 1069:
            case 1072:
            case 1097:
            case 1394:
            case 4046:
            case 4185:
                return AbnormalAveFlags.Sleep;
            case 98:
            case 353:
            case 437:
            case 1064:
            case 1246:
                return AbnormalAveFlags.Silence;
            case 107:
            case 402:
            case 403:
            case 1201:
            case 5023:
                return AbnormalAveFlags.Root;
            case 1042:
            case 4063:
                return AbnormalAveFlags.Paralyze;
            case 65:
            case 1092:
            case 1169:
            case 1272:
            case 1381:
                return AbnormalAveFlags.TurnFlee;
            case 110:
                return AbnormalAveFlags.UltimateDefence;
            case 441:
                return AbnormalAveFlags.FloatingRoot;
            case 442:
            case 443:
            case 1418:
            case 1427:
                return AbnormalAveFlags.Invincibility;
            case 4382:
            case 4492:
                return AbnormalAveFlags.BigHead;
            default:
                return AbnormalAveFlags.None;
        }
    }

    /// <summary>
    /// Mobius abnormal / AVE states that forbid voluntary locomotion (click, WASD, local prediction).
    /// Includes CC visuals plus self-immobilize buffs such as Ultimate Defence.
    /// </summary>
    public const AbnormalAveFlags VoluntaryMovementBlockAveFlags =
        AbnormalAveFlags.Stun
        | AbnormalAveFlags.Sleep
        | AbnormalAveFlags.Root
        | AbnormalAveFlags.Paralyze
        | AbnormalAveFlags.FleshStone
        | AbnormalAveFlags.FloatingRoot
        | AbnormalAveFlags.DanceRoot
        | AbnormalAveFlags.GhostStun
        | AbnormalAveFlags.UltimateDefence;

    static readonly HashSet<string> VoluntaryMovementBlockAbnormalSlots = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        // Mobius AbnormalType — immobilize via BlockMove/Immobilize without a matching AVE bit (Snipe).
        "SNIPE",
        // Shield Vengeance — caster immobile for the skill duration.
        "VENGEANCE",
    };

    static readonly HashSet<int> VoluntaryMovementBlockSkillIds = new HashSet<int>
    {
        313, // Snipe when zone wire omits abnormalType slot on legacy rows.
    };

    public static bool BlocksVoluntaryMovement(AbnormalAveFlags flags) =>
        (flags & VoluntaryMovementBlockAveFlags) != 0;

    public static bool EffectBlocksVoluntaryMovement(EffectHolder effect)
    {
        if (effect == null)
            return false;

        string slot = effect.Slot;
        if (!string.IsNullOrWhiteSpace(slot) && VoluntaryMovementBlockAbnormalSlots.Contains(slot.Trim()))
            return true;

        if (VoluntaryMovementBlockSkillIds.Contains(effect.Id))
            return true;

        return BlocksVoluntaryMovement(FlagFor(effect));
    }

    public static bool BlocksVoluntaryMovement(IList<EffectHolder> effects)
    {
        if (effects == null || effects.Count == 0)
            return false;

        for (int i = 0; i < effects.Count; i++)
        {
            if (EffectBlocksVoluntaryMovement(effects[i]))
                return true;
        }

        return false;
    }

    public static bool BlocksVoluntaryMovement(
        uint normalMask,
        uint specialMask,
        IList<EffectHolder> effects)
    {
        AbnormalAveFlags flags = ResolveFlags(
            normalMask,
            specialMask,
            effects,
            out _,
            out _);
        return BlocksVoluntaryMovement(flags) || BlocksVoluntaryMovement(effects);
    }
}
