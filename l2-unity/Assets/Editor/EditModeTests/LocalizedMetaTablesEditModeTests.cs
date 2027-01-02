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
        LocalizedMetaTables.EnsureLanguageChangeHook();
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
        table.Initialize();
        Assert.AreEqual("Item", table.Get(2));

        PlayerLanguage.SetTag("ru");
        Assert.AreEqual("Предмет", table.Get(2));

        PlayerLanguage.SetTag("en");
        Assert.AreEqual("Item", table.Get(2));
    }

    [Test]
    public void Language_switch_reloads_itemname_table()
    {
        var table = new ItemNameTable();
        TablePacketServices.Bind(itemNames: table);
        table.Initialize();
        ItemName adenaEn = table.GetItemName(57);
        Assert.IsNotNull(adenaEn);
        Assert.AreEqual("Adena", adenaEn.Name);

        PlayerLanguage.SetTag("ru");
        ItemName adenaRu = table.GetItemName(57);
        Assert.IsNotNull(adenaRu);
        Assert.AreEqual("Адена", adenaRu.Name);

        PlayerLanguage.SetTag("en");
        ItemName adenaBack = table.GetItemName(57);
        Assert.AreEqual("Adena", adenaBack.Name);
    }

    [Test]
    public void Language_switch_reloads_skillname_table()
    {
        var table = new SkillNameTable();
        TablePacketServices.Bind(skillNames: table);
        table.Initialize();

        const int skillId = 3;
        const int skillLevel = 1;
        string enName = table.GetName(skillId, skillLevel).Name;
        Assert.AreEqual("Power Strike", enName);

        PlayerLanguage.SetTag("ru");
        Assert.AreEqual("Сильный удар", table.GetName(skillId, skillLevel).Name);

        PlayerLanguage.SetTag("en");
        Assert.AreEqual(enName, table.GetName(skillId, skillLevel).Name);
    }

    [Test]
    public void Questname_retail_russian_parallel_merges_description_and_falls_back_to_english_id()
    {
        var table = new QuestNameTable();
        PlayerLanguage.SetTag("ru");
        table.Initialize();

        QuestName step = table.GetQuestName(1, 1);
        Assert.IsNotNull(step);
        StringAssert.Contains("Дарин", step.Description);
        Assert.AreEqual("Letters of Love", step.Main_name);

        Assert.IsNull(table.GetQuestName(999999, 1));
    }

    [Test]
    public void Language_switch_reloads_questname_via_hook()
    {
        var table = new QuestNameTable();
        TablePacketServices.Bind(questNames: table);
        table.Initialize();
        string enDesc = table.GetQuestName(1, 1).Description;

        PlayerLanguage.SetTag("ru");
        StringAssert.Contains("Дарин", table.GetQuestName(1, 1).Description);

        PlayerLanguage.SetTag("en");
        Assert.AreEqual(enDesc, table.GetQuestName(1, 1).Description);
    }

    [Test]
    public void Retail_parallel_path_resolves_questname_russian_file()
    {
        string parallel = LocalizedTablePathResolver.TryResolveRetailLocaleParallelAbsolute(
            QuestNameTable.DataFile,
            "ru");
        Assert.IsNotNull(parallel);
        Assert.IsTrue(File.Exists(parallel));
        StringAssert.Contains("Questname-r_interlude.txt", parallel);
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

    [Test]
    public void Overlay_path_resolves_actionname_russian()
    {
        string relative = LocalizedTablePathResolver.TryResolveLocaleOverlayRelative(
            InterludeActionNameFile.RelativePath,
            "ru");
        Assert.AreEqual("Data/Meta/ru/ActionName-Interlude.txt", relative);
        Assert.IsTrue(File.Exists(LocalizedTablePathResolver.EnglishAbsolutePath(relative)));
    }

    [Test]
    public void Overlay_path_resolves_zonename_russian()
    {
        string relative = LocalizedTablePathResolver.TryResolveLocaleOverlayRelative(
            InterludeZoneNameTable.RelativePath,
            "ru");
        Assert.AreEqual("Data/Meta/ru/zonename.tsv", relative);
        Assert.IsTrue(File.Exists(LocalizedTablePathResolver.EnglishAbsolutePath(relative)));
    }

    [Test]
    public void Actionname_overlay_covers_all_english_ids()
    {
        Dictionary<int, InterludeActionNameFile.Row> english = ParseActionNameFile(
            Path.Combine(Application.streamingAssetsPath, InterludeActionNameFile.RelativePath));
        Dictionary<int, InterludeActionNameFile.Row> overlay = ParseActionNameFile(
            Path.Combine(Application.streamingAssetsPath, "Data/Meta/ru/ActionName-Interlude.txt"));

        Assert.AreEqual(102, english.Count);
        Assert.AreEqual(english.Count, overlay.Count);
        foreach (KeyValuePair<int, InterludeActionNameFile.Row> pair in english)
        {
            Assert.IsTrue(overlay.TryGetValue(pair.Key, out InterludeActionNameFile.Row ru), "overlay missing action id " + pair.Key);
            Assert.IsFalse(string.IsNullOrEmpty(ru.Cmd), "empty cmd for action id " + pair.Key);
            Assert.IsFalse(string.IsNullOrEmpty(ru.Name), "empty name for action id " + pair.Key);
            Assert.IsTrue(ContainsCyrillic(ru.Cmd), "cmd lacks Cyrillic for action id " + pair.Key);
            Assert.IsTrue(ContainsCyrillic(ru.Name), "name lacks Cyrillic for action id " + pair.Key);
            Assert.AreEqual(pair.Value.Desc, ru.Desc, "desc must stay English key for action id " + pair.Key);
        }
    }

    [Test]
    public void Zonename_overlay_covers_all_english_ids()
    {
        string enPath = Path.Combine(Application.streamingAssetsPath, InterludeZoneNameTable.RelativePath);
        string ruPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/ru/zonename.tsv");
        string[] enLines = File.ReadAllLines(enPath);
        string[] ruLines = File.ReadAllLines(ruPath);

        Assert.AreEqual(
            "nbr\tzone_color_id\tx_world_grid\ty_world_grid\ttop_z\tbottom_z\tzone_name\tcoords?\tunk01\tmap",
            ruLines[0]);
        Assert.AreEqual(enLines.Length, ruLines.Length);
        Assert.AreEqual(363, enLines.Length);

        var overlayById = new Dictionary<int, string[]>();
        for (int i = 1; i < ruLines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(ruLines[i]))
                continue;
            string[] cells = ruLines[i].Split('\t');
            Assert.GreaterOrEqual(cells.Length, 7, "bad overlay row line " + (i + 1));
            Assert.IsTrue(int.TryParse(cells[0], out int id), "overlay id parse line " + (i + 1));
            overlayById[id] = cells;
        }

        int englishRows = 0;
        for (int i = 1; i < enLines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(enLines[i]))
                continue;
            englishRows++;
            string[] enCells = enLines[i].Split('\t');
            Assert.IsTrue(int.TryParse(enCells[0], out int id), "english id parse line " + (i + 1));
            Assert.IsTrue(overlayById.TryGetValue(id, out string[] ruCells), "overlay missing zone id " + id);
            Assert.AreEqual(enCells.Length, ruCells.Length, "column count mismatch for zone id " + id);
            for (int c = 0; c < enCells.Length; c++)
            {
                if (c == 6)
                    continue;
                Assert.AreEqual(enCells[c], ruCells[c], "non-localized column " + c + " changed for zone id " + id);
            }

            Assert.IsFalse(string.IsNullOrEmpty(ruCells[6]), "empty zone_name for id " + id);
            Assert.IsTrue(ContainsCyrillic(ruCells[6]), "zone_name lacks Cyrillic for id " + id);
        }

        Assert.AreEqual(362, englishRows);
        Assert.AreEqual(englishRows, overlayById.Count);

        var errors = new List<string>();
        InterludeZoneNameTable parsed = InterludeZoneNameTable.Parse(File.ReadAllText(ruPath), errors);
        Assert.AreEqual(0, errors.Count, string.Join("; ", errors));
        Assert.AreEqual(362, parsed.Count);
    }

    [Test]
    public void Language_switch_reloads_actionname_table()
    {
        var table = new ActionNameTable();
        TablePacketServices.Bind(actionNames: table);
        ActionNameTable.Bind(table);
        table.Initialize();

        ActionData sit = table.GetAction(ActionType.Sit);
        Assert.IsNotNull(sit);
        Assert.AreEqual("Sit/Stand", sit.Name);
        StringAssert.Contains("Toggle Sit/Stand", sit.Descripion);

        PlayerLanguage.SetTag("ru");
        sit = table.GetAction(ActionType.Sit);
        Assert.IsNotNull(sit);
        Assert.AreEqual("Сесть/Встать", sit.Name);
        StringAssert.Contains("Сесть/Встать", sit.Descripion);

        PlayerLanguage.SetTag("en");
        sit = table.GetAction(ActionType.Sit);
        Assert.AreEqual("Sit/Stand", sit.Name);
        StringAssert.Contains("Toggle Sit/Stand", sit.Descripion);
    }

    [Test]
    public void Language_switch_reloads_zonename_via_shared_table()
    {
        InterludeZoneNameTable.ReloadForLocaleChange();
        AssertZoneName(1, "Talking Island");
        AssertZoneName(20, "Town of Gludio");
        AssertZoneName(48, "Town of Dion");
        AssertZoneName(43, "Giran Castle Town");

        PlayerLanguage.SetTag("ru");
        AssertZoneName(1, "Остров Говорящих");
        AssertZoneName(20, "Деревня Глудио");
        AssertZoneName(48, "Деревня Дион");
        AssertZoneName(43, "Город Гиран");

        PlayerLanguage.SetTag("en");
        AssertZoneName(1, "Talking Island");
        AssertZoneName(20, "Town of Gludio");
        AssertZoneName(48, "Town of Dion");
        AssertZoneName(43, "Giran Castle Town");
    }

    static Dictionary<int, InterludeActionNameFile.Row> ParseActionNameFile(string path)
    {
        var rows = new Dictionary<int, InterludeActionNameFile.Row>();
        foreach (string line in File.ReadAllLines(path))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("//"))
                continue;
            Assert.IsTrue(InterludeActionNameFile.TryParseLine(line, out InterludeActionNameFile.Row row), "parse failed: " + line);
            rows[row.Id] = row;
        }

        return rows;
    }

    static void AssertZoneName(int id, string expected)
    {
        InterludeZoneNameTable table = InterludeZoneNameTable.Shared;
        Assert.IsNotNull(table);
        Assert.IsTrue(table.TryGetById(id, out InterludeZoneNameTable.Row row), "missing zone id " + id);
        Assert.AreEqual(expected, row.Name);
    }

    static bool ContainsCyrillic(string text)
    {
        if (string.IsNullOrEmpty(text))
            return false;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch >= '\u0400' && ch <= '\u04FF')
                return true;
        }

        return false;
    }
}