#if UNITY_EDITOR
using NUnit.Framework;

/// <summary>
/// Rule resolution that the Editor importer and scripts/lib/asset_import_policy.py must agree on (#2211).
/// </summary>
public sealed class ImportPolicyRulesEditModeTests
{
    const string ShortClip = "Assets/Resources/Data/Sounds/ItemSound/sys_battle_start.wav";
    const string LongClipByName = "Assets/Resources/Data/Sounds/MonSound/boss_fin/frintessa_damage2.wav";
    const string DefaultClip = "Assets/Resources/Data/Sounds/AmbSound/Abandoned_Camp/ac_percussion_01.wav";
    const string OutsideSounds = "Assets/Resources/Data/Audio/intro.ogg";

    [Test]
    public void PathGlobRuleWinsOverAudioDefault()
    {
        // The clip is 3.95 s, so audio-default's thresholds would turn it into CompressedInMemory 0.65.
        var rule = FineageAssetImportRules.ResolveAudioRule(ShortClip);
        Assert.AreEqual("audio-sfx-short", rule.id);
        var expectation = FineageAssetImportRules.BuildAudioExpectation(rule, ShortClip);
        Assert.AreEqual(UnityEngine.AudioClipLoadType.DecompressOnLoad, expectation.LoadType);
        Assert.AreEqual(1.0f, expectation.Quality, 1e-6f);
    }

    [Test]
    public void FilenameGlobRuleReachesStreamingLong()
    {
        var rule = FineageAssetImportRules.ResolveAudioRule(LongClipByName);
        Assert.AreEqual("audio-streaming-long", rule.id);
        var expectation = FineageAssetImportRules.BuildAudioExpectation(rule, LongClipByName);
        Assert.AreEqual(UnityEngine.AudioClipLoadType.Streaming, expectation.LoadType);
        Assert.AreEqual(0.7f, expectation.Quality, 1e-6f);
    }

    [Test]
    public void DurationOverridesExistOnlyWhereTheRulesFileDeclaresThem()
    {
        // JsonUtility instantiates a nested [Serializable] object even when the key is absent, which is
        // how every rule ended up running audio-default's thresholds. Only the raw JSON decides presence.
        var shortRule = FineageAssetImportRules.ResolveAudioRule(ShortClip);
        var defaultRule = FineageAssetImportRules.ResolveAudioRule(DefaultClip);
        Assert.IsNull(shortRule.durationOverrides, "audio-sfx-short declares no thresholds");
        Assert.IsNotNull(defaultRule.durationOverrides, "audio-default declares thresholds");
        Assert.AreEqual(30f, defaultRule.durationOverrides.streamingMinSeconds, 1e-6f);
    }

    [Test]
    public void ClipOutsideSoundsHasAnExplicitRule()
    {
        // intro.ogg used to resolve to nothing and log "no audio rule matched".
        var rule = FineageAssetImportRules.ResolveAudioRule(OutsideSounds);
        Assert.AreEqual("audio-outside-sounds", rule.id);
    }

    [Test]
    public void VendorPluginsAreOutsideTheSharedScope()
    {
        Assert.IsFalse(FineageAssetImportRules.IsInTextureScope("Assets/Plugins/FMOD/images/AddIcon.png"));
        Assert.IsFalse(FineageAssetImportRules.IsInTextureScope(
            "Assets/Plugins/Simple Water Shader/WaterSurface_atlas.tif"));
        Assert.IsTrue(FineageAssetImportRules.IsInTextureScope(
            "Assets/Resources/Data/UI/Assets/Button/Next.png"));
        // Outside the scope there is no rule to apply, and that is not an error.
        Assert.IsNull(FineageAssetImportRules.ResolveTextureRule("Assets/Plugins/FMOD/images/AddIcon.png"));
    }

    [Test]
    public void MissingSourceInsideScopeThrowsNamingThePath()
    {
        // Inside textureScope a texture the policy must rule can never be skipped silently: the
        // postprocessor used to log "no texture rule matched" and continue, which left the asset
        // imported with whatever settings it already had while CI compared the same rule and drifted.
        // The alpha rule needs the source, so a path with no file is the reachable miss.
        const string missing = "Assets/Resources/Data/Textures/__import_policy_missing__.png";
        var ex = Assert.Throws<System.IO.FileNotFoundException>(
            () => FineageAssetImportRules.ResolveTextureRule(missing));
        StringAssert.Contains("__import_policy_missing__", ex.Message);
    }
}
#endif
