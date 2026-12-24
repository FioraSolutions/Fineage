using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

public sealed class L2DiagPaths2781EditModeTests
{
    [TearDown]
    public void TearDown()
    {
        L2Diag2781EditModeTestState.ResetDiagCache();
        L2Diag2781EditModeTestState.ResetCombatTrace();
        L2Diag2781EditModeTestState.ResetCombatDiag();
    }

    [Test]
    public void Standalone_player_resolution_uses_persistent_data_path_not_install_dir()
    {
        L2Diag2781EditModeTestState.ResetDiagCache();
        L2Diag2781EditModeTestState.SetSimulateStandalonePlayer(true);

        string persistentDiag = Path.Combine(Application.persistentDataPath, "logs", "diag");
        string installRoot = Directory.GetParent(Application.dataPath)!.FullName;
        string installDiag = Path.Combine(installRoot, "logs", "diag");

        L2Diag2781EditModeTestState.SetTryCreateDirectory(dir => string.Equals(dir, persistentDiag, StringComparison.Ordinal));

        string resolved = L2DiagPaths.DiagDir;
        Assert.That(resolved, Is.EqualTo(persistentDiag));
        Assert.That(resolved, Does.Contain(Application.persistentDataPath));
        Assert.That(resolved, Is.Not.EqualTo(installDiag));
    }

    [Test]
    public void Denied_candidates_disable_diag_without_throwing()
    {
        L2Diag2781EditModeTestState.ResetDiagCache();
        L2Diag2781EditModeTestState.SetTryCreateDirectory(_ => false);

        Assert.DoesNotThrow(() =>
        {
            Assert.That(L2DiagPaths.DiagDir, Is.Null);
            Assert.That(L2DiagPaths.DiagFile("probe.txt"), Is.Null);
            Assert.IsFalse(L2DiagPaths.DiagWritesAvailable);
        });

        // Cached: repeated access must not retry creation or throw.
        Assert.DoesNotThrow(() =>
        {
            Assert.That(L2DiagPaths.DiagDir, Is.Null);
            Assert.That(L2DiagPaths.DiagFile("probe.txt"), Is.Null);
        });
    }

    [Test]
    public void CombatTrace_and_CombatDiag_enabled_probe_never_throw_when_diag_disabled()
    {
        L2Diag2781EditModeTestState.ResetDiagCache();
        L2Diag2781EditModeTestState.SetTryCreateDirectory(_ => false);
        L2Diag2781EditModeTestState.ResetCombatTrace();
        L2Diag2781EditModeTestState.ResetCombatDiag();

        Environment.SetEnvironmentVariable(CombatTrace.Variable, "1");
        Environment.SetEnvironmentVariable(CombatDiag.Variable, "1");

        try
        {
            Assert.DoesNotThrow(() =>
            {
                Assert.IsFalse(CombatTrace.Enabled);
                CombatTrace.Write("probe", "field=1");

                Assert.IsFalse(CombatDiag.Enabled);
                CombatDiag.MeleeAttackPacket(1, 2, 1, false, 300f, 1200f, "sword", 1, ranged: false);
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable(CombatTrace.Variable, null);
            Environment.SetEnvironmentVariable(CombatDiag.Variable, null);
        }
    }
}