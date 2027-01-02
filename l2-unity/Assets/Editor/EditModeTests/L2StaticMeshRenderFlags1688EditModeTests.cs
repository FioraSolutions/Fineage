using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Refs #1688: StaticMeshActor display / Lineage LOD flags from t3d and runtime TSV.</summary>
public sealed class L2StaticMeshRenderFlags1688EditModeTests
{
    [Test]
    public void T3d_parser_reads_unlit_shadow_and_l2_lod_fields()
    {
        string t3d = Path.Combine(Application.temporaryCachePath, "sma-render-1688.t3d");
        File.WriteAllText(
            t3d,
            "Begin Map\n"
            + "Begin Actor Class=StaticMeshActor Name=TorchActor\n"
            + "    StaticMesh=StaticMesh'FX_E_S.Flameset.Default_Flame01'\n"
            + "    Location=(X=0,Y=0,Z=0)\n"
            + "    bUnlit=True\n"
            + "    bShadowCast=False\n"
            + "    L2LodViewDuration=1.8\n"
            + "    L2CurrentLod=2\n"
            + "End Actor\n"
            + "End Map\n");

        L2TerrainInfo info = L2T3DInfoParser.LoadStaticMeshInfo(t3d);
        Assert.AreEqual(1, info.staticMeshes.Count);
        var mesh = info.staticMeshes[0];
        Assert.IsTrue(mesh.render.bUnlit);
        Assert.IsFalse(mesh.render.bShadowCast);
        Assert.IsTrue(mesh.render.bStaticLighting);
        Assert.IsTrue(mesh.render.hasL2LodViewDuration);
        Assert.AreEqual(1.8f, mesh.render.l2LodViewDuration, 1e-4f);
        Assert.IsTrue(mesh.render.hasL2CurrentLod);
        Assert.AreEqual(2, mesh.render.l2CurrentLod);
    }

    [Test]
    public void Render_flags_TSV_round_trips_defaults_and_authored_values()
    {
        string[] lines =
        {
            "tile\tactor\tbUnlit\tbShadowCast\tbStaticLighting\tbIgnoredRange\tL2LodViewDuration\tL2CurrentLod\tRangeForIgnoredRange\thasStaticMeshInstance",
            "17_25\tStaticMeshActor1\t0\t1\t1\t0\t\t\t\t0",
            "17_25\tStaticMeshActor2\t1\t0\t1\t1\t1.8\t2\t\t0",
            "17_25\tStaticMeshActor577\t0\t1\t1\t1\t\t\t20000\t1",
        };
        L2StaticMeshRenderFlagsData.Parse(lines, "test.tsv", out Dictionary<string, Dictionary<string, L2StaticMeshRenderFlagsData.Actor>> byTile);

        Assert.IsTrue(byTile["17_25"].TryGetValue("StaticMeshActor2", out L2StaticMeshRenderFlagsData.Actor row));
        Assert.IsTrue(row.bUnlit);
        Assert.IsFalse(row.bShadowCast);
        Assert.IsTrue(row.bIgnoredRange);
        Assert.IsTrue(row.hasL2LodViewDuration);
        Assert.AreEqual(2, row.l2CurrentLod);

        Assert.IsTrue(byTile["17_25"].TryGetValue("StaticMeshActor577", out L2StaticMeshRenderFlagsData.Actor capped));
        Assert.IsTrue(capped.hasRangeForIgnoredRange);
        Assert.AreEqual(20000f, capped.rangeForIgnoredRangeUu, 1e-3f);
        Assert.IsTrue(capped.hasStaticMeshInstance);
    }

    [Test]
    public void T3d_parser_reads_StaticMeshInstance_reference()
    {
        string t3d = Path.Combine(Application.temporaryCachePath, "sma-instance-1688.t3d");
        File.WriteAllText(
            t3d,
            "Begin Map\n"
            + "Begin Actor Class=StaticMeshActor Name=LitProp\n"
            + "    StaticMesh=StaticMesh'pkg.mesh'\n"
            + "    StaticMeshInstance=StaticMeshInstance'myLevel.StaticMeshInstance0'\n"
            + "    Location=(X=0,Y=0,Z=0)\n"
            + "End Actor\n"
            + "End Map\n");

        L2TerrainInfo info = L2T3DInfoParser.LoadStaticMeshInfo(t3d);
        Assert.IsTrue(info.staticMeshes[0].render.hasStaticMeshInstance);
    }

    [Test]
    public void Apply_enables_vertex_light_shader_flag_for_instance_actors()
    {
        var go = new GameObject("vertex-light-test");
        try
        {
            var renderer = go.AddComponent<MeshRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = new Material(shader);
            renderer.sharedMaterial = material;
            var flags = go.AddComponent<L2InterludeStaticMeshActorRender>();
            flags.hasStaticMeshInstance = true;
            flags.bUnlit = false;
            L2StaticMeshRenderFlagsApply.Apply(renderer, flags);
            Assert.AreEqual(1f, material.GetFloat("_L2UseVertexLight"), 1e-4f);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void Apply_sets_shadow_cast_off_when_dump_says_so()
    {
        var go = new GameObject("render-flag-test");
        try
        {
            var renderer = go.AddComponent<MeshRenderer>();
            var flags = go.AddComponent<L2InterludeStaticMeshActorRender>();
            flags.bShadowCast = false;
            flags.bStaticLighting = true;
            L2StaticMeshRenderFlagsApply.Apply(renderer, flags);
            Assert.AreEqual(ShadowCastingMode.Off, renderer.shadowCastingMode);
            Assert.IsFalse(renderer.receiveShadows);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}