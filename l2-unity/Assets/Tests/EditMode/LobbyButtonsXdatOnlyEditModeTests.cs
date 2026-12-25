using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// The lobby Start/Create/Delete/Re-Login buttons are laid out natively in CharSelectWindow.uxml/USS
/// (InterludeWindowLayout.Apply is no longer called on them). Their single face is the Interlude
/// bigbutton / bigbutton2 texture on the Button itself, from the shared .il-native-btn /
/// .il-native-btn-lg primitives (:hover / :active only swap that same face). A UXML "ButtonBg"
/// overlay or any other non-state stylesheet rule that paints a background-image on these buttons
/// (compound selectors such as .il-char-select .il-native-btn, or #btnStart etc.) is a second face.
/// </summary>
public sealed class LobbyButtonsXdatOnlyEditModeTests
{
    const string UxmlPath = "Resources/Data/UI/_Elements/Login/CharSelectWindow.uxml";
    const string UssPath = "Resources/Data/UI/_Elements/L2StyleSheet.uss";
    static readonly string[] Buttons = { "btnStart", "btnCreate", "btnDelete", "btnReLogin" };
    static readonly string[] FaceClasses = { "il-native-btn", "il-native-btn-lg" };

    static string Load(string relative)
    {
        string path = Path.Combine(Application.dataPath, relative);
        if (!File.Exists(path))
            Assert.Fail("missing Assets/" + relative);
        return File.ReadAllText(path);
    }

    static Match ButtonTag(string uxml, string id)
    {
        Match open = Regex.Match(uxml, "<ui:Button[^>]*name=\"" + id + "\"[^>]*>");
        Assert.IsTrue(open.Success, "CharSelectWindow.uxml has no Button '" + id + "'");
        return open;
    }

    static List<string> ClassesOf(Match open)
    {
        Match cls = Regex.Match(open.Value, "class=\"([^\"]*)\"");
        var list = new List<string>();
        if (cls.Success)
            list.AddRange(cls.Groups[1].Value.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
        return list;
    }

    [Test]
    public void LobbyButtonsHaveNoUxmlFaceOverlay()
    {
        string uxml = Load(UxmlPath);
        foreach (string id in Buttons)
        {
            Match open = ButtonTag(uxml, id);
            int close = uxml.IndexOf("</ui:Button>", open.Index, System.StringComparison.Ordinal);
            Assert.Greater(close, open.Index, "Button '" + id + "' is not closed");
            string body = uxml.Substring(open.Index, close - open.Index);
            StringAssert.DoesNotContain("ButtonBg", body,
                "Button '" + id + "' has a ButtonBg overlay; its single face is the .il-native-btn(-lg) texture on the Button itself");
            StringAssert.DoesNotContain("background-image", open.Value,
                "Button '" + id + "' sets an inline background-image; its single face is the .il-native-btn(-lg) texture");
            StringAssert.DoesNotContain("margin-top", open.Value,
                "Button '" + id + "' has a UXML margin; its place comes from the native Start/menu panel layout in UXML/USS");
        }
    }

    [Test]
    public void LobbyButtonsUseNativeFaceClasses()
    {
        string uxml = Load(UxmlPath);
        foreach (string id in Buttons)
        {
            List<string> classes = ClassesOf(ButtonTag(uxml, id));
            string expected = id == "btnStart" ? "il-native-btn-lg" : "il-native-btn";
            string other = id == "btnStart" ? "il-native-btn" : "il-native-btn-lg";
            Assert.IsTrue(classes.Contains(expected), "Button '" + id + "' must have class " + expected);
            Assert.IsFalse(classes.Contains(other), "Button '" + id + "' must not have class " + other);
        }
    }

    // The rightmost compound of a selector is the element the rule styles.
    static string Subject(string selector)
    {
        string s = selector.Trim();
        int depth = 0;
        int cut = -1;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '(' || c == '[') depth++;
            else if (c == ')' || c == ']') depth--;
            else if (depth == 0 && (c == ' ' || c == '>' || c == '+' || c == '~' || c == '\t' || c == '\n' || c == '\r'))
                cut = i;
        }
        return cut >= 0 ? s.Substring(cut + 1) : s;
    }

    static bool SubjectIsLobbyButton(string subject, HashSet<string> buttonClasses)
    {
        foreach (string id in Buttons)
            if (Regex.IsMatch(subject, "#" + id + "(?![\\w-])"))
                return true;
        foreach (Match m in Regex.Matches(subject, @"\.([\w-]+)"))
            if (buttonClasses.Contains(m.Groups[1].Value))
                return true;
        return false;
    }

    static bool IsStateSelector(string selector)
    {
        return Regex.IsMatch(selector, @":(hover|active|focus|checked|disabled|inactive)\b");
    }

    [Test]
    public void LobbyButtonsHaveSingleStylesheetFace()
    {
        string uxml = Load(UxmlPath);
        // Every class the four buttons carry, so a rule on .l2-button or any extra class is caught too.
        var buttonClasses = new HashSet<string>(FaceClasses);
        foreach (string id in Buttons)
            foreach (string c in ClassesOf(ButtonTag(uxml, id)))
                buttonClasses.Add(c);

        string uss = Regex.Replace(Load(UssPath), @"/\*.*?\*/", "", RegexOptions.Singleline);
        var faces = new Dictionary<string, int> { { "il-native-btn", 0 }, { "il-native-btn-lg", 0 } };
        var extraFaces = new List<string>();
        foreach (Match rule in Regex.Matches(uss, @"([^{}]*)\{([^}]*)\}"))
        {
            string body = rule.Groups[2].Value;
            Match bg = Regex.Match(body, @"(^|[;\s])background-image\s*:\s*([^;]*)");
            bool paintsImage = bg.Success && bg.Groups[2].Value.Trim() != "none";
            if (!paintsImage)
                continue;
            foreach (string raw in rule.Groups[1].Value.Split(','))
            {
                string selector = Regex.Replace(raw.Trim(), @"\s+", " ");
                if (selector.Length == 0 || !SubjectIsLobbyButton(Subject(selector), buttonClasses))
                    continue;
                if (IsStateSelector(selector))
                    continue;
                if (faces.ContainsKey(selector.TrimStart('.')) && selector.StartsWith("."))
                {
                    faces[selector.Substring(1)]++;
                    continue;
                }
                extraFaces.Add(selector);
            }
        }

        Assert.IsEmpty(extraFaces,
            "non-state stylesheet rule(s) paint an extra face on the lobby Start/Create/Delete/Re-Login buttons: "
            + string.Join(", ", extraFaces));
        foreach (var kv in faces)
            Assert.AreEqual(1, kv.Value, "." + kv.Key + " must have exactly one base face rule");
    }
}
