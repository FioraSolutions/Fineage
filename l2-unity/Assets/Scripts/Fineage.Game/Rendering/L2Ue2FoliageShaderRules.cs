using System;

/// <summary>
/// One retail rule for when a UE2 foliage material uses <see cref="L2Ue2MaterialApply.GrassShaderName"/>
/// vs <see cref="L2Ue2MaterialApply.TreeLeafShaderName"/>. Shared by runtime Apply and editor rebake.
/// Proof table: <c>l2-unity/docs/interlude-ref/materials/l2grass-shader-proof.md</c>.
/// </summary>
public static class L2Ue2FoliageShaderRules
{
    public const string FieldDecoTexturePackage = "field_deco_T";
    public const string PrimitiveFieldObjTexturePackage = "Primitive_FieldOBJ_T";

    /// <summary>
    /// UE2 field-deco grass card fingerprint (AlphaTest cutout, modulate2x, shared Diffuse/Opacity on OB_Normal).
    /// Does not use texture or package name substrings.
    /// </summary>
    public static bool IsDecoGrassCardProps(L2Ue2MaterialChain.Eval eval)
    {
        if (eval == null || eval.Errors.Count > 0)
            return false;
        if (!eval.AlphaTest || eval.TreatAsTwoSided || !eval.TwoSided)
            return false;
        if (!eval.ModulateStaticLighting2X || eval.ModulateSpecular2X)
            return false;
        if (!eval.ZWrite)
            return false;
        if (eval.HasColorModifier)
            return false;
        if (!string.IsNullOrEmpty(eval.FrameBufferBlending))
            return false;
        if (!string.IsNullOrEmpty(eval.OutputBlending)
            && !eval.OutputBlending.Equals("OB_Normal", StringComparison.Ordinal))
            return false;
        if (string.IsNullOrEmpty(eval.DiffuseTexture) || string.IsNullOrEmpty(eval.OpacityTexture))
            return false;
        if (!eval.DiffuseTexture.Equals(eval.OpacityTexture, StringComparison.Ordinal))
            return false;
        if (L2Ue2MaterialChain.NeedsChainShader(eval))
            return false;
        return true;
    }

    /// <summary>
    /// L2Grass when the shader lives in the field_deco texture package and matches the deco grass card props.
    /// Primitive_FieldOBJ_T materials with the same props (e.g. Primitive_BigLong_Leaf*) stay TreeLeaf.
    /// </summary>
    public static bool UsesGrassShader(L2Ue2MaterialChain.Eval eval, string propsIndexPackage)
    {
        if (string.IsNullOrEmpty(propsIndexPackage))
            return false;
        if (!propsIndexPackage.Equals(FieldDecoTexturePackage, StringComparison.OrdinalIgnoreCase))
            return false;
        return IsDecoGrassCardProps(eval);
    }

    public static string ResolveFoliageShaderName(L2Ue2MaterialChain.Eval eval, string propsIndexPackage)
    {
        return UsesGrassShader(eval, propsIndexPackage)
            ? L2Ue2MaterialApply.GrassShaderName
            : L2Ue2MaterialApply.TreeLeafShaderName;
    }
}