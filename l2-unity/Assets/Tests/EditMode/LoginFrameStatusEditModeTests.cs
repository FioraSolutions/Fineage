using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The login frame is 256x125 with no message: Remember me sits under the password edit and
/// Login/Exit move down, then the frame grows to hold a wrapped status line under the buttons.
/// </summary>
public sealed class LoginFrameStatusEditModeTests
{
    static string LoadUss()
    {
        string path = Path.Combine(Application.dataPath, "Resources/Data/UI/_Elements/L2StyleSheet.uss");
        Assert.IsTrue(File.Exists(path), "missing L2StyleSheet.uss");
        return Regex.Replace(File.ReadAllText(path), @"/\*.*?\*/", "", RegexOptions.Singleline);
    }

    // Declarations of every rule whose selector list contains exactly this selector.
    static string RuleBody(string uss, string selector)
    {
        string found = null;
        int count = 0;
        foreach (Match rule in Regex.Matches(uss, @"([^{}]*)\{([^}]*)\}"))
        {
            foreach (string raw in rule.Groups[1].Value.Split(','))
            {
                if (Regex.Replace(raw.Trim(), @"\s+", " ") != selector)
                    continue;
                count++;
                found = (found ?? "") + ";" + rule.Groups[2].Value;
            }
        }
        Assert.IsNotNull(found, "L2StyleSheet.uss has no rule '" + selector + "'");
        return found;
    }

    static string Decl(string body, string prop)
    {
        Match m = null;
        foreach (Match candidate in Regex.Matches(body, @"(?:^|[;\s])" + Regex.Escape(prop) + @"\s*:\s*([^;]*)"))
            m = candidate;
        return m == null ? null : Regex.Replace(m.Groups[1].Value.Trim(), @"\s+", " ");
    }

    [Test]
    public void Login_frame_is_pinned_by_its_top_edge_and_grows_downward()
    {
        string uss = LoadUss();
        string frame = RuleBody(uss, ".il-login .il-login-frame");
        Assert.AreEqual("absolute", Decl(frame, "position"),
            ".il-login .il-login-frame must be absolutely positioned so flex centering cannot move it when the status line appears");
        Assert.AreEqual("50%", Decl(frame, "left"));
        Assert.AreEqual("50%", Decl(frame, "top"));
        Assert.AreEqual("-128px -54px", Decl(frame, "translate"),
            "fixed top edge: translate must not depend on the frame height");
        Assert.AreEqual("256px", Decl(frame, "width"));
        Assert.AreEqual("auto", Decl(frame, "height"), "height auto lets the status line grow the frame downward");
        Assert.AreEqual("125px", Decl(frame, "min-height"), "base frame height without a message");
        Assert.IsNull(Decl(frame, "background-color"));

        // No other rule may re-anchor the frame.
        foreach (Match rule in Regex.Matches(uss, @"([^{}]*)\{([^}]*)\}"))
        {
            string selector = rule.Groups[1].Value;
            bool targetsFrame = false;
            foreach (string raw in selector.Split(','))
            {
                string one = Regex.Replace(raw.Trim(), @"\s+", " ");
                int sp = one.LastIndexOf(' ');
                string subject = sp >= 0 ? one.Substring(sp + 1) : one;
                if (Regex.IsMatch(subject, @"\.il-login-frame(?![\w-])"))
                    targetsFrame = true;
            }
            if (!targetsFrame)
                continue;
            string body = rule.Groups[2].Value;
            string pos = Decl(body, "position");
            if (pos != null)
                Assert.AreEqual("absolute", pos, "rule '" + selector.Trim() + "' changes the login frame positioning");
        }
    }

    [Test]
    public void Status_line_is_in_the_frame_flow_below_the_buttons()
    {
        VisualTreeAsset asset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Login/LoginWindow");
        Assert.IsNotNull(asset, "Data/UI/_Elements/Login/LoginWindow.uxml did not load");
        VisualElement frame = asset.CloneTree().Q<VisualElement>("LoginFrame");
        Assert.IsNotNull(frame, "LoginFrame");
        Label status = frame.Q<Label>("LabelError");
        VisualElement buttons = frame.Q<VisualElement>("LoginButtons");
        Assert.IsNotNull(status, "LabelError");
        Assert.IsNotNull(buttons, "LoginButtons");
        Assert.AreSame(frame, status.parent, "status line must be a direct child of the frame");
        Assert.Greater(frame.IndexOf(status), frame.IndexOf(buttons), "status line comes after Login/Exit in the flex column");

        string error = RuleBody(LoadUss(), ".il-login .il-login-error");
        Assert.AreEqual("relative", Decl(error, "position"), "status line must stay in the flex flow so it stretches the frame");
        Assert.AreEqual("normal", Decl(error, "white-space"), "status line wraps to 1-2 lines");
        Assert.AreEqual("none", Decl(error, "display"), "status line is hidden until there is a message");
    }

    [Test]
    public void Remember_checkbox_checked_rule_swaps_the_box_texture()
    {
        string uss = LoadUss();
        string box = RuleBody(uss, ".il-native-checkbox-box");
        StringAssert.Contains("Interlude_CheckBox", Decl(box, "background-image") ?? "");
        string checkedBox = RuleBody(uss, ".il-native-checkbox:checked .il-native-checkbox-box");
        StringAssert.Contains("Interlude_CheckBox_Checked", Decl(checkedBox, "background-image") ?? "");
        Assert.IsFalse(Regex.IsMatch(uss, @"unity-toggle__checkmark|#unity-checkmark"),
            "the remember checkbox is drawn by RememberBox; Unity checkmark rules would paint a second box");

        VisualTreeAsset asset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Login/LoginWindow");
        Toggle remember = asset.CloneTree().Q<Toggle>("RememberToggle");
        Assert.IsTrue(remember.ClassListContains("il-native-checkbox"));
        Assert.IsTrue(remember.Q<VisualElement>("RememberBox").ClassListContains("il-native-checkbox-box"));
    }

