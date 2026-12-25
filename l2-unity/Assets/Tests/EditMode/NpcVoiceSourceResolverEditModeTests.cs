using NUnit.Framework;

public sealed class NpcVoiceSourceResolverEditModeTests
{
    [Test]
    public void Peaceful_npcs_on_monster_meshes_resolve_to_MonSound_without_error()
    {
        // Nerupa (30370), Fairy (31848), Treant (31851)
        var nerupa = NpcVoiceSourceResolver.Resolve(new[] { "MonSound.arachnid_dmg_1", "MonSound.arachnid_dmg_2", "MonSound.arachnid_dmg_3" });
        Assert.AreEqual(NpcVoiceSourceKind.MonSound, nerupa.Kind);
        Assert.AreEqual("arachnid", nerupa.MonSoundNpcName);
        Assert.IsFalse(nerupa.IsError);

        var fairy = NpcVoiceSourceResolver.Resolve(new[] { "MonSound.fairy_dmg_1", "MonSound.fairy_dmg_2", "MonSound.fairy_dmg_3" });
        Assert.AreEqual(NpcVoiceSourceKind.MonSound, fairy.Kind);
        Assert.AreEqual("fairy", fairy.MonSoundNpcName);
        Assert.IsFalse(fairy.IsError);

        var treant = NpcVoiceSourceResolver.Resolve(new[] { "MonSound.treant_dmg_1", "MonSound.treant_dmg_2", "MonSound.treant_dmg_3" });
        Assert.AreEqual(NpcVoiceSourceKind.MonSound, treant.Kind);
        Assert.AreEqual("treant", treant.MonSoundNpcName);
        Assert.IsFalse(treant.IsError);
    }

    [Test]
    public void Empty_damage_sound_including_ParseArray_empty_braces_is_valid_None()
    {
        string[] parsedEmpty = DatUtils.ParseArray("{}");
        var fromBraces = NpcVoiceSourceResolver.Resolve(parsedEmpty);
        Assert.AreEqual(NpcVoiceSourceKind.None, fromBraces.Kind);
        Assert.IsFalse(fromBraces.IsError);

        var fromZeroLength = NpcVoiceSourceResolver.Resolve(new string[0]);
        Assert.AreEqual(NpcVoiceSourceKind.None, fromZeroLength.Kind);
        Assert.IsFalse(fromZeroLength.IsError);

        var fromWhitespace = NpcVoiceSourceResolver.Resolve(new[] { "", "   ", "{}" });
        Assert.AreEqual(NpcVoiceSourceKind.None, fromWhitespace.Kind);
        Assert.IsFalse(fromWhitespace.IsError);
    }

    [Test]
    public void Missing_field_or_unknown_token_is_flagged_as_error()
    {
        var missing = NpcVoiceSourceResolver.Resolve((string[])null);
        Assert.IsTrue(missing.MissingField);
        Assert.IsTrue(missing.IsError);

        var unknown = NpcVoiceSourceResolver.Resolve(new[] { "MysteryBank.foo_dmg_1" });
        Assert.AreEqual(NpcVoiceSourceKind.Unknown, unknown.Kind);
        Assert.IsTrue(unknown.IsError);
        Assert.AreEqual("MysteryBank.foo_dmg_1", unknown.RawToken);
    }

    [Test]
    public void MonSound_numbered_banks_are_accepted_by_token_path_and_voice_resolver()
    {
        string[] banks = { "MonSound", "MonSound2", "MonSound3", "MonSound4", "MonSound6", "MonSound7", "MonSound19" };
        for (int i = 0; i < banks.Length; i++)
        {
            string token = banks[i] + ".golem_dmg_1";
            Assert.IsTrue(InterludeSoundTokenPath.TryFromDatToken(token, out string eventPath), token);
            Assert.AreEqual("event:/MonSound/golem_dmg_1", eventPath, token);

            var resolved = NpcVoiceSourceResolver.Resolve(new[] { token });
            Assert.AreEqual(NpcVoiceSourceKind.MonSound, resolved.Kind, token);
            Assert.AreEqual("golem", resolved.MonSoundNpcName, token);
            Assert.IsFalse(resolved.IsError, token);
        }
    }

    [Test]
    public void Monster_with_ChrSound_resolves_to_ChrSound_bank()
    {
        var source = NpcVoiceSourceResolver.Resolve(new[] { "ChrSound.MHFighter_Dmg_1", "ChrSound.MHFighter_Dmg_2" });
        Assert.AreEqual(NpcVoiceSourceKind.ChrSound, source.Kind);
        Assert.AreEqual("MHFighter", source.ChrSoundBank);
        Assert.IsFalse(source.IsError);
    }
}
