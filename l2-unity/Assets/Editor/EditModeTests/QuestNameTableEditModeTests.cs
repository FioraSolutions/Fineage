using System.IO;
using NUnit.Framework;
using UnityEngine;

public sealed class QuestNameTableEditModeTests
{
    [Test]
    public void Initialize_LoadsInterludeRows_IntoTheInjectedInstance()
    {
        var table = new QuestNameTable();

        table.Initialize();

        QuestName row = table.GetQuestName(1, 1);
        Assert.IsNotNull(row, "quest 1 step 1 must come from " + QuestNameTable.DataFile);
        StringAssert.Contains("Letters of Love", row.Main_name);
        Assert.IsNull(table.GetQuestName(999, 1), "quest 999 has no original questname row");
    }

    [Test]
    public void Instances_DoNotShareRows()
    {
        var loaded = new QuestNameTable();
        loaded.Initialize();

        Assert.IsNull(new QuestNameTable().GetQuestName(1, 1));
    }

    [Test]
    public void Initialize_Twice_DoesNotDuplicateSteps()
    {
        var table = new QuestNameTable();

        table.Initialize();
        int steps = table.GetQuestNames(1).Count;
        table.Initialize();

        Assert.AreEqual(steps, table.GetQuestNames(1).Count);
    }

    [Test]
    public void DataFile_IsShipped()
    {
        string path = Path.Combine(Application.streamingAssetsPath, QuestNameTable.DataFile);
        Assert.IsTrue(File.Exists(path), path);
    }
}
