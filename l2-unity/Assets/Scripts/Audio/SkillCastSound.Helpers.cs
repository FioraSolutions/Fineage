using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public static partial class SkillCastSound
{
    static void PlayRelease(int casterId, Entity caster, string shotClip, string throwVoiceKind, string reason)
    {
        // Local release: the first of local release / MagicSkillLaunched marks this cast released.
        SkillCastEndLedger.MarkReleased(casterId);
        PendingCast pending;
        float t = 0f;
        float planned = 0f;
        int skillId = 0;
        if (_pending.TryGetValue(casterId, out pending))
        {
            t = Time.time - pending.StartTime;
            planned = pending.ShotDelaySec;
            skillId = pending.SkillId;
            if (pending.ShotPlayed)
            {
                Debug.Log(
                    "[CastSync] SFX.release SKIP duplicate reason=" + reason +
                    " skill=" + skillId + " t=" + t.ToString("F3"));
                return;
            }
            pending.ShotPlayed = true;
            if (string.IsNullOrEmpty(shotClip))
                shotClip = pending.ShotClip;
            if (string.IsNullOrEmpty(throwVoiceKind))
                throwVoiceKind = pending.ThrowVoiceKind;
            _pending[casterId] = pending;
        }

        bool castWasPlaying = InterludeSfx.IsCastPlaying(casterId);
        float castLeft = InterludeSfx.CastRemainingSec(casterId);
        InterludeSfx.StopCast(casterId);

        Vector3 pos = caster != null ? caster.transform.position : Vector3.zero;
        bool listener = caster == DomainPacketServices.LocalPlayer;
        bool shotOk = false;
        if (pending.SkillId != 0 || pending.ShotCue.HasClip || (pending.ShotEffects != null && pending.ShotEffects.Length > 0))
        {
            shotOk = PlayCue(pending.ShotCue, "shot", pending.SkillId, casterId, pos, listener, asCast: false);
            shotOk = PlayCueList(pending.ShotEffects, "shot", pending.SkillId, casterId, pos, listener) || shotOk;
        }
        else if (!string.IsNullOrEmpty(shotClip))
        {
            shotOk = PlayCue(CueFromStem(shotClip), "shot", skillId, casterId, pos, listener, asCast: false);
        }

        PlayThrowVoiceAtRelease(casterId, throwVoiceKind, t, planned);

        float barRem = CastBarOverlay.Remaining01;
        Debug.Log(
            "[CastSync] PIPELINE.hit RELEASE reason=" + reason +
            " skill=" + skillId +
            " t=" + t.ToString("F3") +
            " planned=" + planned.ToString("F3") +
            " drift=" + (t - planned).ToString("F3") +
            " barRemainPct=" + (barRem < 0f ? -1f : barRem * 100f).ToString("F0") +
            " StopCast wasPlaying=" + castWasPlaying +
            " leftSec=" + castLeft.ToString("F2") +
            " shot=" + (shotClip ?? "-") + " ok=" + shotOk +
            " voiceThrow=" + (throwVoiceKind ?? "-"));

        int releaseSkillId = skillId;
        int releaseSkillLevel = 1;
        if (_pending.TryGetValue(casterId, out PendingCast releasePending))
            releaseSkillLevel = releasePending.SkillLevel > 0 ? releasePending.SkillLevel : 1;

        if (caster != null && caster.IsSpiritshotCharged &&
            WeaponChargeSpiritshotConsumeRules.CastPlaysSpiritshotConsumePresentationOnRelease(
                releaseSkillId, releaseSkillLevel))
        {
            WeaponChargePresentation.PlaySpiritshotConsumeOnMagicRelease(caster, releaseSkillId, releaseSkillLevel);
        }

        if (caster != null && caster.IsSpiritshotCharged &&
            WeaponChargeSpiritshotConsumeRules.CastSpendsSpiritshotChargeOnRelease(releaseSkillId, releaseSkillLevel))
        {
            caster.IsSpiritshotCharged = false;
        }

        // Flying skill orb (el_*_fl) — CastClip AnimationShoot often never reaches V2.
        // Contract: the callers pass the caster captured at cast start (SkillCastSound.Play.Core timer, Play.Helpers castBar).
        // A caster removed by DeleteObject before the release is either destroyed or returned to the pool, and the pool keeps
        // the Entity object alive but inactive and out of World._objects. So "left the world" is: destroyed (Unity null), or
        // casterId no longer resolves to this caster in the world. Such a caster has no orb to launch (traced); a caster still
        // in the world launches, and any failure of the launch propagates.
        if (CasterLeftWorld(casterId, caster))
        {
            if (CombatTrace.Enabled)
                CombatTrace.Write("skill.orb.caster-gone", "caster=" + casterId + " skill=" + skillId + " reason=" + reason);
        }
        else
        {
            SkillCastEndLedger.CastEndRecord releasingCast = SkillCastEndLedger.CurrentOf(casterId);
            ulong castGeneration = releasingCast != null ? releasingCast.PipelineGeneration : 0;
            if (castGeneration != 0)
                MagicSkillOrbLaunch.ForceAtRelease(caster, skillId, castGeneration);
        }

        SkillCastEndLedger.CastEndRecord pipelineCast = SkillCastEndLedger.CurrentOf(casterId);
        if (pipelineCast != null && pipelineCast.PipelineGeneration != 0)
        {
            SkillCastPipeline pipeline = SkillCastPipelinePacketServices.Pipeline;
            pipeline?.NotifyLocalCastReleased(casterId, pipelineCast.PipelineGeneration);
        }

        TryFlushPendingExplode(casterId);
    }

    static void TryFlushPendingExplode(int casterId)
    {
        if (!_pending.TryGetValue(casterId, out PendingCast pending) || !pending.PendingExplode)
            return;
        pending.PendingExplode = false;
        _pending[casterId] = pending;
        TryPlayExplode(casterId, pending.PendingExplodePos, "release-deferred");
    }

    /// <summary>The release caster is gone: destroyed, or its id no longer names this entity in the world (DeleteObject pooled it).</summary>
    static bool CasterLeftWorld(int casterId, Entity caster)
    {
        if (caster == null)
            return true;
        if (caster == DomainPacketServices.LocalPlayer)
            return false;
        World world = WorldApplyPacketServices.GameWorld ?? GamePacketServices.GameWorld;
        if (world == null)
            throw new InvalidOperationException("[SkillCastSound] release caster=" + casterId + ": no world to tell whether the caster left");
        return world.GetEntityNoLockSync(casterId) != caster;
    }

    static void TryPlayExplode(int casterId, Vector3 pos, string reason)
    {
        PendingCast pending;
        if (!_pending.TryGetValue(casterId, out pending) || pending.ExplodePlayed)
            return;
        // Flying skills: RELEASE (shot + orb launch) is at HitTime − flight; explode is impact at HitTime — never before RELEASE.
        if (!pending.ShotPlayed && pending.ShotDelaySec > 0.001f &&
            pending.ShotDelaySec + ReleaseGuardEpsilon < pending.HitTimeMs / 1000f)
        {
            pending.PendingExplode = true;
            pending.PendingExplodePos = pos;
            _pending[casterId] = pending;
            return;
        }
        if (!HasAnyCue(pending.ExplodeCue, pending.ExpEffects) && string.IsNullOrEmpty(pending.ExplodeClip))
            return;
        pending.ExplodePlayed = true;
        _pending[casterId] = pending;
        float t = Time.time - pending.StartTime;
        Vector3 impactPos = string.Equals(reason, "projectile", StringComparison.Ordinal)
            ? pos
            : ResolveImpactWorldPosition(pending);
        bool ok = PlayImpactCue(pending.ExplodeCue, pending.SkillId, impactPos, casterId);
        ok = PlayImpactCueList(pending.ExpEffects, pending.SkillId, impactPos, casterId) || ok;
        if (!ok && !pending.ExplodeCue.HasClip && !string.IsNullOrEmpty(pending.ExplodeClip))
            ok = PlayImpactCue(CueFromStem(pending.ExplodeClip), pending.SkillId, impactPos, casterId);
        float barRem = CastBarOverlay.Remaining01;
        Debug.Log(
            "[CastSync] PIPELINE.hit EXPLODE reason=" + reason +
            " skill=" + pending.SkillId +
            " t=" + t.ToString("F3") +
            " hitMs=" + pending.HitTimeMs.ToString("F0") +
            " barRemainPct=" + (barRem < 0f ? -1f : barRem * 100f).ToString("F0") +
            " clip=" + pending.ExplodeClip +
            " ok=" + ok);
    }

    static float ClipLengthSec(string root, string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return 0f;
        AudioClip clip = Load(root, clipName);
        if (clip == null)
            clip = Load(root, clipName.ToLowerInvariant());
        return clip != null ? clip.length : 0f;
    }

    static float VoiceClipLengthSec(Entity caster, string kind)
    {
        string prefix = VoicePrefixFor(caster);
        if (string.IsNullOrEmpty(prefix) || string.IsNullOrEmpty(kind))
            return 0f;
        AudioClip clip = Load(VoiceRoot, prefix + "_" + kind);
        return clip != null ? clip.length : 0f;
    }

    /// <summary>
    /// Self cast for the sound's flight time, identical to dev: the packet names the caster, or the resolved target
    /// (packet target, else the caster's current target when the packet names none) is the caster's own transform.
    /// </summary>
    public static bool IsSelfCastTarget(Entity caster, int targetId, Transform resolvedTarget)
    {
        if (caster == null)
            return false;
        if (caster.Identity != null && targetId > 0 && targetId == caster.Identity.Id)
            return true;
        return ReferenceEquals(resolvedTarget, caster.transform);
    }

    static Transform ResolveTargetTransform(Entity caster, int targetId)
    {
        if (targetId > 0)
        {
            World world = WorldApplyPacketServices.GameWorld ?? GamePacketServices.GameWorld;
            Entity target = world != null ? world.GetEntityNoLockSync(targetId) : null;
            if (target != null)
                return target.transform;
        }
        return caster != null ? caster.Target : null;
    }

    static Entity ResolveImpactTargetEntity(Entity caster, int targetId, Transform targetTf)
    {
        if (targetId > 0)
        {
            World world = WorldApplyPacketServices.GameWorld ?? GamePacketServices.GameWorld;
            Entity target = world != null ? world.GetEntityNoLockSync(targetId) : null;
            if (target != null)
                return target;
        }
        if (targetTf != null)
        {
            Entity fromTf = targetTf.GetComponent<Entity>();
            if (fromTf != null)
                return fromTf;
        }
        return null;
    }

    static Vector3 ResolveImpactWorldPosition(in PendingCast pending)
    {
        if (pending.ImpactTargetEntity != null && pending.ImpactTargetId > 0)
        {
            World world = WorldApplyPacketServices.GameWorld ?? GamePacketServices.GameWorld;
            if (world != null)
            {
                Entity current = world.GetEntityNoLockSync(pending.ImpactTargetId);
                if (current != null && current == pending.ImpactTargetEntity)
                    return ResolveTargetCylinderCenterWorld(current);
            }
        }
        return pending.ImpactFallbackPos;
    }

    static Vector3 ResolveImpactPositionAtCapture(Entity target, Transform targetTf, Vector3 casterFeet)
    {
        if (target != null)
            return target.transform.position;
        if (targetTf != null)
            return targetTf.position;

        return casterFeet;
    }

    /// <summary>
    /// Retail impact anchor for targeted cast SFX/VFX: cylinder center (TargetCenter), not the feet root.
    /// </summary>
    internal static Vector3 ResolveTargetCylinderCenterWorld(Entity entity)
    {
        if (entity == null || entity.transform == null)
            return Vector3.zero;

        Transform root = entity.transform;
        if (RetailPawnCylinder.TryGet(entity, root, out _, out float retailHalfHeight, out _))
            return RetailPawnCylinder.CenterWorld(root, retailHalfHeight);

        return root.position;
    }

    static float EffectiveImpactRadius(in SkillSoundCue cue) =>
        cue.Rad > 0f ? cue.Rad : Ue2SoundAudibility.TransientSoundRadiusUu;

    static int LocalHeroCasterId()
    {
        Entity hero = DomainPacketServices.LocalPlayer;
        return hero != null && hero.Identity != null ? hero.Identity.Id : 0;
    }

    /// <summary>Local hero impacts are always audible (3D at target); distant impacts still respect hear range.</summary>
    static bool ImpactAudibleAt(Vector3 pos, int casterId)
    {
        int localId = LocalHeroCasterId();
        if (localId > 0 && casterId == localId)
            return true;
        return AudioWorldGate.IsWithinHearRange(pos);
    }

    static void PlayCastSfx(string clipName, float volume)
    {
        int casterId = LocalHeroCasterId();
        PlayCue(CueFromStem(clipName), "cast", 0, casterId, Vector3.zero, true, asCast: true, overrideVolume: volume);
    }

    static bool PlayCueList(
        SkillSoundCue[] cues,
        string phase,
        int skillId,
        int casterId,
        Vector3 pos,
        bool listener)
    {
        if (cues == null || cues.Length == 0)
            return false;
        bool any = false;
        for (int i = 0; i < cues.Length; i++)
            any = PlayCue(cues[i], phase, skillId, casterId, pos, listener, asCast: false) || any;
        return any;
    }

    static bool PlayImpactCueList(SkillSoundCue[] cues, int skillId, Vector3 pos, int casterId)
    {
        if (cues == null || cues.Length == 0)
            return false;
        bool any = false;
        for (int i = 0; i < cues.Length; i++)
            any = PlayImpactCue(cues[i], skillId, pos, casterId) || any;
        return any;
    }

    static bool PlayImpactCue(SkillSoundCue cue, int skillId, Vector3 pos, int casterId, float overrideVolume = -1f)
    {
        if (!cue.HasClip)
            return false;

        AudioClip clip = LoadCueClip(cue);
        if (clip == null)
        {
            string package = string.IsNullOrEmpty(cue.Package) ? "?" : cue.Package;
            string name = string.IsNullOrEmpty(cue.Name) ? cue.Clip : cue.Name;
            Debug.LogError(
                "[SkillCastSound] missing clip package=" + package +
                " name=" + name +
                " token=" + (cue.Token ?? "") +
                " skill=" + skillId +
                " phase=exp");
            return false;
        }

        if (!ImpactAudibleAt(pos, casterId))
            return false;

        float volume = overrideVolume >= 0f ? overrideVolume : VolumeFromTable(cue.Vol);
        InterludeSfx.PlayAt(clip, pos, volume, false, EffectiveImpactRadius(cue), casterId);
        return true;
    }

    static bool PlayCue(
        SkillSoundCue cue,
        string phase,
        int skillId,
        int casterId,
        Vector3 pos,
        bool listener,
        bool asCast,
        float overrideVolume = -1f)
    {
        if (!cue.HasClip)
            return false;

        AudioClip clip = LoadCueClip(cue);
        if (clip == null)
        {
            string package = string.IsNullOrEmpty(cue.Package) ? "?" : cue.Package;
            string name = string.IsNullOrEmpty(cue.Name) ? cue.Clip : cue.Name;
            Debug.LogError(
                "[SkillCastSound] missing clip package=" + package +
                " name=" + name +
                " token=" + (cue.Token ?? "") +
                " skill=" + skillId +
                " phase=" + phase);
            return false;
        }

        float volume = overrideVolume >= 0f ? overrideVolume : VolumeFromTable(cue.Vol);
        if (asCast)
        {
            if (casterId <= 0)
            {
                Debug.LogError("[SkillCastSound] cast cue requires casterId skill=" + skillId + " phase=" + phase);
                return false;
            }

            if (!listener && !AudioWorldGate.IsWithinHearRange(pos))
                return false;

            ClaimCastSfxChannel(casterId);
            InterludeSfx.PlayCast(casterId, pos, listener, clip, volume);
        }
        else if (listener)
            InterludeSfx.Play(clip, volume);
        else
        {
            if (!AudioWorldGate.IsWithinHearRange(pos))
                return false;
            InterludeSfx.PlayAt(
                clip, pos, volume, listener, cue.Rad > 0f ? cue.Rad : float.NaN, casterId);
        }

        return true;
    }

    static AudioClip LoadCueClip(SkillSoundCue cue)
    {
        string path;
        string error;
        bool hasPackage = !string.IsNullOrEmpty(cue.Package);
        if (TryResolveEffectClip(cue.Package, cue.Name, cue.Clip, out path, out error))
        {
            AudioClip official = InterludeSfx.Load(path);
            if (official != null)
                return official;
            if (hasPackage)
            {
                Debug.LogError(
                    "[SkillCastSound] missing clip at official path=" + path +
                    " package=" + cue.Package +
                    " name=" + (cue.Name ?? cue.Clip ?? "") +
                    " token=" + (cue.Token ?? ""));
                return null;
            }
        }
        else if (hasPackage)
        {
            if (!string.IsNullOrEmpty(cue.Clip))
            {
                AudioClip stemClip = Load(SfxRoot, cue.Clip);
                if (stemClip == null)
                    stemClip = Load(SfxRoot, cue.Clip.ToLowerInvariant());
                if (stemClip != null)
                    return stemClip;
            }

            if (string.IsNullOrEmpty(error))
                error = OfficialWaveTable.FormatMissingWaveError(cue.Package, cue.Name ?? cue.Clip, "skillsoundgrp cue");
            Debug.LogError("[SkillCastSound] " + error);
            return null;
        }

        if (string.IsNullOrEmpty(cue.Clip))
            return null;
        AudioClip clip = Load(SfxRoot, cue.Clip);
        if (clip == null)
            clip = Load(SfxRoot, cue.Clip.ToLowerInvariant());
        return clip;
    }

    /// <summary>
    /// Mirrors cast SFX resolution in <see cref="OnMagicSkillUse"/> for EditMode LogAssert.Expect.
    /// </summary>
    internal static bool EditModeCastSfxWouldLogMissingClip(int skillId, int level = 1)
    {
        EnsureGrpLoaded();
        if (!TryGetRow(skillId, level, out SkillSoundRow row) || !row.CastCue.HasClip)
            return false;
        return LoadCueClip(row.CastCue) == null;
    }

    /// <summary>EditMode: same clip path as runtime <see cref="LoadCueClip"/> for skillsoundgrp DTO fields.</summary>
    internal static AudioClip EditModeLoadGrpCueClip(string package, string name, string clip, string token = null)
    {
        return LoadCueClip(new SkillSoundCue
        {
            Package = package ?? string.Empty,
            Name = name ?? string.Empty,
            Clip = clip ?? string.Empty,
            Token = token ?? string.Empty,
        });
    }

    public static bool TryResolveEffectClip(
        string package,
        string name,
        string clip,
        out string resourcesPath,
        out string error)
    {
        resourcesPath = null;
        error = null;
        string waveName = !string.IsNullOrEmpty(name) ? name : clip;
        if (string.IsNullOrEmpty(waveName))
        {
            error = OfficialWaveTable.FormatMissingWaveError(package, waveName, "empty name");
            return false;
        }

        OfficialWaveTable.Entry entry;
        if (OfficialWaveTable.TryResolve(waveName, out entry, out error, package))
        {
            resourcesPath = entry.ResourcesPath;
            return !string.IsNullOrEmpty(resourcesPath);
        }

        return false;
    }

    static string StemFromClip(string clip)
    {
        if (string.IsNullOrEmpty(clip))
            return null;
        if (clip.EndsWith("_cast", StringComparison.Ordinal))
            return clip.Substring(0, clip.Length - 5);
        if (clip.EndsWith("_shot", StringComparison.Ordinal))
            return clip.Substring(0, clip.Length - 5);
        return clip;
    }

}
