using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

/// <summary>
/// #3011 audit guard: Game/**/*.uxml must use il-native-* (or stay on the explicit defer list below).
/// </summary>
public sealed class GameUxmlNativeAudit3011EditModeTests
{
    const string GameUxmlRoot = "Assets/Resources/Data/UI/_Elements/Game";

    /// <summary>
    /// Windows not yet on il-native-* in UXML (layout shells, xdat-only hosts, or follow-up batches).
    /// Update when migrating; the test fails if a new unmigrated file appears outside this set.
    /// </summary>
    static readonly HashSet<string> DeferredWithoutIlNativePrefix = new(System.StringComparer.Ordinal)
    {
        "Assets/Resources/Data/UI/_Elements/Game/Chat/MessageLabelTemplate.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/ItemEnchant/EnchantWindow.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/JoinPartyWindow.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/Map/MapWindow.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/PetStatusWindow.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/PetWindow.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/SkillLearn/TabActive.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/SkillLearn/TabPassive.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/Skillbar/SkillBarHorizontal.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/Skillbar/SkillBarVertical.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/TradeRequestWindow.uxml",
        "Assets/Resources/Data/UI/_Elements/Game/TradeWindow.uxml",
    };

    static string[] AllGameUxmlPaths() =>
        Directory.GetFiles(GameUxmlRoot, "*.uxml", SearchOption.AllDirectories)
            .Select(p => p.Replace('\\', '/'))
            .OrderBy(p => p, System.StringComparer.Ordinal)
            .ToArray();

    [Test]
    public void Audit_all_Game_uxml_either_il_native_or_explicit_defer_list()
    {
        var withoutIlNative = new List<string>();
        foreach (string path in AllGameUxmlPaths())
        {
            string text = File.ReadAllText(path);
            if (!text.Contains("il-native-"))
                withoutIlNative.Add(path);
        }

        foreach (string path in withoutIlNative)
            Assert.IsTrue(
                DeferredWithoutIlNativePrefix.Contains(path),
                path + " has no il-native-* class; migrate it or add to DeferredWithoutIlNativePrefix with justification.");

        var unexpectedDefer = DeferredWithoutIlNativePrefix
            .Where(p => !withoutIlNative.Contains(p) && File.Exists(p))
            .ToList();
        Assert.IsEmpty(
            unexpectedDefer,
            "Deferred list includes files that already use il-native-*; remove from DeferredWithoutIlNativePrefix: "
            + string.Join(", ", unexpectedDefer));
    }

    [Test]
    public void Audit_no_Game_uxml_uses_inline_style_attribute()
    {
        foreach (string path in AllGameUxmlPaths())
        {
            string text = File.ReadAllText(path);
            Assert.IsFalse(text.Contains("style=\""), path + " must not use inline style attributes (#3011)");
        }
    }
}