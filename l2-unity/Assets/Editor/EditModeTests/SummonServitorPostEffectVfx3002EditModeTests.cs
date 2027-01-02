using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3002: owned servitor creature casts (MobSkillAnimgrp cosmetic body clips + unified body-less plan)
/// must spawn shot / buff-application (_ta) VFX on the master at server release, not only casting (_ca) on the summon.
/// </summary>
public sealed class SummonServitorPostEffectVfx3002EditModeTests
{
    const int MasterRecharge = 4025;
    const int HydroScrew = 4137;
    const int GiftOfQueen = 4700;
    const int BlessingOfSeraphim = 4702;
    const int GiftOfSeraphim = 4703;
    const int UnicornBoxerNpcId = 14129;
    const int SummonObjectId = 3_002_001;
    const int MasterObjectId = 3_002_002;
    const int HitMs = 2500;
    const int CastTimeMs = 60000;
    const string TargetShotAssetKey = "wh_recharge_ta";

    static readonly BindingFlags InstanceNonPublic =
        BindingFlags.Instance | BindingFlags.NonPublic;

    static readonly FieldInfo LiveByCastIdField = typeof(SkillCastProductionVisualDirector).GetField(
        "LiveByCastId", BindingFlags.NonPublic | BindingFlags.Static);

    static readonly FieldInfo PendingShootField = typeof(CompositeEffectV2).GetField(
        "_pendingAnimationShoot", InstanceNonPublic);


    readonly List<GameObject> _spawned = new List<GameObject>();
    EffectManager _effects;

    [OneTimeSetUp]
    public void BindTables()
    {
        EditModeSkillgrp.Bind();
        Assert.NotNull(TablePacketServices.SkillGrps.GetSkill(MasterRecharge, 1), "skillgrp 4025");
    }

    [OneTimeTearDown]
    public void UnbindTables() => SkillgrpTable.Unbind();

    [SetUp]
    public void SetUp()
    {
        _effects = CreateEffectManager();
        ServicePacketServices.Bind(effects: _effects);
        SkillCastEndLedger.ClearAll();
        var live = (IDictionary)LiveByCastIdField.GetValue(null);
        live?.Clear();
    }

    [TearDown]
    public void TearDown()
    {
        ServicePacketServices.Bind(effects: null);
        SkillCastEndLedger.ClearAll();
        var live = (IDictionary)LiveByCastIdField.GetValue(null);
        live?.Clear();
        ControllerPacketServices.EditorClearGameWorldBinding();
        for (int i = 0; i < _spawned.Count; i++)
        {
            if (_spawned[i] != null)
                Object.DestroyImmediate(_spawned[i]);
        }

        _spawned.Clear();
    }

    [Test]
    public void Master_recharge_4025_parts_include_target_shot_ta()
    {
        MonsterEntity summon = SpawnBoxer();
        PlayerEntity master = SpawnMaster();
        BindWorld(master);

        SkillVisualResolution resolution =
            SkillVisualRuntime.Catalog().Resolve(MasterRecharge, 1, _ => true);
        Assert.IsTrue(
            SkillVisualPlayback.TryBuildParts(summon, resolution, MasterObjectId, out CompositePart[] parts),
            "Master Recharge catalog parts");

        CompositePart shot = FindPart(parts, TargetShotAssetKey);
        Assert.NotNull(shot, "H5 shot phase wh_recharge_ta");
        Assert.AreEqual(CompositePartSpawnTiming.OnAnimationShoot, shot.spawnTiming);
    }

    [Test]
    public void Unicorn_boxer_deferred_shot_when_unified_plan_has_no_animation_contact()
    {
        MonsterEntity boxer = SpawnBoxer();
        SkillExecutionPlan plan = CreatureBodyLessPlan(boxer, MasterRecharge, MasterObjectId, HitMs);
        Assert.IsFalse(SkillTimelinePlanResolver.PlanBooksAnimationContact(plan),
            "creature body-less plans must not book CastClip AttackShot");

        Assert.IsTrue(TablePacketServices.MobSkillAnimGrps.NamesBodySequence(UnicornBoxerNpcId, MasterRecharge, out _),
            "precondition: Unicorn Boxer has MobSkillAnimgrp atk01");

        boxer.ApplyCastTiming(MasterRecharge, plan.Timing, booksUnifiedCastAnimationContact: false);
        MagicCastData cast = boxer.GetMagicCastData();
        Assert.IsFalse(cast.SpawnShotVisualsImmediately,
            "server release wall + no animation contact → deferred shot (_ta), flushed at cast visual end");
        Assert.Greater(cast.serverTimeToShoot, 0f);
    }

