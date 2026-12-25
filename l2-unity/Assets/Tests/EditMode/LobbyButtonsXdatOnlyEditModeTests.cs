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
    public void LobbyButtonsHaveSingleStylesheetFace()
    {
        // CharSelect Start/menu are laid out natively now (InterludeWindowLayout.Apply is no longer
        // called on them), so the one face is the stylesheet texture on the Button itself.
        string uss = Regex.Replace(Load(UssPath), @"/\*.*?\*/", "", RegexOptions.Singleline);
        foreach (string cls in new[] { "il-native-btn-lg", "il-native-btn" })
        {
            int faces = 0;
            foreach (Match rule in Regex.Matches(uss, @"([^{}]*)\{([^}]*)\}"))
            {
                string selector = rule.Groups[1].Value;
                if (!selector.Contains(cls))
                    continue;
                StringAssert.DoesNotContain("l2-button-bg", selector,
                    "stylesheet rule '" + selector.Trim() + "' paints a second face on a lobby button");
                if (Regex.IsMatch(selector.Trim(), @"^\." + cls + "$")
                    && Regex.IsMatch(rule.Groups[2].Value, @"background-image\s*:\s*resource\("))
                    faces++;
            }
            Assert.AreEqual(1, faces, cls + " must have exactly one base face rule");
        }
    }
}
