using UnityEngine;

public sealed partial class PooledInstance : MonoBehaviour
{
    public void CaptureSharedMaterials()
    {
        if (_sharedMaterials != null)
        {
            return;
        }

        _renderers = GetComponentsInChildren<Renderer>(true);
        _sharedMaterials = new Material[_renderers.Length][];
        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer r = _renderers[i];
            _sharedMaterials[i] = r != null ? r.sharedMaterials : null;
        }
    }

    public void RestoreSharedMaterials()
    {
        if (_renderers == null || _sharedMaterials == null)
        {
            return;
        }

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer r = _renderers[i];
            if (r == null || _sharedMaterials[i] == null)
            {
                continue;
            }

            // Drop runtime material instances created by death-fade (.material / .materials).
            // Never read Renderer.materials in EditMode — it instantiates and logs errors.
            Material[] captured = _sharedMaterials[i];
            Material[] onRenderer = r.sharedMaterials;
            r.sharedMaterials = captured;
            DestroyOrphanMaterialInstances(onRenderer, captured);
        }
    }

    static void DestroyOrphanMaterialInstances(Material[] previous, Material[] sharedBaseline)
    {
        if (previous == null || sharedBaseline == null)
            return;

        for (int m = 0; m < previous.Length; m++)
        {
            Material inst = previous[m];
            if (inst == null || IsSharedMaterial(inst, sharedBaseline))
                continue;
            DestroyMaterialInstance(inst);
        }
    }

    static bool IsSharedMaterial(Material inst, Material[] sharedBaseline)
    {
        for (int s = 0; s < sharedBaseline.Length; s++)
        {
            if (inst == sharedBaseline[s])
                return true;
        }

        return false;
    }

    static void DestroyMaterialInstance(Material mat)
    {
        if (mat == null)
            return;
#if UNITY_EDITOR
        if (!Application.isPlaying)
            DestroyImmediate(mat);
        else
#endif
            Destroy(mat);
    }
}
