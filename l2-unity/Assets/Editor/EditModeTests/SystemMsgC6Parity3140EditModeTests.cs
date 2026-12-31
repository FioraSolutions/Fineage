using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #3140 PR 1b: Interlude C6 systemmsg-e.tsv is the sole runtime system message source.
/// </summary>
public sealed class SystemMsgC6Parity3140EditModeTests
{
    [Test]
    public void Loaded_table_maps_system_menu_exit_questions()
    {
        var table = new SystemMessageTable();
        table.Initialize();

        Assert.AreEqual(
            "Do you wish to exit to the character select screen?",
            table.GetSystemMessage(126).Message);
        Assert.AreEqual("Do you wish to exit the game?", table.GetSystemMessage(125).Message);
    }

    [Test]
    public void Loaded_table_maps_trade_and_party_questions_to_c6_templates()
    {
        var table = new SystemMessageTable();
        table.Initialize();

        Assert.That(table.GetSystemMessage(100).Message, Does.Contain("$s1 has requested a trade"));
        Assert.That(table.GetSystemMessage(66).Message, Does.Contain("$s1 has invited you to his/her party"));
    }

    [Test]
    public void Missing_systemmsg_logs_error_and_returns_visible_placeholder()
    {
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            @"SystemMessageTable: missing systemmsg id=42424242 in table path="));

        var table = new SystemMessageTable();
        table.Initialize();

        const int missingId = 42_424_242;
        Assert.AreEqual("[text " + missingId + "]", table.GetSystemMessage(missingId).Message);
        Assert.AreEqual("[text " + missingId + "]", table.GetSystemMessage(missingId).Message);
    }

    [Test]
    public void Format_fills_c6_trade_template_with_s1_spelling()
    {
        var messages = new SystemMessageTable();
        messages.Initialize();
        TablePacketServices.Bind(systemMessages: messages);

        string text = InterludeSystemMsgFormat.Format(100, "Nikita");
        Assert.AreEqual("Nikita has requested a trade. Do you wish to continue?", text);
    }

    [Test]
    public void Runtime_systemmsg_tsv_matches_interlude_ref_authority()
    {
        string runtime = Path.Combine(
            Application.streamingAssetsPath, SystemMessageTable.InterludeSystemMsgRelativePath);
        string authority = Path.GetFullPath(Path.Combine(
            Application.dataPath, "..", "docs", "interlude-ref", "dats", "systemmsg-e.tsv"));

        Assert.IsTrue(File.Exists(runtime), "runtime systemmsg-e.tsv missing: " + runtime);
        Assert.IsTrue(File.Exists(authority), "authority systemmsg-e.tsv missing: " + authority);
        CollectionAssert.AreEqual(
            File.ReadAllBytes(authority),
            File.ReadAllBytes(runtime),
            "StreamingAssets systemmsg-e.tsv must match docs/interlude-ref/dats/");
    }

    [Test]
    public void Classic_systemmsg_asset_is_absent()
    {
        string metaDir = Path.Combine(Application.streamingAssetsPath, "Data/Meta");
        Assert.IsFalse(File.Exists(Path.Combine(metaDir, "SystemMsg_Classic-eu.txt")));
    }
}