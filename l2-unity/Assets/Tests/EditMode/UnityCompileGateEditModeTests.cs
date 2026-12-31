using NUnit.Framework;

/// <summary>Refs unity-compiles CI: single smoke test so the test runner reports exactly one pass.</summary>
public sealed class UnityCompileGateEditModeTests
{
    [Test]
    public void When_project_loads_smoke_passes()
    {
        Assert.Pass("unity-compiles uses -executeMethod FineageUnityCompileGateCli.Run for compilation proof");
    }
}