using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Issue #2719: relog / restart mob teardown and async spawn session generation.
/// Types in Assembly-CSharp are reached only via reflection (Fineage.EditModeTests has no asmdef ref).
/// </summary>
public sealed class Issue2719RelogEditModeTests
{
    const int SharedMobObjectId = 2719_001;
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags StaticAny = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    static readonly List<GameObject> SessionHosts = new List<GameObject>();

    static Type GameType(string name) =>
        Type.GetType(name + ", Fineage.Game") ?? FindType(name);

    [SetUp]
    public void SetUp()
    {
        BindGameWorldForTests(null);
        InvokeStorageVoid("ClearKnownlist");
        SpawnFrameBudgetClearAllCancelled();
    }

    [TearDown]
    public void TearDown()
    {
        BindGameWorldForTests(null);
        DestroySessionHosts();
        InvokeStorageVoid("ClearKnownlist");
        SpawnFrameBudgetClearAllCancelled();
    }

    [Test]
    public void Same_mob_id_after_relog_teardown_gets_new_active_body()
    {
        Type regEntityType = FindType("Entity");
        Type regType = typeof(WorldEntityRegistry<>).MakeGenericType(regEntityType);
        object registry = Activator.CreateInstance(regType);
        Type worldType = FindType("World");
        GameObject worldGo = new GameObject("world-2719-relog-body");
        Component world = worldGo.AddComponent(worldType);
        SetField(world, "_entities", registry);
        BindGameWorldForTests(world);

        GameObject firstBody = CreateRegisteredMonster(registry, regType, regEntityType, SharedMobObjectId, "mob-first");
        InvokeStaticTeardown("reset-active-world-client-state", tearDownEntities: true);
        Assert.AreEqual(0, (int)regType.GetProperty("NpcCount", InstanceAny).GetValue(registry));

        GameObject secondBody = CreateRegisteredMonster(registry, regType, regEntityType, SharedMobObjectId, "mob-second");
        Assert.AreNotSame(firstBody, secondBody);
        MethodInfo tryGet = regType.GetMethod("TryGet", InstanceAny);
        object[] args = { SharedMobObjectId, null };
        Assert.IsTrue((bool)tryGet.Invoke(registry, args));
        Component entity = args[1] as Component;
        Assert.IsNotNull(entity);
        Assert.AreSame(secondBody, entity.gameObject);
        Assert.IsTrue(entity.gameObject.activeInHierarchy);

        UnityEngine.Object.DestroyImmediate(secondBody);
        UnityEngine.Object.DestroyImmediate(firstBody);
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    [Test]
    public void Restart_during_async_npc_load_then_teardown_leaves_single_clean_pending_slot()
    {
        Type worldType = FindType("World");
        GameObject worldGo = new GameObject("world-2719-async-restart");
        Component world = worldGo.AddComponent(worldType);
        BindGameWorldForTests(world);

        object request = BuildPendingNpcSpawnRequest(SharedMobObjectId);
        Invoke(world, "QueuePendingNpcSpawn", request);

        HashSet<int> pendingBefore = GetIntHashSetField(world, "_pendingAsyncNpcSpawns");
        Assert.IsTrue(pendingBefore.Contains(SharedMobObjectId));

        Type genType = GameType("WorldSessionGeneration");
        uint genBefore = (uint)genType.GetProperty("Current", StaticAny).GetValue(null);
        InvokeStaticTeardown("zone-lobby-restart", tearDownEntities: true);
        uint genAfter = (uint)genType.GetProperty("Current", StaticAny).GetValue(null);
        Assert.Greater(genAfter, genBefore);

        HashSet<int> pendingAfterTeardown = GetIntHashSetField(world, "_pendingAsyncNpcSpawns");
        Assert.AreEqual(0, pendingAfterTeardown.Count, "teardown must stop async work for the ended session");

        Invoke(world, "QueuePendingNpcSpawn", request);
        HashSet<int> pendingReenter = GetIntHashSetField(world, "_pendingAsyncNpcSpawns");
        Assert.AreEqual(1, pendingReenter.Count);
        Assert.IsTrue(pendingReenter.Contains(SharedMobObjectId));

        InvokeStaticTeardown("cleanup", tearDownEntities: true);
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    [Test]
    public void Keep_world_handoff_does_not_end_session_generation_or_clear_async_npc_state()
    {
        Type worldType = FindType("World");
        GameObject worldGo = new GameObject("world-2719-keep-handoff");
        Component world = worldGo.AddComponent(worldType);
        BindGameWorldForTests(world);

        Type genType = GameType("WorldSessionGeneration");
        uint captured = (uint)genType.GetProperty("Current", StaticAny).GetValue(null);

        object request = BuildPendingNpcSpawnRequest(SharedMobObjectId);
        Invoke(world, "QueuePendingNpcSpawn", request);
        int pendingCount = GetIntHashSetField(world, "_pendingAsyncNpcSpawns").Count;
        Assert.AreEqual(1, pendingCount);

        InvokeStaticTeardown("keep-world-handoff", tearDownEntities: false);

        uint after = (uint)genType.GetProperty("Current", StaticAny).GetValue(null);
        Assert.AreEqual(captured, after, "keep-world handoff must not bump WorldSessionGeneration");
        Assert.AreEqual(
            pendingCount,
            GetIntHashSetField(world, "_pendingAsyncNpcSpawns").Count,
            "keep-world handoff must not cancel async NPC spawn state");

        InvokeStaticTeardown("cleanup", tearDownEntities: true);
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    [Test]
    public void LoadMenu_during_handoff_still_clears_entity_registry()
    {
        Type regEntityType = FindType("Entity");
        Type regType = typeof(WorldEntityRegistry<>).MakeGenericType(regEntityType);
        object registry = Activator.CreateInstance(regType);
        Type worldType = FindType("World");
        GameObject worldGo = new GameObject("world-2719-loadmenu-handoff");
        Component world = worldGo.AddComponent(worldType);
        SetField(world, "_entities", registry);
        BindGameWorldForTests(world);

        Component session = CreateBareSession();
        SetPrivate(session, "_handoffConnectInFlight", true);
        var managerGo = new GameObject("gm-handoff");
        Component manager = managerGo.AddComponent(FindType("GameManager"));
        SetProp(manager, "WorldSpawnReady", true);
        BindGameWorldForTests(world, manager);

        GameObject mobGo = CreateRegisteredMonster(registry, regType, regEntityType, SharedMobObjectId, "handoff-mob");
        Assert.Greater((int)regType.GetProperty("NpcCount", InstanceAny).GetValue(registry), 0);

        InvokeStaticTeardown("load-menu", tearDownEntities: true);
        Assert.AreEqual(0, (int)regType.GetProperty("NpcCount", InstanceAny).GetValue(registry));

        UnityEngine.Object.DestroyImmediate(mobGo);
        UnityEngine.Object.DestroyImmediate(managerGo);
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    static GameObject CreateRegisteredMonster(
        object registry,
        Type regType,
        Type regEntityType,
        int objectId,
        string goName)
    {
        Type monsterType = FindType("MonsterEntity");
        GameObject mobGo = new GameObject(goName);
        Component monster = mobGo.AddComponent(monsterType);
        var identity = new Fineage.Net.Contract.EntityIdentity
        {
            Id = objectId,
            NpcId = 20001,
            EntityType = Fineage.Net.Contract.EntityType.Monster
        };
        regEntityType.GetProperty("Identity", InstanceAny).SetValue(monster, identity);
        regType.GetMethod("RegisterNpc", InstanceAny).Invoke(registry, new object[] { objectId, monster });
        return mobGo;
    }

    static void BindGameWorldForTests(Component world, Component manager = null)
    {
        Type services = FindType("GamePacketServices");
        MethodInfo bind = services.GetMethod("Bind", StaticAny);
        bind.Invoke(null, new object[] { world, null, manager, null });
    }

    static void InvokeStaticTeardown(string reason, bool tearDownEntities)
    {
        Type teardownType = FindType("ActiveWorldClientTeardown");
        MethodInfo methodInfo = teardownType.GetMethod(
            "Run",
            StaticAny,
            null,
            new[] { typeof(string), typeof(bool) },
            null);
        methodInfo.Invoke(null, new object[] { reason, tearDownEntities });
    }

    static void SpawnFrameBudgetClearAllCancelled()
    {
        Type budget = GameType("SpawnFrameBudget");
        MethodInfo clear = budget.GetMethod("ClearAllCancelled", StaticAny);
        clear?.Invoke(null, null);
    }

    static object BuildPendingNpcSpawnRequest(int objectId)
    {
        Type requestType = FindType("NpcSpawnRequest");
        Type npcgrpType = FindType("Npcgrp");
        object request = Activator.CreateInstance(requestType);
        var identity = new Fineage.Net.Contract.EntityIdentity
        {
            Id = objectId,
            NpcId = 20001,
            EntityType = Fineage.Net.Contract.EntityType.Monster,
            Name = "gremlin"
        };
        identity.SetL2jPos(0f, 0f, 0f);
        object row = Activator.CreateInstance(npcgrpType);
        PropertyInfo meshProperty = npcgrpType.GetProperty("Mesh", InstanceAny);
        if (meshProperty != null)
            meshProperty.SetValue(row, "LineageMonsters.gremlin_m00");
        else
            npcgrpType.GetField("_mesh", InstanceAny).SetValue(row, "LineageMonsters.gremlin_m00");
        requestType.GetField("Identity", InstanceAny).SetValue(request, identity);
        requestType.GetField("Npcgrp", InstanceAny).SetValue(request, row);
        requestType.GetField("Status", InstanceAny).SetValue(request, new Fineage.Net.Contract.NpcStatusInterlude());
        requestType.GetField("Stats", InstanceAny).SetValue(request, new Fineage.Net.Contract.Stats { MaxHp = 100, Level = 1 });
        return request;
    }

    static HashSet<int> GetIntHashSetField(Component world, string fieldName)
    {
        object set = GetField(world, fieldName);
        var hash = new HashSet<int>();
        if (set is IEnumerable enumerable)
        {
            foreach (object item in enumerable)
            {
                if (item is int id)
                    hash.Add(id);
            }
        }

        return hash;
    }

    static Dictionary<int, object> GetCoroutineMap(Component world)
    {
        object raw = GetField(world, "_asyncNpcSpawnCoroutines");
        var map = new Dictionary<int, object>();
        if (raw is IDictionary dict)
        {
            foreach (DictionaryEntry entry in dict)
                map[(int)entry.Key] = entry.Value;
        }

        return map;
    }

    static void InvokeStorageVoid(string name)
    {
        Type storageType = FindType("StorageNpc");
        object storage = storageType.GetMethod("getInstance", StaticAny).Invoke(null, null);
        storageType.GetMethod(name, InstanceAny).Invoke(storage, null);
    }

    static Component CreateBareSession()
    {
        DestroySessionHosts();
        var go = new GameObject("2719-NetSession");
        SessionHosts.Add(go);
        Component session = go.AddComponent(FindType("NetSession"));
        FindType("NetSession").GetMethod("Awake", InstanceAny).Invoke(session, null);
        return session;
    }

    static void DestroySessionHosts()
    {
        for (int i = 0; i < SessionHosts.Count; i++)
        {
            if (SessionHosts[i] != null)
                UnityEngine.Object.DestroyImmediate(SessionHosts[i]);
        }

        SessionHosts.Clear();
    }

    static Type FindType(string name)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type type = assembly.GetType(name);
            if (type != null)
                return type;
        }

        Assert.Fail("type not found: " + name);
        return null;
    }

    static void SetField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, InstanceAny);
        field.SetValue(target, value);
    }

    static object GetField(object target, string fieldName) =>
        target.GetType().GetField(fieldName, InstanceAny).GetValue(target);

    static void SetPrivate(object target, string fieldName, object value) =>
        SetField(target, fieldName, value);

    static void SetProp(object target, string name, object value) =>
        target.GetType().GetProperty(name, InstanceAny).SetValue(target, value);

    static void Invoke(object target, string name, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethod(name, InstanceAny);
        method.Invoke(target, args);
    }
}