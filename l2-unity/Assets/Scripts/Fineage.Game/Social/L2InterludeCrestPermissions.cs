/// <summary>Who may register or clear the clan crest in the clan window.</summary>
public static class L2InterludeCrestPermissions
{
    public static bool CanRegisterClanCrest(int selfObjectId, int localPrivileges)
    {
        if (NetClanBook.Shared.IsLeader(selfObjectId))
            return true;
        return (localPrivileges & ClanPrivileges.CP_CL_REGISTER_CREST) != 0;
    }
}