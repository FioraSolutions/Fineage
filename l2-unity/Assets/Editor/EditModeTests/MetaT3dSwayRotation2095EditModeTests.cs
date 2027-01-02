using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2095: bake yaw from t3d follows <c>bSwayObject ? SwayRotationOrig : Rotation</c> (legacy single-field fallback).
/// </summary>
public sealed class MetaT3dSwayRotation2095EditModeTests
{
    [Test]
    public void T3d_parser_picks_rotation_field_by_mesh_bSwayObject()
    {
        string t3d = Path.Combine(Application.temporaryCachePath, "meta-t3d-sway-2095.t3d");
        File.WriteAllText(
            t3d,
            "Begin Map\n"
            + "Begin Actor Class=StaticMeshActor Name=SwayActor\n"
            + "    StaticMesh=StaticMesh'field_deco_S.Aden_grass.Aden_gardengrass002'\n"
            + "    Location=(X=0,Y=0,Z=0)\n"
            + "    Rotation=(Yaw=100)\n"
            + "    SwayRotationOrig=(Yaw=5000)\n"
            + "End Actor\n"
            + "Begin Actor Class=StaticMeshActor Name=RockActor\n"
            + "    StaticMesh=StaticMesh'Field_Deco_Orc_S.Orc_Rock06'\n"
            + "    Location=(X=1,Y=0,Z=0)\n"
            + "    Rotation=(Yaw=1024)\n"
            + "    SwayRotationOrig=(Yaw=17408)\n"
            + "End Actor\n"
            + "End Map\n");

        L2TerrainInfo info = L2T3DInfoParser.LoadStaticMeshInfo(t3d);
        Assert.AreEqual(2, info.staticMeshes.Count);
        Assert.AreEqual(5000f, info.staticMeshes[0].eulerAngles.y);
        Assert.AreEqual(1024f, info.staticMeshes[1].eulerAngles.y);
    }
}