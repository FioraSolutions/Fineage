using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Explicit (Bind, Unbind) registry for game-scope static bridges (#2825). Add a pair here with every new GameScope bind.
/// </summary>
public static class GameScopePacketServicesRegistry
{
    static readonly (string Name, Action Unbind)[] UnbindSteps =
    {
        ("EventProcessor.DiscardPendingGameApplies", EventProcessor.DiscardPendingGameApplies),
        ("QueueApplyIncomingPacketServices.UnbindGameScope", QueueApplyIncomingPacketServices.UnbindGameScope),
        ("LocatorApplyIncomingPacketServices.UnbindGameScope", LocatorApplyIncomingPacketServices.UnbindGameScope),
        ("ApplyServices.Reset", ApplyServices.Reset),
        ("NetworkingPacketServices.UnbindGameScope", NetworkingPacketServices.UnbindGameScope),
        ("WorldApplyPacketServices.UnbindGameScope", WorldApplyPacketServices.UnbindGameScope),
        ("ItemPacketServices.UnbindGameScope", ItemPacketServices.UnbindGameScope),
        ("AnimationPacketServices.UnbindGameScope", AnimationPacketServices.UnbindGameScope),
        ("ActionAvailabilityPacketServices.UnbindGameScope", ActionAvailabilityPacketServices.UnbindGameScope),
        ("StatsConverterPacketServices.UnbindGameScope", StatsConverterPacketServices.UnbindGameScope),
        ("CombatPacketServices.UnbindGameScope", CombatPacketServices.UnbindGameScope),
        ("ServicePacketServices.UnbindGameScope", ServicePacketServices.UnbindGameScope),
        ("SharedMoveRoster.ClearSceneBinding", ClearSharedMoveScene),
    };

    public static IReadOnlyList<(string Name, Action Unbind)> RegisteredUnbindSteps => UnbindSteps;

    public static void TeardownIfOwner(GameLifetimeScope scope)
    {
        if (!GameScopeBindingOwner.ShouldTeardown(scope))
            return;

        if (scope.GameScopeTeardownRan)
            return;

        scope.MarkGameScopeTeardownRan();

        var failures = new List<Exception>();
        for (int i = 0; i < UnbindSteps.Length; i++)
        {
            (string name, Action unbind) = UnbindSteps[i];
            try
            {
                unbind();
            }
            catch (Exception ex)
            {
                failures.Add(ex);
                Debug.LogException(ex);
            }
        }

        if (failures.Count > 0)
        {
            Debug.LogError(
                "[GameScopePacketServicesRegistry] Teardown completed with "
                + failures.Count
                + " failing step(s). See logged exceptions above.");
        }
    }

    static void ClearSharedMoveScene()
    {
        if (!App.HasContainer)
            return;
        try
        {
            IMoveRoster roster = App.Resolve<IMoveRoster>();
            if (roster is SharedMoveRoster shared)
                shared.ClearSceneBinding();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "[GameScopePacketServicesRegistry] SharedMoveRoster.ClearSceneBinding failed.", ex);
        }
    }
}