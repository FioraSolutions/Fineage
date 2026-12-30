using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Fineage.Net.Contract;
using Xunit;

namespace Fineage.Client.Domain.Tests;

/// <summary>
/// Step 2 of #2223: client <see cref="NetCodec.DecodeAbnormalStatusUpdate"/> fed with golden zone wire bytes
/// merged from Fineage-Backend#1560. EditMode tests cover abnormal visuals and movement; this host pins decode.
/// </summary>
public sealed class DebuffAbnormalWire2223Tests
{
    public sealed class WireFixture
    {
        public int SkillId { get; set; }
        public string Label { get; set; }
        public string SelfHex { get; set; }
        public string PeerHex { get; set; }
        public int EffectId { get; set; }
        public string Slot { get; set; }
        public string Visual { get; set; }
    }

    sealed class WireFixtureFile
    {
        public List<WireFixture> Entries { get; set; }
        public ClearedAbnormalFixture ClearedAbnormal { get; set; }
    }

    sealed class ClearedAbnormalFixture
    {
        public string SelfHex { get; set; }
        public string PeerHex { get; set; }
    }

    static string FixturePath =>
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Fixtures", "debuff-abnormal-wire-reference.json");

    public static IEnumerable<object[]> FixtureRows()
    {
        WireFixtureFile file = LoadFixture();
        for (int i = 0; i < file.Entries.Count; i++)
        {
            WireFixture row = file.Entries[i];
            yield return new object[] { row };
        }
    }

    static WireFixtureFile LoadFixture()
    {
        string json = File.ReadAllText(Path.GetFullPath(FixturePath));
        var file = JsonSerializer.Deserialize<WireFixtureFile>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        });
        Assert.NotNull(file);
        Assert.Equal(7, file.Entries.Count);
        return file;
    }

    [Theory]
    [MemberData(nameof(FixtureRows))]
    public void DecodeAbnormalStatusUpdate_matches_backend_golden_self_wire(WireFixture row)
    {
        AssertDecodeRow(row.SelfHex, row);
    }

    [Theory]
    [MemberData(nameof(FixtureRows))]
    public void DecodeAbnormalStatusUpdate_matches_backend_golden_peer_wire(WireFixture row)
    {
        AssertDecodeRow(row.PeerHex, row);
    }

    static void AssertDecodeRow(string hex, WireFixture row)
    {
        byte[] payload = Convert.FromHexString(hex);
        AbnormalStatusUpdateNetMsg decoded = NetCodec.DecodeAbnormalStatusUpdate(payload);

        Assert.Equal(1, decoded.ObjectId);
        Assert.NotNull(decoded.Effects);
        Assert.Single(decoded.Effects);

        AbnormalEffectNet effect = decoded.Effects[0];
        Assert.Equal(row.EffectId, effect.Id);
        Assert.Equal(1, effect.Value);
        Assert.Equal(120, effect.DurationSeconds);
        Assert.Equal(row.Slot, effect.Slot);
        Assert.Equal(row.Visual, effect.Visual);
    }

    [Fact]
    public void Cleared_abnormal_wire_matches_zone_encoder_and_decodes_empty_row()
    {
        WireFixtureFile file = LoadFixture();
        Assert.NotNull(file.ClearedAbnormal);
        string goldenHex = file.ClearedAbnormal.SelfHex;
        Assert.False(string.IsNullOrEmpty(goldenHex));

        var encoded = NetCodec.EncodeAbnormalStatusUpdate(new AbnormalStatusUpdateNetMsg
        {
            ObjectId = 1,
            Effects = System.Array.Empty<AbnormalEffectNet>(),
        });
        Assert.Equal(goldenHex, Convert.ToHexString(encoded), ignoreCase: true);

        AbnormalStatusUpdateNetMsg decoded = NetCodec.DecodeAbnormalStatusUpdate(encoded);
        Assert.Equal(1, decoded.ObjectId);
        Assert.NotNull(decoded.Effects);
        Assert.Empty(decoded.Effects);
    }

    [Fact]
    public void Fixture_lists_all_seven_priority_interlude_debuffs()
    {
        WireFixtureFile file = LoadFixture();
        var ids = new HashSet<int>();
        for (int i = 0; i < file.Entries.Count; i++)
            ids.Add(file.Entries[i].SkillId);

        int[] expected = { 92, 1064, 1069, 1092, 1168, 1170, 1201 };
        Assert.Equal(expected.Length, ids.Count);
        for (int i = 0; i < expected.Length; i++)
            Assert.True(ids.Contains(expected[i]), "missing skillId " + expected[i]);
    }
}