    [Test]
    public void Audited_servitor_buff_skills_use_creature_body_less_plans_without_animation_contact()
    {
        int[] skillIds =
        {
            MasterRecharge,
            HydroScrew,
            GiftOfQueen,
            BlessingOfSeraphim,
            GiftOfSeraphim
        };

        MonsterEntity standIn = SpawnBoxer();
        for (int i = 0; i < skillIds.Length; i++)
        {
            int skillId = skillIds[i];
            Skillgrp row = TablePacketServices.SkillGrps.GetSkill(skillId, 1);
            Assert.NotNull(row, "skillgrp " + skillId);
            SkillExecutionPlan plan = CreatureBodyLessPlan(standIn, skillId, MasterObjectId, HitMs);
            Assert.IsFalse(
                SkillTimelinePlanResolver.PlanBooksAnimationContact(plan),
                "servitor skill " + skillId + " must use ServerImpact delivery, not unified CastClip contact");
        }
    }

    [Test]
    public void EndCast_completed_after_hit_flushes_pending_shot_before_teardown()
    {
        MonsterEntity summon = SpawnBoxer();
        PlayerEntity master = SpawnMaster();
        BindWorld(master, summon);

        SkillExecutionPlan plan = CreatureBodyLessPlan(summon, MasterRecharge, MasterObjectId, HitMs);
        summon.ApplyCastTiming(MasterRecharge, plan.Timing, booksUnifiedCastAnimationContact: false);

        SkillVisualResolution resolution =
            SkillVisualRuntime.Catalog().Resolve(MasterRecharge, 1, _ => true);
        GameObject visualRoot = SkillVisualPlayback.Play(
            summon,
            resolution,
            summon.GetMagicCastData(),
            MasterObjectId,
            new SkillCastId(SummonObjectId, 7UL));
        Assert.NotNull(visualRoot);

        var composite = visualRoot.GetComponent<CompositeEffectV2>();
        Assert.NotNull(composite);
        int pendingBefore = PendingShootCount(composite);
        Assert.Greater(pendingBefore, 0, "shot/_ta waits for release when MobSkillAnimgrp does not drive AnimationShoot");

        var director = new SkillCastProductionVisualDirector(BuildMagic(MasterRecharge), null, null);
        var live = (IDictionary)LiveByCastIdField.GetValue(null);
        RegisterHandle(live, new SkillCastId(SummonObjectId, 7UL), visualRoot, plan.Timing.ServerCastMs / 1000f,
            plan.Timing.ServerCastMs / 1000f, hasReleased: true);

        director.EndCast(new SkillCastId(SummonObjectId, 7UL), SkillCastEndReason.Completed);

        Assert.IsTrue(visualRoot == null, "cast visual tears down after completed release flush");
        Assert.IsTrue(HasDescendantNamed(master.transform, "wh_recharge"),
            "Master Recharge post VFX must attach on the summoner (target) at server release");
    }

