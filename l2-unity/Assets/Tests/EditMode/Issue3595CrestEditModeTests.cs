using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class Issue3595CrestEditModeTests
{
    [TearDown]
    public void TearDown()
    {
#if UNITY_EDITOR
        L2InterludeCrestRegistry.ClearForTests();
#endif
    }

    [Test]
    public void NameplateLayout_C6_placesAllyLeftOfClanLeftOfName()
    {
        L2NameplateCrestLayout.RowLayout row = L2NameplateCrestLayout.Compute(
            anchorX: 100f,
            nameWidthPx: 40f,
            showAlly: true,
            showClan: true);

        Assert.IsTrue(row.ShowAlly && row.ShowClan);
        Assert.Less(row.AllyLeftPx, row.ClanLeftPx);
        Assert.Less(row.ClanLeftPx, row.NameLeftPx);
        Assert.AreEqual(8f + 2f + 16f + 2f + 40f, row.TotalWidthPx, 0.01f);
    }

    [Test]
    public void BmpValidation_rejectsWrongDimensions_forPledgeCrest()
    {
        byte[] bmp = MinimalIndexedBmp(8, 12);
        L2InterludeCrestBmp.ValidationResult v = L2InterludeCrestBmp.ValidateForKind(bmp, L2InterludeCrestKind.Pledge);
        Assert.IsFalse(v.Ok);
        StringAssert.Contains("16", v.Error);
    }

    [Test]
    public void EncodeUploadBmp_roundTripsThroughDxt1Dds()
    {
        byte[] bmp = MinimalIndexedBmp(16, 12);
        Assert.IsTrue(L2InterludeCrestCodec.TryEncodeUploadBmpToWireBlob(
            L2InterludeCrestKind.Pledge, bmp, out byte[] wire, out string error), error);

        Assert.IsTrue(L2InterludeCrestCodec.TryCreateTextureFromWireBlob(
            L2InterludeCrestKind.Pledge, wire, out Texture2D tex, out error), error);
        try
        {
            Assert.NotNull(tex);
            Assert.AreEqual(16, tex.width);
            Assert.AreEqual(12, tex.height);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }

    [Test]
    public void Registry_storesAndReturnsDecodedTexture()
    {
        byte[] bmp = MinimalIndexedBmp(8, 12);
        Assert.IsTrue(L2InterludeCrestCodec.TryEncodeUploadBmpToWireBlob(
            L2InterludeCrestKind.Ally, bmp, out byte[] wire, out _));

        L2InterludeCrestRegistry.StoreTexture(L2InterludeCrestKind.Ally, 42, wire);
        Texture2D got = L2InterludeCrestRegistry.GetTexture(L2InterludeCrestKind.Ally, 42);
        Assert.NotNull(got);
        Assert.AreEqual(8, got.width);
        UnityEngine.Object.DestroyImmediate(got);
    }

    [Test]
    public void Permissions_registerCrest_requiresPrivilegeOrLeader()
    {
        Assert.IsFalse(L2InterludeCrestPermissions.CanRegisterClanCrest(0, 0));
        Assert.IsTrue(L2InterludeCrestPermissions.CanRegisterClanCrest(0, ClanPrivileges.CP_CL_REGISTER_CREST));
    }

    [Test]
    public void PledgeShieldBinder_setsDistinctInstanceMaterialWithoutMutatingSharedPrefab()
    {
        LogAssert.ignoreFailingMessages = true;
        var root = new GameObject("pledge_shield_test");
        var filter = root.AddComponent<MeshFilter>();
        var rend = root.AddComponent<MeshRenderer>();
        var mesh = new Mesh();
        mesh.subMeshCount = 2;
        filter.sharedMesh = mesh;

        var sharedA = new Material(Shader.Find("Unlit/Color"));
        sharedA.name = "pledge_shield_t00_sh";
        var sharedB = new Material(Shader.Find("Unlit/Color"));
        sharedB.name = "pledge_shield_t01_sh";
        rend.sharedMaterials = new[] { sharedA, sharedB };

        byte[] bmp = MinimalIndexedBmp(16, 12);
        L2InterludeCrestCodec.TryEncodeUploadBmpToWireBlob(L2InterludeCrestKind.Pledge, bmp, out byte[] wire, out _);
        L2InterludeCrestRegistry.StoreTexture(L2InterludeCrestKind.Pledge, 7, wire);

        Material[] beforeShared = rend.sharedMaterials;
        PledgeShieldCrestBinder.Bind(root, PledgeShieldCrestBinder.ClanHallPledgeShieldItemId, 7);

        Assert.AreSame(beforeShared[0], rend.sharedMaterials[0]);
        Assert.AreNotSame(beforeShared[1], rend.materials[1]);
        Assert.AreNotSame(rend.sharedMaterials[1], rend.materials[1]);

        UnityEngine.Object.DestroyImmediate(mesh);
        UnityEngine.Object.DestroyImmediate(sharedA);
        UnityEngine.Object.DestroyImmediate(sharedB);
        UnityEngine.Object.DestroyImmediate(root);
        LogAssert.ignoreFailingMessages = false;
    }

    static byte[] MinimalIndexedBmp(int width, int height)
    {
        int paletteColors = 256;
        int rowBytes = ((width * 8 + 31) / 32) * 4;
        int pixelBytes = rowBytes * height;
        int header = 14 + 40;
        int paletteStart = header;
        int dataOffset = paletteStart + paletteColors * 4;
        var bmp = new byte[dataOffset + pixelBytes];

        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        WriteLe32(bmp, 2, bmp.Length);
        WriteLe32(bmp, 10, dataOffset);
        WriteLe32(bmp, 14, 40);
        WriteLe32(bmp, 18, width);
        WriteLe32(bmp, 22, height);
        WriteLe16(bmp, 28, 8);
        WriteLe32(bmp, 46, paletteColors);

        for (int i = 0; i < paletteColors; i++)
        {
            int p = paletteStart + i * 4;
            bmp[p] = (byte)(i * 3);
            bmp[p + 1] = (byte)(i * 2);
            bmp[p + 2] = (byte)i;
            bmp[p + 3] = 255;
        }

        for (int y = 0; y < height; y++)
        {
            int row = dataOffset + y * rowBytes;
            for (int x = 0; x < width; x++)
                bmp[row + x] = (byte)((x + y) % 256);
        }

        return bmp;
    }

    static void WriteLe32(byte[] b, int o, int v)
    {
        b[o] = (byte)v;
        b[o + 1] = (byte)(v >> 8);
        b[o + 2] = (byte)(v >> 16);
        b[o + 3] = (byte)(v >> 24);
    }

    static void WriteLe16(byte[] b, int o, int v)
    {
        b[o] = (byte)v;
        b[o + 1] = (byte)(v >> 8);
    }
}