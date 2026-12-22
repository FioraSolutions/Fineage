#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Applies shared import rules from <c>ImportPolicy/asset-import-rules.json</c>.
///
/// <para>
/// Inside the shared scope a texture or clip that no rule covers is an exception naming the path (and
/// the rule ids that were tried), never a log-and-continue: a logged error left the asset imported with
/// whatever the importer happened to keep, and the CI checker then drifted from the tree with nobody
/// responsible for the file. The only silent path is the one the rules file declares itself —
/// <c>textureScope.excludePathGlobs</c>, which vendor plugins match (their metas are the plugin's own).
/// </para>
/// </summary>
public sealed class FineageAssetImportPostprocessor : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        string path = assetPath.Replace('\\', '/');
        var importer = (TextureImporter)assetImporter;
        // No pre-decoded alpha argument: the rule resolves through SourceAlpha itself, so the preprocess
        // pass and the postprocess pass can never disagree about the same texture (#2211). Outside the
        // scope this returns null and the importer's own settings stand; inside it, a miss throws.
        var rule = FineageAssetImportRules.ResolveTextureRule(path);
        if (rule == null)
            return;

        var expectation = FineageAssetImportRules.BuildTextureExpectation(rule);
        if (expectation == null)
            throw new InvalidOperationException(
                "import policy: rule " + rule.id + " produced no texture expectation path=" + path);

        FineageAssetImportRules.ApplyTextureRule(importer, expectation);
    }

    void OnPreprocessAudio()
    {
        string path = assetPath.Replace('\\', '/');
        var rule = FineageAssetImportRules.ResolveAudioRule(path);

        var expectation = FineageAssetImportRules.BuildAudioExpectation(rule, path);
        FineageAssetImportRules.ApplyAudioRule((AudioImporter)assetImporter, expectation);
    }

    void OnPreprocessModel()
    {
        string path = assetPath.Replace('\\', '/');
        if (!FineageAssetImportRules.IsInMeshScope(path))
            return;

        var expectation = FineageAssetImportRules.BuildMeshReadableExpectation(path);
        FineageAssetImportRules.ApplyMeshReadableRule((ModelImporter)assetImporter, expectation);
    }

    static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
    {
        var rules = FineageAssetImportRules.Load();
        if (rules?.requiredReadableAssets == null)
            return;

        foreach (var required in rules.requiredReadableAssets)
        {
            if (string.IsNullOrEmpty(required.assetPath))
                continue;
            string full = System.IO.Path.GetFullPath(
                System.IO.Path.Combine(Application.dataPath, "..", required.assetPath));
            string text = System.IO.File.Exists(full) ? System.IO.File.ReadAllText(full) : null;
            if (text == null)
                throw new InvalidOperationException(
                    "import policy: required readable asset missing path="
                    + required.assetPath
                    + " reason="
                    + required.reason);

            string needle = "  " + required.yamlField + ": " + required.expectedValue;
            if (!text.Contains(needle))
            {
                throw new InvalidOperationException(
                    "import policy: required "
                    + required.yamlField
                    + "="
                    + required.expectedValue
                    + " not set on "
                    + required.assetPath
                    + " ("
                    + required.reason
                    + ")");
            }
        }

        foreach (string path in importedAssets)
        {
            string normalized = path.Replace('\\', '/');
            if (normalized.EndsWith(".anim", StringComparison.OrdinalIgnoreCase)
                && (normalized.StartsWith("Assets/Resources/Data/Animations/LineageNPCs", StringComparison.OrdinalIgnoreCase)
                    || normalized.StartsWith("Assets/Resources/Data/Animations/LineageMonsters", StringComparison.OrdinalIgnoreCase)))
            {
                AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(normalized);
                if (clip != null)
                {
                    if (L2AnimClipPipeline.IsDeathWaitSequence(clip.name))
                    {
                        AnimationClipSettings st = AnimationUtility.GetAnimationClipSettings(clip);
                        if (!st.loopTime)
                            L2AnimClipPipeline.ApplyStandardLoopSettings(clip, true);
                    }
                    else if (L2AnimClipPipeline.IsDeathSequence(clip.name))
                    {
                        AnimationClipSettings st = AnimationUtility.GetAnimationClipSettings(clip);
                        if (st.loopTime)
                            L2AnimClipPipeline.ApplyStandardLoopSettings(clip, false);
                    }
                }
                continue;
            }
            if (!normalized.EndsWith(".png") && !normalized.EndsWith(".jpg") && !normalized.EndsWith(".jpeg")
                && !normalized.EndsWith(".tga") && !normalized.EndsWith(".psd"))
                continue;
            var rule = FineageAssetImportRules.ResolveTextureRule(normalized);
            if (rule == null || !rule.readable)
                continue;
            var tex = AssetImporter.GetAtPath(normalized) as TextureImporter;
            if (tex != null && !tex.isReadable)
            {
                throw new InvalidOperationException(
                    "import policy: texture rule "
                    + rule.id
                    + " expects readable but isReadable=false path="
                    + normalized);
            }
        }
    }
}
#endif
