using UnityEngine;

/// <summary>
/// Holds the one <see cref="CombatEventPipeline"/> of the running client and adapts Unity types to it.
/// Every combat event source calls through here; nothing else plays combat sound.
/// </summary>
public static class CombatPipelineRuntime
{
    static CombatEventPipeline _pipeline;

    public static CombatEventPipeline Pipeline =>
        _pipeline ??= new CombatEventPipeline(new CombatSoundCueSink(), new CombatReactionSink(), () => Time.unscaledTime);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetForPlaySession() => _pipeline = null;

    /// <summary>EditMode: replace the production pipeline with a recording instance.</summary>
    internal static void BindPipelineForEditModeTests(CombatEventPipeline pipeline) => _pipeline = pipeline;

    /// <summary>EditMode: drop a test pipeline so the next <see cref="Pipeline"/> access creates a fresh production instance.</summary>
    internal static void ClearPipelineForEditModeTests() => _pipeline = null;

    public static int IdOf(Entity entity) =>
        entity != null && entity.Identity != null ? entity.Identity.Id : 0;

    public static CombatHitFlags FlagsOf(Hit hit) =>
        hit == null
            ? CombatHitFlags.None
            : new CombatHitFlags(hit.isCrit(), hit.isMiss(), hit.isShielded(), hit.hasSoulshot());

    public static CombatActorClass ClassOf(Entity entity) =>
        entity is MonsterEntity ? CombatActorClass.Monster : CombatActorClass.Pawn;

    /// <summary>The melee Attack packet: a new swing for the attacker, its damaging rows booked against their targets.</summary>
    public static void OnAttackPacket(Entity attacker, AttackDto packet)
    {
        int attackerId = IdOf(attacker);
        if (attackerId == 0 || packet == null)
            return;
        Pipeline.OnAttackPacket(attackerId, BuildRows(packet));
    }

    /// <summary>MagicSkillLaunched spell rows: expected-damage booking and per-cast row dedup only (no melee swing).</summary>
    public static void OnSpellCastPacket(Entity caster, AttackDto packet)
    {
        int casterId = IdOf(caster);
        if (casterId == 0 || packet == null)
            return;
        Pipeline.OnSpellCastPacket(casterId, BuildRows(packet));
    }

    public static CombatHitRow[] BuildRowsFromHits(Hit[] hits)
    {
        if (hits == null || hits.Length == 0)
            return System.Array.Empty<CombatHitRow>();
        var rows = new CombatHitRow[hits.Length];
        for (int i = 0; i < hits.Length; i++)
        {
            Hit hit = hits[i];
            rows[i] = hit == null ? default : new CombatHitRow(hit.TargetId, hit.Damage, FlagsOf(hit));
        }

        return rows;
    }

    static CombatHitRow[] BuildRows(AttackDto packet)
    {
        int count = AttackHitPresentation.CountHits(packet);
        var rows = new CombatHitRow[count];
        for (int i = 0; i < count; i++)
        {
            Hit hit = AttackHitPresentation.ResolveHit(packet, i);
            rows[i] = hit == null
                ? default
                : new CombatHitRow(hit.TargetId, hit.Damage, FlagsOf(hit));
        }

        return rows;
    }

    public static bool OnDeath(Entity entity, bool alreadyCorpse)
    {
        int id = IdOf(entity);
        return id != 0 && Pipeline.OnDeath(entity, id, ClassOf(entity), alreadyCorpse);
    }

    public static void OnFakeDeathPose(Entity entity)
    {
        int id = IdOf(entity);
        if (id != 0)
            Pipeline.OnFakeDeathPose(entity, id);
    }

    public static void SyncAlive(Entity entity)
    {
        int id = IdOf(entity);
        if (id != 0 && _pipeline != null)
            _pipeline.SyncAlive(id);
    }

    public static void OnHpDrop(Entity entity, float drop)
    {
        int id = IdOf(entity);
        if (id != 0)
            Pipeline.OnHpDrop(entity, id, drop);
    }
}
