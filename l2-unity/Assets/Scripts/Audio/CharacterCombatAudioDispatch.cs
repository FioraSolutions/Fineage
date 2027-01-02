using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One combat/character SFX path: resolve event → backend (FMOD or Resources clip) → play.
/// Soulshot/cast paths stay on InterludeSfx; locomotion steps use ChrSound banks here too.
/// </summary>
public static class CharacterCombatAudioDispatch
{
    static readonly HashSet<string> LoggedUnresolvedMonsterSounds = new HashSet<string>();
    public static bool PlayCharacterBank(
        string chrSoundBank,
        CharacterSoundEvent soundEvent,
        Vector3 position,
        int entityId) =>
        PlayCharacterBank(chrSoundBank, soundEvent, position, entityId, Ue2SoundAudibility.PawnVoiceRadiusUu, 1f);

    public static bool PlayCharacterBank(
        string chrSoundBank,
        CharacterSoundEvent soundEvent,
        Vector3 position,
        int entityId,
        float radiusUu,
        float volumeScale)
    {
        if (!AudioWorldGate.ShouldPlayWorldSound(entityId, position))
            return false;

        AudioService service = RequiredAudioServices.RequireService(nameof(CharacterCombatAudioDispatch));
        if (service == null)
            return false;

        if (string.IsNullOrEmpty(chrSoundBank))
        {
            service.LogCombatAudioError(
                "ChrSound bank empty for " + soundEvent,
                entityId,
                chrSoundBankPath: null,
                soundEvent.ToString());
            return false;
        }

        if (TryPlayOfficialCharacterWaves(service, chrSoundBank, soundEvent, position, entityId, radiusUu, volumeScale))
            return true;

        string fmodBank = NpcChrSoundBankResolver.MapDamageBankToFmodBank(chrSoundBank);
        string path = AudioPathResolver.FmodChrSoundBank(fmodBank, soundEvent);
        return service.PlayFmodEvent(
            path, AudioCategory.Sfx, position, entityId, soundEvent.ToString(), radiusUu);
    }

    public static bool PlayCharacterRace(
        CharacterSoundEvent soundEvent,
        CharacterRaceSound race,
        Vector3 position,
        int entityId) =>
        PlayCharacterRace(soundEvent, race, position, entityId, Ue2SoundAudibility.PawnVoiceRadiusUu, 1f);

    public static bool PlayCharacterRace(
        CharacterSoundEvent soundEvent,
        CharacterRaceSound race,
        Vector3 position,
        int entityId,
        float radiusUu,
        float volumeScale)
    {
        if (!AudioWorldGate.ShouldPlayWorldSound(entityId, position))
            return false;

        if (race == CharacterRaceSound.Default)
        {
            AudioService service = RequiredAudioServices.RequireService(nameof(CharacterCombatAudioDispatch));
            service?.LogCombatAudioError(
                "ChrSound race unset for " + soundEvent,
                entityId,
                AudioPathResolver.FmodChrSound(race, soundEvent),
                soundEvent.ToString());
            return false;
        }

        AudioService servicePlay = RequiredAudioServices.RequireService(nameof(CharacterCombatAudioDispatch));
        if (servicePlay == null)
            return false;

        if (TryPlayOfficialCharacterWaves(servicePlay, race.ToString(), soundEvent, position, entityId, radiusUu, volumeScale))
            return true;

        string path = AudioPathResolver.FmodChrSound(race, soundEvent);
        return servicePlay.PlayFmodEvent(
            path, AudioCategory.Sfx, position, entityId, soundEvent.ToString(), radiusUu);
    }

