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
    /// <summary>Freeze current skeleton frame + ice tint + frost FX — FREEZING.</summary>
    Freeze = 3,
    /// <summary>Freeze current skeleton frame without stone tint — Hold Undead / Paralysis (PARALYZE).</summary>
    Paralyze = 4,
}

/// <summary>Where an abnormal visual effect attaches on a creature.</summary>
public enum AbnormalVisualAttachPoint
{
    Root = 0,
    Head = 1,
}

/// <summary>Visual presentation mode for an Interlude abnormal visual effect bit.</summary>
public enum AbnormalVisualKind
{
    Prefab = 0,
    StunStars = 1,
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
    public readonly Vector3 LocalOffsetIfBone;
    public readonly Vector3 LocalOffsetIfRoot;
    public readonly bool HasTint;
    public readonly Color TintColor;
    public readonly string SourceReference;

    public AbnormalVisualDescriptor(
        AbnormalAveFlags flag,
        string interludeName,
        uint normalBitMask,
        uint specialBitMask,
        AbnormalVisualKind kind,
        string resourcePath,
        AbnormalVisualAttachPoint attachPoint,
        Vector3 localOffsetIfBone,
        Vector3 localOffsetIfRoot,
        bool hasTint,
        Color tintColor,
        string sourceReference)
    {
        Flag = flag;
        InterludeName = interludeName;
        NormalBitMask = normalBitMask;
        SpecialBitMask = specialBitMask;
        Kind = kind;
        ResourcePath = resourcePath ?? string.Empty;
        AttachPoint = attachPoint;
        LocalOffsetIfBone = localOffsetIfBone;
        LocalOffsetIfRoot = localOffsetIfRoot;
        HasTint = hasTint;
        TintColor = tintColor;
        SourceReference = sourceReference ?? string.Empty;
    }
}

/// <summary>
/// Single authoritative Interlude abnormal visual effect resolver.
/// Maps Mobius CT0 <c>AbnormalVisualEffect</c> bitmasks and <c>AbnormalStatusUpdate</c> rows
/// to authentic Interlude <c>Resources/Data/Effects</c> assets, material tints, scale, and pose rules.
/// </summary>
public static class AbnormalVisualCatalog
{
    public const string BleedingPrefabPath = "Data/Effects/imported-missing/ab_bleeding/ab_bleeding/ab_bleeding";
    public const string PoisonPrefabPath = "Data/Effects/curse_poison/bl_curse_poison_ta/bl_curse_poison_ta";
    public const string FirePrefabPath = "Data/Effects/bl_berserker_spirit_v1159/el_flame_strike_ta/el_flame_strike_ta";
    public const string WaterPrefabPath = "Data/Effects/el_aqua_swirl_v1175/el_aqua_swirl_ta/el_aqua_swirl_ta";
    public const string WindPrefabPath = "Data/Effects/el_wind_strike/el_wind_strike_ta/el_wind_strike_ta";
    public const string SoilPrefabPath = "Data/Effects/imported-missing/e_u828_conestone_ta/e_u828_conestone_ta/e_u828_conestone_ta";
    public const string SleepPrefabPath = "Data/Effects/su_empower_v1069/su_sleep_ta/su_sleep_ta";
    public const string SilencePrefabPath = "Data/Effects/viz_353/at_shield_slam_ta/at_shield_slam_ta";
    public const string RootPrefabPath = "Data/Effects/m_u013_a_v1201/sp_dryad_root_ta/sp_dryad_root_ta";
    public const string ParalyzePrefabPath = "Data/Effects/at_fatal_strike_v279/pm_lightening_strike_ta/pm_lightening_strike_ta";
    public const string DotMpPrefabPath = "Data/Effects/el_aura_burn_v1172/el_aura_burn_ta/el_aura_burn_ta";
    public const string FreezingPrefabPath = "Data/Effects/el_ice_bolt/el_ice_bolt_ta/el_ice_bolt_ta";
    public const string UltimateDefencePrefabPath = "Data/Effects/s_u612_ca_a_v110/mo_ultimate_defence_ta/mo_ultimate_defence_ta";
    public const string FearPrefabPath = "Data/Effects/m_u025_a_v1092/m_u025_a/m_u025_a";
    public const string InvincibilityPrefabPath = "Data/Effects/s_u804_a_v443/s_u804_a_ca/s_u804_a_ca";
    public const string MagicSquarePrefabPath = "Data/Effects/wh_heal_v1036/wh_magic_barrier_ta/wh_magic_barrier_ta";
    public const string StunStarTexturePath = "Data/Textures/LineageEffectsTextures/fx_m_t7018";

