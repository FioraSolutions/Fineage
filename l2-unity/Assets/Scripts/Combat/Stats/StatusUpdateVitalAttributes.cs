using System.Collections.Generic;
using System;

/// <summary>
/// Applies Interlude StatusUpdate HP/MP ids (0x09–0x0c) from zone regen and combat fan-out.
/// </summary>
public static class StatusUpdateVitalAttributes
{
    public static bool TryApply(Status status, Stats stats, int attributeId, int value) =>
        PlayerVitalStatusApply.TryApply(status, stats, attributeId, value);

    public static bool ApplyAll(Status status, Stats stats, IList<StatusUpdate.Attribute> attributes) =>
        PlayerVitalStatusApply.ApplyAll(status, stats, attributes);

    public static void ReconcilePlayerCaps(Status status, Stats stats) =>
        PlayerVitalStatusApply.Reconcile(status, stats);
}