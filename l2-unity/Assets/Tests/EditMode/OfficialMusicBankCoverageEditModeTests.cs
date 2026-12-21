using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// EditMode contract matches pr-sanity <c>build_official_music_bank_events.py --check</c>:
/// every committed TSV row must resolve in Music.bank at runtime.
/// Full MusicVolume coverage is audited separately via the same script's <c>--audit</c> (#2537).
/// </summary>
public sealed class OfficialMusicBankCoverageEditModeTests
{
    const string MusicBankGuid = "ad9e8f2b-af5b-4194-af12-590617ccf463";

    [SetUp]
    public void SetUp()
    {
        OfficialMusicInfo.ClearForTests();
        OfficialMusicBankEvents.ClearForTests();
        OfficialMusicVolumeTable.ClearForTests();
    }

    [TearDown]
    public void TearDown()
    {
        OfficialMusicInfo.ClearForTests();
        OfficialMusicBankEvents.ClearForTests();
        OfficialMusicVolumeTable.ClearForTests();
    }

    [Test]
    public void Committed_official_music_bank_event_rows_resolve_in_Music_bank()
    {
        string path = Path.Combine(Application.streamingAssetsPath, OfficialMusicBankEvents.RelativePath);
        Assert.IsTrue(File.Exists(path), path);
        string text = File.ReadAllText(path);
        using var reader = new StringReader(text);
        Assert.AreEqual("track\tevent_path", reader.ReadLine());
        string line;
        int count = 0;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            string[] cols = line.Split('\t');
            Assert.AreEqual(2, cols.Length, line);
            string track = cols[0];
            string expectedPath = cols[1];
            Assert.IsTrue(
                OfficialMusicBankEvents.TryResolve(track, out string actual, out string err),
                track + ": " + err);
            Assert.AreEqual(expectedPath, actual, track);
            count++;
        }

