using NUnit.Framework;

public class NpcMeshlessEditModeTests
{
    [TestCase("None")]
    [TestCase("none")]
    [TestCase("-1")]
    [TestCase("")]
    [TestCase(null)]
    public void Rows_without_a_mesh_are_meshless(string mesh)
    {
        Assert.IsTrue(NpcMeshless.IsMeshless(mesh));
    }

    [TestCase("LineageNPCs.a_patriarch_MElf_m00")]
    [TestCase("LineageMonsters.angel_m00")]
    public void Package_object_names_are_not_meshless(string mesh)
    {
        Assert.IsFalse(NpcMeshless.IsMeshless(mesh));
    }

    [Test]
    public void Error_names_the_class_and_the_dump_command()
    {
        string error = NpcMeshless.FormatError("LineageNPC.teleport_npc_sm", "None");
        StringAssert.Contains("LineageNPC.teleport_npc_sm", error);
        StringAssert.Contains("lineagenpc.u", error);
        StringAssert.Contains(NpcMeshless.DumpCommand, error);
    }
}
