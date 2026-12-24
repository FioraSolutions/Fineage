using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Edit.log pure-code fixes for issue #2503 (Orc Village playtest triage).</summary>
public sealed class EditorLog2503EditModeTests
{
    static string ScriptsRoot => Path.Combine(Application.dataPath, "Scripts");

    [SetUp]
    public void SetUp() => InterludeWindowLayout.ResetForEditModeTests();

    [Test]
    public void World_enter_diag_lines_use_FineageLog_Info_not_Error()
    {
        AssertUsesFineageLogInfo(
            "Game/Manager/SceneLoader.Scenes.Helpers.cs",
            "EnsureGameplayCamera ok");
        AssertUsesFineageLogInfo(
            "Game/Manager/SceneLoader.Load.Helpers.cs",
            "LobbyClean PASS");
        AssertUsesFineageLogInfo(
            "Game/Manager/SceneLoader.Load.Core.cs",
            "LoadSWMap tile='");
    }

    [Test]
    public void StatusWnd_UserName_resolves_percent_insets_to_retail_rect()
    {
        float lineHeight = InterludeNameCtrlLayout.ExplicitSingleLineHeightFromPeerRows();
        Assert.Greater(lineHeight, 0f, "NameCtrl peer rows in WindowLayouts must define a line height");

        Assert.IsTrue(
            InterludeWindowLayout.TryControlRect("StatusWnd", "UserName", out _, out _, out float width, out float height));
        Assert.AreEqual(126f, width, 0.01f, "width = parent*1.0 - 50");
        Assert.AreEqual(lineHeight, height, 0.01f, "collapsed NameCtrl uses the extract's explicit single-line height");
    }

    [Test]
    public void StatusWnd_apply_does_not_log_UserName_height_debt()
    {
        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "StatusWnd"));
        Assert.IsNotNull(host.Q("UserName"));
    }

    [Test]
    public void StatusWnd_right_grip_texture_matches_xdat_uv_rectangle()
    {
        var control = FindControl("StatusWnd", "StatusWndRightTex");
        Assert.IsNotNull(control.texture);
        Texture2D texture = L2UiResources.LoadTexture(control.texture);
        Assert.IsNotNull(texture, control.texture);
        Assert.GreaterOrEqual(texture.width, control.uvU + control.uvW);
        Assert.GreaterOrEqual(texture.height, control.uvV + control.uvH);
    }

    [Test]
    public void Sky_cloud_allowlisted_mesh_is_readable_and_builds_multipass_cloud_mesh()
    {
        Mesh source = Resources.Load<Mesh>("Data/StaticMeshes/L2Sky_S/L2sky_sp01");
        Assert.IsNotNull(source, "missing L2sky_sp01 package mesh");
        Assert.IsTrue(
            source.isReadable,
            "L2sky_sp01 is allowlisted readable: L2CloudSimple.BuildMultiPassMesh reads colors/triangles at runtime");

        const int passes = 2;
        Mesh built = L2CloudSimple.EditorBuildMultiPassMesh(source, passes);
        Assert.IsNotNull(built);
        Assert.AreEqual(passes, built.subMeshCount);
        for (int i = 0; i < passes; i++)
            Assert.Greater(built.GetIndexCount(i), 0);
        Object.DestroyImmediate(built);
    }

    static InterludeLayoutControl FindControl(string windowName, string controlName)
    {
        TextAsset json = Resources.Load<TextAsset>("Data/UI/Interlude/WindowLayouts");
        Assert.IsNotNull(json);
        InterludeLayoutFile file = JsonUtility.FromJson<InterludeLayoutFile>(json.text);
        Assert.IsNotNull(file?.windows);
        for (int w = 0; w < file.windows.Length; w++)
        {
            InterludeLayoutWindow window = file.windows[w];
            if (window.name != windowName || window.controls == null)
                continue;
            for (int c = 0; c < window.controls.Length; c++)
            {
                if (window.controls[c].name == controlName)
                    return window.controls[c];
            }
        }

        Assert.Fail("missing control " + windowName + "/" + controlName);
        return null;
    }

    static void AssertUsesFineageLogInfo(string relativePath, string messageFragment)
    {
        string path = Path.Combine(ScriptsRoot, relativePath);
        Assert.IsTrue(File.Exists(path), "missing " + path);
        string source = File.ReadAllText(path);
        int index = source.IndexOf(messageFragment, System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(index, 0, "fragment not in " + relativePath);
        int start = Mathf.Max(0, index - 200);
        string window = source.Substring(start, index - start);
        StringAssert.Contains("FineageLog.Info", window);
        StringAssert.DoesNotContain("FineageLog.Error", window);
    }
}