        Assert.Greater(count, 0, "official-music-bank-events.tsv must list at least one mapped track");
    }

    [Test]
    public void Confirmed_music_bank_tracks_resolve_to_real_fmod_events()
    {
        OfficialMusicBankEvents.LoadFrom(
            File.ReadAllText(Path.Combine(Application.streamingAssetsPath, OfficialMusicBankEvents.RelativePath)),
            "prod://bank");

        var expected = new Dictionary<string, string>
        {
            { "S16_L", "event:/Music/17_25/17_25_weaponsmith" },
            { "s16_l", "event:/Music/17_25/17_25_weaponsmith" },
            { "S16_D", "event:/Music/17_25/17_25_grocery" },
            { "S15_L", "event:/Music/17_25/17_25_church" },
            { "S02_F", "event:/Music/17_25/17_25_magic" },
            { "S04_F", "event:/Music/17_25/17_25_elvenruins" },
            { "S11_F", "event:/Music/17_25/17_25_warriorguild" },
            { "S13_F", "event:/Music/17_25/17_25_harbour" },
            { "T20_F", "event:/Music/17_25/17_25_warehouse" },
            { "NT_Speaking", "event:/Music/17_25/17_25_talkingisland" },
            { "NT_Oren", "event:/Music/l2_lobby/nt_oren" },
            { "INTRO", "event:/Music/l2_lobby/intro" },
            { "CT_Human", "event:/Music/l2_lobby/ct_human" },
            { "CT_Elf", "event:/Music/l2_lobby/ct_elf" },
            { "CT_DarkElf", "event:/Music/l2_lobby/ct_darkelf" },
            { "CT_Orc", "event:/Music/l2_lobby/ct_orc" },
            { "CT_Dwarf", "event:/Music/l2_lobby/ct_dwarf" },
        };

        foreach (KeyValuePair<string, string> pair in expected)
        {
            Assert.IsTrue(
                OfficialMusicBankEvents.TryResolve(pair.Key, out string path, out string error),
                "Expected track \"" + pair.Key + "\" to resolve, got: " + error);
            Assert.AreEqual(pair.Value, path, "Track \"" + pair.Key + "\" resolved to wrong FMOD event path");
        }
    }

    [Test]
    public void Every_committed_music_bank_mapping_matches_verified_bank_event()
    {
        string tsvPath = Path.Combine(Application.streamingAssetsPath, OfficialMusicBankEvents.RelativePath);
        string[] lines = File.ReadAllLines(tsvPath);
        Assert.Greater(lines.Length, 1, "official-music-bank-events.tsv must not be empty");

        string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        string fmodMeta = Path.Combine(repoRoot, "l2-unity-fmod", "Metadata");
        Dictionary<string, Guid> fmodEvents = Directory.Exists(fmodMeta)
            ? LoadMusicBankEventGuids(fmodMeta)
            : null;
        byte[] musicBank = File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath, "Music.bank"));
        byte[] stringsBank = File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath, "Master.strings.bank"));

        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                continue;
            string[] cols = line.Split('\t');
            Assert.GreaterOrEqual(cols.Length, 2, "Malformed TSV row " + (i + 1));
            string eventPath = cols[1];
            StringAssert.StartsWith("event:/Music/", eventPath);
            Assert.IsFalse(
                eventPath.StartsWith("event:/Music/Interior/", StringComparison.OrdinalIgnoreCase),
                "Invented Interior event path must not exist in TSV: " + eventPath);

            if (fmodEvents != null)
            {
                Assert.IsTrue(
                    fmodEvents.TryGetValue(eventPath, out Guid guid),
                    "TSV event path not found in l2-unity-fmod Metadata: " + eventPath);
                byte[] guidBytes = guid.ToByteArray();
                Assert.IsTrue(ContainsBytes(musicBank, guidBytes), "Event GUID missing from Music.bank: " + eventPath);
                Assert.IsTrue(ContainsBytes(stringsBank, guidBytes), "Event GUID missing from Master.strings.bank: " + eventPath);
            }
        }

        IReadOnlyList<string> missing = OfficialMusicVolumeBankCoverage.CollectUnresolvedMusicVolumeTracks();
        Assert.IsFalse(ContainsIgnoreCase(missing, "S16_L"), "S16_L must be resolved, not unresolved");
        Assert.IsFalse(ContainsIgnoreCase(missing, "NT_Speaking"), "NT_Speaking must be resolved, not unresolved");
        Assert.IsFalse(ContainsIgnoreCase(missing, "T20_F"), "T20_F must be resolved, not unresolved");
    }

    static bool ContainsIgnoreCase(IReadOnlyList<string> items, string target)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (string.Equals(items[i], target, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    static bool ContainsBytes(byte[] haystack, byte[] needle)
    {
        if (haystack == null || needle == null || needle.Length == 0 || haystack.Length < needle.Length)
            return false;
        int limit = haystack.Length - needle.Length;
        for (int i = 0; i <= limit; i++)
        {
            int j = 0;
            while (j < needle.Length && haystack[i + j] == needle[j])
                j++;
            if (j == needle.Length)
                return true;
        }
        return false;
    }

    static Dictionary<string, Guid> LoadMusicBankEventGuids(string fmodMetaDir)
    {
        var guidRegex = new Regex(@"\{([0-9a-fA-F-]{36})\}");
        var folders = new Dictionary<string, (string Name, string Parent)>(StringComparer.OrdinalIgnoreCase);
        string folderDir = Path.Combine(fmodMetaDir, "EventFolder");
        foreach (string file in Directory.GetFiles(folderDir, "*.xml"))
        {
            XDocument doc = XDocument.Load(file);
            foreach (XElement obj in doc.Descendants("object"))
            {
                if ((string)obj.Attribute("class") != "EventFolder")
                    continue;
                string id = ((string)obj.Attribute("id") ?? "").Trim('{', '}');
                string name = "";
                foreach (XElement prop in obj.Elements("property"))
                {
                    if ((string)prop.Attribute("name") == "name")
                        name = prop.Element("value")?.Value ?? "";
                }
                string parent = null;
                foreach (XElement rel in obj.Elements("relationship"))
                {
                    if ((string)rel.Attribute("name") != "folder")
                        continue;
                    string dest = rel.Element("destination")?.Value ?? "";
                    Match m = guidRegex.Match(dest);
                    if (m.Success)
                        parent = m.Groups[1].Value;
                }
                if (!string.IsNullOrEmpty(id))
                    folders[id] = (name, parent);
            }
        }

        var result = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        string eventDir = Path.Combine(fmodMetaDir, "Event");
        foreach (string file in Directory.GetFiles(eventDir, "*.xml"))
        {
            XDocument doc = XDocument.Load(file);
            XElement ev = null;
            foreach (XElement obj in doc.Descendants("object"))
            {
                if ((string)obj.Attribute("class") == "Event")
                {
                    ev = obj;
                    break;
                }
            }
            if (ev == null)
                continue;

            bool inMusicBank = false;
            string folderGuid = null;
            foreach (XElement rel in ev.Elements("relationship"))
            {
                string relName = (string)rel.Attribute("name");
                if (relName == "banks")
                {
                    foreach (XElement dest in rel.Elements("destination"))
                    {
                        if ((dest.Value ?? "").IndexOf(MusicBankGuid, StringComparison.OrdinalIgnoreCase) >= 0)
                            inMusicBank = true;
                    }
                }
                else if (relName == "folder")
                {
                    Match m = guidRegex.Match(rel.Element("destination")?.Value ?? "");
                    if (m.Success)
                        folderGuid = m.Groups[1].Value;
                }
            }

            if (!inMusicBank || string.IsNullOrEmpty(folderGuid))
                continue;

            string eventName = "";
            foreach (XElement prop in ev.Elements("property"))
            {
                if ((string)prop.Attribute("name") == "name")
                    eventName = prop.Element("value")?.Value ?? "";
            }
            string idStr = ((string)ev.Attribute("id") ?? "").Trim('{', '}');
            if (string.IsNullOrEmpty(eventName) || !Guid.TryParse(idStr, out Guid parsedGuid))
                continue;

            var parts = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string cur = folderGuid;
            while (!string.IsNullOrEmpty(cur) && seen.Add(cur) && folders.TryGetValue(cur, out var entry))
            {
                if (!string.IsNullOrEmpty(entry.Name))
                    parts.Add(entry.Name);
                cur = entry.Parent;
            }
            parts.Reverse();
            if (parts.Count == 0 || parts[0] != "Music")
                continue;

            parts.Add(eventName);
            string eventPath = "event:/" + string.Join("/", parts);
            result[eventPath] = parsedGuid;
        }

        return result;
    }
}
