using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2825: game-scope static *PacketServices teardown and Unity-safe getters.</summary>
public sealed class GameScopePacketServicesTeardown2825EditModeTests
{
    static readonly (Type Type, string[] PreservedStaticFields)[] AuditTypes =
    {
        (typeof(NetworkingPacketServices), new[] { "_manager", "_login", "_events", "_session", "_loginWindow" }),
        (typeof(WorldApplyPacketServices), Array.Empty<string>()),
        (typeof(ItemPacketServices), Array.Empty<string>()),
        (typeof(AnimationPacketServices), Array.Empty<string>()),
        (typeof(LocatorApplyIncomingPacketServices), Array.Empty<string>()),
        (typeof(QueueApplyIncomingPacketServices), new[] { "_events" }),
        (typeof(CombatPacketServices), Array.Empty<string>()),
        (typeof(ServicePacketServices), Array.Empty<string>()),
        (typeof(StatsConverterPacketServices), Array.Empty<string>()),
        (typeof(ActionAvailabilityPacketServices), Array.Empty<string>()),
    };

    [SetUp]
    public void SetUp() => TearDownAll();

    [TearDown]
    public void TearDownAll()
    {
        NetworkingPacketServices.UnbindGameScope();
        WorldApplyPacketServices.UnbindGameScope();
        ItemPacketServices.UnbindGameScope();
        AnimationPacketServices.UnbindGameScope();
        LocatorApplyIncomingPacketServices.UnbindGameScope();
        QueueApplyIncomingPacketServices.UnbindGameScope();
        CombatPacketServices.UnbindGameScope();
        ServicePacketServices.UnbindGameScope();
        StatsConverterPacketServices.UnbindGameScope();
        ActionAvailabilityPacketServices.UnbindGameScope();
        ApplyServices.Reset();
        EventProcessor.DiscardPendingGameApplies();
    }

    static GameLifetimeScope CreateScope(string name)
    {
        var go = new GameObject(name);
        go.SetActive(false);
        GameLifetimeScope scope = go.AddComponent<GameLifetimeScope>();
        scope.autoRun = false;
        go.SetActive(true);
        return scope;
    }

    [Test]
    public void Destroyed_world_raw_static_ref_non_null_but_getter_is_csharp_null()
    {
        var go = new GameObject("world-host");
        World world = go.AddComponent<World>();
        NetworkingPacketServices.Bind(world: world);

        object raw = GetStaticField(typeof(NetworkingPacketServices), "_world");
        UnityEngine.Object.DestroyImmediate(go);

        Assert.IsFalse(ReferenceEquals(raw, null), "Unity destroy leaves a non-null managed reference");
        Assert.IsTrue(ReferenceEquals((object)NetworkingPacketServices.GameWorld, null));
    }

    [Test]
    public void Interface_typed_animation_manager_getter_returns_csharp_null_after_destroy()
    {
        var go = new GameObject("anim");
        var manager = go.AddComponent<AnimationManager>();
        IAnimationManager iface = manager;
        AnimationPacketServices.Bind(animations: manager);

        UnityEngine.Object.DestroyImmediate(go);
        Assert.IsTrue(ReferenceEquals((object)AnimationPacketServices.Animations, null));
    }

