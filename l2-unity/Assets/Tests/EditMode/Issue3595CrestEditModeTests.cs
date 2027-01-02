using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class Issue3595CrestEditModeTests
{
    int _requestCount;

    [SetUp]
    public void SetUp()
    {
        _requestCount = 0;
        L2InterludeCrestRegistry.Clear();
        L2InterludeCrestRegistry.OnCrestMissing = (_, __) => _requestCount++;
        CrestPacketServices.EnsureWired();
    }

    [TearDown]
    public void TearDown()
    {
        L2InterludeCrestRegistry.Clear();
        L2InterludeCrestRegistry.OnCrestMissing = null;
    }

    [Test]
    public void WireDds_byteLengths_matchInterludeAcis_paddedSurfaces()
    {
        Assert.IsTrue(L2InterludeCrestKind.TryGetExpectedWireDdsByteLength(L2InterludeCrestKind.Pledge, out int pledge));
        Assert.IsTrue(L2InterludeCrestKind.TryGetExpectedWireDdsByteLength(L2InterludeCrestKind.Ally, out int ally));
        Assert.AreEqual(256, pledge, "pledge 16×16 DXT1 + 128 header");
        Assert.AreEqual(192, ally, "ally 8×16 DXT1 + 128 header");
    }

    [Test]
    public void EncodeRoundTrip_preservesCornerPixels()
    {
        byte[] bmp = MinimalIndexedBmp(16, 12, (x, y) => (byte)((x * 3 + y * 5) % 256));
        Assert.IsTrue(L2InterludeCrestCodec.TryEncodeUploadBmpToWireBlob(
            L2InterludeCrestKind.Pledge, bmp, out byte[] wire, out string error), error);
        Assert.AreEqual(256, wire.Length);

        Assert.IsTrue(L2InterludeCrestBmp.TryDecodeToRgba32(bmp, out byte[] src, out _, out _, out _));
        Assert.IsTrue(L2InterludeCrestCodec.TryCreateTextureFromWireBlob(
            L2InterludeCrestKind.Pledge, wire, out Texture2D tex, out error), error);
        try
        {
            Color c00 = tex.GetPixel(0, 0);
            Color s00 = new Color(src[0] / 255f, src[1] / 255f, src[2] / 255f, src[3] / 255f);
            Assert.Less(ColorDistance(c00, s00), 0.12f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }

    [Test]
    public void NameplateLayout_pixelScale2_doublesCrestWidths()
    {
        var s1 = L2NameplateCrestLayout.Compute(100f, 40f, true, true, 1f);
        var s2 = L2NameplateCrestLayout.Compute(100f, 40f, true, true, 2f);
        Assert.AreEqual((8f + 2f + 16f + 2f) * 2 + 40f, s2.TotalWidthPx, 0.01f);
        Assert.Greater(s2.ClanLeftPx - s2.AllyLeftPx, s1.ClanLeftPx - s1.AllyLeftPx);
    }

    [Test]
    public void NameplateDrawer_usesSeparateBatchPerTexture()
    {
        byte[] bmpA = MinimalIndexedBmp(16, 12, (x, y) => 40);
        byte[] bmpB = MinimalIndexedBmp(16, 12, (x, y) => 200);
        L2InterludeCrestCodec.TryEncodeUploadBmpToWireBlob(L2InterludeCrestKind.Pledge, bmpA, out byte[] wireA, out _);
        L2InterludeCrestCodec.TryEncodeUploadBmpToWireBlob(L2InterludeCrestKind.Pledge, bmpB, out byte[] wireB, out _);
        L2InterludeCrestRegistry.StoreTexture(L2InterludeCrestKind.Pledge, 1, wireA);
        L2InterludeCrestRegistry.StoreTexture(L2InterludeCrestKind.Pledge, 2, wireB);

        var drawer = new NameplateCrestDrawer();
        try
        {
            FieldInfo clanField = typeof(NameplateCrestDrawer).GetField("_clanBatches", BindingFlags.NonPublic | BindingFlags.Instance);
            var map = (Dictionary<Texture2D, L2NameplateScreenBatch>)clanField.GetValue(drawer);
            Assert.AreEqual(0, map.Count);

            var paint = new List<NameplatePaintItem>
            {
                MakePaintItem(1, 0, 1, 0),
                MakePaintItem(2, 0, 0, 2),
            };
            var camGo = new GameObject("crest-test-cam");
            var cam = camGo.AddComponent<Camera>();
            cam.pixelHeight = 768;
            drawer.Draw(cam, paint, 768f);
            UnityEngine.Object.DestroyImmediate(camGo);
            Assert.GreaterOrEqual(map.Count, 2, "each clan crest texture needs its own batch");
        }
        finally
        {
            drawer.Dispose();
        }
    }

    [Test]
    public void Registry_pendingRecordedOnlyWhenMarkedAndClearedOnStore()
    {
        L2InterludeCrestRegistry.RequestIfAbsent(L2InterludeCrestKind.Pledge, 99);
        Assert.AreEqual(1, _requestCount);
        L2InterludeCrestRegistry.RequestIfAbsent(L2InterludeCrestKind.Pledge, 99);
        Assert.AreEqual(1, _requestCount, "second request while pending must not resend");

        byte[] bmp = MinimalIndexedBmp(16, 12, (x, y) => 1);
        L2InterludeCrestCodec.TryEncodeUploadBmpToWireBlob(L2InterludeCrestKind.Pledge, bmp, out byte[] wire, out _);
        L2InterludeCrestRegistry.StoreTexture(L2InterludeCrestKind.Pledge, 99, wire);

        _requestCount = 0;
        L2InterludeCrestRegistry.RequestIfAbsent(L2InterludeCrestKind.Pledge, 99);
        Assert.AreEqual(0, _requestCount, "cached crest must not request again");
    }

    [Test]
    public void Registry_clearAllowsRequestAfterReconnect()
    {
        L2InterludeCrestRegistry.RequestIfAbsent(L2InterludeCrestKind.Ally, 5);
        L2InterludeCrestRegistry.Clear();
        L2InterludeCrestRegistry.RequestIfAbsent(L2InterludeCrestKind.Ally, 5);
        Assert.AreEqual(2, _requestCount);
    }

    [Test]
    public void Permissions_registerCrest_requiresPrivilegeOrLeader()
    {
        const int playerId = 10042;
        Assert.IsFalse(L2InterludeCrestPermissions.CanRegisterClanCrest(playerId, 0));
        Assert.IsTrue(L2InterludeCrestPermissions.CanRegisterClanCrest(playerId, ClanPrivileges.CP_CL_REGISTER_CREST));
    }

    [Test]
    public void MalformedBmp_rejectsHugeDimensions_withoutLargeAlloc()
    {
        var bmp = MinimalIndexedBmp(16, 12, (x, y) => 0);
        bmp[22] = 0xFF;
        bmp[23] = 0xFF;
        bmp[24] = 0xFF;
        bmp[25] = 0x7F;
        Assert.IsFalse(L2InterludeCrestBmp.TryDecodeToRgba32(bmp, out _, out _, out _, out _));
    }

    [Test]
    public void MalformedBmp_rejectsOutOfRangePaletteIndex()
    {
        byte[] bmp = MinimalIndexedBmp(8, 12, (x, y) => 255);
        Assert.IsFalse(L2InterludeCrestBmp.ValidateForKind(bmp, L2InterludeCrestKind.Ally).Ok);
        L2InterludeCrestBmp.ValidationResult pledge = L2InterludeCrestBmp.ValidateForKind(
            MinimalIndexedBmp(16, 12, (x, y) => 255), L2InterludeCrestKind.Pledge);
        Assert.IsTrue(pledge.Ok);
        bmp = MinimalIndexedBmp(16, 12, (x, y) => 255);
        int dataOffset = BitConverter.ToInt32(bmp, 10);
        bmp[dataOffset] = 200;
        Assert.IsFalse(L2InterludeCrestBmp.TryDecodeToRgba32(bmp, out _, out _, out _, out string err));
        StringAssert.Contains("palette", err);
    }

    [Test]
    public void MalformedDds_rejectsWrongLengthForKind()
    {
        byte[] bmp = MinimalIndexedBmp(16, 12, (x, y) => 3);
        L2InterludeCrestCodec.TryEncodeUploadBmpToWireBlob(L2InterludeCrestKind.Pledge, bmp, out byte[] wire, out _);
        var shortBuf = new byte[wire.Length - 1];
        Buffer.BlockCopy(wire, 0, shortBuf, 0, shortBuf.Length);
        Assert.IsFalse(L2InterludeCrestDxt1.ValidateWireBlobForKind(L2InterludeCrestKind.Pledge, shortBuf, out _));
    }

    [Test]
    public void PledgeShield_lateCrest_appliesAfterStore()
    {
        const string BucklerPrefab = "Data/Animations/LineageWeapons/buckler_m00_sh";
        GameObject prefab = Resources.Load<GameObject>(BucklerPrefab);
        if (prefab == null)
            Assert.Inconclusive(BucklerPrefab + " missing in Resources");

        GameObject root = UnityEngine.Object.Instantiate(prefab);
        var filter = root.GetComponentInChildren<MeshFilter>();
        var rend = root.GetComponentInChildren<MeshRenderer>();
        Assert.IsNotNull(filter);
        Assert.IsNotNull(rend);
        Mesh mesh = filter.sharedMesh;
        if (mesh.subMeshCount < 2)
        {
            mesh = UnityEngine.Object.Instantiate(mesh);
            mesh.subMeshCount = 2;
            filter.sharedMesh = mesh;
        }

        Material[] shared = rend.sharedMaterials;
        if (shared == null || shared.Length < 2)
        {
            var expanded = new Material[2];
            expanded[0] = new Material(Shader.Find("Unlit/Color"));
            expanded[1] = new Material(Shader.Find("Unlit/Color"));
            rend.sharedMaterials = expanded;
        }

        try
        {
            PledgeShieldCrestBinder.Bind(root, PledgeShieldCrestBinder.ClanHallPledgeShieldItemId, 77);
            Texture2D before = rend.materials.Length > 1 ? rend.materials[1].mainTexture as Texture2D : null;
            Assert.IsNull(before);

            byte[] bmp = MinimalIndexedBmp(16, 12, (x, y) => 90);
            L2InterludeCrestCodec.TryEncodeUploadBmpToWireBlob(L2InterludeCrestKind.Pledge, bmp, out byte[] wire, out _);
            L2InterludeCrestRegistry.StoreTexture(L2InterludeCrestKind.Pledge, 77, wire);
            PledgeShieldCrestBinding.RefreshAll();

            Texture2D after = rend.materials.Length > 1 ? rend.materials[1].mainTexture as Texture2D : null;
            Assert.NotNull(after);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            if (mesh != null && mesh.name.Contains("Clone"))
                UnityEngine.Object.DestroyImmediate(mesh);
        }
    }

    [Test]
    public void PledgeShield_twoInstances_keepDistinctCrestTextures()
    {
        const string BucklerPrefab = "Data/Animations/LineageWeapons/buckler_m00_sh";
        GameObject prefab = Resources.Load<GameObject>(BucklerPrefab);
        if (prefab == null)
            Assert.Inconclusive(BucklerPrefab + " missing in Resources");

        GameObject a = UnityEngine.Object.Instantiate(prefab);
        GameObject b = UnityEngine.Object.Instantiate(prefab);
        try
        {
            PrepareTwoSlotShield(a);
            PrepareTwoSlotShield(b);

            L2InterludeCrestCodec.TryEncodeUploadBmpToWireBlob(
                L2InterludeCrestKind.Pledge, MinimalIndexedBmp(16, 12, (x, y) => 10), out byte[] wireA, out _);
            L2InterludeCrestCodec.TryEncodeUploadBmpToWireBlob(
                L2InterludeCrestKind.Pledge, MinimalIndexedBmp(16, 12, (x, y) => 20), out byte[] wireB, out _);
            L2InterludeCrestRegistry.StoreTexture(L2InterludeCrestKind.Pledge, 11, wireA);
            L2InterludeCrestRegistry.StoreTexture(L2InterludeCrestKind.Pledge, 22, wireB);

            PledgeShieldCrestBinder.Bind(a, PledgeShieldCrestBinder.ClanHallPledgeShieldItemId, 11);
            PledgeShieldCrestBinder.Bind(b, PledgeShieldCrestBinder.ClanHallPledgeShieldItemId, 22);

            Texture ta = a.GetComponentInChildren<MeshRenderer>().materials[1].mainTexture;
            Texture tb = b.GetComponentInChildren<MeshRenderer>().materials[1].mainTexture;
            Assert.NotNull(ta);
            Assert.NotNull(tb);
            Assert.AreNotSame(ta, tb);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(a);
            UnityEngine.Object.DestroyImmediate(b);
        }
    }

    static void PrepareTwoSlotShield(GameObject root)
    {
        MeshFilter filter = root.GetComponentInChildren<MeshFilter>();
        MeshRenderer rend = root.GetComponentInChildren<MeshRenderer>();
        if (filter.sharedMesh.subMeshCount < 2)
        {
            Mesh mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            mesh.subMeshCount = 2;
            filter.sharedMesh = mesh;
        }

        if (rend.sharedMaterials == null || rend.sharedMaterials.Length < 2)
        {
            rend.sharedMaterials = new[]
            {
                new Material(Shader.Find("Unlit/Color")),
                new Material(Shader.Find("Unlit/Color")),
            };
        }
    }

    static NameplatePaintItem MakePaintItem(int id, float ax, int clanId, int allyId)
    {
        return new NameplatePaintItem
        {
            Id = id,
            ScreenValid = true,
            CrestLayoutValid = true,
            AnchorX = ax,
            Depth = 0.5f,
            YNameTop = 100f,
            YNameBottom = 112f,
            ClanCrestId = clanId,
            AllyCrestId = allyId,
            CrestRow = L2NameplateCrestLayout.Compute(ax, 40f, allyId > 0, clanId > 0, 1f),
        };
    }

    static float ColorDistance(Color a, Color b)
    {
        float dr = a.r - b.r;
        float dg = a.g - b.g;
        float db = a.b - b.b;
        return Mathf.Sqrt(dr * dr + dg * dg + db * db);
    }

    static byte[] MinimalIndexedBmp(int width, int height, Func<int, int, byte> pixel = null)
    {
        int paletteColors = 256;
        int rowBytes = ((width * 8 + 31) / 32) * 4;
        int header = 14 + 40;
        int dataOffset = header + paletteColors * 4;
        var bmp = new byte[dataOffset + rowBytes * height];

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
            int p = header + i * 4;
            bmp[p] = (byte)(i * 3);
            bmp[p + 1] = (byte)(i * 2);
            bmp[p + 2] = (byte)i;
            bmp[p + 3] = 255;
        }

        for (int y = 0; y < height; y++)
        {
            int row = dataOffset + y * rowBytes;
            for (int x = 0; x < width; x++)
                bmp[row + x] = pixel != null ? pixel(x, y) : (byte)((x + y) % 256);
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