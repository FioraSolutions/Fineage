using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

/// <summary>
/// Structured melee attack diagnostics for playtest (#2540). One grep-friendly line per lifecycle step with
/// <c>[CombatDiag]</c>, monotonic <c>mono</c>, <c>frame</c>, <c>objId</c>, weapon fields, and optional deltas
/// from the Attack packet and clip start. Logs to <c>logs/diag/combat-diag.txt</c> and the Unity console when enabled.
/// </summary>
public static partial class CombatDiag
{
    public const string Prefix = "[CombatDiag]";
    public const string Variable = "FINEAGE_COMBAT_DIAG";
    public const string FileName = "combat-diag.txt";

    static bool? _enabled;
    static bool _logToConsole = true;
    static string _path;
    static int _mainThreadId = -1;
    static readonly object Gate = new object();
    static readonly Dictionary<int, SwingState> Swings = new Dictionary<int, SwingState>();

    sealed class SwingState
    {
        public int Serial;
        public float PacketMono;
        public int PacketFrame;
        public float ClipMono = -1f;
        public int ClipFrame = -1;
        public string ClipId;
    }

    static void EnsureInitialized()
    {
        if (_mainThreadId < 0)
            _mainThreadId = Thread.CurrentThread.ManagedThreadId;
        if (string.IsNullOrEmpty(_path))
            _path = L2DiagPaths.DiagFile(FileName);
        if (!_enabled.HasValue)
        {
            bool wantDiag = ResolveDefault(Environment.GetEnvironmentVariable(Variable));
            _enabled = wantDiag && !string.IsNullOrEmpty(_path);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void OnSubsystemRegistration()
    {
        EnsureInitialized();
        Swings.Clear();
    }

    static bool OnMainThread => Thread.CurrentThread.ManagedThreadId == _mainThreadId;

    public static bool Enabled
    {
        get
        {
            EnsureInitialized();
            return _enabled.Value;
        }
        set
        {
            _enabled = value;
            if (!value)
            {
                lock (Swings)
                    Swings.Clear();
            }
        }
    }

    /// <summary>When false, events still go to the diag file but not <see cref="Debug.Log"/> (tests).</summary>
    public static bool LogToConsole
    {
        get => _logToConsole;
        set => _logToConsole = value;
    }

    public static bool ResolveDefault(string envValue)
    {
        if (!string.IsNullOrEmpty(envValue))
        {
            string v = envValue.Trim().ToLowerInvariant();
            return v == "1" || v == "true" || v == "on" || v == "yes";
        }

        if (Application.isBatchMode)
            return false;

        return Application.isEditor || Debug.isDebugBuild;
    }

    public static float MonoNow() => Time.unscaledTime;

    public static int CurrentFrame => OnMainThread ? Time.frameCount : -1;

    /// <summary>Builds one line without writing (EditMode tests).</summary>
    public static string FormatLine(string evt, int objectId, string fields)
    {
        var sb = new StringBuilder(192);
        AppendHeader(sb, evt, objectId);
        if (!string.IsNullOrEmpty(fields))
            sb.Append(' ').Append(fields);
        return sb.ToString();
    }

    static void AppendHeader(StringBuilder sb, string evt, int objectId)
    {
        sb.Append(Prefix)
            .Append(" evt=").Append(evt)
            .Append(" mono=").Append(MonoNow().ToString("F3"))
            .Append(" frame=").Append(CurrentFrame)
            .Append(" objId=").Append(objectId);
    }

    static void AppendWeapon(StringBuilder sb, string weaponSuffix, int handness)
    {
        sb.Append(" weapon=").Append(string.IsNullOrEmpty(weaponSuffix) ? "?" : weaponSuffix)
            .Append(" handness=").Append(handness);
    }

    static void AppendDeltas(StringBuilder sb, int objectId)
    {
        if (!TryGetSwing(objectId, out SwingState swing))
            return;
        float mono = MonoNow();
        sb.Append(" swing=").Append(swing.Serial)
            .Append(" dPktMs=").Append(((mono - swing.PacketMono) * 1000f).ToString("F1"));
        if (swing.ClipMono >= 0f)
            sb.Append(" dClipMs=").Append(((mono - swing.ClipMono) * 1000f).ToString("F1"));
    }

    static bool TryGetSwing(int objectId, out SwingState swing)
    {
        lock (Swings)
            return Swings.TryGetValue(objectId, out swing);
    }

    static int BeginSwingLocked(int objectId)
    {
        lock (Swings)
        {
            if (Swings.Count > 256)
                Swings.Clear();
            if (!Swings.TryGetValue(objectId, out SwingState swing) || swing == null)
            {
                swing = new SwingState();
                Swings[objectId] = swing;
            }

            swing.Serial++;
            swing.PacketMono = MonoNow();
            swing.PacketFrame = CurrentFrame;
            swing.ClipMono = -1f;
            swing.ClipFrame = -1;
            swing.ClipId = null;
            return swing.Serial;
        }
    }

    public static void NoteClipStart(int objectId, string clipId)
    {
        if (!Enabled || objectId == 0)
            return;
        lock (Swings)
        {
            if (!Swings.TryGetValue(objectId, out SwingState swing) || swing == null)
                return;
            swing.ClipMono = MonoNow();
            swing.ClipFrame = CurrentFrame;
            swing.ClipId = clipId ?? string.Empty;
        }
    }

    static void Write(string evt, int objectId, Action<StringBuilder> appendFields)
    {
        if (!Enabled || objectId == 0)
            return;

        EnsureInitialized();

        var sb = new StringBuilder(220);
        AppendHeader(sb, evt, objectId);
        appendFields?.Invoke(sb);
        sb.Append('\n');
        string line = sb.ToString();

        if (_logToConsole)
            Debug.Log(line.TrimEnd('\n'));

        if (string.IsNullOrEmpty(_path))
            return;

        try
        {
            lock (Gate)
                File.AppendAllText(_path, line);
        }
        catch (Exception ex)
        {
            _enabled = false;
            Debug.LogError(Prefix + " cannot write " + _path + ": " + ex.Message + " — diagnostics turned off.");
        }
    }

#if UNITY_INCLUDE_TESTS
    public static void ResetForTests()
    {
        _enabled = null;
        _path = null;
        _mainThreadId = -1;
        lock (Swings)
            Swings.Clear();
    }
#endif

    public static string FormatMeleeAttackPacketFields(
        int swing,
        int targetId,
        int hitCount,
        bool soulshot,
        float pAtkSpd,
        float cycleMs,
        string weaponSuffix,
        int handness,
        int statsPAtkSpd = 0,
        float basePAtkSpd = 0f,
        string weaponType = null)
    {
        var sb = new StringBuilder(160);
        AppendWeapon(sb, weaponSuffix, handness);
        if (!string.IsNullOrEmpty(weaponType))
            sb.Append(" weaponType=").Append(weaponType);
        sb.Append(" swing=").Append(swing)
            .Append(" tgt=").Append(targetId)
            .Append(" hits=").Append(hitCount)
            .Append(" ss=").Append(soulshot ? 1 : 0)
            .Append(" pAtkSpd=").Append(pAtkSpd.ToString("F0"));
        if (statsPAtkSpd > 0 || basePAtkSpd > 0f)
        {
            sb.Append(" statsPAtkSpd=").Append(statsPAtkSpd)
                .Append(" basePAtkSpd=").Append(basePAtkSpd.ToString("F0"));
        }

        sb.Append(" cycleMs=").Append(cycleMs.ToString("F0"))
            .Append(" dPktMs=0.0");
        return sb.ToString();
    }

    public static string FormatMeleeAnimEndFields(
        string animName,
        float elapsedMs,
        float cycleMs,
        float animNorm,
        string reason,
        string weaponSuffix,
        int handness)
    {
        var sb = new StringBuilder(140);
        AppendWeapon(sb, weaponSuffix, handness);
        sb.Append(" anim=").Append(string.IsNullOrEmpty(animName) ? "?" : animName)
            .Append(" elapsedMs=").Append(elapsedMs.ToString("F1"))
            .Append(" cycleMs=").Append(cycleMs.ToString("F1"))
            .Append(" driftMs=").Append((elapsedMs - cycleMs).ToString("F1"))
            .Append(" animNorm=").Append(animNorm.ToString("F3"))
            .Append(" reason=").Append(string.IsNullOrEmpty(reason) ? "?" : reason);
        return sb.ToString();
    }

    public static void MeleeAttackPacket(
        int attackerId,
        int targetId,
        int hitCount,
        bool soulshot,
        float pAtkSpd,
        float cycleMs,
        string weaponSuffix,
        int handness,
        bool ranged,
        int statsPAtkSpd = 0,
        float basePAtkSpd = 0f,
        string weaponType = null)
    {
        if (!Enabled || attackerId == 0 || ranged)
            return;

        int swing = BeginSwingLocked(attackerId);
        string fields = FormatMeleeAttackPacketFields(
            swing, targetId, hitCount, soulshot, pAtkSpd, cycleMs, weaponSuffix, handness,
            statsPAtkSpd, basePAtkSpd, weaponType);
        Write("attack.packet", attackerId, sb => sb.Append(fields));
    }

    public static void MeleeChaseHalt(
        int objectId,
        string reason,
        string weaponSuffix,
        int handness,
        string fromState = null)
    {
        if (!Enabled || objectId == 0)
            return;
        Write("move.halt-attack", objectId, sb =>
        {
            AppendWeapon(sb, weaponSuffix, handness);
            AppendDeltas(sb, objectId);
            sb.Append(" reason=").Append(reason ?? "attack");
            if (!string.IsNullOrEmpty(fromState))
                sb.Append(" fromState=").Append(fromState);
        });
    }

    public static void MeleeAnimEnd(
        int objectId,
        string animName,
        float elapsedMs,
        float cycleMs,
        float animNorm,
        string reason,
        string weaponSuffix,
        int handness)
    {
        if (!Enabled || objectId == 0)
            return;
        string fields = FormatMeleeAnimEndFields(animName, elapsedMs, cycleMs, animNorm, reason, weaponSuffix, handness);
        Write("anim.end", objectId, sb =>
        {
            AppendDeltas(sb, objectId);
            sb.Append(fields);
        });
    }

    public static void MeleeAttackStart(
        int attackerId,
        int targetId,
        float distUu,
        int attackRangeUu,
        string weaponSuffix,
        int handness)
    {
        if (!Enabled || attackerId == 0)
            return;
        Write("attack.start", attackerId, sb =>
        {
            AppendWeapon(sb, weaponSuffix, handness);
            AppendDeltas(sb, attackerId);
            sb.Append(" tgt=").Append(targetId)
                .Append(" distUu=").Append(distUu.ToString("F1"))
                .Append(" rangeUu=").Append(attackRangeUu)
                .Append(" inRange=").Append(distUu <= attackRangeUu ? 1 : 0);
        });
    }

    public static void MeleeAnimTrigger(
        int objectId,
        string clipOrTrigger,
        float cycleMs,
        string weaponSuffix,
        int handness,
        string who)
    {
        if (!Enabled || objectId == 0)
            return;
        NoteClipStart(objectId, clipOrTrigger);
        Write("anim.trigger", objectId, sb =>
        {
            AppendWeapon(sb, weaponSuffix, handness);
            AppendDeltas(sb, objectId);
            sb.Append(" who=").Append(who ?? "?")
                .Append(" clip=").Append(clipOrTrigger ?? "?")
                .Append(" cycleMs=").Append(cycleMs.ToString("F0"));
        });
    }

    public static void MeleeAnimClip(
        int objectId,
        string clipName,
        float clipLenSec,
        float animatorRate,
        float cycleMs,
        string weaponSuffix,
        int handness)
    {
        if (!Enabled || objectId == 0)
            return;
        NoteClipStart(objectId, clipName);
        float effectiveSec = animatorRate > 0.0001f ? clipLenSec / animatorRate : clipLenSec;
        Write("anim.clip", objectId, sb =>
        {
            AppendWeapon(sb, weaponSuffix, handness);
            AppendDeltas(sb, objectId);
            sb.Append(" clip=").Append(clipName ?? "?")
                .Append(" clipLenSec=").Append(clipLenSec.ToString("F3"))
                .Append(" rate=").Append(animatorRate.ToString("F3"))
                .Append(" effDurSec=").Append(effectiveSec.ToString("F3"))
                .Append(" cycleMs=").Append(cycleMs.ToString("F0"));
        });
    }

    public static void MeleeAttackShot(int objectId, int hitIndex, string clipId, string weaponSuffix, int handness)
    {
        if (!Enabled || objectId == 0)
            return;
        Write("anim.attackshot", objectId, sb =>
        {
            AppendWeapon(sb, weaponSuffix, handness);
            AppendDeltas(sb, objectId);
            sb.Append(" hitIndex=").Append(hitIndex)
                .Append(" clip=").Append(clipId ?? "?");
        });
    }

    public static void MeleeHitShown(
        int attackerId,
        int targetId,
        int hitIndex,
        int hitCount,
        int damage,
        bool miss,
        bool crit,
        bool soulshot,
        string weaponSuffix,
        int handness,
        string via)
    {
        if (!Enabled || attackerId == 0)
            return;
        Write("hit.shown", attackerId, sb =>
        {
            AppendWeapon(sb, weaponSuffix, handness);
            AppendDeltas(sb, attackerId);
            sb.Append(" tgt=").Append(targetId)
                .Append(" index=").Append(hitIndex).Append('/').Append(hitCount)
                .Append(" dmg=").Append(damage)
                .Append(" miss=").Append(miss ? 1 : 0)
                .Append(" crit=").Append(crit ? 1 : 0)
                .Append(" ss=").Append(soulshot ? 1 : 0)
                .Append(" via=").Append(via ?? "?");
        });
    }

    public static void MeleeHitFeedback(
        int attackerId,
        int targetId,
        bool soulshotFx,
        bool impactFx,
        string cueKind,
        string weaponSuffix,
        int handness)
    {
        if (!Enabled || attackerId == 0)
            return;
        Write("hit.feedback", attackerId, sb =>
        {
            AppendWeapon(sb, weaponSuffix, handness);
            AppendDeltas(sb, attackerId);
            sb.Append(" tgt=").Append(targetId)
                .Append(" ssFx=").Append(soulshotFx ? 1 : 0)
                .Append(" impactFx=").Append(impactFx ? 1 : 0)
                .Append(" cue=").Append(cueKind ?? "?");
        });
    }
}