    [Test]
    public void Teardown_clears_registered_game_scope_static_fields()
    {
        GameLifetimeScope scope = CreateScope("teardown-audit");
        int id = GameScopeBindingOwner.BeginScope(scope);
        var worldGo = new GameObject("w");
        World world = worldGo.AddComponent<World>();
        NetworkingPacketServices.Bind(world: world);
        WorldApplyPacketServices.Bind(gameWorld: world);
        LocatorApplyIncomingPacketServices.Bind(gameWorld: world);
        GameScopeBindingOwner.MarkBuildCompleted(scope, id);

        GameScopePacketServicesRegistry.TeardownIfOwner(scope);

        AssertNoGameScopeStaticFields(scope);
        UnityEngine.Object.DestroyImmediate(scope.gameObject);
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    [Test]
    public void Teardown_without_finished_build_is_no_op()
    {
        GameLifetimeScope scope = CreateScope("incomplete");
        GameScopeBindingOwner.BeginScope(scope);
        var worldGo = new GameObject("w");
        World world = worldGo.AddComponent<World>();
        NetworkingPacketServices.Bind(world: world);

        GameScopePacketServicesRegistry.TeardownIfOwner(scope);

        Assert.IsFalse(ReferenceEquals(GetStaticField(typeof(NetworkingPacketServices), "_world"), null));
        UnityEngine.Object.DestroyImmediate(scope.gameObject);
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    [Test]
    public void Teardown_called_twice_is_safe()
    {
        GameLifetimeScope scope = CreateScope("twice");
        int id = GameScopeBindingOwner.BeginScope(scope);
        var worldGo = new GameObject("w");
        World world = worldGo.AddComponent<World>();
        NetworkingPacketServices.Bind(world: world);
        GameScopeBindingOwner.MarkBuildCompleted(scope, id);

        Assert.DoesNotThrow(() => GameScopePacketServicesRegistry.TeardownIfOwner(scope));
        Assert.DoesNotThrow(() => GameScopePacketServicesRegistry.TeardownIfOwner(scope));

        UnityEngine.Object.DestroyImmediate(scope.gameObject);
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    [Test]
    public void Overlapping_scopes_old_teardown_leaves_new_bindings()
    {
        GameLifetimeScope older = CreateScope("older");
        int oldId = GameScopeBindingOwner.BeginScope(older);
        var oldGo = new GameObject("old-world");
        World oldWorld = oldGo.AddComponent<World>();
        NetworkingPacketServices.Bind(world: oldWorld);
        GameScopeBindingOwner.MarkBuildCompleted(older, oldId);

        GameLifetimeScope newer = CreateScope("newer");
        int newId = GameScopeBindingOwner.BeginScope(newer);
        var newGo = new GameObject("new-world");
        World newWorld = newGo.AddComponent<World>();
        NetworkingPacketServices.Bind(world: newWorld);
        GameScopeBindingOwner.MarkBuildCompleted(newer, newId);

        GameScopePacketServicesRegistry.TeardownIfOwner(older);

        Assert.IsTrue(ReferenceEquals(GetStaticField(typeof(NetworkingPacketServices), "_world"), newWorld));

        GameScopePacketServicesRegistry.TeardownIfOwner(newer);
        Assert.IsTrue(ReferenceEquals(GetStaticField(typeof(NetworkingPacketServices), "_world"), null));

        UnityEngine.Object.DestroyImmediate(older.gameObject);
        UnityEngine.Object.DestroyImmediate(newer.gameObject);
        UnityEngine.Object.DestroyImmediate(oldGo);
        UnityEngine.Object.DestroyImmediate(newGo);
    }

    [Test]
    public void Queued_packet_discarded_on_teardown_does_not_run()
    {
        var host = new GameObject("events");
        EventProcessor events = host.AddComponent<EventProcessor>();
        NetworkingPacketServices.Bind(events: events);
        QueueApplyIncomingPacketServices.Bind(
            applyQueue: new PacketApplyQueue(new EventProcessorApplyPump(events)),
            events: events);

        bool ran = false;
        QueueApplyIncomingPacketServices.Queue(() => ran = true);

        GameLifetimeScope scope = CreateScope("queue");
        int id = GameScopeBindingOwner.BeginScope(scope);
        GameScopeBindingOwner.MarkBuildCompleted(scope, id);
        GameScopePacketServicesRegistry.TeardownIfOwner(scope);

        events.SendMessage("Update");
        Assert.IsFalse(ran);

        UnityEngine.Object.DestroyImmediate(host);
        UnityEngine.Object.DestroyImmediate(scope.gameObject);
    }

    [Test]
    public void App_ddol_fields_preserved_after_game_scope_teardown()
    {
        var sessionGo = new GameObject("session");
        var session = sessionGo.AddComponent<NetSession>();
        var eventsGo = new GameObject("events");
        var events = eventsGo.AddComponent<EventProcessor>();

        NetworkingPacketServices.Bind(session: session, events: events);
        object sessionBefore = GetStaticField(typeof(NetworkingPacketServices), "_session");
        object eventsBefore = GetStaticField(typeof(NetworkingPacketServices), "_events");

        GameLifetimeScope scope = CreateScope("ddol");
        int id = GameScopeBindingOwner.BeginScope(scope);
        var worldGo = new GameObject("w");
        World world = worldGo.AddComponent<World>();
        NetworkingPacketServices.Bind(world: world);
        GameScopeBindingOwner.MarkBuildCompleted(scope, id);
        GameScopePacketServicesRegistry.TeardownIfOwner(scope);

        Assert.IsTrue(ReferenceEquals(sessionBefore, GetStaticField(typeof(NetworkingPacketServices), "_session")));
        Assert.IsTrue(ReferenceEquals(eventsBefore, GetStaticField(typeof(NetworkingPacketServices), "_events")));

        UnityEngine.Object.DestroyImmediate(sessionGo);
        UnityEngine.Object.DestroyImmediate(eventsGo);
        UnityEngine.Object.DestroyImmediate(scope.gameObject);
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    [Test]
    public void Fault_isolation_one_throwing_step_still_clears_other_fields()
    {
        GameLifetimeScope scope = CreateScope("fault");
        int id = GameScopeBindingOwner.BeginScope(scope);
        var worldGo = new GameObject("w");
        World world = worldGo.AddComponent<World>();
        NetworkingPacketServices.Bind(world: world);
        LocatorApplyIncomingPacketServices.Bind(gameWorld: world);
        GameScopeBindingOwner.MarkBuildCompleted(scope, id);

        var failures = new List<Exception>();
        foreach ((string name, Action unbind) in GameScopePacketServicesRegistry.RegisteredUnbindSteps)
        {
            if (name == "LocatorApplyIncomingPacketServices.UnbindGameScope")
            {
                failures.Add(new InvalidOperationException("test throw"));
                continue;
            }

            try
            {
                unbind();
            }
            catch (Exception ex)
            {
                failures.Add(ex);
            }
        }

        Assert.AreEqual(1, failures.Count);
        Assert.IsTrue(ReferenceEquals(GetStaticField(typeof(NetworkingPacketServices), "_world"), null));

        UnityEngine.Object.DestroyImmediate(scope.gameObject);
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    static object GetStaticField(Type type, string name)
    {
        FieldInfo field = type.GetField(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(field, "Missing static field " + type.Name + "." + name);
        return field.GetValue(null);
    }

    static void AssertNoGameScopeStaticFields(GameLifetimeScope scope)
    {
        foreach ((Type type, string[] preserved) in AuditTypes)
        {
            FieldInfo[] fields = type.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            var preservedSet = new HashSet<string>(preserved, StringComparer.Ordinal);
            foreach (FieldInfo field in fields)
            {
                if (preservedSet.Contains(field.Name))
                    continue;
                if (!field.FieldType.IsClass)
                    continue;
                object value = field.GetValue(null);
                if (value == null)
                    continue;
                Assert.Fail(
                    scope.name
                    + " teardown left "
                    + type.Name
                    + "."
                    + field.Name
                    + " non-null");
            }
        }
    }

    [UnityTest]
    public IEnumerator PlayMode_restart_cycle_rebinds_fresh_world()
    {
        yield return new EnterPlayMode();

        GameLifetimeScope scopeA = CreateScope("play-a");
        int idA = GameScopeBindingOwner.BeginScope(scopeA);
        var goA = new GameObject("world-a");
        World worldA = goA.AddComponent<World>();
        NetworkingPacketServices.Bind(world: worldA);
        GameScopeBindingOwner.MarkBuildCompleted(scopeA, idA);

        GameScopePacketServicesRegistry.TeardownIfOwner(scopeA);
        UnityEngine.Object.Destroy(scopeA.gameObject);
        yield return null;

        GameLifetimeScope scopeB = CreateScope("play-b");
        int idB = GameScopeBindingOwner.BeginScope(scopeB);
        var goB = new GameObject("world-b");
        World worldB = goB.AddComponent<World>();
        NetworkingPacketServices.Bind(world: worldB);
        GameScopeBindingOwner.MarkBuildCompleted(scopeB, idB);

        Assert.IsTrue(ReferenceEquals(GetStaticField(typeof(NetworkingPacketServices), "_world"), worldB));
        Assert.IsTrue(ReferenceEquals((object)NetworkingPacketServices.GameWorld, worldB));

        GameScopePacketServicesRegistry.TeardownIfOwner(scopeB);
        UnityEngine.Object.Destroy(scopeB.gameObject);
        UnityEngine.Object.Destroy(goA);
        UnityEngine.Object.Destroy(goB);
        yield return new ExitPlayMode();
    }
}