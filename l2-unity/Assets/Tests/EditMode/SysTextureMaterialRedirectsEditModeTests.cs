using NUnit.Framework;

public sealed class SysTextureMaterialRedirectsEditModeTests
{
    [Test]
    public void Redirects_interlude_datapack_gaps()
    {
        Assert.IsTrue(SysTextureMaterialRedirects.TryRedirect(
            "MShaman.MShaman_m007_t83_b", out string shamanBoots));
        Assert.AreEqual("MShaman.MShaman_m008_t83_b", shamanBoots);

        Assert.IsTrue(SysTextureMaterialRedirects.TryRedirect(
            "MMagic.MMagic_m006_t1006_l", out string magicLower));
        Assert.AreEqual("MMagic.MMagic_m006_t1006_u", magicLower);

        Assert.IsFalse(SysTextureMaterialRedirects.TryRedirect("MMagic.MMagic_m006_t1006_u", out _));
    }
}