    static SkillExecutionPlan CreatureBodyLessPlan(Entity caster, int skillId, int targetId, int hitMs)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(
            caster.Identity.Id,
            targetId,
            skillId,
            1,
            hitMs,
            CastTimeMs,
            0,
            0,
            0,
            0,
            0,
            0,
            0);
        Skillgrp row = TablePacketServices.SkillGrps.GetSkill(skillId, 1);
        string[] none = SkillExecutionPlanResolver.NoBodyAnimationCombo(row.Animation).GetAnimCycle();
        return SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            skillId,
            1,
            SkillPlanKind.Magic,
            none,
            phases => SkillPlanTimingResolver.Build(use, caster, null, phases)));
    }

    static CompositePart FindPart(CompositePart[] parts, string assetKey)
    {
        if (parts == null)
            return null;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null &&
                string.Equals(parts[i].name, assetKey, System.StringComparison.OrdinalIgnoreCase))
                return parts[i];
        }

        return null;
    }

    static int PendingShootCount(CompositeEffectV2 composite)
    {
        var list = PendingShootField?.GetValue(composite) as IList;
        return list?.Count ?? 0;
    }


    static bool HasDescendantNamed(Transform root, string fragment)
    {
        if (root == null)
            return false;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name.IndexOf(fragment, System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            if (HasDescendantNamed(child, fragment))
                return true;
        }

        return false;
    }

    MonsterEntity SpawnBoxer()
    {
        var go = new GameObject("unicorn-boxer");
        _spawned.Add(go);
        var boxer = go.AddComponent<MonsterEntity>();
        boxer.Identity = new EntityIdentity
        {
            Id = SummonObjectId,
            NpcId = UnicornBoxerNpcId,
            Owned = true,
            EntityType = EntityType.Monster
        };
        boxer.Status = new Status();
        boxer.Status.SetHp(100);
        boxer.Appearance = new Appearance { CollisionRadius = 9f, CollisionHeight = 12f };
        return boxer;
    }

    PlayerEntity SpawnMaster()
    {
        var go = new GameObject("summoner-master");
        _spawned.Add(go);
        var master = go.AddComponent<PlayerEntity>();
        master.Identity = new EntityIdentity
        {
            Id = MasterObjectId,
            EntityType = EntityType.Player,
            PlayerClass = 0
        };
        master.Appearance = new PlayerAppearance { Sex = 0, CollisionHeight = 23f, CollisionRadius = 9f };
        go.AddComponent<CharacterController>();
        PlayerPawnCollisionApply.BindCharacterController(go, master.Appearance);
        return master;
    }

    void BindWorld(params Entity[] entities)
    {
        var worldGo = new GameObject("servitor-post-vfx-world");
        _spawned.Add(worldGo);
        World world = worldGo.AddComponent<World>();
        var registry = new WorldEntityRegistry<Entity>();
        for (int i = 0; i < entities.Length; i++)
        {
            Entity e = entities[i];
            if (e.Identity.EntityType == EntityType.Player)
                registry.RegisterPlayer(e.Identity.Id, e);
            else
                registry.RegisterNpc(e.Identity.Id, e);
        }

        typeof(World).GetField("_entities", InstanceNonPublic)?.SetValue(world, registry);
        ControllerPacketServices.Bind(gameWorld: world);
    }

    static EffectManager CreateEffectManager()
    {
        EffectDatabase database =
            AssetDatabase.LoadAssetAtPath<EffectDatabase>(EffectDatabase.GlobalEffectDatabasePath);
        Assert.NotNull(database, "GlobalEffect.asset");
        var fxGo = new GameObject("servitor-post-vfx-fx");
        fxGo.SetActive(false);
        var manager = fxGo.AddComponent<EffectManager>();
        manager.database = database;
        fxGo.SetActive(true);
        return manager;
    }

    static void RegisterHandle(
        IDictionary live,
        SkillCastId castId,
        GameObject root,
        float serverHit,
        float presentationLife,
        bool hasReleased)
    {
        System.Type handleType = typeof(SkillCastProductionVisualDirector).GetNestedType(
            "SkillCastVisualHandle",
            BindingFlags.NonPublic);
        object handle = System.Activator.CreateInstance(handleType, castId);
        handleType.GetField("VisualRoot").SetValue(handle, root);
        handleType.GetField("ServerHitSeconds").SetValue(handle, serverHit);
        handleType.GetField("PresentationLifeSeconds").SetValue(handle, presentationLife);
        live[castId] = handle;
        SkillCastEndLedger.BindPipelineCast(castId.CasterObjectId, castId.Generation, MasterRecharge);
        if (hasReleased)
            SkillCastEndLedger.MarkReleased(castId.CasterObjectId);
    }

    static MagicSkillUseDto BuildMagic(int skillId)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(SummonObjectId, MasterObjectId, skillId, 1, HitMs, HitMs, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }
}