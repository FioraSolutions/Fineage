using NUnit.Framework;

public class ImportedMeshFoldersEditModeTests
{
    const string Table =
        "ukx\tfolder\troot\nlineagenpcs\tLineageNPCs\tAnimations\nlineagenpcs\tLineageNPCs4\tAnimations\n"
        + "dropitems\tdropitems\tStaticMeshes\n";

    [SetUp]
    public void SetUp()
    {
        ImportedMeshFolders.ClearForTests();
        ImportedMeshFolders.LoadFrom(Table, "test://folders");
    }

    [TearDown]
    public void TearDown() => ImportedMeshFolders.ClearForTests();

    [Test]
    public void Package_name_is_case_insensitive_and_keeps_table_order()
    {
        Assert.IsTrue(ImportedMeshFolders.TryGetFolders("LineageNpcs", out string[] folders));
        CollectionAssert.AreEqual(new[] { "LineageNPCs", "LineageNPCs4" }, folders);
    }

    [Test]
    public void Package_missing_from_the_original_client_has_no_folders_and_is_described()
    {
        Assert.IsFalse(ImportedMeshFolders.TryGetFolders("LineageNPCs4", out _));
        string text = ImportedMeshFolders.Describe("LineageNPCs4.a_wharfinger_MHuman_m00");
        StringAssert.Contains("package 'LineageNPCs4'", text);
        StringAssert.Contains("ImportedMeshFolders.tsv", text);
    }

    [Test]
    public void Describe_lists_every_folder_searched()
    {
        string text = ImportedMeshFolders.Describe("LineageNPCs.a_patriarch_MElf_m00");
        StringAssert.Contains("Resources/Data/Animations/LineageNPCs/a_patriarch_MElf_m00", text);
        StringAssert.Contains("Resources/Data/Animations/LineageNPCs4/a_patriarch_MElf_m00", text);
    }

    [Test]
    public void Static_mesh_packages_use_the_static_meshes_root()
    {
        string text = ImportedMeshFolders.Describe("dropitems.drop_leaf_m00");
        StringAssert.Contains("Resources/Data/StaticMeshes/dropitems/drop_leaf_m00", text);
    }

    [Test]
    public void Missing_table_is_an_error()
    {
        ImportedMeshFolders.ClearForTests();
        string logged = null;
        ImportedMeshFolders.ErrorLogged = m => logged = m;
        ImportedMeshFolders.TextOverride = () => null;
        UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Error, new System.Text.RegularExpressions.Regex("ImportedMeshFolders: missing table"));
        Assert.IsFalse(ImportedMeshFolders.TryGetFolders("LineageNPCs", out _));
        StringAssert.Contains("missing table", logged);
    }
}
