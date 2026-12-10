using System;
using System.Collections.Generic;
using NUnit.Framework;

/// <summary>Port of Engine.dll IsShowQuestMark (0x1062ae30) and the OneTimeQuest fold (0x1060faf0).</summary>
public sealed class QuestMarkResolverEditModeTests
{
    sealed class Player : IQuestMarkPlayer
    {
        public int Level { get; set; } = 1;
        public int ClassId { get; set; }
        public readonly HashSet<int> Active = new();
        public readonly HashSet<int> Items = new();
        public byte[] Mask = new byte[QuestMarkResolver.CompletedMaskBytes];
        public bool IsActive(int questId) => Active.Contains(questId);
        public bool IsCleared(int questId) => QuestMarkResolver.IsBitSet(Mask, questId);
        public bool HasItem(int itemId) => Items.Contains(itemId);
        public void Clear(params int[] ids) => Mask = Mask(ids);
    }

    static byte[] Mask(params int[] ids)
    {
        var mask = new byte[QuestMarkResolver.CompletedMaskBytes];
        foreach (int id in ids)
        {
            int bit = QuestMarkResolver.CompletedBitIndex(id);
            mask[bit >> 3] |= (byte)(1 << (bit & 7));
        }
        return mask;
    }

    static QuestName Row(int id, int min = 1, int max = 0, int markType = 0, int[] classes = null, int[] items = null, int cleared = 0, int orAnd = 0)
    {
        var q = new QuestName { Quest_id = id, QuestProg = 1, LvlMin = min, LvlMax = max, ClanPetQuest = markType, ClearedQuest = cleared, OrAnd = orAnd };
        q.SetClassLimit(classes ?? Array.Empty<int>());
        q.SetHaveItems(items ?? Array.Empty<int>());
        return q;
    }

    static QuestMarkKind Resolve(Player p, params QuestName[] rows)
    {
        var byId = new Dictionary<int, QuestName>();
        var ids = new List<int>();
        foreach (QuestName r in rows)
        {
            byId[r.Quest_id] = r;
            ids.Add(r.Quest_id);
        }
        return QuestMarkResolver.Resolve(ids, id => byId.TryGetValue(id, out QuestName q) ? q : null, p);
    }

    [Test]
    public void Level_window_inclusive_and_zero_max_is_uncapped()
    {
        var p = new Player { Level = 8 };
        Assert.AreEqual(QuestMarkKind.None, Resolve(p, Row(101, min: 9, max: 16)));
        p.Level = 9;
        Assert.AreEqual(QuestMarkKind.Normal, Resolve(p, Row(101, min: 9, max: 16)));
        p.Level = 16;
        Assert.AreEqual(QuestMarkKind.Normal, Resolve(p, Row(101, min: 9, max: 16)));
        p.Level = 17;
        Assert.AreEqual(QuestMarkKind.None, Resolve(p, Row(101, min: 9, max: 16)));
        p.Level = 80;
        Assert.AreEqual(QuestMarkKind.Normal, Resolve(p, Row(5, min: 9, max: 0)));
    }

    [Test]
    public void Class_limit_must_contain_class()
    {
        var p = new Player { Level = 3, ClassId = 18 };
        Assert.AreEqual(QuestMarkKind.None, Resolve(p, Row(2, classes: new[] { 0, 1 })));
        p.ClassId = 1;
        Assert.AreEqual(QuestMarkKind.Normal, Resolve(p, Row(2, classes: new[] { 0, 1 })));
    }

    [Test]
    public void Active_or_cleared_quest_hides_mark()
    {
        var p = new Player { Level = 3 };
        p.Active.Add(1);
        Assert.AreEqual(QuestMarkKind.None, Resolve(p, Row(1)));
        p.Active.Clear();
        p.Clear(1);
        Assert.AreEqual(QuestMarkKind.None, Resolve(p, Row(1)));
    }

    [Test]
    public void Cleared_prerequisite_required()
    {
        var p = new Player { Level = 20 };
        Assert.AreEqual(QuestMarkKind.None, Resolve(p, Row(7, cleared: 3)));
        p.Clear(3);
        Assert.AreEqual(QuestMarkKind.Normal, Resolve(p, Row(7, cleared: 3)));
    }

    [Test]
    public void Have_item_or_and_zero_any_one_last_only()
    {
        var p = new Player { Level = 20 };
        p.Items.Add(100);
        Assert.AreEqual(QuestMarkKind.Normal, Resolve(p, Row(8, items: new[] { 100, 200 }, orAnd: 0)));
        Assert.AreEqual(QuestMarkKind.None, Resolve(p, Row(8, items: new[] { 100, 200 }, orAnd: 1)));
        p.Items.Add(200);
        Assert.AreEqual(QuestMarkKind.Normal, Resolve(p, Row(8, items: new[] { 100, 200 }, orAnd: 1)));
        p.Items.Clear();
        Assert.AreEqual(QuestMarkKind.None, Resolve(p, Row(8, items: new[] { 100 })));
    }

    [Test]
    public void Mark_type_one_only_when_every_passing_quest_is_type_one()
    {
        var p = new Player { Level = 20 };
        Assert.AreEqual(QuestMarkKind.AllMarkType1, Resolve(p, Row(30, markType: 1), Row(31, markType: 1)));
        Assert.AreEqual(QuestMarkKind.Normal, Resolve(p, Row(30, markType: 1), Row(31, markType: 0)));
        // A failing type-0 quest does not count.
        Assert.AreEqual(QuestMarkKind.AllMarkType1, Resolve(p, Row(30, markType: 1), Row(31, min: 40, markType: 0)));
    }

    [Test]
    public void Missing_step1_row_throws_naming_id()
    {
        var ex = Assert.Throws<InterludeDataMissingException>(() =>
            QuestMarkResolver.Resolve(new[] { 4242 }, _ => null, new Player()));
        StringAssert.Contains("4242", ex.Message);
    }

    [TestCase(1, 1)]
    [TestCase(1023, 1023)]
    [TestCase(10254, -1)]
    [TestCase(10255, 255)]
    [TestCase(11023, 1023)]
    [TestCase(11024, -1)]
    public void Completed_bit_fold_matches_engine(int questId, int bit)
    {
        Assert.AreEqual(bit, QuestMarkResolver.CompletedBitIndex(questId));
    }

    [Test]
    public void Completed_mask_reads_folded_bit()
    {
        byte[] mask = Mask(10257);
        Assert.AreEqual(1 << 1, mask[257 >> 3]);
        Assert.IsTrue(QuestMarkResolver.IsBitSet(mask, 257));
        Assert.IsTrue(QuestMarkResolver.IsBitSet(mask, 10257));
        Assert.IsFalse(QuestMarkResolver.IsBitSet(mask, 5000));
    }
}
