using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Lobby music per front-end screen from retail Interlude <c>system/ALAudio.int</c> [LobbySound] (#2788, PR #2799).
/// </summary>
public sealed class LobbyMusic2788EditModeTests
{
    const string LobbyMusicBankGuid = "07c1d97e-6d00-4deb-ab1e-8fbb98f08c61";
    const string MusicBankGuid = "ad9e8f2b-af5b-4194-af12-590617ccf463";

    static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
    static string FmodMeta => Path.Combine(RepoRoot, "l2-unity-fmod", "Metadata");

    [TestCase(GameState.LOGIN_SCREEN, null, AudioMusicIds.LobbyLogInFmodPath)]
    [TestCase(GameState.SERVER_LIST, null, AudioMusicIds.LobbyLogInFmodPath)]
    [TestCase(GameState.CHAR_SELECT, null, AudioMusicIds.LobbyCharSelectFmodPath)]
    [TestCase(GameState.CHAR_CREATION, null, AudioMusicIds.LobbyCharCreateFmodPath)]
    [TestCase(GameState.CHAR_CREATION, "", AudioMusicIds.LobbyCharCreateFmodPath)]
    [TestCase(GameState.CHAR_CREATION, "Human", AudioMusicIds.LobbyCharCreateHumanFmodPath)]
    [TestCase(GameState.CHAR_CREATION, "Elf", AudioMusicIds.LobbyCharCreateElfFmodPath)]
    [TestCase(GameState.CHAR_CREATION, "Dark Elf", AudioMusicIds.LobbyCharCreateDarkElfFmodPath)]
    [TestCase(GameState.CHAR_CREATION, "Orc", AudioMusicIds.LobbyCharCreateOrcFmodPath)]
    [TestCase(GameState.CHAR_CREATION, "Dwarf", AudioMusicIds.LobbyCharCreateDwarfFmodPath)]
    [TestCase(GameState.CHAR_SELECT, "Orc", AudioMusicIds.LobbyCharSelectFmodPath)]
    public void Screen_maps_to_retail_lobby_track(GameState state, string race, string expected)
    {
        Assert.AreEqual(expected, LoginForestMusic.ResolveScreenEventPath(state, race));
    }

    [Test]
    public void Every_char_create_race_label_has_its_theme()
    {
        var expected = new Dictionary<string, string>
        {
            { "Human", "event:/Music/l2_lobby/ct_human" },
            { "Elf", "event:/Music/l2_lobby/ct_elf" },
            { "Dark Elf", "event:/Music/l2_lobby/ct_darkelf" },
            { "Orc", "event:/Music/l2_lobby/ct_orc" },
            { "Dwarf", "event:/Music/l2_lobby/ct_dwarf" },
        };

        CollectionAssert.AreEquivalent(expected.Keys, LobbyRaceCatalog.RaceNames);
        foreach (KeyValuePair<string, string> pair in expected)
            Assert.AreEqual(pair.Value, LoginForestMusic.CharCreateRaceEventPath(pair.Key), pair.Key);

        Assert.IsNull(LoginForestMusic.CharCreateRaceEventPath(null));
        Assert.IsNull(LoginForestMusic.CharCreateRaceEventPath("Kamael"));
    }

    [TestCase("ls01_f", LobbyMusicBankGuid)]
    [TestCase("ns04_f", LobbyMusicBankGuid)]
    [TestCase("nt_oren", MusicBankGuid)]
    [TestCase("ct_human", MusicBankGuid)]
    [TestCase("ct_elf", MusicBankGuid)]
    [TestCase("ct_darkelf", MusicBankGuid)]
    [TestCase("ct_orc", MusicBankGuid)]
    [TestCase("ct_dwarf", MusicBankGuid)]
    public void Lobby_event_belongs_to_expected_bank(string eventName, string bankGuid)
    {
        XDocument doc = LoadLobbyEvent(eventName);
        XElement ev = doc.Descendants("object").First(o => (string)o.Attribute("class") == "Event");
        string[] banks = ev.Elements("relationship")
            .Where(r => (string)r.Attribute("name") == "banks")
            .Elements("destination")
            .Select(d => d.Value.Trim('{', '}'))
            .ToArray();
        CollectionAssert.Contains(banks, bankGuid, eventName + " bank assignment");
    }

    [TestCase("ls01_f")]
    [TestCase("ns04_f")]
    public void New_lobby_music_bank_event_loops_over_its_full_length(string eventName)
    {
        XDocument doc = LoadLobbyEvent(eventName);
        XElement loop = doc.Descendants("object").FirstOrDefault(o => (string)o.Attribute("class") == "LoopRegion");
        Assert.IsNotNull(loop, eventName + " must have a LoopRegion (retail lobby music loops)");

        double position = double.Parse(Property(loop, "position"), System.Globalization.CultureInfo.InvariantCulture);
        double length = double.Parse(Property(loop, "length"), System.Globalization.CultureInfo.InvariantCulture);
        XElement sound = doc.Descendants("object").First(o => (string)o.Attribute("class") == "SingleSound");
        double soundLength = double.Parse(Property(sound, "length"), System.Globalization.CultureInfo.InvariantCulture);

        Assert.AreEqual(0d, position, 1e-9);
        Assert.AreEqual(soundLength, length, 1e-6, eventName + " LoopRegion must cover the whole track");

        string timeline = loop.Elements("relationship")
            .First(r => (string)r.Attribute("name") == "timeline").Element("destination").Value;
        XElement tl = doc.Descendants("object").First(o => (string)o.Attribute("id") == timeline);
        CollectionAssert.Contains(
            tl.Elements("relationship").Where(r => (string)r.Attribute("name") == "markers").Elements("destination").Select(d => d.Value).ToArray(),
            (string)loop.Attribute("id"),
            eventName + " LoopRegion must be registered on its timeline");
    }

    [Test]
    public void LobbyMusic_bank_is_configured_and_shipped()
    {
        string settings = File.ReadAllText(Path.Combine(Application.dataPath, "Plugins", "FMOD", "Resources", "FMODStudioSettings.asset"));
        int banks = settings.IndexOf("\n  Banks:\n", StringComparison.Ordinal);
        Assert.GreaterOrEqual(banks, 0, "FMODStudioSettings Banks list");
        int end = settings.IndexOf("\n  BanksToLoad:", banks, StringComparison.Ordinal);
        string list = settings.Substring(banks, end - banks);
        StringAssert.Contains("\n  - LobbyMusic\n", list + "\n");

        string bank = Path.Combine(Application.streamingAssetsPath, "LobbyMusic.bank");
        Assert.IsTrue(File.Exists(bank), bank);
        Assert.Greater(new FileInfo(bank).Length, 0);
    }

    static XDocument LoadLobbyEvent(string eventName)
    {
        string dir = Path.Combine(FmodMeta, "Event");
        Assert.IsTrue(Directory.Exists(dir), dir);
        foreach (string file in Directory.GetFiles(dir, "*.xml"))
        {
            XDocument doc = XDocument.Load(file);
            XElement ev = doc.Descendants("object").FirstOrDefault(o => (string)o.Attribute("class") == "Event");
            if (ev != null && Property(ev, "name") == eventName)
                return doc;
        }

        Assert.Fail("FMOD event not found in Metadata/Event: " + eventName);
        return null;
    }

    static string Property(XElement obj, string name)
    {
        return obj.Elements("property").FirstOrDefault(p => (string)p.Attribute("name") == name)?.Element("value")?.Value;
    }
}
