using System.Collections.Generic;

/// <summary>Safe list prep for first lobby roster before any prior spawn.</summary>
public static class LobbyRosterPawnListPrep
{
    public static List<UnityEngine.GameObject> EnsurePawnList(List<UnityEngine.GameObject> list)
    {
        return list ?? new List<UnityEngine.GameObject>();
    }
}