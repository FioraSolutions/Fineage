/// <summary>
/// Status attribute apply, constructed by the container instead of reached through the
/// static <c>*ApplyIncomingPacketServices</c> relay (#142 slice 3 pilot).
/// </summary>
using System.Collections.Generic;
using System;

public sealed class StatusUpdateApplyService
{
    public World GameWorld => WorldApplyIncomingPacketServices.GameWorld;

    /// <param name="hpIsSkillCost">
    /// The HP drop in this update is a skill's own <c>hpConsume</c> (Mobius <c>isHPConsumption</c>), not damage:
    /// the world must not play the hurt voice or the flinch for it.
    /// </param>
    public void Apply(int objectId, System.Collections.Generic.List<StatusUpdate.Attribute> attributes,
        bool hpIsSkillCost = false)
    {
        WorldPacketApply worldApply = WorldApplyPacketServices.WorldApply;
        if (worldApply != null && worldApply.DeferNpcStatusUpdate(objectId, attributes, hpIsSkillCost))
            return;

        World gameWorld = GameWorld;
        if (gameWorld != null)
            gameWorld.StatusUpdate(objectId, attributes, hpIsSkillCost);
    }
}