    public static readonly Color StoneTintColor = new Color(0.55f, 0.55f, 0.58f, 1f);
    public static readonly Color FreezeTintColor = new Color(0.55f, 0.78f, 1.00f, 1f);
    public static readonly Color BlindTintColor = new Color(0.42f, 0.42f, 0.48f, 1f);
    public static readonly Color ChangeTextureTintColor = new Color(0.85f, 0.78f, 0.62f, 1f);

    /// <summary>Complete Interlude abnormal visual effect mapping table (29 normal bits + special Invincibility).</summary>
    public static readonly AbnormalVisualDescriptor[] AllDescriptors =
    {
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotBleeding, "DOT_BLEEDING", 0x00000001u, 0u,
            AbnormalVisualKind.Prefab, BleedingPrefabPath, AbnormalVisualAttachPoint.Root,
            new Vector3(0f, 0.9f, 0f), new Vector3(0f, 0.9f, 0f), false, Color.white,
            "Engine.dll FNAbnormalStat_DOT_BLEEDING / LineageEffect.ab_bleeding"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotPoison, "DOT_POISON", 0x00000002u, 0u,
            AbnormalVisualKind.Prefab, PoisonPrefabPath, AbnormalVisualAttachPoint.Root,
            new Vector3(0f, 0.4f, 0f), new Vector3(0f, 0.4f, 0f), false, Color.white,
            "Engine.dll FNAbnormalStat_DOT_POISON / LineageEffect.bl_curse_poison_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotFire, "DOT_FIRE", 0x00000004u, 0u,
            AbnormalVisualKind.Prefab, FirePrefabPath, AbnormalVisualAttachPoint.Root,
            new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0.5f, 0f), false, Color.white,
            "Engine.dll FNAbnormalStat_DOT_FIRE / LineageEffect.el_flame_strike_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotWater, "DOT_WATER", 0x00000008u, 0u,
            AbnormalVisualKind.Prefab, WaterPrefabPath, AbnormalVisualAttachPoint.Root,
            new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0.5f, 0f), false, Color.white,
            "Engine.dll FNAbnormalStat_DOT_WATER / LineageEffect.el_aqua_swirl_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotWind, "DOT_WIND", 0x00000010u, 0u,
            AbnormalVisualKind.Prefab, WindPrefabPath, AbnormalVisualAttachPoint.Root,
            new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0.5f, 0f), false, Color.white,
            "Engine.dll FNAbnormalStat_DOT_WIND / LineageEffect.el_wind_strike_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotSoil, "DOT_SOIL", 0x00000020u, 0u,
            AbnormalVisualKind.Prefab, SoilPrefabPath, AbnormalVisualAttachPoint.Root,
            Vector3.zero, Vector3.zero, false, Color.white,
            "Engine.dll FNAbnormalStat_DOT_SOIL / LineageEffect.e_u828_conestone_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Stun, "STUN", 0x00000040u, 0u,
            AbnormalVisualKind.StunStars, StunStarTexturePath, AbnormalVisualAttachPoint.Head,
            new Vector3(0f, 0.25f, 0f), new Vector3(0f, 2.2f, 0f), false, Color.white,
            "Engine.dll FNAbnormalStat_STUN / LineageEffectsStaticmeshes.starz + fx_m_t7018"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Sleep, "SLEEP", 0x00000080u, 0u,
            AbnormalVisualKind.Prefab, SleepPrefabPath, AbnormalVisualAttachPoint.Head,
            new Vector3(0f, 0.15f, 0f), new Vector3(0f, 2.2f, 0f), false, Color.white,
            "Engine.dll FNAbnormalStat_SLEEP / LineageEffect.su_sleep_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Silence, "SILENCE", 0x00000100u, 0u,
            AbnormalVisualKind.Prefab, SilencePrefabPath, AbnormalVisualAttachPoint.Head,
            new Vector3(0f, 0.2f, 0f), new Vector3(0f, 2.1f, 0f), false, Color.white,
            "Engine.dll FNAbnormalStat_SILENCE / LineageEffect.at_shield_slam_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Root, "ROOT", 0x00000200u, 0u,
            AbnormalVisualKind.Prefab, RootPrefabPath, AbnormalVisualAttachPoint.Root,
            Vector3.zero, Vector3.zero, false, Color.white,
            "Engine.dll FNAbnormalStat_ROOT / LineageEffect.sp_dryad_root_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Paralyze, "PARALYZE", 0x00000400u, 0u,
            AbnormalVisualKind.FreezeOnly, ParalyzePrefabPath, AbnormalVisualAttachPoint.Root,
            new Vector3(0f, 0.4f, 0f), new Vector3(0f, 0.4f, 0f), false, Color.white,
            "Engine.dll FNAbnormalStat_PARALYZE / LineageEffect.pm_lightening_strike_ta + FreezeAnimAt"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.FleshStone, "FLESH_STONE", 0x00000800u, 0u,
            AbnormalVisualKind.MaterialTintAndFreeze, string.Empty, AbnormalVisualAttachPoint.Root,
            Vector3.zero, Vector3.zero, true, StoneTintColor,
            "Engine.dll FNAbnormalStat_FLESH_STONE (R/G/B stone tint + USkeletalMeshInstance::FreezeAnimAt)"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotMp, "DOT_MP", 0x00001000u, 0u,
            AbnormalVisualKind.Prefab, DotMpPrefabPath, AbnormalVisualAttachPoint.Root,
            new Vector3(0f, 0.6f, 0f), new Vector3(0f, 0.6f, 0f), false, Color.white,
            "Engine.dll FNAbnormalStat_DOT_MP / LineageEffect.el_aura_burn_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.BigHead, "BIG_HEAD", 0x00002000u, 0u,
            AbnormalVisualKind.HeadScale, string.Empty, AbnormalVisualAttachPoint.Head,
            Vector3.zero, Vector3.zero, false, Color.white,
            "Engine.dll FNAbnormalStat_BIGHEAD / APawn::IsBigHead (2.0x head bone scale)"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DotFireArea, "DOT_FIRE_AREA", 0x00004000u, 0u,
            AbnormalVisualKind.Prefab, FirePrefabPath, AbnormalVisualAttachPoint.Root,
            Vector3.zero, Vector3.zero, false, Color.white,
            "Engine.dll FNAbnormalStat_DOT_FIRE_AREA / LineageEffect.el_flame_strike_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.ChangeTexture, "CHANGE_TEXTURE", 0x00008000u, 0u,
            AbnormalVisualKind.MaterialTint, string.Empty, AbnormalVisualAttachPoint.Root,
            Vector3.zero, Vector3.zero, true, ChangeTextureTintColor,
            "Engine.dll FNAbnormalStat_CHANGE_TEXTURE"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.BigBody, "BIG_BODY", 0x00010000u, 0u,
            AbnormalVisualKind.BodyScale, string.Empty, AbnormalVisualAttachPoint.Root,
            Vector3.zero, Vector3.zero, false, Color.white,
            "Engine.dll FNAbnormalStat_BIGBODY (1.35x pawn body scale)"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.FloatingRoot, "FLOATING_ROOT", 0x00020000u, 0u,
            AbnormalVisualKind.Prefab, RootPrefabPath, AbnormalVisualAttachPoint.Root,
            new Vector3(0f, 0.25f, 0f), new Vector3(0f, 0.25f, 0f), false, Color.white,
            "Engine.dll FNAbnormalStat_FLOATING_ROOT / LineageEffect.sp_dryad_root_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.DanceRoot, "DANCE_ROOT", 0x00040000u, 0u,
            AbnormalVisualKind.Prefab, RootPrefabPath, AbnormalVisualAttachPoint.Root,
            Vector3.zero, Vector3.zero, false, Color.white,
            "Engine.dll FNAbnormalStat_DANCE_ROOT / LineageEffect.sp_dryad_root_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.GhostStun, "GHOST_STUN", 0x00080000u, 0u,
            AbnormalVisualKind.StunStars, StunStarTexturePath, AbnormalVisualAttachPoint.Head,
            new Vector3(0f, 0.25f, 0f), new Vector3(0f, 2.2f, 0f), false, Color.white,
            "Engine.dll FNAbnormalStat_GHOST_STUN / LineageEffectsStaticmeshes.starz + fx_m_t7018"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Stealth, "STEALTH", 0x00100000u, 0u,
            AbnormalVisualKind.StealthFade, string.Empty, AbnormalVisualAttachPoint.Root,
            Vector3.zero, Vector3.zero, false, Color.white,
            "Engine.dll FNAbnormalStat_STEALTH / AActor::SetAlphaTexModifier(128)"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Seizure1, "SEIZURE1", 0x00200000u, 0u,
            AbnormalVisualKind.Prefab, ParalyzePrefabPath, AbnormalVisualAttachPoint.Root,
            new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0.5f, 0f), false, Color.white,
            "Engine.dll FNAbnormalStat_SEIZURE1 / LineageEffect.pm_lightening_strike_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Seizure2, "SEIZURE2", 0x00400000u, 0u,
            AbnormalVisualKind.Prefab, ParalyzePrefabPath, AbnormalVisualAttachPoint.Root,
            new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0.5f, 0f), false, Color.white,
            "Engine.dll FNAbnormalStat_SEIZURE2 / LineageEffect.pm_lightening_strike_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.MagicSquare, "MAGIC_SQUARE", 0x00800000u, 0u,
            AbnormalVisualKind.Prefab, MagicSquarePrefabPath, AbnormalVisualAttachPoint.Root,
            Vector3.zero, Vector3.zero, false, Color.white,
            "Engine.dll FNAbnormalStat_MAGIC_SQUARE / LineageEffect.wh_magic_barrier_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Freezing, "FREEZING", 0x01000000u, 0u,
            AbnormalVisualKind.MaterialTintAndFreeze, FreezingPrefabPath, AbnormalVisualAttachPoint.Root,
            new Vector3(0f, 0.4f, 0f), new Vector3(0f, 0.4f, 0f), true, FreezeTintColor,
            "Mobius AbnormalVisualEffect.FREEZING / LineageEffect.el_ice_bolt_ta + ice tint + FreezeAnimAt"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Shake, "SHAKE", 0x02000000u, 0u,
            AbnormalVisualKind.Prefab, SoilPrefabPath, AbnormalVisualAttachPoint.Root,
            Vector3.zero, Vector3.zero, false, Color.white,
            "Mobius AbnormalVisualEffect.SHAKE / LineageEffect.e_u828_conestone_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Blind, "BLIND", 0x04000000u, 0u,
            AbnormalVisualKind.MaterialTint, string.Empty, AbnormalVisualAttachPoint.Head,
            Vector3.zero, Vector3.zero, true, BlindTintColor,
            "Mobius AbnormalVisualEffect.BLIND"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.UltimateDefence, "ULTIMATE_DEFENCE", 0x08000000u, 0u,
            AbnormalVisualKind.Prefab, UltimateDefencePrefabPath, AbnormalVisualAttachPoint.Root,
            Vector3.zero, Vector3.zero, false, Color.white,
            "Mobius AbnormalVisualEffect.ULTIMATE_DEFENCE / LineageEffect.mo_ultimate_defence_ta"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.TurnFlee, "TURN_FLEE", 0x80000000u, 0u,
            AbnormalVisualKind.Prefab, FearPrefabPath, AbnormalVisualAttachPoint.Head,
            new Vector3(0f, 0.25f, 0f), new Vector3(0f, 2.2f, 0f), false, Color.white,
            "Mobius AbnormalVisualEffect.TURN_FLEE (Fear/Horror) / LineageEffect.m_u025_a"),
        new AbnormalVisualDescriptor(
            AbnormalAveFlags.Invincibility, "INVINCIBILITY", 0u, 0x00000001u,
            AbnormalVisualKind.Prefab, InvincibilityPrefabPath, AbnormalVisualAttachPoint.Root,
            Vector3.zero, Vector3.zero, false, Color.white,
            "Mobius AbnormalVisualEffect.INVINCIBILITY (special 0x01) / LineageEffect.s_u804_a_ca"),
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

    /// <summary>
    /// Strict Interlude bitmask decoder: decodes every set bit in <paramref name="normalMask"/> and
    /// <paramref name="specialMask"/>; throws <see cref="ArgumentOutOfRangeException"/> naming any unmapped bit.
    /// </summary>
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

    /// <summary>
    /// Lenient decoder for runtime packet paths: decodes all known bits and reports any unknown bits
    /// so the caller can fail-loud via <see cref="Debug.LogError"/> without dropping valid active effects.
    /// </summary>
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

    /// <summary>Resolves an Interlude wire bitmask strictly into ordered descriptors; throws on any unmapped bit.</summary>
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
        // Priority: Petrify (stone + freeze) > Freeze (ice + freeze) > Paralyze (freeze) > Idle (wait/atkwait).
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
        if ((flags & AbnormalAveFlags.Freezing) != 0)
        {
            tint = FreezeTintColor;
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
        AbnormalAveFlags fromVisual = ParseVisualName(e.Visual);
        if (fromVisual != AbnormalAveFlags.None)
            return fromVisual;

        if (FleshStoneSkillIds.Contains(e.Id))
            return AbnormalAveFlags.FleshStone;

        string slot = e.Slot;
        if (!string.IsNullOrEmpty(slot))
        {
            if (slot.Equals("STEALTH", StringComparison.OrdinalIgnoreCase)
                || slot.Equals("DANCE_OF_SHADOW", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.Stealth;
            if (slot.Equals("TURN_STONE", StringComparison.OrdinalIgnoreCase)
                || slot.Equals("HOLD_2", StringComparison.OrdinalIgnoreCase)
                || slot.Equals("PETRIFICATION", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.FleshStone;
            if (slot.Equals("HOLD_1", StringComparison.OrdinalIgnoreCase))
                return AbnormalAveFlags.Paralyze;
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
            case 4515:
                return AbnormalAveFlags.FleshStone;
            case 4382:
            case 4492:
                return AbnormalAveFlags.BigHead;
            default:
                return AbnormalAveFlags.None;
        }
    }
}
