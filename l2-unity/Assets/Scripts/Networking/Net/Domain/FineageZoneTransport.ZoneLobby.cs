public sealed partial class FineageZoneTransport : IZoneTransport
{
    public bool IsZoneLobbyActive
    {
        get
        {
            NetSession session = Session;
            return session != null && session.ZoneLobbyActive;
        }
    }

    public void BeginZoneLobbyRestartToCharacterSelect()
    {
        NetSession session = Session;
        if (session == null)
        {
            UnityEngine.Debug.LogError(
                "[Net] BeginZoneLobbyRestartToCharacterSelect: NetSession is not bound.");
            return;
        }

        session.BeginZoneLobbyRestartToCharacterSelect();
    }

    public void NotifyZoneLobbyFrontEndReady()
    {
        Session?.NotifyZoneLobbyFrontEndReady();
    }

    public void CloseZoneLobbyForRelogin()
    {
        Session?.CloseZoneLobbyForRelogin();
    }
}