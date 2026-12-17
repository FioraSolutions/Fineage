using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Behavioral coverage for Editor.log init/data order fixes (#2359).
/// </summary>
public sealed class EditorLog2359EditModeTests
{
    [TearDown]
    public void TearDown()
    {
        OfficialWaveTable.ClearForTests();
        OfficialUkxSoundImports.ClearForTests();
        OfficialMusicBankEvents.ClearForTests();
        InterludeFontTypeTable.ClearForTests();
    }

    [Test]
    public void Map_snap_defers_without_local_player()
    {
        Assert.IsFalse(MapPlayerAdjustViewPolicy.ShouldSnapMapToLocalPlayer(false));
        Assert.IsTrue(MapPlayerAdjustViewPolicy.ShouldDeferSnapUntilLocalPlayer(false));
        Assert.IsTrue(MapPlayerAdjustViewPolicy.ShouldSnapMapToLocalPlayer(true));
        Assert.IsFalse(MapPlayerAdjustViewPolicy.ShouldDeferSnapUntilLocalPlayer(true));
    }

    [Test]
    public void Map_tile_parts_place_terrain_before_deco_layer()
    {
        IReadOnlyList<string> parts = MapTilePrefabInstantiationOrder.PrefabParts("20_18");
        int terrain = -1;
        int deco = -1;
        for (int i = 0; i < parts.Count; i++)
        {
            if (MapTilePrefabInstantiationOrder.IsTerrainPart("20_18", parts[i]))
                terrain = i;
            if (MapTilePrefabInstantiationOrder.IsDecoLayerPart("20_18", parts[i]))
                deco = i;
        }

        Assert.AreEqual(0, terrain);
        Assert.Greater(deco, terrain);
        Assert.AreEqual(
            "Data/Maps/20_18/20_18",
            MapTilePrefabInstantiationOrder.TerrainResourcePath("20_18"));
    }

    [Test]
    public void Untagged_surface_uses_default_prefix_without_fallback_log()
    {
        Assert.IsTrue(AnimNotifySurfaceTagPolicy.TryGetStepArrayPrefix("Untagged", out string prefix, out bool log));
        Assert.AreEqual("Default", prefix);
        Assert.IsFalse(log);
    }

    [Test]
    public void Ukx_import_disambiguates_h_silenos_wait_alt_2()
    {
        OfficialWaveTable.LoadFrom(
            "package\tgroup\tname\tresources_path\n"
            + "monsound2\theltor_silenos\th_silenos_wait_alt_2\tData/Sounds/MonSound/heltor_silenos/h_silenos_wait_alt_2\n"
            + "monsound2\theltor_silenos_warrior\th_silenos_wait_alt_2\tData/Sounds/MonSound/heltor_silenos_warrior/h_silenos_wait_alt_2\n",
            "test://waves");
        OfficialUkxSoundImports.LoadFrom(
            "ukx_package\tnotify_name\tsound_stem\twave_package\twave_group\n"
            + "LineageMonsters2\tAnimNotify_Sound358\th_silenos_wait_alt_2\tmonsound2\theltor_silenos_warrior\n",
            "test://ukx");

        Assert.IsFalse(OfficialWaveTable.TryResolve("h_silenos_wait_alt_2", out _, out string ambiguous));
        Assert.IsTrue(ambiguous.Contains("ambiguous"), ambiguous);

        const string ukx = "LineageMonsters2";
        const string notify = "AnimNotify_Sound358";
        const string stem = "h_silenos_wait_alt_2";

        Assert.IsTrue(OfficialUkxSoundImports.TryGetImport(ukx, notify, stem, out string pkg, out string grp));
        Assert.AreEqual("monsound2", pkg);
        Assert.AreEqual("heltor_silenos_warrior", grp);

        Assert.IsTrue(OfficialWaveTable.TryResolve(
            stem, out OfficialWaveTable.Entry entry, out _, packageHint: pkg, groupHint: grp));
        Assert.AreEqual(
            "Data/Sounds/MonSound/heltor_silenos_warrior/h_silenos_wait_alt_2",
            entry.ResourcesPath);
    }

    [Test]
    public void L2Ui_canonical_path_drops_assets_segment()
    {
        string legacy = "Data/UI/Assets/Frame/Frame_DF_Ver/ps_sizecontrol1";
        Assert.AreEqual(
            "Data/UI/Frame/Frame_DF_Ver/ps_sizecontrol1",
            L2UiResources.CanonicalResourcesPath(legacy));
    }

    [Test]
    public void Interlude_font_type_6_maps_to_tahoma_resource()
    {
        InterludeFontTypeTable.LoadFrom(
            "font_type\tresources_font_path\n6\tData/UI/Font/tahoma\n",
            "test://fonts");
        Assert.IsTrue(InterludeFontTypeTable.TryGetResourcesFontPath(6, out string path));
        Assert.AreEqual("Data/UI/Font/tahoma", path);
        Assert.IsNotNull(Resources.Load<Font>(path));
    }

    [Test]
    public void Music_bank_resolves_s16_d_and_ct_darkelf_case_aliases()
    {
        OfficialMusicBankEvents.LoadFrom(
            "track\tevent_path\n"
            + "S16_D\tevent:/Music/l2_lobby/s16_d\n"
            + "CT_DarkElf\tevent:/Music/l2_lobby/ct_darkelf\n",
            "test://bank");
        Assert.IsTrue(OfficialMusicBankEvents.TryResolve("S16_D", out string s16, out _));
        Assert.AreEqual("event:/Music/l2_lobby/s16_d", s16);
        Assert.IsTrue(OfficialMusicBankEvents.TryResolve("ct_darkelf", out string ct, out _));
        Assert.AreEqual("event:/Music/l2_lobby/ct_darkelf", ct);
    }

    [Test]
    public void Music_bank_has_no_invented_NT_DarkElf_event()
    {
        OfficialMusicBankEvents.LoadFrom(
            File.ReadAllText(
                System.IO.Path.Combine(
                    Application.streamingAssetsPath,
                    OfficialMusicBankEvents.RelativePath)),
            "prod://bank");
        Assert.IsFalse(OfficialMusicBankEvents.TryResolve("NT_DarkElf", out _, out string error));
        Assert.IsTrue(error.Contains("NT_DarkElf"), error);
    }
}