using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public enum OfficialMusicSourceKind
{
    None = 0,
    FmodBankEvent = 1,
    OggStreamFile = 2
}

public readonly struct OfficialMusicResolution
{
    public OfficialMusicSourceKind Kind { get; }
    public string Target { get; }
    public string Track { get; }
    public string Error { get; }
    public bool Resolved => Kind != OfficialMusicSourceKind.None;

    public OfficialMusicResolution(OfficialMusicSourceKind kind, string target, string track, string error)
    {
        Kind = kind;
        Target = target;
        Track = track;
        Error = error;
    }
}

/// <summary>
/// Resolves official Interlude musicinfo track stems to local .ogg files on disk
/// (StreamingAssets/Music and, in Editor, l2-unity-fmod/Assets/Music) so retail tracks
/// not yet packed into Music.bank can stream cleanly through FMOD Core without rebuilding banks.
/// </summary>
public static class OfficialMusicOggCatalog
{
    static readonly object CacheLock = new object();
    static Dictionary<string, string> _defaultIndex;
    static string _defaultCacheKey;

    public static IReadOnlyList<string> DefaultSearchRoots()
    {
        var roots = new List<string>(2);
        string streaming = Application.streamingAssetsPath;
        if (!string.IsNullOrEmpty(streaming))
            roots.Add(Path.Combine(streaming, "Music"));
#if UNITY_EDITOR
        string dataPath = Application.dataPath;
        if (!string.IsNullOrEmpty(dataPath))
            roots.Add(Path.GetFullPath(Path.Combine(dataPath, "../../l2-unity-fmod/Assets/Music")));
#endif
        return roots;
    }

    public static bool TryResolve(string track, out string oggFilePath, out string error) =>
        TryResolveFromRoots(track, DefaultSearchRoots(), useCache: true, out oggFilePath, out error);

    public static bool TryResolveFromRoots(
        string track,
        IReadOnlyList<string> roots,
        out string oggFilePath,
        out string error) =>
        TryResolveFromRoots(track, roots, useCache: false, out oggFilePath, out error);

    static bool TryResolveFromRoots(
        string track,
        IReadOnlyList<string> roots,
        bool useCache,
        out string oggFilePath,
        out string error)
    {
        oggFilePath = null;
        error = null;
        if (string.IsNullOrWhiteSpace(track))
            return false;

        string stem = track.Trim();
        Dictionary<string, string> index = useCache ? GetDefaultIndex(roots) : BuildIndex(roots);
        if (!index.TryGetValue(stem, out string candidate))
            return false;

        if (!HasValidOggHeader(candidate, out string headerTag))
        {
            error = "OfficialMusicOggCatalog: invalid Ogg header \"" + headerTag + "\" for track=\"" + stem
                + "\" path=\"" + candidate + "\" (if L2SD, run tools/interlude-extract/import_interlude_music_ogg.py)";
            return false;
        }

        oggFilePath = candidate;
        return true;
    }

    public static bool HasValidOggHeader(string filePath, out string headerTag)
    {
        headerTag = "";
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            return false;

        var buf = new byte[4];
        using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            int read = fs.Read(buf, 0, 4);
            if (read < 4)
            {
                headerTag = "short(" + read + ")";
                return false;
            }
        }

        if (buf[0] == (byte)'O' && buf[1] == (byte)'g' && buf[2] == (byte)'g' && buf[3] == (byte)'S')
        {
            headerTag = "OggS";
            return true;
        }

        headerTag = System.Text.Encoding.ASCII.GetString(buf);
        return false;
    }

    static Dictionary<string, string> GetDefaultIndex(IReadOnlyList<string> roots)
    {
        string key = roots == null ? "" : string.Join("|", roots);
        lock (CacheLock)
        {
            if (_defaultIndex != null && string.Equals(_defaultCacheKey, key, StringComparison.Ordinal))
                return _defaultIndex;
            _defaultIndex = BuildIndex(roots);
            _defaultCacheKey = key;
            return _defaultIndex;
        }
    }

    static Dictionary<string, string> BuildIndex(IReadOnlyList<string> roots)
    {
        var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (roots == null)
            return index;

        for (int i = 0; i < roots.Count; i++)
        {
            string dir = roots[i];
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                continue;

            string[] files = Directory.GetFiles(dir, "*.ogg", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            for (int f = 0; f < files.Length; f++)
            {
                string stem = Path.GetFileNameWithoutExtension(files[f]);
                if (!string.IsNullOrEmpty(stem) && !index.ContainsKey(stem))
                    index[stem] = files[f];
            }
        }

        return index;
    }
}

/// <summary>
/// Resolves an OfficialMusicVolumeTable.Volume (respecting day/night musicId) to either
/// a GUID-verified Music.bank FMOD event or a local retail .ogg stream, or produces a
/// concrete fail-loud error naming the map, volume, nMusicID, and missing track(s).
/// </summary>
public static class OfficialMusicVolumeResolver
{
    public static int SelectMusicId(OfficialMusicVolumeTable.Volume volume, bool isNight)
    {
        if (volume == null)
            return 0;
        if (volume.hasNightMusic && isNight && volume.nightMusicId != 0)
            return volume.nightMusicId;
        return volume.musicId;
    }

    public static OfficialMusicResolution Resolve(
        OfficialMusicVolumeTable.Volume volume,
        bool isNight,
        IReadOnlyList<string> oggRoots = null)
    {
        if (volume == null)
            return new OfficialMusicResolution(OfficialMusicSourceKind.None, null, null, null);

        int musicId = SelectMusicId(volume, isNight);
        IReadOnlyList<string> tracks = OfficialMusicInfo.TracksFor(musicId);
        if (tracks.Count == 0)
        {
            string err = "OfficialMusicVolumePlayback: musicinfo has no tracks for nMusicID="
                + musicId + " map=\"" + volume.map + "\" name=\"" + volume.name + "\"";
            return new OfficialMusicResolution(OfficialMusicSourceKind.None, null, null, err);
        }

        for (int i = 0; i < tracks.Count; i++)
        {
            if (OfficialMusicBankEvents.TryResolve(tracks[i], out string eventPath, out _))
                return new OfficialMusicResolution(OfficialMusicSourceKind.FmodBankEvent, eventPath, tracks[i], null);
        }

        string firstOggError = null;
        for (int i = 0; i < tracks.Count; i++)
        {
            bool found = oggRoots != null
                ? OfficialMusicOggCatalog.TryResolveFromRoots(tracks[i], oggRoots, out string oggPath, out string oggError)
                : OfficialMusicOggCatalog.TryResolve(tracks[i], out oggPath, out oggError);
            if (found)
                return new OfficialMusicResolution(OfficialMusicSourceKind.OggStreamFile, oggPath, tracks[i], null);
            if (firstOggError == null && !string.IsNullOrEmpty(oggError))
                firstOggError = oggError;
        }

        if (!string.IsNullOrEmpty(firstOggError))
            return new OfficialMusicResolution(OfficialMusicSourceKind.None, null, tracks[0], firstOggError);

        string missing = "OfficialMusicVolumePlayback: no Music.bank event or StreamingAssets/Music/*.ogg for nMusicID="
            + musicId + " map=\"" + volume.map + "\" name=\"" + volume.name
            + "\" tracks=" + string.Join(",", tracks);
        return new OfficialMusicResolution(OfficialMusicSourceKind.None, null, tracks[0], missing);
    }
}
