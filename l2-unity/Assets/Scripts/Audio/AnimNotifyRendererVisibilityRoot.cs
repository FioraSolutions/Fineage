using UnityEngine;

/// <summary>
/// Resolves which transform owns the skinned meshes used to decide whether anim-notify audio may play.
/// Playback lives on <c>&lt;Race&gt;_anim</c>; armor and hair are siblings under <c>model</c>, not children of the anim root.
/// </summary>
public static class AnimNotifyRendererVisibilityRoot
{
    const string ModelChildName = "model";

    public static Transform Resolve(Transform playbackTransform)
    {
        if (playbackTransform == null)
            throw new System.ArgumentNullException(nameof(playbackTransform));

        Entity entity = playbackTransform.GetComponentInParent<Entity>();
        if (entity != null)
            return UserGear.ResolveGearContainerTransform(entity.transform);

        for (Transform cur = playbackTransform; cur != null; cur = cur.parent)
        {
            if (string.Equals(cur.name, ModelChildName, System.StringComparison.Ordinal))
                return cur;
        }

        return playbackTransform;
    }
}