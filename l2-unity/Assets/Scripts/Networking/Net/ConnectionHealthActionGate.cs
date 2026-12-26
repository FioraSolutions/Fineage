/// <summary>Player actions that are dropped (not queued) while the zone link is stalled or disconnected (#2897).</summary>
public static class ConnectionHealthActionGate
{
    public static bool IsPlayerAction(INetworkCommand command)
    {
        return command is MoveToCommand
            || command is ClickActionCommand
            || command is ZonePickupRequestCommand
            || command is RequestMagicSkillUseCommand;
    }
}
