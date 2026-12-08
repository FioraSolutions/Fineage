using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// An armour piece's materials resolve per slot: one missing <c>.mat</c> leaves its own slot
/// unbound with an error naming the slot and texture, and every other slot still binds.
/// </summary>
public sealed class ArmorMaterialSlotsEditModeTests
{
    // A real material stands in for a resolved asset; nothing destroys it, so no test can turn it
    // into Unity's "fake null" halfway through the fixture.
    static Material _shared;

    static Material Shared
    {
        get
        {
            if (_shared == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
                Assert.IsNotNull(shader, "no shader available to build the stand-in material");
                _shared = new Material(shader) { name = "shared" };
            }
            return _shared;
        }
    }

    [SetUp]
    public void ResetSession() => ArmorMaterialSlots.ResetReportedForTests();

    static Material Load(Dictionary<string, Material> available, string name)
    {
        return available.TryGetValue(name, out Material material) ? material : null;
    }

    [Test]
    public void Missing_slot_does_not_abort_the_others()
    {
        var available = new Dictionary<string, Material>
        {
            ["upper_t00"] = Shared,
            ["gloves_t00"] = Shared,
        };

        ArmorMaterialSlots.SlotSet result = ArmorMaterialSlots.Resolve(
            "piece (id 1, chest)", 0, new List<string> { "upper_t00", "lower_t00", "gloves_t00" },
            name => Load(available, name));

        Assert.AreEqual(3, result.Materials.Length);
        Assert.AreSame(Shared, result.Materials[0], "slot 0 bound");
        Assert.IsTrue(ReferenceEquals(result.Materials[1], null), "slot 1 stays unbound instead of nulling the set");
        Assert.AreSame(Shared, result.Materials[2], "slot 2 still binds after slot 1 failed");
        Assert.AreSame(Shared, result.FirstBound);

        Assert.AreEqual(1, result.Errors.Count, "exactly the missing slot is reported");
        StringAssert.Contains("texture slot 1", result.Errors[0]);
        StringAssert.Contains("lower_t00", result.Errors[0]);
        StringAssert.Contains("id 1", result.Errors[0]);
    }

    [Test]
    public void None_and_empty_are_data_not_missing_assets()
    {
        var available = new Dictionary<string, Material> { ["upper_t00"] = Shared };

        ArmorMaterialSlots.SlotSet result = ArmorMaterialSlots.Resolve(
            "piece (id 2, legs)", 3, new List<string> { "upper_t00", "None", "" },
            name => Load(available, name));

        Assert.AreEqual(0, result.Errors.Count, "None/empty slots are original data, not an error");
        Assert.AreSame(Shared, result.Materials[0]);
        Assert.IsTrue(ReferenceEquals(result.Materials[1], null));
        Assert.IsTrue(ReferenceEquals(result.Materials[2], null));
    }

    [Test]
    public void Every_slot_missing_is_reported_per_slot_and_binds_nothing()
    {
        ArmorMaterialSlots.SlotSet result = ArmorMaterialSlots.Resolve(
            "piece (id 3, fullarmor)", 7, new List<string> { "a_t00", "b_t00" }, _ => null);

        Assert.IsNull(result.FirstBound, "no slot may be substituted with a default material");
        Assert.AreEqual(2, result.Errors.Count, "each named slot is named in an error");
        StringAssert.Contains("a_t00", result.Errors[0]);
        StringAssert.Contains("b_t00", result.Errors[1]);
    }

    [Test]
    public void The_same_missing_texture_is_reported_once_per_session()
    {
        // One armour piece is cached for many armorgrp rows and race slots; the shared resolver
        // must not repeat the same error for every row.
        var textures = new List<string> { "pkg.gone_t00_u", "pkg.gone_t00_l" };
        ArmorMaterialSlots.SlotSet first = ArmorMaterialSlots.Resolve("item A (id 1, chest)", 0, textures, _ => null);
        ArmorMaterialSlots.SlotSet again = ArmorMaterialSlots.Resolve("item B (id 2, legs)", 5, textures, _ => null);
        ArmorMaterialSlots.SlotSet upper = ArmorMaterialSlots.Resolve("item C (id 3, chest)", 1,
            new List<string> { "PKG.GONE_T00_U" }, _ => null);

        Assert.AreEqual(2, first.Errors.Count, "first sight reports every missing texture");
        StringAssert.Contains("item A", first.Errors[0], "the report names the first item that asked");
        Assert.AreEqual(0, again.Errors.Count, "a texture already reported stays quiet");
        Assert.AreEqual(0, upper.Errors.Count, "texture names compare case-insensitively like UE2");
        Assert.IsNull(again.FirstBound, "quiet is not a fallback: the slot still stays unbound");

        ArmorMaterialSlots.ResetReportedForTests();
        Assert.AreEqual(2, ArmorMaterialSlots.Resolve("item D (id 4, chest)", 0, textures, _ => null).Errors.Count,
            "a new session reports again");
    }
}
