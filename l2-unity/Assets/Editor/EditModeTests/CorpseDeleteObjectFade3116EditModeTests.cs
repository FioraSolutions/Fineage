using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Refs #3116: consumed / deleted corpses fade visually after leaving the world registry.
/// </summary>
public sealed class CorpseDeleteObjectFade3116EditModeTests
{
    const int CorpseObjectId = 3116_001;
    const int CasterObjectId = 3116_002;

    static readonly BindingFlags Inst = BindingFlags.Instance | BindingFlags.NonPublic;

    readonly List<GameObject> _roots = new List<GameObject>();
    int _fadeFinishedCount;
    DeadData _lastFinished;
    L2ActorFade _savedActorFadeBinding;

    [SetUp]
    public void SetUp() => _savedActorFadeBinding = ManagerInteractionPacketServices.ActorFade;

    [TearDown]
    public void TearDown()
    {
        for (int i = _roots.Count - 1; i >= 0; i--)
        {
            if (_roots[i] != null)
                Object.DestroyImmediate(_roots[i]);
        }

        _roots.Clear();
        _fadeFinishedCount = 0;
        _lastFinished = null;
        ManagerInteractionPacketServices.Bind(actorFade: _savedActorFadeBinding);
    }

    [Test]
    public void DeleteObject_on_dead_monster_does_not_finish_corpse_fade_on_first_frame()
    {
        DeadManagerHarness harness = CreateDeadManagerHarness();
        MonsterEntity corpse = CreateDeadMonster("fade-corpse", CorpseObjectId, withBodyMesh: true);
        harness.WorldRegistry.RegisterNpc(CorpseObjectId, corpse);

        DeleteObjectSync(harness.World, CorpseObjectId);

        Assert.IsNull(harness.WorldRegistry.GetOrNull(CorpseObjectId), "corpse must leave registry immediately");
        Assert.AreEqual(0, _fadeFinishedCount);
        Assert.AreEqual(1, GetFadingCount(harness.DeadManager));
        Assert.IsTrue(corpse.gameObject.activeInHierarchy);
    }

    [Test]
    public void Corpse_fade_runs_full_duration_before_visual_finish()
    {
        DeadManagerHarness harness = CreateDeadManagerHarness();
        MonsterEntity corpse = CreateDeadMonster("timed-fade", CorpseObjectId, withBodyMesh: true);
        harness.WorldRegistry.RegisterNpc(CorpseObjectId, corpse);

        DeleteObjectSync(harness.World, CorpseObjectId);
        Assert.AreEqual(0, _fadeFinishedCount);

        AdvanceFadingCorpseToFinish(harness.DeadManager);

        Assert.AreEqual(1, _fadeFinishedCount);
        Assert.AreEqual(0, GetFadingCount(harness.DeadManager));
    }

    [Test]
    public void Effect_disabled_body_renderer_is_recovered_before_fade_starts()
    {
        DeadManagerHarness harness = CreateDeadManagerHarness();
        MonsterEntity corpse = CreateDeadMonster("disabled-body", CorpseObjectId, withBodyMesh: true);
        MeshRenderer body = corpse.GetComponentInChildren<MeshRenderer>();
        Assert.IsNotNull(body);
        body.enabled = false;
        Assert.IsTrue(CorpseFadeDespawnPrep.IsRecoverableEffectDisabledBody(body));

        DeleteObjectSync(harness.World, CorpseObjectId);

        Assert.IsTrue(body.enabled, "corpse fade prep must re-enable effect-disabled body meshes");
        Assert.AreEqual(1, GetFadingCount(harness.DeadManager));
        Assert.AreEqual(0, _fadeFinishedCount);
    }

    [Test]
    public void Second_DeleteObject_while_fading_is_harmless()
    {
        DeadManagerHarness harness = CreateDeadManagerHarness();
        MonsterEntity corpse = CreateDeadMonster("dup-delete", CorpseObjectId, withBodyMesh: true);
        harness.WorldRegistry.RegisterNpc(CorpseObjectId, corpse);

        DeleteObjectSync(harness.World, CorpseObjectId);
        DeleteObjectSync(harness.World, CorpseObjectId);

        Assert.AreEqual(1, GetFadingCount(harness.DeadManager));
        Assert.AreEqual(0, _fadeFinishedCount);
    }

    [Test]
    public void DeleteObject_while_not_dead_still_removes_immediately()
    {
        DeadManagerHarness harness = CreateDeadManagerHarness();
        MonsterEntity living = CreateLivingMonster("living", CorpseObjectId);
        harness.WorldRegistry.RegisterNpc(CorpseObjectId, living);

        harness.World.RemoveObject(CorpseObjectId);

        Assert.IsNull(harness.WorldRegistry.GetOrNull(CorpseObjectId));
        Assert.AreEqual(0, GetFadingCount(harness.DeadManager));
    }

