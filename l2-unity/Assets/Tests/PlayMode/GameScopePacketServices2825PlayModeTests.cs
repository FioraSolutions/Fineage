using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2825 PR B: PlayMode assembly smoke for game-scope *PacketServices restart paths.</summary>
public sealed class GameScopePacketServices2825PlayModeTests
{
    [UnityTest]
    public IEnumerator Teardown_clears_controller_game_domain_and_second_bind_restores()
    {
        var root = new GameObject("pm-2825-root");
        World world = root.AddComponent<World>();
        PlayerController player = root.AddComponent<PlayerController>();
        player.Initialize();
        TargetManager targets = root.AddComponent<TargetManager>();
        PlayerEntity local = root.AddComponent<PlayerEntity>();
        AnimationManager anim = new AnimationManager();
        var busGo = new GameObject("pm-2825-bus");
        busGo.transform.SetParent(root.transform);
        EventBus bus = busGo.AddComponent<EventBus>();

        ControllerPacketServices.Bind(
            gameWorld: world,
            player: player,
            targets: targets,
            animations: anim,
            bus: bus);
        GamePacketServices.Bind(gameWorld: world, bus: bus, animations: anim);
        DomainPacketServices.Bind(localPlayer: local);

        Assert.IsNotNull(ControllerPacketServices.GameWorld);
        Assert.IsNotNull(DomainPacketServices.LocalPlayer);

        ControllerPacketServices.UnbindGameScope();
        GamePacketServices.UnbindGameScope();
        DomainPacketServices.UnbindGameScope();

        Assert.IsTrue(ReferenceEquals((object)ControllerPacketServices.GameWorld, null));
        Assert.IsTrue(ReferenceEquals((object)DomainPacketServices.LocalPlayer, null));

        var root2 = new GameObject("pm-2825-root-2");
        World world2 = root2.AddComponent<World>();
        PlayerController player2 = root2.AddComponent<PlayerController>();
        player2.Initialize();
        TargetManager targets2 = root2.AddComponent<TargetManager>();
        PlayerEntity local2 = root2.AddComponent<PlayerEntity>();
        ControllerPacketServices.Bind(gameWorld: world2, player: player2, targets: targets2, bus: bus);
        GamePacketServices.Bind(gameWorld: world2, bus: bus);
        DomainPacketServices.Bind(localPlayer: local2);

        Assert.AreSame(world2, ControllerPacketServices.GameWorld);
        Assert.AreSame(local2, DomainPacketServices.LocalPlayer);
        Assert.IsNotNull(GamePacketServices.Bus);

        Object.Destroy(root);
        Object.Destroy(root2);
        yield return null;
    }
}