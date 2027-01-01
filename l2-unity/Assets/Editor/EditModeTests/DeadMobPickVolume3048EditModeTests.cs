using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#3048: corpse <c>click_area</c> must lie flat; upright living pick volumes must not block mobs behind corpses.</summary>
public sealed class DeadMobPickVolume3048EditModeTests
{
    const string WolfPrefab = "Assets/Resources/Data/Animations/LineageMonsters/wolf_m00/wolf_m00.prefab";
    const string WolfDeathClip = "Assets/Resources/Data/Animations/LineageMonsters/wolf_m00/wolf_m00.ao_death.anim";
    const string NpcgrpPath = "Assets/StreamingAssets/Data/Meta/Npcgrp.txt";
    const int WolfNpcId = 20120;

    readonly List<GameObject> _tearDown = new List<GameObject>();
    AnimationManager _animations;
    IAnimationManager _previousAnimations;
    readonly List<EntityHandle> _registeredAnimHandles = new List<EntityHandle>();

    [SetUp]
    public void SetUp()
    {
        NpcPickVolumeBounds.ClearForTests();
        _animations = new AnimationManager();
        _previousAnimations = ControllerPacketServices.Animations;
        ControllerPacketServices.Bind(animations: _animations);
        EntitySpawnShared.SetEditModeSpawnAnimationFallback(_animations);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = _registeredAnimHandles.Count - 1; i >= 0; i--)
            _animations.UnregisterController(_registeredAnimHandles[i]);
        _registeredAnimHandles.Clear();

        ControllerPacketServices.Bind(animations: _previousAnimations);
        _previousAnimations = null;
        _animations = null;

        for (int i = _tearDown.Count - 1; i >= 0; i--)
        {
            if (_tearDown[i] != null)
                Object.DestroyImmediate(_tearDown[i]);
        }