    [Test]
    public void New_mob_same_objectId_while_corpse_fades_does_not_block_spawn()
    {
        DeadManagerHarness harness = CreateDeadManagerHarness();
        MonsterEntity corpse = CreateDeadMonster("old-corpse", CorpseObjectId, withBodyMesh: true);
        harness.WorldRegistry.RegisterNpc(CorpseObjectId, corpse);

        DeleteObjectSync(harness.World, CorpseObjectId);
        Assert.IsNull(harness.WorldRegistry.GetOrNull(CorpseObjectId));

        MonsterEntity replacement = CreateLivingMonster("replacement", CorpseObjectId);
        harness.WorldRegistry.RegisterNpc(CorpseObjectId, replacement);

        Assert.AreSame(replacement, harness.WorldRegistry.GetOrNull(CorpseObjectId));
        Assert.AreEqual(1, GetFadingCount(harness.DeadManager));
        Assert.IsTrue(corpse.gameObject.activeInHierarchy);
        Assert.IsTrue(replacement.gameObject.activeInHierarchy);
        Assert.AreNotSame(corpse.gameObject, replacement.gameObject);
    }

    [Test]
    public void Pooled_mob_reused_after_fade_has_restored_materials_and_full_alpha()
    {
        DeadManagerHarness harness = CreateDeadManagerHarness();
        MonsterEntity corpse = CreateDeadMonster("pool-corpse", CorpseObjectId, withBodyMesh: true, withPooledInstance: true);
        MeshRenderer body = corpse.GetComponentInChildren<MeshRenderer>();
        Material shared = body.sharedMaterial;

        DeleteObjectSync(harness.World, CorpseObjectId);
        AdvanceFadingCorpseToFinish(harness.DeadManager);

        Assert.AreEqual(1, _fadeFinishedCount);
        Assert.IsTrue(corpse == null || !corpse.gameObject, "faded corpse body must be destroyed or pooled off");
        Assert.GreaterOrEqual(shared.GetFloat("_ActorAlpha"), 0.99f, "shared baseline stays full alpha for reuse");
    }

    [Test]
    public void World_clear_during_fade_finishes_all_fading_corpses_immediately()
    {
        DeadManagerHarness harness = CreateDeadManagerHarness();
        MonsterEntity corpse = CreateDeadMonster("teardown", CorpseObjectId, withBodyMesh: true);
        DeleteObjectSync(harness.World, CorpseObjectId);
        Assert.AreEqual(1, GetFadingCount(harness.DeadManager));

        harness.World.ClearFadingCorpsesImmediately();

        Assert.AreEqual(0, GetFadingCount(harness.DeadManager));
        Assert.AreEqual(1, _fadeFinishedCount);
    }

    [Test]
    public void Corpse_with_skill_cast_vfx_parented_fades_without_immediate_finish()
    {
        DeadManagerHarness harness = CreateDeadManagerHarness();
        MonsterEntity corpse = CreateDeadMonster("vfx-corpse", CorpseObjectId, withBodyMesh: true);

        GameObject vfxRoot = new GameObject("skill_cast_vfx");
        _roots.Add(vfxRoot);
        vfxRoot.transform.SetParent(corpse.transform, false);
        vfxRoot.AddComponent<CorpseFadeTestSkillEffect>();
        SkillCastVisualTag.Stamp(vfxRoot, CasterObjectId, 42);

        DeleteObjectSync(harness.World, CorpseObjectId);

        Assert.AreEqual(0, _fadeFinishedCount);
        Assert.AreEqual(1, GetFadingCount(harness.DeadManager));
        Assert.IsNull(vfxRoot.transform.parent, "skill VFX must detach at corpse despawn");
    }

    static void DeleteObjectSync(World world, int objectId)
    {
        world.DeleteObject(objectId).GetAwaiter().GetResult();
    }

    static int GetFadingCount(DeadManager manager)
    {
        FieldInfo dictField = typeof(DeadManager).GetField("_dict", Inst);
        var dict = (Dictionary<int, DeadData>)dictField.GetValue(manager);
        return dict.Count;
    }

    static void AdvanceFadingCorpseToFinish(DeadManager manager)
    {
        DeadData data = GetSingleFadingData(manager);
        Assert.IsNotNull(data);
        typeof(DeadData).GetField("_elapsed", Inst).SetValue(data, L2ActorFade.DurationSeconds + 0.01f);
        typeof(DeadManager).GetMethod("Update", Inst).Invoke(manager, null);
    }

    static DeadData GetSingleFadingData(DeadManager manager)
    {
        var dict = (Dictionary<int, DeadData>)typeof(DeadManager).GetField("_dict", Inst).GetValue(manager);
        using var e = dict.Values.GetEnumerator();
        return e.MoveNext() ? e.Current : null;
    }