    public static bool PlayMonster(MonsterSoundEvent soundEvent, string npcClassName, Vector3 position, int entityId)
    {
        AudioService service = RequiredAudioServices.RequireService(nameof(CharacterCombatAudioDispatch));
        if (service == null)
            return false;

        if (position.sqrMagnitude <= 0.0001f)
        {
            service.LogCombatAudioError(
                "monster combat sound missing world position",
                entityId,
                AudioPathResolver.FmodMonsterSound(
                    AudioPathResolver.NormalizeMonsterSoundFolder(npcClassName),
                    soundEvent.ToString().ToLowerInvariant()),
                soundEvent.ToString());
            return false;
        }

        if (!AudioWorldGate.ShouldPlayWorldSound(entityId, position))
            return false;

        if (string.IsNullOrEmpty(npcClassName))
        {
            service.LogCombatAudioError(
                "monster class name empty for " + soundEvent,
                entityId,
                null,
                soundEvent.ToString());
            return false;
        }

        string folder = AudioPathResolver.NormalizeMonsterSoundFolder(npcClassName);
        string key = soundEvent.ToString().ToLowerInvariant();
        string path = AudioPathResolver.FmodMonsterSound(folder, key);
        if (service.TryPlayFmodOrResourcesMonster(soundEvent, folder, position, entityId, path))
            return true;

        string logKey = folder + "/" + key;
        if (LoggedUnresolvedMonsterSounds.Add(logKey))
        {
            service.LogCombatAudioError(
                "monster combat sound unresolved",
                entityId,
                path,
                soundEvent.ToString());
        }

        return false;
    }

    public static bool PlayHitImpact(
        bool criticalHit,
        Vector3 position,
        int entityId,
        Entity attacker,
        Entity target,
        bool shieldBlock = false)
    {
        if (!AudioWorldGate.ShouldPlayWorldSound(entityId, position))
            return false;

        AudioService service = RequiredAudioServices.RequireService(nameof(CharacterCombatAudioDispatch));
        if (service == null)
            return false;

        string eventPath;
        if (shieldBlock)
        {
            eventPath = CombatHitSoundResolver.ResolveShieldBlockFmodEventPath(target);
        }
        else
        {
            int weaponItemId = CombatHitSoundResolver.ResolveAttackerWeaponItemId(attacker);
            eventPath = CombatHitSoundResolver.ResolveFmodEventPath(
                criticalHit,
                attacker,
                target,
                weaponItemId);
        }

        if (string.IsNullOrEmpty(eventPath))
        {
            service.LogCombatAudioError(
                "hit impact event path empty",
                entityId,
                null,
                "HitImpact");
            return false;
        }

        if (!InterludeSoundTokenPath.IsCombatSfxEvent(eventPath))
        {
            service.LogCombatAudioError(
                "hit impact path is not combat SFX",
                entityId,
                eventPath,
                "HitImpact");
            return false;
        }

        return PlayCombatSfxEvent(service, eventPath, position, entityId, "HitImpact", volumeScale: 0.75f);
    }

    public static bool PlayItemSoundToken(string datToken, Vector3 position, int entityId)
    {
        if (!AudioWorldGate.ShouldPlayWorldSound(entityId, position))
            return false;

        if (!InterludeSoundTokenPath.TryFromDatToken(datToken, out string eventPath))
        {
            if (OfficialWaveTable.TryResolveDatToken(datToken, out string officialTokenPath, out string tokenError))
            {
                AudioService officialService = RequiredAudioServices.RequireService(nameof(CharacterCombatAudioDispatch));
                if (officialService == null)
                    return false;
                return PlayCombatWave(officialService, officialTokenPath, position, 1f, ItemSoundRadiusUu, entityId);
            }

            AudioService service = RequiredAudioServices.RequireService(nameof(CharacterCombatAudioDispatch));
            service?.LogCombatAudioError(
                tokenError ?? ("item_sound token unresolved token=\"" + datToken + "\""),
                entityId,
                datToken,
                "WeaponSwing");
            return false;
        }

        if (InterludeSoundTokenPath.IsUiOrInterfaceEvent(eventPath))
        {
            AudioService service = RequiredAudioServices.RequireService(nameof(CharacterCombatAudioDispatch));
            service?.LogCombatAudioError(
                "refused UI/interface weapon sound",
                entityId,
                eventPath,
                "WeaponSwing");
            return false;
        }

        AudioService play = RequiredAudioServices.RequireService(nameof(CharacterCombatAudioDispatch));
        if (play == null)
            return false;

        return PlayCombatSfxEvent(play, eventPath, position, entityId, "WeaponSwing", volumeScale: 1f);
    }

