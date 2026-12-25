using System;

public enum NpcVoiceSourceKind
{
    None,
    ChrSound,
    MonSound,
    Unknown,
}

public readonly struct NpcVoiceSource
{
    public readonly NpcVoiceSourceKind Kind;
    public readonly bool MissingField;
    public readonly string ChrSoundBank;
    public readonly string MonSoundToken;
    public readonly string MonSoundNpcName;
    public readonly string RawToken;

    public NpcVoiceSource(
        NpcVoiceSourceKind kind,
        bool missingField = false,
        string chrSoundBank = null,
        string monSoundToken = null,
        string monSoundNpcName = null,
        string rawToken = null)
    {
        Kind = kind;
        MissingField = missingField;
        ChrSoundBank = chrSoundBank;
        MonSoundToken = monSoundToken;
        MonSoundNpcName = monSoundNpcName;
        RawToken = rawToken;
    }

    public bool IsError => MissingField || Kind == NpcVoiceSourceKind.Unknown;
}

/// <summary>
/// Single voice-source classifier over npcgrp damage_sound for both NpcEntity and MonsterEntity.
/// Handles ChrSound.*, MonSound*.* (MonSound, MonSound2..7, MonSound19, ...), valid empty {} (including
/// DatUtils.ParseArray("{}") returning [""]), and flags only missing fields or unknown tokens as errors.
/// </summary>
public static class NpcVoiceSourceResolver
{
    public static NpcVoiceSource Resolve(Npcgrp npcgrp)
    {
        if (npcgrp == null)
            return new NpcVoiceSource(NpcVoiceSourceKind.Unknown, missingField: true);
        return Resolve(npcgrp.DamageSounds);
    }

    public static NpcVoiceSource Resolve(string[] damageSounds)
    {
        if (damageSounds == null)
            return new NpcVoiceSource(NpcVoiceSourceKind.Unknown, missingField: true);

        string firstUnknown = null;
        bool hasAnyToken = false;

        for (int i = 0; i < damageSounds.Length; i++)
        {
            string raw = damageSounds[i];
            if (string.IsNullOrWhiteSpace(raw))
                continue;

            string cleaned = DatUtils.CleanupString(raw);
            if (string.IsNullOrWhiteSpace(cleaned) || cleaned == "{}" || cleaned == "[]")
                continue;

            hasAnyToken = true;

            if (NpcChrSoundBankResolver.TryParseChrSoundBankToken(cleaned, out string chrBank))
            {
                string fmodBank = NpcChrSoundBankResolver.MapDamageBankToFmodBank(chrBank);
                return new NpcVoiceSource(
                    NpcVoiceSourceKind.ChrSound,
                    chrSoundBank: fmodBank,
                    rawToken: cleaned);
            }

            if (TryParseMonSoundToken(cleaned, out string monNpcName))
            {
                return new NpcVoiceSource(
                    NpcVoiceSourceKind.MonSound,
                    monSoundToken: cleaned,
                    monSoundNpcName: monNpcName,
                    rawToken: cleaned);
            }

            if (firstUnknown == null)
                firstUnknown = cleaned;
        }

        if (!hasAnyToken)
            return new NpcVoiceSource(NpcVoiceSourceKind.None);

        return new NpcVoiceSource(NpcVoiceSourceKind.Unknown, rawToken: firstUnknown);
    }

    public static bool TryParseMonSoundToken(string token, out string monNpcName)
    {
        monNpcName = null;
        if (string.IsNullOrWhiteSpace(token))
            return false;

        string cleaned = DatUtils.CleanupString(token);
        if (string.IsNullOrWhiteSpace(cleaned))
            return false;

        int dot = cleaned.IndexOf('.');
        if (dot <= 0 || dot >= cleaned.Length - 1)
            return false;

        string bank = cleaned.Substring(0, dot);
        string stem = cleaned.Substring(dot + 1);
        if (!InterludeSoundTokenPath.IsMonSoundBank(bank) || string.IsNullOrWhiteSpace(stem))
            return false;

        int dmgIdx = stem.LastIndexOf("_dmg", StringComparison.OrdinalIgnoreCase);
        monNpcName = dmgIdx > 0 ? stem.Substring(0, dmgIdx).ToLowerInvariant() : stem.ToLowerInvariant();
        return true;
    }
}