    DeadManagerHarness CreateDeadManagerHarness()
    {
        var worldGo = new GameObject("world-3116");
        _roots.Add(worldGo);
        World world = worldGo.AddComponent<World>();

        var fadeGo = new GameObject("fade-3116");
        _roots.Add(fadeGo);
        DeadManager deadManager = fadeGo.AddComponent<DeadManager>();
        L2ActorFade actorFade = new L2ActorFade();
        ManagerInteractionPacketServices.Bind(actorFade: actorFade);

        typeof(World).GetField("_deadManager", Inst).SetValue(world, deadManager);
        typeof(World).GetField("_entities", Inst).SetValue(world, new WorldEntityRegistry<Entity>());
        typeof(World).GetField("_visibility", Inst).SetValue(world, new NoopVisibilityRoster());
        typeof(World).GetField("_moveRoster", Inst).SetValue(world, new NoopMoveRoster());
        typeof(World).GetField("_entityActions", Inst).SetValue(world, new NoopEntityActionRoster());
        typeof(World).GetField("_animationRoster", Inst).SetValue(world, new NoopAnimationRoster());

        typeof(DeadManager).GetField("_actorFade", Inst).SetValue(deadManager, actorFade);
        typeof(DeadManager).GetField("_dict", Inst).SetValue(deadManager, new Dictionary<int, DeadData>());

        MethodInfo complete = typeof(World).GetMethod("CompleteCorpseFadeVisual", Inst);
        deadManager.OnCorpseFadeFinished += data =>
        {
            _fadeFinishedCount++;
            _lastFinished = data;
            complete.Invoke(world, new object[] { data });
        };

        return new DeadManagerHarness(world, deadManager);
    }

    MonsterEntity CreateDeadMonster(string name, int objectId, bool withBodyMesh, bool withPooledInstance = false)
    {
        MonsterEntity entity = CreateMonsterRoot(name, objectId);
        entity.SetDead(true);
        if (withBodyMesh)
        {
            AddBodyMesh(entity);
        }

        if (withPooledInstance)
        {
            PooledInstance pooled = entity.gameObject.AddComponent<PooledInstance>();
            pooled.CaptureSharedMaterials();
        }

        return entity;
    }

    MonsterEntity CreateLivingMonster(string name, int objectId)
    {
        MonsterEntity entity = CreateMonsterRoot(name, objectId);
        entity.SetDead(false);
        AddBodyMesh(entity);
        return entity;
    }

    MonsterEntity CreateMonsterRoot(string name, int objectId)
    {
        var go = new GameObject(name);
        _roots.Add(go);
        var entity = go.AddComponent<MonsterEntity>();
        entity.Identity = new EntityIdentity
        {
            Id = objectId,
            Name = name,
            EntityType = EntityType.Monster,
        };
        return entity;
    }

    static void AddBodyMesh(MonsterEntity entity)
    {
        var meshGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        meshGo.name = "body";
        meshGo.transform.SetParent(entity.transform, false);
        Object.DestroyImmediate(meshGo.GetComponent<Collider>());

        Shader shader = Shader.Find("Fineage/World/L2ActorEnvAdd");
        if (shader == null)
        {
            Assert.Inconclusive("Fineage/World/L2ActorEnvAdd shader is required for corpse fade tests");
        }

        var renderer = meshGo.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = new Material(shader);
    }

    sealed class CorpseFadeTestSkillEffect : BaseEffect
    {
        public override void Play() { }

        public override void SetProgress(float normalizedTime) { }
    }

    sealed class DeadManagerHarness
    {
        public readonly World World;
        public readonly DeadManager DeadManager;
        public readonly WorldEntityRegistry<Entity> WorldRegistry;

        public DeadManagerHarness(World world, DeadManager deadManager)
        {
            World = world;
            DeadManager = deadManager;
            WorldRegistry = (WorldEntityRegistry<Entity>)typeof(World)
                .GetField("_entities", Inst)
                .GetValue(world);
        }

    }

    sealed class NoopVisibilityRoster : IVisibilityRoster
    {
        public int TrackedPawnCount => 0;

        public void Register(int entityId, Transform root, bool isLocalPlayer = false) { }

        public void Unregister(int entityId) { }
    }

    sealed class NoopAnimationRoster : IAnimationRoster
    {
        public void UnregisterController(EntityHandle expected) { }

        public void RetireUnanimated(int objectId) { }
    }

    sealed class NoopMoveRoster : IMoveRoster
    {
        public bool IsMoving(int objId) => false;

        public void Forget(int objId) { }

        public void ReplayUserGait(int objId) { }
    }

    sealed class NoopEntityActionRoster : IEntityActionRoster
    {
        public void Remove(IWorldEntity entity) { }
    }
}