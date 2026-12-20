using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Audits MusicVolume nMusicID → musicinfo → Music.bank event resolution for EditMode coverage.
/// </summary>
public static class OfficialMusicVolumeBankCoverage
{
    public static IReadOnlyList<string> CollectUnresolvedMusicVolumeTracks()
    {
        OfficialMusicInfo.ClearForTests();
        OfficialMusicBankEvents.ClearForTests();
        OfficialMusicVolumeTable.ClearForTests();
        OfficialMusicVolumeTable.Load();

        var missing = new List<string>();
        var seen = new HashSet<string>();
        IReadOnlyList<OfficialMusicVolumeTable.Volume> volumes = OfficialMusicVolumeTable.AllEntries;
        for (int v = 0; v < volumes.Count; v++)
        {
            CollectForId(volumes[v].musicId, missing, seen);
            if (volumes[v].hasNightMusic && volumes[v].nightMusicId != 0)
                CollectForId(volumes[v].nightMusicId, missing, seen);
        }
        return missing;
    }

    static void CollectForId(int musicId, List<string> missing, HashSet<string> seen)
    {
        IReadOnlyList<string> tracks = OfficialMusicInfo.TracksFor(musicId);
        for (int i = 0; i < tracks.Count; i++)
        {
            string track = tracks[i];
            if (string.IsNullOrEmpty(track) || !seen.Add(track))
                continue;
            if (OfficialMusicBankEvents.TryResolve(track, out _, out _))
                continue;
            missing.Add(track);
        }
    }

    /// <summary>Orc Village MusicVolume10 uses nMusicID 181408 → T14_F.</summary>
    public static bool TryGetOrcVillageT14F(out string eventPath)
    {
        eventPath = null;
        if (!OfficialMusicBankEvents.TryResolve("T14_F", out eventPath, out _))
            return false;
        return true;
    }
}