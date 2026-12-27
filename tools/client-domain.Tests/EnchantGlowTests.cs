using Xunit;

namespace Fineage.Client.Domain.Tests;

/// <summary>
/// <see cref="EnchantGlow"/> retained only level cap + UU scale after FIN-482 (#2859).
/// Placement/style/particle tests live under Unity EditMode (<c>WeaponEnchantGlowEditModeTests</c>).
/// </summary>
public class EnchantGlowTests
{
    [Fact]
    public void Cap_clamps_to_the_official_0_127_range()
    {
        Assert.Equal(0, EnchantGlow.Cap(-3));
        Assert.Equal(15, EnchantGlow.Cap(15));
        Assert.Equal(127, EnchantGlow.Cap(200));
    }
}