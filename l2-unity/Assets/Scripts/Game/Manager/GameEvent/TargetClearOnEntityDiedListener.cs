using System;

/// <summary>
/// Subscribes to <see cref="EntityDiedEvent"/> and ends the auto-attack selection (#143).
/// </summary>
/// <remarks>
/// Interlude keeps the clicked pawn selected after it dies: the corpse stays a legal target until it decays, so corpse
/// skills (Sweeper, Corpse Life Drain/Burst/Plague, Corpse Scatter) can still be cast on it. Only the attack loop stops.
/// The selection itself is dropped later by <see cref="TargetManager"/> once the corpse leaves the world
/// (<c>DeleteObject</c> → spawn catalog removal), never by the death packet.
/// </remarks>
public sealed class TargetClearOnEntityDiedListener : IDisposable
{
    private readonly IDisposable _subscription;

    public TargetClearOnEntityDiedListener(IGameEventBus gameEvents)
    {
        if (gameEvents == null)
            throw new ArgumentNullException(nameof(gameEvents));

        _subscription = gameEvents.Subscribe<EntityDiedEvent>(OnEntityDied);
    }

    private void OnEntityDied(EntityDiedEvent e)
    {
        TargetManager targets = GameEventPacketServices.Targets;
        if (targets == null)
            return;

        if (!targets.HasAttackTarget())
            return;

        TargetData attack = targets.AttackTarget;
        int attackId = attack != null && attack.Identity != null ? attack.Identity.Id : -1;
        if (attackId == e.ObjectId)
            targets.ClearAttackTarget();
    }

    public void Dispose()
    {
        _subscription?.Dispose();
    }
}
