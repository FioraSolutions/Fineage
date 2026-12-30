/// <summary>
/// Forwards enter-world success/failure to the char-select window when it is open.
/// </summary>
public static class CharSelectEnterWorld
{
    public static bool IsEntering =>
        LoginPacketServices.CharSelect != null && LoginPacketServices.CharSelect.IsEnteringWorld;

    public static void Failed(string message)
    {
        NetSession session = NetSession.TryGetBound();
        session?.EndHandoffConnect();

        string line = string.IsNullOrWhiteSpace(message)
            ? "Could not enter the world. Try again."
            : message.Trim();
        CharSelectNetworkPhase.MarkFailed(line);
        WorldEntryFailureDispatcher.Report(line, CharSelectNetworkPhaseResult.Failed);
        if (WorldEntryFailureDispatcher.PreSpawnFailure == null
            && LoginPacketServices.CharSelect != null)
            LoginPacketServices.CharSelect.NotifyEnterWorldFailed(line);
    }

    public static void Succeeded()
    {
        NetSession.TryGetBound()?.EndHandoffConnect();
        CharSelectNetworkPhase.MarkSpawned();
        if (LoginPacketServices.CharSelect != null)
            LoginPacketServices.CharSelect.NotifyEnterWorldSucceeded();
    }
}