    [Test]
    public void Login_uxml_has_remember_toggle_and_status_label_inside_the_frame()
    {
        VisualTreeAsset asset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Login/LoginWindow");
        Assert.IsNotNull(asset, "Data/UI/_Elements/Login/LoginWindow.uxml did not load");
        VisualElement root = asset.CloneTree();
        VisualElement frame = root.Q<VisualElement>("LoginFrame");
        Assert.IsNotNull(frame, "LoginFrame");

        Toggle remember = frame.Q<Toggle>("RememberToggle");
        Assert.IsNotNull(remember, "RememberToggle must be inside LoginFrame");
        Assert.IsTrue(remember.ClassListContains("il-login-remember"));

        Label status = frame.Q<Label>("LabelError");
        Assert.IsNotNull(status, "LabelError must be inside LoginFrame");
        Assert.IsTrue(status.ClassListContains("il-login-error"));
        Assert.AreEqual(PickingMode.Ignore, status.pickingMode);
    }
    [Test]
    public void Login_uxml_has_remember_box_and_interlude_minilogo_and_no_replay()
    {
        VisualTreeAsset asset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Login/LoginWindow");
        Assert.IsNotNull(asset, "Data/UI/_Elements/Login/LoginWindow.uxml did not load");
        VisualElement root = asset.CloneTree();

        VisualElement mini = root.Q<VisualElement>("InterludeMiniLogo");
        Assert.IsNotNull(mini, "InterludeMiniLogo must be on the login screen");
        Assert.IsTrue(mini.ClassListContains("il-login-minilogo"));

        Toggle remember = root.Q<Toggle>("RememberToggle");
        Assert.IsNotNull(remember, "RememberToggle");
        VisualElement box = remember.Q<VisualElement>("RememberBox");
        Assert.IsNotNull(box, "RememberBox must be inside RememberToggle");
        Assert.IsTrue(box.ClassListContains("il-login-remember-box"));

        VisualElement menu = root.Q<VisualElement>("LoginMenu");
        Assert.IsNotNull(menu, "LoginMenu");
        Assert.IsNull(menu.Q<VisualElement>("ReplayButton"), "ReplayButton was removed from the login menu");
        Assert.IsNotNull(menu.Q<VisualElement>("NewAccountButton"));
        Assert.IsNotNull(menu.Q<VisualElement>("LostAccountButton"));
        Assert.IsNotNull(menu.Q<VisualElement>("OptionsButton"));
        Assert.IsNotNull(menu.Q<VisualElement>("ProductionTeamButton"));
    }

    [Test]
    public void Remember_row_sits_under_the_password_edit_in_the_frame_flow()
    {
        string remember = RuleBody(LoadUss(), ".il-login .il-login-remember");
        Assert.AreEqual("relative", Decl(remember, "position"), "remember row is laid out by the frame flex column");
        Assert.AreEqual("84px", Decl(remember, "margin-left"), "remember box aligns with the edits at x=84");
        Assert.AreEqual("16px", Decl(remember, "height"));
    }

    [Test]
    public void Login_textures_load_as_Texture2D()
    {
        Texture2D mini = Resources.Load<Texture2D>("Data/UI/Login/mini_logo-e");
        Assert.IsNotNull(mini, "Data/UI/Login/mini_logo-e did not load as Texture2D");
        Assert.AreEqual(256, mini.width, "mini_logo-e width");
        Assert.AreEqual(256, mini.height, "mini_logo-e height");

        Texture2D box = Resources.Load<Texture2D>("Data/UI/Common/Interlude/Interlude_CheckBox");
        Assert.IsNotNull(box, "Data/UI/Common/Interlude/Interlude_CheckBox did not load as Texture2D");
        Texture2D checkedBox = Resources.Load<Texture2D>("Data/UI/Common/Interlude/Interlude_CheckBox_Checked");
        Assert.IsNotNull(checkedBox, "Data/UI/Common/Interlude/Interlude_CheckBox_Checked did not load as Texture2D");
    }

    [Test]
    public void Remember_box_is_a_direct_child_of_the_toggle()
    {
        VisualTreeAsset asset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Login/LoginWindow");
        Assert.IsNotNull(asset, "Data/UI/_Elements/Login/LoginWindow.uxml did not load");
        VisualElement root = asset.CloneTree();
        Toggle remember = root.Q<Toggle>("RememberToggle");
        Assert.IsNotNull(remember, "RememberToggle");
        VisualElement box = remember.Q<VisualElement>("RememberBox");
        Assert.IsNotNull(box, "RememberBox");
        // The checked texture is applied by .il-native-checkbox:checked .il-native-checkbox-box on this box.
        Assert.AreSame(remember, box.parent, "RememberBox must be a direct child of RememberToggle");

        remember.SetValueWithoutNotify(true);
        Assert.IsTrue(remember.value);
        remember.SetValueWithoutNotify(false);
        Assert.IsFalse(remember.value);
    }
}
