using System;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Assembly-CSharp hot paths that touch <see cref="CombatTrace"/> via diag resolution (#2781).
/// </summary>
public sealed class L2DiagHotPath2781EditModeTests
{
    Texture2D _cursorTex;

    [SetUp]
    public void SetUp()
    {
        L2Diag2781EditModeTestState.ResetDiagCache();
        L2Diag2781EditModeTestState.ResetCombatTrace();
        L2Diag2781EditModeTestState.SetTryCreateDirectory(_ => false);
        Environment.SetEnvironmentVariable(CombatTrace.Variable, "1");
        _cursorTex = new Texture2D(2, 2);
    }

    [TearDown]
    public void TearDown()
    {
        Environment.SetEnvironmentVariable(CombatTrace.Variable, null);
        L2Diag2781EditModeTestState.ResetDiagCache();
        L2Diag2781EditModeTestState.ResetCombatTrace();
        if (_cursorTex != null)
            UnityEngine.Object.DestroyImmediate(_cursorTex);
        GameCursor.Invalidate();
    }

    [Test]
    public void GameCursor_apply_does_not_throw_when_diag_dir_unavailable()
    {
        Assert.DoesNotThrow(() =>
        {
            GameCursor.Invalidate();
            GameCursor.Apply(GameCursor.DefaultId, _cursorTex, GameCursor.ArrowHotspot);
        });
    }

    [Test]
    public void AudioService_trace_path_does_not_throw_when_diag_dir_unavailable()
    {
        var go = new GameObject("AudioService2781");
        var service = go.AddComponent<AudioService>();
        AudioClip clip = AudioClip.Create("test_clip", 441, 1, 44100, false);

        try
        {
            Assert.DoesNotThrow(() =>
            {
                service.PlayLoadedClip2D(clip, AudioCategory.Ui, 1f, "probe-ui");
            });
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(clip);
        }
    }
}