        _tearDown.Clear();
        NpcPickVolumeBounds.ClearForTests();
        EntitySpawnShared.SetEditModeSpawnAnimationFallback(null);
    }

    static Npcgrp LoadNpcgrpRow(int npcId)
    {
        foreach (string line in File.ReadAllLines(NpcgrpPath))
        {
            Match id = Regex.Match(line, @"npc_id=(\d+)");
            if (!id.Success || int.Parse(id.Groups[1].Value) != npcId)
                continue;
            var grp = new Npcgrp { NpcId = npcId };
            Match cls = Regex.Match(line, @"class_name=\[([^\]]*)\]");
            grp.ClassName = cls.Success ? cls.Groups[1].Value : null;
            Match mesh = Regex.Match(line, @"mesh_name=\[([^\]]*)\]");
            grp.Mesh = mesh.Success ? mesh.Groups[1].Value : null;
            Match r = Regex.Match(line, @"collision_radius=([-\d.]+)");
            Match h = Regex.Match(line, @"collision_height=([-\d.]+)");
            grp.CollisionRadius = r.Success ? float.Parse(r.Groups[1].Value, CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter : 0f;
            grp.CollisionHeight = h.Success ? float.Parse(h.Groups[1].Value, CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter : 0f;
            return grp;
        }

        Assert.Fail("npcgrp row " + npcId + " not found");
        return null;
    }

    MonsterEntity SpawnWolf(Vector3 position)
    {
        Npcgrp grp = LoadNpcgrpRow(WolfNpcId);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WolfPrefab);
        Assert.IsNotNull(prefab, WolfPrefab);
        GameObject instance = Object.Instantiate(prefab, position, Quaternion.identity);
        instance.SetActive(true);
        _tearDown.Add(instance);

        MonsterEntity entity = EntitySpawnShared.FindOnPrefab<MonsterEntity>(instance);
        if (entity == null)
        {
            Animator animator = instance.GetComponentInChildren<Animator>(true);
            GameObject host = animator != null ? animator.gameObject : instance;
            entity = host.GetComponent<MonsterEntity>();
            if (entity == null)
                entity = host.AddComponent<MonsterEntity>();
        }

        entity.NpcData = new NpcData(new NpcName { Name = "Wolf" }, grp);
        EnsureRuntime(entity);
        entity.Initialize();
        RegisterWolfAnimation(instance, entity);

        EntitySpawnShared.EnsureEntityClickArea(instance);
        EntitySpawnShared.ApplyNpcPickVolume(instance, entity, grp);
        Physics.SyncTransforms();
        return entity;
    }

    void RegisterWolfAnimation(GameObject instance, MonsterEntity entity)
    {
        NetworkAnimationController nac = EntitySpawnShared.FindOnPrefab<NetworkAnimationController>(instance);
        Assert.IsNotNull(nac, "wolf prefab must have NetworkAnimationController for creature death visuals");
        EntitySpawnShared.BindPawnAnimationManager(nac, _animations, entity.Identity.Id);
        PooledNpcAnimatorLifecycle.ResetAnimators(instance);
        nac.Initialize();
        AnimPlayback.RestoreAnimatorSpeed(nac);
        _registeredAnimHandles.Add(_animations.RegisterController(entity.Identity.Id, nac, entity));
    }

    static void EnsureRuntime(MonsterEntity entity)
    {
        if (entity.Status == null)
            entity.Status = new Status();
        if (entity.Stats == null)
            entity.Stats = new Stats();
        if (entity.Identity == null)
            entity.Identity = new EntityIdentity { Id = 304800 + entity.GetInstanceID(), EntityType = EntityType.Monster, NpcId = WolfNpcId };
    }

    static BoxCollider PickBox(MonsterEntity entity)
    {
        GameObject pawnRoot = NpcPickVolumeLifeSync.ResolvePawnRootForEntity(entity);
        Assert.IsNotNull(pawnRoot, "pawn root with click_area missing");
        Transform area = pawnRoot.transform.Find(EntitySpawnShared.ClickAreaName);
        Assert.IsNotNull(area, "click_area missing");
        return area.GetComponent<BoxCollider>();
    }

    static CharacterController LivingController(MonsterEntity entity)
    {
        CharacterController cc = entity.GetCharacterController();
        Assert.IsNotNull(cc, "wolf prefab must have CharacterController");
        Assert.IsTrue(cc.enabled, "precondition: living wolf uses CharacterController");
        return cc;
    }

    static Entity PickEntity(Ray ray)
    {
        Assert.IsTrue(EntityPick.TryPick(ray, 200f, out Entity entity, out _), "EntityPick ray missed EntityClick");
        return entity;
    }

    static void SampleDeathVisible(GameObject wolf)
    {
        AnimationClip death = AssetDatabase.LoadAssetAtPath<AnimationClip>(WolfDeathClip);
        Assert.IsNotNull(death, WolfDeathClip);
        death.SampleAnimation(wolf, death.length * MonsterStateDeath.HoldNorm);
        Physics.SyncTransforms();
    }

    void KillViaPlayDeath(MonsterEntity entity, bool alreadyCorpse)
    {
        EntityActionVisual.PlayDeath(entity, alreadyCorpse);
        Physics.SyncTransforms();
    }

    [Test]
    public void Ray_over_corpse_at_standing_height_selects_live_mob_behind()
    {
        MonsterEntity front = SpawnWolf(new Vector3(0f, 0f, 0f));
        MonsterEntity back = SpawnWolf(new Vector3(0f, 0f, 6f));
        float livingPickHeight = PickBox(front).bounds.size.y;
        Assert.Greater(livingPickHeight, 1f, "precondition: living wolf pick volume is tall");

        KillViaPlayDeath(front, alreadyCorpse: false);
        float corpsePickHeight = PickBox(front).bounds.size.y;
        Assert.Less(corpsePickHeight, livingPickHeight * 0.65f, "corpse pick must be much shorter than living");

        float aimY = livingPickHeight * 0.45f;
        Ray ray = new Ray(new Vector3(0f, aimY, -4f), Vector3.forward);
        Entity picked = PickEntity(ray);
        Assert.AreSame(back, picked, "standing-height ray over flat corpse must reach the live wolf behind");
    }

    [Test]
    public void Ray_on_corpse_body_selects_corpse_when_live_mob_behind()
    {
        MonsterEntity front = SpawnWolf(new Vector3(0f, 0f, 0f));
        MonsterEntity back = SpawnWolf(new Vector3(0f, 0f, 6f));
        KillViaPlayDeath(front, alreadyCorpse: false);
        SampleDeathVisible(front.gameObject);

        Renderer[] bodies = NpcPickVolumeBounds.CollectBodyRenderers(front.gameObject);
        Assert.Greater(bodies.Length, 0);
        Vector3 aim = bodies[0].bounds.center;
        Vector3 dir = (aim - new Vector3(aim.x, aim.y + 1.5f, aim.z - 5f)).normalized;
        Ray ray = new Ray(aim - dir * 8f, dir);
        Entity picked = PickEntity(ray);
        Assert.AreSame(front, picked, "click on the lying corpse body must target the corpse, not the live mob behind");
    }

    [Test]
    public void Mob_already_dead_on_spawn_gets_flat_pick_volume_immediately()
    {
        MonsterEntity entity = SpawnWolf(Vector3.zero);
        float livingHeight = PickBox(entity).bounds.size.y;
        KillViaPlayDeath(entity, alreadyCorpse: true);
        float corpseHeight = PickBox(entity).bounds.size.y;
        Assert.Less(corpseHeight, livingHeight * 0.65f);
        Assert.GreaterOrEqual(corpseHeight, NpcPickVolumeBounds.CorpsePickMinHeightMeters * 0.9f);
    }

    [Test]
    public void Revive_and_pool_reuse_restore_standing_pick_volume()
    {
        MonsterEntity entity = SpawnWolf(Vector3.zero);
        float livingHeight = PickBox(entity).bounds.size.y;
        KillViaPlayDeath(entity, alreadyCorpse: false);
        Assert.Less(PickBox(entity).bounds.size.y, livingHeight * 0.65f);

        entity.SetDead(false);
        Physics.SyncTransforms();
        float revivedHeight = PickBox(entity).bounds.size.y;
        Assert.AreEqual(livingHeight, revivedHeight, 0.05f, "SetDead(false) / revive must restore living pick volume");

        KillViaPlayDeath(entity, alreadyCorpse: true);
        entity.SetDead(false);
        EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);
        EntitySpawnShared.ApplyNpcPickVolume(entity.gameObject, entity, entity.NpcData.Npcgrp);
        Physics.SyncTransforms();
        float respawnHeight = PickBox(entity).bounds.size.y;
        Assert.AreEqual(livingHeight, respawnHeight, 0.05f, "pool-style respawn must restore living pick volume");
    }

    [Test]
    public void Living_corpse_keeps_CharacterController_enabled_until_death_pose_holds()
    {
        MonsterEntity entity = SpawnWolf(Vector3.zero);
        CharacterController cc = LivingController(entity);
        entity.SetDead(true);
        Assert.IsTrue(cc.enabled, "CC stays up while the death clip falls to the floor");
        entity.ActionSlot.DeathPoseHeld = true;
        NpcCorpseCharacterControllerLifeSync.OnCorpseLanded(entity);
        Assert.IsFalse(cc.enabled, "landed corpse must disable CharacterController");
    }

    [Test]
    public void Already_corpse_play_death_disables_CharacterController_immediately()
    {
        MonsterEntity entity = SpawnWolf(Vector3.zero);
        CharacterController cc = LivingController(entity);
        KillViaPlayDeath(entity, alreadyCorpse: true);
        Assert.IsFalse(cc.enabled);
    }

    [Test]
    public void Revive_and_pool_reuse_re_enable_CharacterController()
    {
        MonsterEntity entity = SpawnWolf(Vector3.zero);
        CharacterController cc = LivingController(entity);
        KillViaPlayDeath(entity, alreadyCorpse: true);
        Assert.IsFalse(cc.enabled);

        entity.SetDead(false);
        Assert.IsTrue(cc.enabled, "SetDead(false) must re-enable CharacterController");

        KillViaPlayDeath(entity, alreadyCorpse: true);
        entity.SetDead(false);
        EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);
        EntitySpawnShared.ApplyNpcPickVolume(entity.gameObject, entity, entity.NpcData.Npcgrp);
        Assert.IsTrue(cc.enabled, "pool-style respawn must re-enable CharacterController");
    }

    [Test]
    public void Quadruped_corpse_pick_volume_covers_lying_body()
    {
        MonsterEntity wolf = SpawnWolf(Vector3.zero);
        KillViaPlayDeath(wolf, alreadyCorpse: false);
        SampleDeathVisible(wolf.gameObject);
        Bounds pick = PickBox(wolf).bounds;

        Renderer[] bodies = NpcPickVolumeBounds.CollectBodyRenderers(wolf.gameObject);
        Assert.Greater(bodies.Length, 0);
        int misses = 0;
        foreach (Renderer body in bodies)
        {
            if (body == null)
                continue;
            Vector3 c = body.bounds.center;
            if (!pick.Contains(c))
                misses++;
            Assert.IsTrue(
                PickHitsEntity(wolf.gameObject, c, Vector3.forward) || PickHitsEntity(wolf.gameObject, c, Vector3.right),
                "lying body point must ray-hit EntityClick: " + c);
        }

        Assert.AreEqual(0, misses, "pick AABB must contain every body renderer center");
    }

    static bool PickHitsEntity(GameObject go, Vector3 worldPoint, Vector3 direction)
    {
        Ray ray = new Ray(worldPoint - direction * 15f, direction);
        if (!Physics.Raycast(ray, out RaycastHit hit, 40f, LayerMask.GetMask("EntityClick"), QueryTriggerInteraction.Collide))
            return false;
        return hit.collider != null && hit.collider.transform.IsChildOf(go.transform);
    }
}