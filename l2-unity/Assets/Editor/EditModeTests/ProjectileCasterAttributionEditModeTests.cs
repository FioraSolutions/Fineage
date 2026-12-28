using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2758 CL-5: projectiles must never attribute a foreign or ownerless orb to LocalPlayer.</summary>
public sealed class ProjectileCasterAttributionEditModeTests
{
    const int LocalId = 2758001;
    const int ForeignId = 2758002;
    const int TargetId = 2758003;
    const int SkillWind = 1177;

    static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    ProjectileManager _projectiles;
    SkillCastPipeline _pipeline;
    PlayerEntity _local;
    PlayerEntity _previousLocal;
    readonly List<GameObject> _spawned = new List<GameObject>();
    readonly List<int> _deliveredSkills = new List<int>();
    int _targetHitEvents;

    [OneTimeSetUp]
    public void BindTables()
    {
        EditModeSkillgrp.Bind();
        MethodInfo ensureGrp = typeof(SkillCastSound).GetMethod(
            "EnsureGrpLoaded",
            BindingFlags.Static | BindingFlags.NonPublic);
        ensureGrp?.Invoke(null, null);
    }

    [SetUp]
    public void SetUp()
    {
        _deliveredSkills.Clear();
        _targetHitEvents = 0;
        _spawned.Clear();
        SkillCastSound.ClearCastAudioChannelClaims();

        _previousLocal = DomainPacketServices.LocalPlayer;
        var localGo = new GameObject("local-caster");
        _spawned.Add(localGo);
        _local = localGo.AddComponent<PlayerEntity>();
        _local.Identity = new EntityIdentity { Id = LocalId };
        typeof(Entity).GetField("_castData", Inst)?.SetValue(_local, null);
        DomainPacketServices.Bind(localPlayer: _local);

        var pmGo = new GameObject("projectile-mgr");
        _spawned.Add(pmGo);
        _projectiles = pmGo.AddComponent<ProjectileManager>();
        ProjectilePacketServices.Bind(projectiles: _projectiles);

        _pipeline = new SkillCastPipeline(new SkillCastResourceRegistry());
        SkillCastPipeline.TestDeliverSink = (_, skill, __, ___) => _deliveredSkills.Add(skill);
        SkillCastPipelinePacketServices.Bind(_pipeline);

        _projectiles.OnHitEffectProjectile += OnTargetHit;
    }

    [TearDown]
    public void TearDown()
    {
        SkillCastPipeline.TestDeliverSink = null;
        _pipeline?.Clear();
        if (_projectiles != null)
            _projectiles.OnHitEffectProjectile -= OnTargetHit;
        ProjectilePacketServices.Bind(projectiles: null);
        SkillCastPipelinePacketServices.Bind(null);
        DomainPacketServices.Bind(localPlayer: _previousLocal);
        foreach (GameObject go in _spawned)
        {
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        }
        _spawned.Clear();
    }

    void OnTargetHit(GameObject _, Transform __, Vector3 ___, Vector3 ____, int _____) => _targetHitEvents++;

    [Test]
    public void Orb_without_caster_does_not_complete_local_cast_or_sound()
    {
        StartLocalImpactGatedCast(1UL);
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[ProjectileManager\\].*ownerless"));
        int id = LaunchOrbViaV2(casterObjectId: 0, castGeneration: 1UL);
        ForceImpact(id);
        Assert.IsEmpty(_deliveredSkills);
        Assert.AreEqual(1, _targetHitEvents, "target subscriber still runs for impact VFX");
        Assert.IsFalse(ReadSkillCastExplodePlayed(LocalId));
    }

    [Test]
    public void Foreign_orb_caster_still_present_does_not_touch_local_cast()
    {
        StartLocalImpactGatedCast(2UL);
        int id = LaunchOrbViaV2(ForeignId, 1UL);
        ForceImpact(id);
        Assert.IsEmpty(_deliveredSkills);
        Assert.IsFalse(ReadSkillCastExplodePlayed(LocalId));
    }

