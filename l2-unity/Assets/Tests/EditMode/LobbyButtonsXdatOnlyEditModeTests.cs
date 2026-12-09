using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// The lobby Start/Create/Delete/Re-Login buttons are xdat controls of NCLobbyStartWnd and
/// NCLobbyFunctionWnd: InterludeWindowLayout places them at their CharacterSelect.json rect and
/// stamps BigButton/BigButton2 (+ _down) on the Button itself. A UXML "ButtonBg" overlay or a
/// stylesheet face on these buttons is a second face path; the old one (min-height 32, 9-slice 15,
/// bigbutton2 128x32 stretched into 116x31) is what drew the faces outside the frames.
/// </summary>
public sealed class LobbyButtonsXdatOnlyEditModeTests
{
    const string UxmlPath = "Resources/Data/UI/_Elements/Login/CharSelectWindow.uxml";
    const string UssPath = "Resources/Data/UI/_Elements/L2StyleSheet.uss";
    static readonly string[] Buttons = { "btnStart", "btnCreate", "btnDelete", "btnReLogin" };

    static string Load(string relative)
    {
        string path = Path.Combine(Application.dataPath, relative);
        if (!File.Exists(path))
            Assert.Fail("missing Assets/" + relative);
        return File.ReadAllText(path);
    }

    [Test]
    public void LobbyButtonsHaveNoUxmlFaceOverlay()
    {
        string uxml = Load(UxmlPath);
        foreach (string id in Buttons)
        {
            Match open = Regex.Match(uxml, "<ui:Button[^>]*name=\"" + id + "\"[^>]*>");
            Assert.IsTrue(open.Success, "CharSelectWindow.uxml has no Button '" + id + "'");
            int close = uxml.IndexOf("</ui:Button>", open.Index, System.StringComparison.Ordinal);
            Assert.Greater(close, open.Index, "Button '" + id + "' is not closed");
            string body = uxml.Substring(open.Index, close - open.Index);
            StringAssert.DoesNotContain("ButtonBg", body,
                "Button '" + id + "' has a ButtonBg overlay; its face comes from WindowLayouts.json only");
            StringAssert.DoesNotContain("margin-top", open.Value,
                "Button '" + id + "' has a UXML margin; its rect comes from WindowLayouts.json only");
        }
    }

    [Test]
    public void LobbyButtonsHaveNoStylesheetFace()
    {
        string uss = Load(UssPath);
        foreach (Match rule in Regex.Matches(uss, @"([^{}]*)\{([^}]*)\}"))
        {
            string selector = rule.Groups[1].Value;
            if (!selector.Contains("il-char-select-start-btn") && !selector.Contains("il-char-select-menu-btn"))
                continue;
            StringAssert.DoesNotContain("l2-button-bg", selector,
                "stylesheet rule '" + selector.Trim() + "' paints a second face on a lobby xdat button");
            StringAssert.DoesNotMatch(@"background-image\s*:\s*resource\(", rule.Groups[2].Value,
                "stylesheet rule '" + selector.Trim() + "' paints a texture on a lobby xdat button");
        }
    }
}
