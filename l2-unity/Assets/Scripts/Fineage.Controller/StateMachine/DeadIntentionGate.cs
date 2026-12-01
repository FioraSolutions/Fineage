/// <summary>
/// A pawn in <see cref="PlayerState.DEAD"/> leaves it only through Revive (<c>PlayerWorldApply.OnRevive</c> →
/// <see cref="PlayerState.REBIRTH"/>), like Pawn.uc bDead: only the server's Revive ends death.
/// Swing/cast callbacks that are still armed when the Die packet lands (attack SMB exit, hit callbacks,
/// cast end) call ChangeIntention(IDLE); accepted, they stand the corpse up before the death clip and its
/// AnimNotify sounds play. The state machine consults this gate for every intention change.
/// </summary>
public static class DeadIntentionGate
{
    public static bool Allows(PlayerState current, Intention requested)
    {
        return current != PlayerState.DEAD || requested == Intention.INTENTION_DEAD;
    }
}
