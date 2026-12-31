using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>#2076: QuestTreeWnd reads Interlude sysstring-e (not Classic), shows the "Location" checkbox label and uses the shared scrollbar.</summary>
public sealed class QuestTreeWndParity2076EditModeTests
{
    static string Read(params string[] parts) => File.ReadAllText(Path.Combine(parts));

    static string InterludeSysString(int id)
    {
        string path = Path.Combine(Application.dataPath, "StreamingAssets", "Data", "Meta", "sysstring-e.tsv");
        Assert.IsTrue(File.Exists(path), "missing " + path);
        foreach (string line in File.ReadLines(path))
        {
            int tab = line.IndexOf('\t');
            if (tab > 0 && int.TryParse(line.Substring(0, tab), out int row) && row == id)
                return line.Substring(tab + 1);
        }
        return null;
    }

    [Test]
    public void InterludeSysStrings_MatchQuestTreeWndLabels()
    {
        Assert.AreEqual("Accepted Quest", InterludeSysString(324));
        Assert.AreEqual("Abort", InterludeSysString(385));
        Assert.AreEqual("Location", InterludeSysString(860));
        Assert.AreEqual("Complete", InterludeSysString(898));
    }

    [Test]
    public void QuestTreeView_UsesInterludeStringsLocationLabelAndSharedScrollbar()
    {
        string src = Read(Application.dataPath, "Scripts", "UI", "Game", "Quest", "QuestTreeView.cs");
        StringAssert.Contains("SysStrings.Get(id)", src);
        StringAssert.Contains("Sys(860)", src);
        StringAssert.Contains("AddToClassList(\"l2-scroll-view\")", src);
        StringAssert.DoesNotContain("fontSize = 11", src);
    }
}
