using NUnit.Framework;

public sealed class AudioPlayTraceEditModeTests
{
    [TearDown]
    public void TearDown() => AudioPlayTrace.ClearForTests();

    [Test]
    public void Trace_is_off_by_default_without_env_or_runtime_toggle()
    {
        AudioPlayTrace.EnabledOverride = null;
        FineageLog.AudioTraceEnabled = false;
        Assert.IsFalse(AudioPlayTrace.IsEnabled);
    }

    [Test]
    public void Runtime_toggle_enables_trace_without_env()
    {
        FineageLog.AudioTraceEnabled = true;
        Assert.IsTrue(AudioPlayTrace.IsEnabled);
        FineageLog.AudioTraceEnabled = false;
    }

    [Test]
    public void Enabled_override_wins_over_runtime_toggle()
    {
        FineageLog.AudioTraceEnabled = true;
        AudioPlayTrace.EnabledOverride = false;
        Assert.IsFalse(AudioPlayTrace.IsEnabled);
    }
}