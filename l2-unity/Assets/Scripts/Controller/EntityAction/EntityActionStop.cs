using UnityEngine;

public sealed partial class EntityActionStop : IEntityActionProcess
{
    static readonly int BlockMask = L2InterludePhysicsLayers.TryGetGroundContactMask().value
        | L2InterludePhysicsLayers.Bit("Deco");

    public L2PawnRange Range { get; }






}
