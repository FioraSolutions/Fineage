using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The login frame is 256x125 with no message: Remember me sits under the password edit and
/// Login/Exit move down, then the frame grows to hold a wrapped status line under the buttons.
/// </summary>
public sealed class LoginFrameStatusEditModeTests
{
    [Test]
    public void Frame_uses_base_height_without_a_message()
    {
        Assert.AreEqual(125f, InterludeLoginFrameMetrics.FrameHeight(0f), 0.01f);
        Assert.AreEqual(125f, InterludeLoginFrameMetrics.FrameHeight(-3f), 0.01f);
        Assert.AreEqual(125f, InterludeLoginFrameMetrics.FrameHeight(float.NaN), 0.01f);
    }

    [Test]
    public void Frame_grows_to_fit_one_and_two_lines()
    {
        // One 11px tahoma line is about 13px, two lines about 26px.
        Assert.AreEqual(116f + 13f + 9f, InterludeLoginFrameMetrics.FrameHeight(13f), 0.01f);
        Assert.AreEqual(116f + 26f + 9f, InterludeLoginFrameMetrics.FrameHeight(25.4f), 0.01f);
    }

    [Test]
    public void Status_line_starts_below_the_buttons_and_inside_the_frame_width()
    {
        Assert.Greater(InterludeLoginFrameMetrics.StatusTop, InterludeLoginFrameMetrics.ButtonsBottom);
        Assert.LessOrEqual(
            InterludeLoginFrameMetrics.StatusLeft * 2f + InterludeLoginFrameMetrics.StatusWidth,
            InterludeLoginFrameMetrics.FrameWidth + 0.01f);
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
    public void Remember_row_and_buttons_fit_the_taller_frame()
    {
        Assert.AreEqual(125f, InterludeLoginFrameMetrics.BaseHeight, 0.01f);
        Assert.AreEqual(89f, InterludeLoginFrameMetrics.ButtonsTop, 0.01f);
        Assert.AreEqual(112f, InterludeLoginFrameMetrics.ButtonsBottom, 0.01f);
        Assert.AreEqual(116f, InterludeLoginFrameMetrics.StatusTop, 0.01f);
        Assert.AreEqual(84f, InterludeLoginFrameMetrics.RememberLeft, 0.01f);
        Assert.AreEqual(66f, InterludeLoginFrameMetrics.RememberTop, 0.01f);
        Assert.Less(InterludeLoginFrameMetrics.RememberTop + 16f, InterludeLoginFrameMetrics.ButtonsTop);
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
        // The USS rule uses the child combinator: .il-login-remember:checked > .il-login-remember-box
        Assert.AreSame(remember, box.parent, "RememberBox must be a direct child of RememberToggle");

        remember.SetValueWithoutNotify(true);
        Assert.IsTrue(remember.value);
        remember.SetValueWithoutNotify(false);
        Assert.IsFalse(remember.value);
    }
}
