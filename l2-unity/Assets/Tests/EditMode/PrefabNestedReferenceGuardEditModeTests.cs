using NUnit.Framework;

/// <summary>
/// Documents the prefab nested-reference guard. YAML scanning runs in CI via
/// <c>scripts/check-prefab-nested-references.py</c> (pr-sanity / build-and-test).
/// </summary>
public sealed class PrefabNestedReferenceGuardEditModeTests
{
    [Test]
    public void Guard_script_path_is_stable()
    {
        const string guard = "scripts/check-prefab-nested-references.py";
        string path = System.IO.Path.GetFullPath(
            System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "..", guard));
        Assert.IsTrue(System.IO.File.Exists(path), guard + " at " + path);
    }
}