    [Test]
    public void Foreign_orb_caster_gone_before_impact_does_not_touch_local_cast()
    {
        StartLocalImpactGatedCast(3UL);
        GameObject foreign = CreateEntityObject(ForeignId);
        int id = LaunchOrbViaV2(ForeignId, 1UL);
        UnityEngine.Object.DestroyImmediate(foreign);
        ForceImpact(id);
        Assert.IsEmpty(_deliveredSkills);
        Assert.IsFalse(ReadSkillCastExplodePlayed(LocalId));
    }

    [Test]
    public void Local_cast_matching_generation_completes_exactly_once()
    {
        StartLocalImpactGatedCast(4UL);
        int id = LaunchOrbViaV2(LocalId, 4UL);
        LogAssert.Expect(
            LogType.Error,
            new System.Text.RegularExpressions.Regex("\\[SkillCastSound\\] missing clip "));
        ForceImpact(id);
        CollectionAssert.AreEqual(new[] { SkillWind }, _deliveredSkills);
    }

    [Test]
    public void Old_local_orb_during_new_cast_does_not_complete_new_cast()
    {
        StartLocalImpactGatedCast(5UL);
        int oldOrb = LaunchOrbViaV2(LocalId, 5UL);
        StartLocalImpactGatedCast(6UL);
        LogAssert.Expect(
            LogType.Error,
            new System.Text.RegularExpressions.Regex("\\[SkillCastSound\\] missing clip "));
        ForceImpact(oldOrb);
        Assert.IsEmpty(_deliveredSkills, "generation 5 must not deliver generation 6");
    }

    [Test]
    public void Orb_without_generation_completes_nothing()
    {
        StartLocalImpactGatedCast(7UL);
        int id = LaunchOrbViaV2(LocalId, 0UL);
        LogAssert.Expect(
            LogType.Error,
            new System.Text.RegularExpressions.Regex("\\[SkillCastSound\\] missing clip "));
        ForceImpact(id);
        Assert.IsEmpty(_deliveredSkills);
    }

    [Test]
    public void BuildContext_populates_caster_user_id_from_visual_tag_when_missing()
    {
        var root = new GameObject("tagged-visual-root");
        _spawned.Add(root);
        SkillCastVisualTag.Stamp(root, ForeignId, 42UL);
        EffectResolveContext ctx = CompositeEffectUtilities.BuildContext(root.transform, null);
        Assert.AreEqual(ForeignId, ctx.CasterUserId);
        Assert.AreEqual(42UL, ctx.CastGeneration);
    }

    [Test]
    public void Flight_without_cast_timing_snapshots_uses_normal_flytime()
    {
        Transform target = CreateTarget();
        var orbGo = new GameObject("orb");
        _spawned.Add(orbGo);
        var orb = orbGo.AddComponent<L2Particle>();
        var shot = new ShotProjectilePart { impactType = ProjectileImpactType.EffectOnly, speed = 100f };
        var ctx = new EffectResolveContext
        {
            CasterUserId = LocalId,
            CastGeneration = 8UL,
            CasterEntity = _local,
            CasterTransform = _local.transform,
            TargetTransform = target
        };
        Assert.IsTrue(shot.TryLaunch(orb, ctx));
        ProjectileData data = SoleProjectile();
        Assert.That(data.flytime, Is.GreaterThan(0f).And.LessThan(60f));
        Assert.AreEqual(-1f, data.castStartTimeSnapshot, "no cast timing snapshot without caster cast data");
    }

    [Test]
    public void Legacy_composite_TryLaunch_unparents_and_keeps_foreign_attribution()
    {
        StartLocalImpactGatedCast(9UL);
        Transform target = CreateTarget();
        var part = new CompositePrefabPart
        {
            name = "legacy-orb",
            projectile = new CompositeProjectileConfig
            {
                launchMode = ProjectileLaunchMode.Immediate,
                impactType = ProjectileImpactType.EffectOnly
            }
        };
        var orbGo = new GameObject("legacy-orb");
        _spawned.Add(orbGo);
        var orb = orbGo.AddComponent<L2Particle>();
        SkillCastVisualTag.Stamp(orbGo, ForeignId, 1UL);
        Assert.IsTrue(CompositeProjectileLaunchHelper.TryLaunch(
            part, orb, target, ForeignId, 1UL, Time.time, "[test]"));
        Assert.IsNull(orbGo.transform.parent, "unparented at launch");
        ProjectileData data = SoleProjectile();
        Assert.AreEqual(ForeignId, data.attackerEntityId);
        ForceImpact(data.id);
        Assert.IsEmpty(_deliveredSkills);
    }

