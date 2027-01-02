using System.Collections.Generic;
using Xunit;

public sealed class L2MetaDumpActorRotationTests
{
    [Theory]
    [InlineData(false, true, 100, false, 0, 100)]
    [InlineData(false, false, 0, true, 200, 200)]
    [InlineData(true, false, 0, true, 300, 300)]
    [InlineData(true, true, 400, true, 300, 300)]
    public void ResolveBakeYaw_follows_bSwayObject(
        bool meshSways,
        bool hasRotation,
        int rotationYaw,
        bool hasSway,
        int swayYaw,
        int expectedYaw)
    {
        int yaw = L2MetaDumpActorRotation.ResolveBakeYaw(
            meshSways,
            hasRotation,
            rotationYaw,
            hasSway,
            swayYaw);
        Assert.Equal(expectedYaw, yaw);
    }

    [Fact]
    public void Resolver_and_rotation_rule_agree_on_fixture_blocks()
    {
        string meta = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "fineage-meta-rot-" + System.Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(meta);
        string t3d = System.IO.Path.Combine(meta, "rot.t3d");
        System.IO.File.WriteAllText(
            t3d,
            "Begin Map\n"
            + "    Begin Actor Class=StaticMeshActor Name=SwayActor\n"
            + "        StaticMesh=StaticMesh'field_deco_S.Aden_grass.Aden_gardengrass002'\n"
            + "        Location=(X=0,Y=0,Z=0)\n"
            + "        Rotation=(Yaw=100)\n"
            + "        SwayRotationOrig=(Yaw=5000)\n"
            + "    End Actor\n"
            + "    Begin Actor Class=StaticMeshActor Name=RockActor\n"
            + "        StaticMesh=StaticMesh'Field_Deco_Orc_S.Orc_Rock06'\n"
            + "        Location=(X=1,Y=0,Z=0)\n"
            + "        Rotation=(Yaw=1024)\n"
            + "        SwayRotationOrig=(Yaw=17408)\n"
            + "    End Actor\n"
            + "End Map\n");

        var meshSways = new Dictionary<string, bool>(System.StringComparer.OrdinalIgnoreCase)
        {
            ["field_deco_s.aden_grass.aden_gardengrass002"] = true,
            ["field_deco_orc_s.orc_rock06"] = false,
        };

        var actors = L2MetaDumpResolver.ReadT3dActors(t3d, meshSways);
        Assert.Equal(2, actors.Count);
        Assert.Equal(5000, actors[0].Yaw);
        Assert.Equal(1024, actors[1].Yaw);
    }
}