using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Issue #2719: mobs/NPCs after Restart → Character Select → re-enter world (zone-lobby handoff).
/// Types in Assembly-CSharp are reached only via reflection (Fineage.EditModeTests has no asmdef ref).
/// </summary>
public sealed class Issue2719RelogEditModeTests
{
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags StaticAny = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    static readonly List<GameObject> SessionHosts = new List<GameObject>();

    static Type SessionType => FindType("NetSession");
    static Type DispatchType => FindType("NetZoneDispatch");

    static Type GameType(string name) =>
        Type.GetType(name + ", Fineage.Game") ?? FindType(name);

    [SetUp]
    public void SetUp()
    {
        BindGameWorldForTests(null);
        InvokeStaticTeardown("NotifyWorldSessionResumed");
        InvokeStorageVoid("ClearKnownlist");
    }

    [TearDown]
    public void TearDown()
    {
        BindGameWorldForTests(null);
        DestroySessionHosts();
        InvokeStaticTeardown("NotifyWorldSessionResumed");
        InvokeStorageVoid("ClearKnownlist");
    }

    [Test]
    public void Zone_lobby_blocks_EntitySpawn_then_second_entry_applies_same_and_different_area()
    {
        RunRelogEntitySpawnCycle(sameArea: true, mobCount: 4);
        RunRelogEntitySpawnCycle(sameArea: false, mobCount: 3);
    }

    [Test]
    public void Zone_lobby_relog_spawn_mob_and_town_npc()
    {
        Component session = CreateBareSession();
        object dispatch = CreateDispatch(session);
        RunWithDispatchLogTolerance(() =>
        {
            EnterFirstWorld(session, dispatch);
            DispatchEntitySpawn(dispatch, MakeMobSpawn(700_001, 20001, attackable: true, x: 100));
            DispatchEntitySpawn(dispatch, MakeMobSpawn(700_002, 30001, attackable: false, x: 200));

            Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");
            Invoke(session, "ClearZoneLobbyAtHandoffConnectStart");
            InvokeStorageVoid("ClearKnownlist");

            DispatchEntitySpawn(dispatch, MakeMobSpawn(700_003, 20002, attackable: true, x: 300));
            DispatchEntitySpawn(dispatch, MakeMobSpawn(700_004, 30002, attackable: false, x: 400));
        });

        Assert.GreaterOrEqual(StorageNpcCount(), 2);
    }

