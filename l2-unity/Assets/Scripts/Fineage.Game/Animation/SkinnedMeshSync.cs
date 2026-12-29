using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class SkinnedMeshSync : MonoBehaviour
{
    [SerializeField] private SkinnedMeshRenderer _rootSkinnedRenderer;
    [SerializeField] private SkinnedMeshRenderer[] _destSkinnedRenderer;

    readonly Queue<GameObject> _waitingObjects = new();
    readonly List<Renderer> _temporarilyHiddenRenderers = new();
    readonly List<Transform> _synthesizedPartBones = new List<Transform>(16);
    bool _isProcessing;

    /// <summary>Cosmetic joints parented under the anim hierarchy by <see cref="SkinnedMeshSync.PartSkeleton"/>.</summary>
    public int SynthesizedPartBoneCountForTests => _synthesizedPartBones.Count;






    /// <summary>
    /// Blender PSK exports add <c>_end</c> leaf bones that the anim FBX omits.
    /// </summary>

}