    [Test]
    public void Bow_ReleaseArrow_stores_attacker_entity_id_on_projectile()
    {
        var attacker = CreateEntityObject(LocalId).GetComponent<PlayerEntity>();
        var target = CreateEntityObject(TargetId).GetComponent<PlayerEntity>();
        var hitsGo = new GameObject("hits");
        _spawned.Add(hitsGo);
        var hits = hitsGo.AddComponent<HitManager>();
        var arrow = new GameObject("arrow");
        _spawned.Add(arrow);
        Gear gear = attacker.gameObject.AddComponent<Gear>();
        typeof(Entity).GetField("_gear", Inst).SetValue(attacker, gear);
        typeof(Gear).GetField("_goCurrentEtcItem", Inst).SetValue(gear, arrow);

        MethodInfo release = typeof(HitManager).GetMethod("ReleaseArrow", Inst);
        object ok = release.Invoke(hits, new object[] { attacker, target, null });
        Assert.IsTrue((bool)ok);
        ProjectileData data = SoleProjectile();
        Assert.AreEqual(LocalId, data.attackerEntityId);
        Assert.AreEqual(ProjectileImpactType.ArrowStick, data.impactType);
    }

    int LaunchOrbViaV2(int casterObjectId, ulong castGeneration)
    {
        Transform target = CreateTarget();
        var orbGo = new GameObject("v2-orb");
        _spawned.Add(orbGo);
        var orb = orbGo.AddComponent<L2Particle>();
        if (casterObjectId > 0 && castGeneration != 0)
            SkillCastVisualTag.Stamp(orbGo, casterObjectId, castGeneration);

        var shot = new ShotProjectilePart
        {
            impactType = ProjectileImpactType.EffectOnly,
            speed = 200f,
            authoredFlyingTimeSec = 0.05f
        };
        var ctx = new EffectResolveContext
        {
            CasterUserId = casterObjectId,
            CastGeneration = castGeneration,
            CasterEntity = casterObjectId == LocalId ? _local : null,
            CasterTransform = casterObjectId == LocalId ? _local.transform : null,
            TargetTransform = target
        };
        ProjectileLaunchCastSnapshot.Capture(orbGo, ctx.CasterUserId, ctx.CastGeneration);
        Assert.IsTrue(shot.TryLaunch(orb, ctx));
        return SoleProjectile().id;
    }