    static bool PlayCombatSfxEvent(
        AudioService service,
        string fmodEventPath,
        Vector3 position,
        int entityId,
        string eventLabel,
        float volumeScale)
    {
        InterludeFmodCombatSoundResolver.EnsureCombatBankForEvent(fmodEventPath);

        string officialPath = null;
        OfficialWaveTable.TryResolveDatToken(TokenFromFmodOrDat(fmodEventPath), out officialPath, out _);

        // [agent 1] A clip that exists is played or refused by the one world-audio terminal (radius, trace, steal
        // rules) and that answer is final. It must not fall through to FMOD, which ignores the UE2 radius: a refused
        // far sound would come back as an audible FMOD one. SkillSound waves (critical_hit) are not in
        // official-waves.tsv, so they use their Resources clip; the FMOD critical_hit event "played" in the trace
        // (snd.fmod played=True) and could not be heard.
        string resourcesPath = officialPath ?? InterludeSoundTokenPath.ResourcesPathFromFmodEvent(fmodEventPath);
        if (!string.IsNullOrEmpty(resourcesPath))
            return PlayCombatWave(service, resourcesPath, position, volumeScale, ItemSoundRadiusUu, entityId);

        if (service.PlayFmodEvent(
                fmodEventPath, AudioCategory.Sfx, position, entityId, eventLabel, ItemSoundRadiusUu))
            return true;

        service.LogCombatAudioError(
            "combat sound unresolved event=\"" + fmodEventPath + "\""
            + (string.IsNullOrEmpty(resourcesPath)
                ? " (no official Resources wave)"
                : " Resources=\"" + resourcesPath + "\""),
            entityId,
            fmodEventPath,
            eventLabel);
        return false;
    }

    static readonly System.Collections.Generic.Dictionary<string, int> ChrVariantCursor =
        new System.Collections.Generic.Dictionary<string, int>(System.StringComparer.Ordinal);

    static bool TryPlayOfficialCharacterWaves(
        AudioService service,
        string bank,
        CharacterSoundEvent soundEvent,
        Vector3 position,
        int entityId,
        float radiusUu,
        float volumeScale)
    {
        if (service == null)
            return false;
        if (!OfficialWaveTable.TryResolveCharacter(bank, soundEvent, out var entries, out string error))
            return false;

        OfficialWaveTable.Entry pick = entries[0];
        if (entries.Count > 1)
        {
            string key = bank + ":" + soundEvent;
            ChrVariantCursor.TryGetValue(key, out int i);
            pick = entries[i % entries.Count];
            ChrVariantCursor[key] = i + 1;
        }

        return PlayCombatWave(service, pick.ResourcesPath, position, volumeScale, radiusUu, entityId);
    }

    /// <summary>
    /// [agent 1] AnimNotify_AttackItem has no radius (Engine.u/AnimNotify_AttackItem.uc).
    /// Actor.PlaySound then uses TransientSoundRadius; L2 Engine.u Actor defaultproperties
    /// set it to 300 (Actor.uc:2096). Not a silent fallback invented here.
    /// Pawn attack voices take the Radius / Volume of their own AnimNotify_AttackVoice row (30 uu on 224 of 226
    /// rows; FDarkElf Atk02_1HS 50, Atk02_Pole 60), passed in by CombatSoundCueSink.PlayAttackVoice.
    /// </summary>
    const float ItemSoundRadiusUu = Ue2SoundAudibility.TransientSoundRadiusUu;

    /// <summary>
    /// The only combat-wave terminal. Radius is required and comes from the caller
    /// (authored notify or the documented PlaySound default). PlayClipAt logs and refuses
    /// a missing radius — it does not invent one.
    /// </summary>
    static bool PlayCombatWave(
        AudioService service, string resourcesPath, Vector3 position, float volumeScale, float innerRadiusUu, int ownerId) =>
        service.PlayClipAtWorld(
            resourcesPath, position, AudioCategory.Sfx, volumeScale, atListener: false,
            innerRadiusUu: innerRadiusUu, ownerId: ownerId, sourceSystem: "Combat");

    static string TokenFromFmodOrDat(string fmodOrToken)
    {
        if (string.IsNullOrEmpty(fmodOrToken))
            return fmodOrToken;
        if (fmodOrToken.StartsWith("event:/", System.StringComparison.OrdinalIgnoreCase))
        {
            string tail = fmodOrToken.Substring("event:/".Length);
            int slash = tail.IndexOf('/');
            if (slash > 0 && slash < tail.Length - 1)
                return tail.Substring(0, slash) + "." + tail.Substring(slash + 1).Replace('/', '.');
        }
        return fmodOrToken;
    }
}