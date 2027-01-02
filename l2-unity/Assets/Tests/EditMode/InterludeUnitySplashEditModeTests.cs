using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Regression for #2763: Unity player splash uses retail Interlude sp_32b_01, not the Made with Unity logo.
/// </summary>
public sealed class InterludeUnitySplashEditModeTests
{
    public const string InterludeSplashAssetPath =
        "Assets/Resources/Data/UI/Splash/Interlude/sp_32b_01.png";

    public const string InterludeSplashAssetGuid = "3fb368dcd8f54200ae86e0d3f8f76002";

    const string SpriteFileId = "6283047192837465123";

    [Test]
    public void ProjectSettings_asset_disables_unity_logo_and_references_interlude_splash()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string settingsPath = Path.Combine(projectRoot, "ProjectSettings/ProjectSettings.asset");
        Assert.IsTrue(File.Exists(settingsPath), "Missing " + settingsPath);

        string yaml = File.ReadAllText(settingsPath);
        Assert.That(yaml, Does.Match(@"\s+m_ShowUnitySplashScreen:\s+1\s"));
        Assert.That(yaml, Does.Match(@"\s+m_ShowUnitySplashLogo:\s+0\s"));
        Assert.That(yaml, Does.Match(@"\s+m_SplashScreenAnimation:\s+0\s"));
        Assert.That(yaml, Does.Match(@"\s+m_SplashScreenBackgroundAnimationZoom:\s+0\s"));
        Assert.That(yaml, Does.Match(@"\s+blurSplashScreenBackground:\s+0\s"));

        string landscapePattern =
            @"splashScreenBackgroundSourceLandscape:\s+\{fileID:\s+"
            + SpriteFileId
            + @",\s+guid:\s+"
            + InterludeSplashAssetGuid
            + @",\s+type:\s+3\}";
        Assert.That(yaml, Does.Match(landscapePattern));

        string portraitPattern =
            @"splashScreenBackgroundSourcePortrait:\s+\{fileID:\s+"
            + SpriteFileId
            + @",\s+guid:\s+"
            + InterludeSplashAssetGuid
            + @",\s+type:\s+3\}";
        Assert.That(yaml, Does.Match(portraitPattern));
    }

    [Test]
    public void Interlude_splash_png_and_meta_exist_on_disk()
    {
        string pngPath = Path.Combine(Application.dataPath, "..", InterludeSplashAssetPath).Replace('\\', '/');
        pngPath = Path.GetFullPath(pngPath);
        Assert.IsTrue(File.Exists(pngPath), "Missing retail splash PNG at " + InterludeSplashAssetPath);

        string metaPath = pngPath + ".meta";
        Assert.IsTrue(File.Exists(metaPath), "Missing .meta for " + InterludeSplashAssetPath);

        string meta = File.ReadAllText(metaPath);
        Assert.That(meta, Does.Contain("guid: " + InterludeSplashAssetGuid));
        Assert.That(meta, Does.Contain("Interlude retail startup splash"));

        var match = Regex.Match(meta, @"width:\s+(\d+)[\s\S]*?height:\s+(\d+)", RegexOptions.Multiline);
        Assert.IsTrue(match.Success, "Sprite rect missing from " + InterludeSplashAssetPath + ".meta");
        Assert.AreEqual("640", match.Groups[1].Value);
        Assert.AreEqual("480", match.Groups[2].Value);
    }

    [Test]
    public void PlayerSettings_API_matches_project_settings_contract()
    {
        Assert.IsTrue(PlayerSettings.SplashScreen.show, "Splash screen must stay enabled with Interlude artwork.");
        Assert.IsFalse(PlayerSettings.SplashScreen.showUnityLogo, "Made with Unity logo must be disabled on Unity 6 Personal.");

        Sprite landscape = PlayerSettings.SplashScreen.background;
        Sprite portrait = PlayerSettings.SplashScreen.backgroundPortrait;
        Assert.IsNotNull(landscape, "Landscape splash background sprite is not assigned.");
        Assert.IsNotNull(portrait, "Portrait splash background sprite is not assigned.");

        string landscapePath = AssetDatabase.GetAssetPath(landscape);
        string portraitPath = AssetDatabase.GetAssetPath(portrait);
        Assert.AreEqual(InterludeSplashAssetPath, landscapePath);
        Assert.AreEqual(InterludeSplashAssetPath, portraitPath);

        Assert.IsFalse(PlayerSettings.SplashScreen.blurBackgroundImage);
        Assert.AreEqual(
            PlayerSettings.SplashScreen.AnimationMode.Static,
            PlayerSettings.SplashScreen.animationMode);
    }
}