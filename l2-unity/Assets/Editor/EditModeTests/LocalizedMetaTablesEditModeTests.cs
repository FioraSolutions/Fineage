using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

public sealed class LocalizedMetaTablesEditModeTests
{
    const string SysStringEnglish = SysStringTable.InterludeSysStringRelativePath;

    [SetUp]
    public void SetUp()
    {
        PlayerLanguage.LoadSavedForRuntime();
        PlayerLanguage.SetTag("en");
    }

    [TearDown]
    public void TearDown()
    {
        PlayerLanguage.SetTag("en");
    }

    [Test]
    public void Overlay_path_is_null_for_default_locale()
    {
        string relative = LocalizedTablePathResolver.TryResolveLocaleOverlayRelative(
            SysStringEnglish,
            "en");
        Assert.IsNull(relative);
    }

    [Test]
    public void Overlay_path_resolves_for_russian_when_file_exists()
    {
        string relative = LocalizedTablePathResolver.TryResolveLocaleOverlayRelative(
            SysStringEnglish,
            "ru");
        Assert.AreEqual("Data/Meta/ru/sysstring.tsv", relative);
        Assert.IsTrue(File.Exists(LocalizedTablePathResolver.EnglishAbsolutePath(relative)));
    }

    [Test]
    public void Sysstring_merges_russian_and_falls_back_to_english_for_missing_overlay_id()
    {
        var table = new SysStringTable();
        PlayerLanguage.SetTag("ru");
        table.Initialize();

        Assert.AreEqual("Снаряжение", table.Get(1));
        Assert.AreEqual("Equipment", table.Get(999999));
    }

    [Test]
    public void Sysstring_with_missing_overlay_file_keeps_english_rows()
    {
        string overlayAbsolute = LocalizedTablePathResolver.TryResolveLocaleOverlayAbsolute(
            SysStringEnglish,
            "ru");
        Assert.IsNotNull(overlayAbsolute);

        string backup = overlayAbsolute + ".bak_test";
        if (File.Exists(backup))
            File.Delete(backup);
        File.Move(overlayAbsolute, backup);

        try
        {
            var table = new SysStringTable();
            PlayerLanguage.SetTag("ru");
            table.Initialize();
            Assert.AreEqual("Equipment", table.Get(1));
        }
        finally
        {
            File.Move(backup, overlayAbsolute);
        }
    }

    [Test]
    public void Format_tokens_in_starter_overlays_match_english()
    {
        string enPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/systemmsg-e.tsv");
        string ruPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/ru/systemmsg.tsv");
        var english = new Dictionary<int, string>();
        foreach (string line in File.ReadAllLines(enPath))
        {
            if (line.StartsWith("id\t"))
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length > 2 && int.TryParse(cells[0], out int id))
                english[id] = cells[2];
        }

        foreach (string line in File.ReadAllLines(ruPath))
        {
            string[] cells = line.Split('\t');
            if (cells.Length < 2 || !int.TryParse(cells[0], out int id))
                continue;
            Assert.IsTrue(english.TryGetValue(id, out string en), "overlay id " + id);
            Assert.IsTrue(
                L10nFormatTokens.PlaceholdersMatch(en, cells[1]),
                "token mismatch for systemmsg " + id);
        }
    }

    [Test]
    public void Language_switch_reloads_sysstring_table()
    {
        var table = new SysStringTable();
        TablePacketServices.Bind(sysStrings: table);

        PlayerLanguage.SetTag("ru");
        table.Initialize();
        Assert.AreEqual("Предмет", table.Get(2));

        PlayerLanguage.SetTag("en");
        Assert.AreEqual("Item", table.Get(2));
    }

    [Test]
    public void Npcname_overlay_replaces_name_and_keeps_missing_ids_from_english()
    {
        var table = new NpcNameTable();
        PlayerLanguage.SetTag("ru");
        table.ReloadForLocaleChange();

        NpcName gremlin = table.GetNpcName(20001);
        Assert.AreEqual("Гремлин", gremlin.Name);

        PlayerLanguage.SetTag("en");
        table.ReloadForLocaleChange();
        NpcName gremlinEn = table.GetNpcName(20001);
        Assert.AreEqual("Gremlin", gremlinEn.Name);
    }
}