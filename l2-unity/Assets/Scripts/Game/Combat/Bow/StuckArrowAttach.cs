using UnityEngine;

/// <summary>Interlude bow arrow mesh placement after ArrowStick impact (#3275).</summary>
public static class StuckArrowAttach
{
    /// <summary>Half-length of the arrow mesh along local +X (UE2 X-forward).</summary>
    public static float ComputeHalfLengthLocalX(GameObject arrowRoot)
    {
        if (arrowRoot == null)
            return 0f;

        float maxExtent = 0f;
        Renderer[] renderers = arrowRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
                continue;
            maxExtent = Mathf.Max(maxExtent, renderer.localBounds.extents.x);
        }

        return maxExtent;
    }

    /// <summary>
    /// Parents the arrow on <paramref name="bone"/> with local +X along <paramref name="hitDirection"/> and the tip near
    /// <paramref name="hitPoint"/>.
    /// </summary>
    public static void ParentOnBone(GameObject arrow, Transform bone, Vector3 hitPoint, Vector3 hitDirection)
    {
        if (arrow == null || bone == null)
            return;

        if (hitDirection.sqrMagnitude <= 1e-8f)
        {
            Debug.LogError("[Attack] stuck arrow hitDirection is zero; cannot orient arrow go=" + arrow.name);
            return;
        }

        Vector3 dir = hitDirection.normalized;
        float halfLength = ComputeHalfLengthLocalX(arrow);
        if (halfLength <= 1e-5f)
        {
            Debug.LogError("[Attack] stuck arrow mesh has no Renderer bounds go=" + arrow.name
                + "; tip placement uses zero half-length.");
        }

        arrow.transform.rotation = VectorUtils.UeXForwardLookRotation(dir);
        arrow.transform.position = hitPoint - dir * halfLength;
        arrow.transform.SetParent(bone, true);
        CompositeProjectileLaunchHelper.SetPartVisualsVisible(arrow.transform, true);
    }
}