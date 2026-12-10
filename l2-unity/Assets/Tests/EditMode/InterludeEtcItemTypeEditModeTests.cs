using NUnit.Framework;

/// <summary>
/// The etc-item kind is a server rule, not a client guess: it comes from the generated Mobius
/// CT 0 table (<c>Data/Meta/EtcItemType_Interlude.tsv</c>) and every id the client table carries
/// has a row. These checks pin the table's coverage, the kinds the zone and the enchant window
/// depend on, and that nothing is derived from drop art / sound / icon any more.
/// </summary>
public sealed class InterludeEtcItemTypeEditModeTests
{
    [TearDown]
    public void TearDown() => InterludeEtcItemType.ResetForTests();

    [Test]
    public void Every_item_table_row_has_a_generated_kind()
    {
        var missing = new System.Collections.Generic.List<int>();
        foreach (int id in ItemIds())
        {
            if (!InterludeEtcItemType.Kinds.ContainsKey(id))
                missing.Add(id);
        }
        CollectionAssert.IsEmpty(missing,
            "ids in EtcItemgrp_interlude.txt without a row in " + InterludeEtcItemType.TableRelativePath
            + " (regenerate with tools/interlude-extract/build_etcitem_type.py): "
            + string.Join(", ", missing.ConvertAll(i => i.ToString()).ToArray()));
    }

    [Test]
    public void Kinds_the_gameplay_reads_come_from_the_server_table()
    {
        // Enchant scrolls: the zone opens the enchant window from these kinds.
        Assert.AreEqual("scrl_enchant_wp", InterludeEtcItemType.Classify(729));
        Assert.AreEqual("scrl_enchant_wp", InterludeEtcItemType.Classify(731));
        Assert.AreEqual("scrl_enchant_am", InterludeEtcItemType.Classify(730));
        // Shots: typed by the Mobius shot action, not by etcitem_type (the datapack has none).
        Assert.AreEqual("soul_shot", InterludeEtcItemType.Classify(1835));
        Assert.AreEqual("soul_shot", InterludeEtcItemType.Classify(5789));
        // Elixirs: Mobius types them ELIXIR; the client table leaves them at family 0.
        Assert.AreEqual("elixir", InterludeEtcItemType.Classify(8622));
        // Plain kinds straight from the datapack.
        Assert.AreEqual("arrow", InterludeEtcItemType.Classify(17));
        Assert.AreEqual("potion", InterludeEtcItemType.Classify(1060));
        Assert.AreEqual("lure", InterludeEtcItemType.Classify(6519));
        Assert.AreEqual("castle_guard", InterludeEtcItemType.Classify(3960));
        // A quest item the datapack does not type stays none.
        Assert.AreEqual(InterludeEtcItemType.None, InterludeEtcItemType.Classify(1419));
        Assert.AreEqual(InterludeEtcItemType.None, InterludeEtcItemType.Classify(1070));
    }

    [Test]
    public void Client_only_ids_take_their_kind_from_the_server_row_they_duplicate()
    {
        // 10001..10030 and 9210..9215 are in the client table and absent from the pinned datapack.
        // Their kind is the one of the server row every etcitemgrp column of which is identical:
        // blessed scrolls are not plain enchant scrolls.
        Assert.AreEqual("scrl_enchant_wp", InterludeEtcItemType.Classify(10001));
        Assert.AreEqual("bless_scrl_enchant_wp", InterludeEtcItemType.Classify(10021));
        Assert.AreEqual("bless_scrl_enchant_am", InterludeEtcItemType.Classify(10030));
        Assert.AreEqual("scroll", InterludeEtcItemType.Classify(9210));
    }

    [Test]
    public void No_kind_row_is_a_guess()
    {
        // Every row says where its kind came from: the datapack's etcitem_type, the datapack's
        // shot action, or the server row the client id duplicates. A row that names nothing
        // (the old name/art heuristic) must not exist.
        string path = System.IO.Path.Combine(UnityEngine.Application.streamingAssetsPath,
            InterludeEtcItemType.TableRelativePath);
        Assert.IsTrue(System.IO.File.Exists(path), "generated kind table missing: " + path);
        int row = 0;
        foreach (string line in System.IO.File.ReadLines(path))
        {
            if (row++ == 0 || string.IsNullOrWhiteSpace(line))
                continue;
            string[] cells = line.Split('\t');
            Assert.AreEqual(3, cells.Length, "kind row must be id<TAB>kind<TAB>source: '" + line + "'");
            string source = cells[2];
            bool honest = source == "mobius" || source.StartsWith("mobius:action:", System.StringComparison.Ordinal)
                || source.StartsWith("client:row-identical-to:", System.StringComparison.Ordinal);
            Assert.IsTrue(honest, "item " + cells[0] + " kind comes from no server source: '" + source + "'");
        }
    }

    [Test]
    public void Kind_is_never_derived_from_drop_art_sound_or_icon()
    {
        // The old signature matcher needed these three columns; the type is now a pure id lookup,
        // so the API no longer even accepts them.
        var classify = typeof(InterludeEtcItemType).GetMethod("Classify");
        Assert.IsNotNull(classify);
        Assert.AreEqual(1, classify.GetParameters().Length,
            "Classify must take the item id only: a row tuple would let drop art back into the kind");
        Assert.AreEqual(typeof(int), classify.GetParameters()[0].ParameterType);
    }

    [Test]
    public void Unknown_id_is_logged_by_id_not_defaulted()
    {
        UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Error, new System.Text.RegularExpressions.Regex(
            @"\[EtcItemType\] item 424242"));
        Assert.AreEqual(InterludeEtcItemType.Unknown, InterludeEtcItemType.Classify(424242));
    }

    static System.Collections.Generic.IEnumerable<int> ItemIds()
    {
        string path = System.IO.Path.Combine(UnityEngine.Application.streamingAssetsPath,
            "Data/Meta/EtcItemgrp_interlude.txt");
        Assert.IsTrue(System.IO.File.Exists(path), "client etcitemgrp table missing: " + path);
        int row = 0;
        foreach (string line in System.IO.File.ReadLines(path))
        {
            if (row++ == 0)
                continue;
            string[] cells = line.Split('\t');
            if (cells.Length > 1 && int.TryParse(cells[1], out int id))
                yield return id;
        }
    }
}