    void StartLocalImpactGatedCast(ulong generation)
    {
        _pipeline.Clear();
        _deliveredSkills.Clear();
        var use = new MagicSkillUseDto();
        use.InitFromNet(LocalId, TargetId, SkillWind, 1, 1500, 60000, 0, 0, 0, 0, 0, 0, 0);
        SkillExecutionPlan exec = SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            SkillWind, 1, SkillPlanKind.Magic, new[] { "none" },
            _ => new SkillPlanTiming(1500, 0f, SkillPlanPhaseLength.Clips(Array.Empty<float>()), 0f, 1, false, 0, 60000)));
        SkillTimelinePlan timeline = new SkillTimelinePlan(
            SkillWind,
            1,
            new SkillReleasePlan(1500, 1500, 200f),
            new SkillDeliveryPlan(SkillDeliveryShape.ServerImpact, true, false, false),
            new SkillTimeoutPolicy(5000),
            exec);
        _pipeline.TestStartSession(
            SkillCastSnapshot.Capture(
                new SkillCastId(LocalId, generation),
                use,
                new SkillActorProfile(new EntityHandle(LocalId, 1), "MMagic", "dual", false),
                () => SkillCastTargetCapture.FromMagic(use, LocalId)),
            timeline,
            new NoopFacing(),
            new NoopVisual(),
            use,
            Environment.TickCount);
        _pipeline.OnSkillHitRows(_local, SkillWind, 1, new[] { new Hit(TargetId, 10, 0) });
        RegisterSkillCastSoundPendingFromGrp(LocalId, SkillWind, 1500);
    }

    Transform CreateTarget()
    {
        var go = CreateEntityObject(TargetId);
        return go.transform;
    }

    GameObject CreateEntityObject(int id)
    {
        var go = new GameObject("entity-" + id);
        _spawned.Add(go);
        var entity = go.AddComponent<PlayerEntity>();
        entity.Identity = new EntityIdentity { Id = id };
        return go;
    }

    void ForceImpact(int projectileId)
    {
        var dict = (Dictionary<int, ProjectileData>)typeof(ProjectileManager)
            .GetField("activeProjectiles", Inst)
            .GetValue(_projectiles);
        Assert.IsTrue(dict.TryGetValue(projectileId, out ProjectileData data));
        data.flytime = 0.001f;
        data.startTime = Time.time - 1f;
        typeof(ProjectileManager).GetMethod("Update", Inst).Invoke(_projectiles, null);
    }

    ProjectileData SoleProjectile()
    {
        var dict = (Dictionary<int, ProjectileData>)typeof(ProjectileManager)
            .GetField("activeProjectiles", Inst)
            .GetValue(_projectiles);
        Assert.AreEqual(1, dict.Count);
        foreach (ProjectileData data in dict.Values)
            return data;
        throw new InvalidOperationException("no projectile");
    }

    static void RegisterSkillCastSoundPendingFromGrp(int casterId, int skillId, int hitTimeMs)
    {
        FieldInfo pendingField = typeof(SkillCastSound).GetField("_pending", BindingFlags.Static | BindingFlags.NonPublic);
        Type pendingType = typeof(SkillCastSound).GetNestedType("PendingCast", BindingFlags.NonPublic);
        object pending = Activator.CreateInstance(pendingType);
        pendingType.GetField("ShotPlayed").SetValue(pending, true);
        pendingType.GetField("ExplodePlayed").SetValue(pending, false);
        pendingType.GetField("SkillId").SetValue(pending, skillId);
        pendingType.GetField("HitTimeMs").SetValue(pending, (float)hitTimeMs);
        pendingType.GetField("ShotDelaySec").SetValue(pending, 0f);
        MethodInfo tryRow = typeof(SkillCastSound).GetMethod(
            "TryGetRow",
            BindingFlags.Static | BindingFlags.NonPublic);
        object[] rowArgs = { skillId, 1, null };
        if (tryRow != null && (bool)tryRow.Invoke(null, rowArgs) && rowArgs[2] != null)
        {
            Type rowType = rowArgs[2].GetType();
            pendingType.GetField("ExplodeCue").SetValue(pending, rowType.GetField("ExplodeCue").GetValue(rowArgs[2]));
            pendingType.GetField("ExplodeClip").SetValue(pending, rowType.GetField("Explode").GetValue(rowArgs[2]));
        }
        else
        {
            pendingType.GetField("ExplodeClip").SetValue(pending, "wind_strike");
        }

        object dict = pendingField.GetValue(null);
        dict.GetType().GetMethod("set_Item").Invoke(dict, new object[] { casterId, pending });
    }

    static bool ReadSkillCastExplodePlayed(int casterId)
    {
        FieldInfo pendingField = typeof(SkillCastSound).GetField("_pending", BindingFlags.Static | BindingFlags.NonPublic);
        object pendingDict = pendingField.GetValue(null);
        MethodInfo tryGet = pendingDict.GetType().GetMethod("TryGetValue");
        object[] args = { casterId, null };
        if (!(bool)tryGet.Invoke(pendingDict, args))
            return false;
        object boxed = args[1];
        FieldInfo explode = boxed.GetType().GetField("ExplodePlayed", Inst);
        return explode != null && (bool)explode.GetValue(boxed);
    }

    sealed class NoopFacing : ISkillFacingDriver
    {
        public void BeginCast(in SkillCastSnapshot snapshot) { }
        public void EndCast(in SkillCastId castId) { }
    }

    sealed class NoopVisual : ISkillVisualDirector
    {
        public void BeginCast(SkillCastSession session) { }
        public void DetachAnimation(in SkillCastId castId) { }
        public void EndCast(in SkillCastId castId) { }
    }
}