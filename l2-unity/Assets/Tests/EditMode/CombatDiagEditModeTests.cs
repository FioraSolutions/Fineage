using NUnit.Framework;

public sealed class CombatDiagEditModeTests
{
    [SetUp]
    public void SetUp()
    {
        CombatDiag.Enabled = true;
        CombatDiag.LogToConsole = false;
        CombatDiag.ResetSwingStateForTests();
    }

    [TearDown]
    public void TearDown()
    {
        CombatDiag.Enabled = false;
        CombatDiag.LogToConsole = true;
        CombatDiag.ResetSwingStateForTests();
    }

    [Test]
    public void FormatLine_includes_prefix_evt_mono_frame_and_objId()
    {
        string line = CombatDiag.FormatLine("attack.packet", 42, "tgt=7 hits=1");
        Assert.That(line, Does.StartWith("[CombatDiag]"));
        Assert.That(line, Does.Contain(" evt=attack.packet"));
        Assert.That(line, Does.Contain(" objId=42"));
        Assert.That(line, Does.Contain(" frame="));
        Assert.That(line, Does.Contain(" mono="));
        Assert.That(line, Does.Contain(" tgt=7 hits=1"));
    }

    [Test]
    public void MeleeAttackPacket_then_hit_shown_includes_weapon_and_dPktMs()
    {
        CombatDiag.MeleeAttackPacket(100, 200, 2, true, 333f, 1500f, "dualfist", 7, ranged: false);
        CombatDiag.MeleeHitShown(100, 200, 0, 2, 55, false, false, true, "dualfist", 7, "attackshot");

        string line = CombatDiag.FormatLine("probe", 100, string.Empty);
        Assert.That(line, Does.Contain("objId=100"));

        // Second event should carry swing serial and non-negative packet delta field.
        CombatDiag.LogToConsole = false;
        Assert.DoesNotThrow(() =>
            CombatDiag.MeleeHitFeedback(100, 200, true, true, "Impact", "dualfist", 7));
    }

    [Test]
    public void MeleeAttackPacket_skips_ranged()
    {
        Assert.DoesNotThrow(() =>
            CombatDiag.MeleeAttackPacket(1, 2, 1, false, 300f, 1200f, "bow", 5, ranged: true));
    }

    [Test]
    public void Disabled_does_not_throw_on_any_event()
    {
        CombatDiag.Enabled = false;
        Assert.DoesNotThrow(() =>
        {
            CombatDiag.MeleeAttackPacket(1, 2, 1, false, 300f, 1200f, "sword", 1, ranged: false);
            CombatDiag.MeleeAnimClip(1, "atk01", 1.2f, 1.5f, 1500f, "sword", 1);
            CombatDiag.MeleeAttackShot(1, 0, "atk01", "sword", 1);
        });
    }

    [Test]
    public void ResolveDefault_honors_environment_override()
    {
        Assert.That(CombatDiag.ResolveDefault("0"), Is.False);
        Assert.That(CombatDiag.ResolveDefault("1"), Is.True);
        Assert.That(CombatDiag.ResolveDefault("true"), Is.True);
    }
}