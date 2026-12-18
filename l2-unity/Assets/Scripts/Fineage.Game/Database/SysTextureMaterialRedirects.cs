using System;

/// <summary>
/// armorgrp/npcgrp texture tokens that do not have a same-named FinalBlend in Interlude UTX
/// (see <c>l2-unity/docs/interlude-ref/packages/exports.part03.tsv</c>) but share another
/// exported skin in the official client. Used only by <see cref="AbstractGetCache.LoadArmorMaterial"/>.
/// </summary>
public static class SysTextureMaterialRedirects
{
    public static bool TryRedirect(string texture, out string redirectedTexture)
    {
        redirectedTexture = null;
        if (string.IsNullOrEmpty(texture))
            return false;

        switch (texture)
        {
            // MShaman.utx: m007_t83_u/g exist; boots t83 FinalBlend is m008_t83_b only.
            case "MShaman.MShaman_m007_t83_b":
                redirectedTexture = "MShaman.MShaman_m008_t83_b";
                return true;
            // MMagic.utx: t1006 has u/b/g FinalBlends; armorgrp lower slot still names _l.
            case "MMagic.MMagic_m006_t1006_l":
                redirectedTexture = "MMagic.MMagic_m006_t1006_u";
                return true;
            default:
                return false;
        }
    }
}