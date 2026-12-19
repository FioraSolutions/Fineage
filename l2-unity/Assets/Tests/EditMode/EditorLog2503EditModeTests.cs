using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Edit.log pure-code fixes for issue #2503 (Orc Village playtest triage).</summary>
public sealed class EditorLog2503EditModeTests
{
    const string RepoRoot = "l2-unity/Assets/Scripts";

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
        Assert.IsTrue(
            InterludeWindowLayout.TryControlRect("StatusWnd", "UserName", out _, out _, out float width, out float height));
        Assert.AreEqual(126f, width, 0.01f, "width = parent*1.0 - 50");
        Assert.AreEqual(14f, height, 0.01f, "NameCtrl line height after percent inset");
    }

    [Test]
    public void StatusWnd_apply_does_not_log_UserName_height_debt()
    {
        VisualElement host = new VisualElement();
        Assert.IsTrue(InterludeWindowLayout.Apply(host, "StatusWnd"));
        Assert.IsNotNull(host.Q("UserName"));
    }

    [Test]
    public void Sky_cloud_package_mesh_can_duplicate_without_read_write_enabled()
    {
        Mesh source = Resources.Load<Mesh>("Data/StaticMeshes/L2Sky_S/L2sky_sp01");
        Assert.IsNotNull(source, "missing L2sky_sp01 package mesh");
        Assert.IsFalse(source.isReadable, "sky mesh should stay non-readable in import settings");

        Mesh copy = Object.Instantiate(source);
        Assert.IsNotNull(copy);
        Assert.Greater(copy.vertexCount, 0);
        Object.DestroyImmediate(copy);
    }

    [Test]
    public void Npc_idle_bootstrap_defers_Animator_Update_until_active()
    {
        string path = "/agent/repos/Fineage/l2-unity/Assets/Scripts/Game/Spawn/NpcIdleAnimationBootstrap.cs";
        string source = File.ReadAllText(path);
        StringAssert.Contains("isActiveAndEnabled", source);
    }

    [Test]
    public void Pooled_npc_animator_reset_plays_base_state_before_update()
    {
        string path = "/agent/repos/Fineage/l2-unity/Assets/Scripts/Game/Manager/ObjectPoolManager/PooledNpcAnimatorLifecycle.cs";
        string source = File.ReadAllText(path);
        StringAssert.Contains("PlayBaseLocomotionState", source);
        StringAssert.Contains("isActiveAndEnabled", source);
    }

    static void AssertUsesFineageLogInfo(string relativePath, string messageFragment)
    {
        string path = Path.Combine("/agent/repos/Fineage", RepoRoot, relativePath);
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