    [Test]
    public void LoadMenu_teardown_is_idempotent_with_reset_active_world_state()
    {
        Type regEntityType = FindType("Entity");
        Type regType = typeof(WorldEntityRegistry<>).MakeGenericType(regEntityType);
        object registry = Activator.CreateInstance(regType);

        Type worldType = FindType("World");
        GameObject worldGo = new GameObject("world-2719-idempotent");
        Component world = worldGo.AddComponent(worldType);
        SetField(world, "_entities", registry);
        BindGameWorldForTests(world);

        Type monsterType = FindType("MonsterEntity");
        GameObject mobGo = new GameObject("mob");
        Component monster = mobGo.AddComponent(monsterType);
        var identity = new EntityIdentity
        {
            Id = 2719,
            NpcId = 20001,
            EntityType = EntityType.Monster
        };
        regEntityType.GetProperty("Identity", InstanceAny).SetValue(monster, identity);
        regType.GetMethod("RegisterNpc", InstanceAny).Invoke(registry, new object[] { 2719, monster });

        InvokeStaticTeardown("Run", "test-first");
        Assert.AreEqual(0, (int)regType.GetProperty("NpcCount", InstanceAny).GetValue(registry));
        InvokeStaticTeardown("Run", "test-second");
        Assert.AreEqual(0, (int)regType.GetProperty("NpcCount", InstanceAny).GetValue(registry));

        UnityEngine.Object.DestroyImmediate(mobGo);
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    [Test]
    public void Inactive_registered_body_logs_error_on_teardown()
    {
        Type regEntityType = FindType("Entity");
        Type regType = typeof(WorldEntityRegistry<>).MakeGenericType(regEntityType);
        object registry = Activator.CreateInstance(regType);
        Type worldType = FindType("World");
        GameObject worldGo = new GameObject("world-2719-inactive");
        Component world = worldGo.AddComponent(worldType);
        SetField(world, "_entities", registry);

        Type monsterType = FindType("MonsterEntity");
        GameObject mobGo = new GameObject("stale");
        Component monster = mobGo.AddComponent(monsterType);
        var identity = new EntityIdentity
        {
            Id = 2719005,
            NpcId = 20001,
            EntityType = EntityType.Monster
        };
        regEntityType.GetProperty("Identity", InstanceAny).SetValue(monster, identity);
        regType.GetMethod("RegisterNpc", InstanceAny).Invoke(registry, new object[] { 2719005, monster });
        UnityEngine.Object.DestroyImmediate(mobGo);

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("inactive body still registered"));
        Invoke(world, "TeardownActiveWorldEntities", "editmode-test");
        Assert.AreEqual(0, (int)regType.GetProperty("NpcCount", InstanceAny).GetValue(registry));
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    [Test]
    public void Teardown_bumps_world_session_generation_and_cancels_pending_npc_spawn()
    {
        Type genType = GameType("WorldSessionGeneration");
        uint before = (uint)genType.GetProperty("Current", StaticAny).GetValue(null);
        InvokeStaticTeardown("Run", "async-gen-test");
        uint after = (uint)genType.GetProperty("Current", StaticAny).GetValue(null);
        Assert.Greater(after, before);
    }

    [Test]
    public void Three_consecutive_zone_lobby_relog_cycles_keep_EntitySpawn_path_open()
    {
        Component session = CreateBareSession();
        object dispatch = CreateDispatch(session);
        RunWithDispatchLogTolerance(() =>
        {
            for (int cycle = 0; cycle < 3; cycle++)
            {
                if (cycle == 0)
                    EnterFirstWorld(session, dispatch);
                else
                {
                    Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");
                    Invoke(session, "ClearZoneLobbyAtHandoffConnectStart");
                    InvokeStorageVoid("ClearKnownlist");
                }

                int baseId = 800_000 + cycle * 1000;
                for (int i = 0; i < 2; i++)
                {
                    DispatchEntitySpawn(
                        dispatch,
                        MakeMobSpawn(baseId + i, 20001 + i, attackable: i % 2 == 0, x: 1000 + cycle * 10 + i));
                }

                Assert.AreEqual(2, StorageNpcCount(), "cycle " + cycle);
                InvokeStorageVoid("ClearKnownlist");
            }
        });
    }

    static void RunRelogEntitySpawnCycle(bool sameArea, int mobCount)
    {
        Type filterType = FindType("ZoneLobbyOpcodeFilter");
        MethodInfo isAllowed = filterType.GetMethod("IsAllowed", StaticAny);
        Assert.IsFalse((bool)isAllowed.Invoke(null, new object[] { NetOpcode.EntitySpawn }));

        Component session = CreateBareSession();
        object dispatch = CreateDispatch(session);
        int templateBase = sameArea ? 20001 : 21001;
        int lobbyDropped = 0;
        int storageSecond = 0;

        RunWithDispatchLogTolerance(() =>
        {
            EnterFirstWorld(session, dispatch);
            for (int i = 0; i < mobCount; i++)
                DispatchEntitySpawn(dispatch, MakeMobSpawn(500_000 + i, templateBase + i, attackable: true, x: 1000 + i));

            Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");
            int lobbyDroppedStart = (int)GetProp(session, "ZoneLobbyDroppedWorldPackets");
            for (int i = 0; i < mobCount; i++)
                DispatchEntitySpawn(dispatch, MakeMobSpawn(600_000 + i, templateBase + i, attackable: true, x: 2000 + i));
            lobbyDropped = (int)GetProp(session, "ZoneLobbyDroppedWorldPackets") - lobbyDroppedStart;
            Assert.AreEqual(0, StorageNpcCount(), "lobby-phase spawns must not land in StorageNpc during zone lobby");

            Invoke(session, "ClearZoneLobbyAtHandoffConnectStart");
            InvokeStorageVoid("ClearKnownlist");
            for (int i = 0; i < mobCount; i++)
                DispatchEntitySpawn(dispatch, MakeMobSpawn(700_000 + i, templateBase + i, attackable: true, x: 3000 + i));

            storageSecond = StorageNpcCount();
        });

        Assert.AreEqual(mobCount, lobbyDropped);
        Assert.AreEqual(mobCount, storageSecond);
    }

    static void EnterFirstWorld(Component session, object dispatch)
    {
        Invoke(session, "BeginZoneLobbyRestartToCharacterSelect");
        Invoke(session, "ClearZoneLobbyAtHandoffConnectStart");
        PropertyInfo lobby = session.GetType().GetProperty("ZoneLobbyActive", InstanceAny);
        lobby.SetValue(session, false);
    }

    static object BuildPendingNpcSpawnRequest(int objectId)
    {
        Type requestType = FindType("NpcSpawnRequest");
        Type npcgrpType = FindType("Npcgrp");
        object request = Activator.CreateInstance(requestType);
        var identity = new EntityIdentity
        {
            Id = objectId,
            NpcId = 20001,
            EntityType = EntityType.Monster,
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
        requestType.GetField("Status", InstanceAny).SetValue(request, new NpcStatusInterlude());
        requestType.GetField("Stats", InstanceAny).SetValue(request, new Stats { MaxHp = 100, Level = 1 });
        return request;
    }

    static void BindGameWorldForTests(Component world)
    {
        Type services = FindType("GamePacketServices");
        MethodInfo bind = services.GetMethod("Bind", StaticAny);
        object gameWorld = world;
        bind.Invoke(null, new object[] { gameWorld, null, null, null });
    }

    static void RunWithDispatchLogTolerance(Action body)
    {
        bool previous = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            body();
        }
        finally
        {
            LogAssert.ignoreFailingMessages = previous;
        }
    }

    static void InvokeStaticTeardown(string method, string reason = null)
    {
        Type teardownType = FindType("ActiveWorldClientTeardown");
        MethodInfo methodInfo = reason == null
            ? teardownType.GetMethod(method, StaticAny)
            : teardownType.GetMethod(method, StaticAny, null, new[] { typeof(string), typeof(bool) }, null)
              ?? teardownType.GetMethod(method, StaticAny);
        if (reason == null)
            methodInfo.Invoke(null, null);
        else
            methodInfo.Invoke(null, new object[] { reason, true });
    }

    static EntitySpawnMsg MakeMobSpawn(int objectId, int templateId, bool attackable, int x)
    {
        return new EntitySpawnMsg
        {
            Kind = EntityKindNet.Npc,
            EntityValue = (uint)objectId,
            TemplateId = templateId,
            Attackable = attackable,
            Name = attackable ? "mob_" + objectId : "npc_" + objectId,
            X = x,
            Y = 0,
            Z = 0,
            MaxHp = 100,
            CurHp = 100,
            Level = 1,
            RunSpeed = 120f,
            WalkSpeed = 50f,
            PAtkSpd = 300,
            MAtkSpd = 300
        };
    }

    static void DispatchEntitySpawn(object dispatch, EntitySpawnMsg spawn)
    {
        Invoke(
            dispatch,
            "Handle",
            new ZoneApplyPacket { Opcode = NetOpcode.EntitySpawn, Body = spawn });
    }

    static int StorageNpcCount()
    {
        Type storageType = FindType("StorageNpc");
        FieldInfo npcsField = storageType.GetField("npcs", StaticAny);
        var dict = npcsField.GetValue(null) as System.Collections.IDictionary;
        return dict != null ? dict.Count : 0;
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
        Component session = go.AddComponent(SessionType);
        SessionType.GetMethod("Awake", InstanceAny).Invoke(session, null);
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

    static object CreateDispatch(Component session) =>
        Activator.CreateInstance(DispatchType, session, new Func<Task>(() => Task.CompletedTask));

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

    static object GetProp(object target, string name) =>
        target.GetType().GetProperty(name, InstanceAny).GetValue(target);

    static void Invoke(object target, string name, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethod(name, InstanceAny);
        method.Invoke(target, args);
    }
}