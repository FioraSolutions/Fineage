using UnityEngine;

public static class VisibilityPacketServices
{
    static VisibilityManager _manager;

    public static IVisibilityRoster Manager => _manager;

    public static void Bind(VisibilityManager manager)
    {
        _manager = manager;
        if (manager == null)
            FineageVisibilityPawnCountRegistry.Clear();
    }

    /// <summary>Clears scene <see cref="VisibilityManager"/> binding and per-zone registries (#2825).</summary>
    public static void UnbindGameScope()
    {
        _manager = null;
        VisibilityTierRegistry.Clear();
        WorldHearRangeGate.Clear();
        FineageVisibilityPawnCountRegistry.Clear();
        VisibilityTerrainRegistry.Clear();
    }

    public static CrowdDetailTier GetTier(int entityId) =>
        _manager != null ? _manager.GetTier(entityId) : CrowdDetailTier.T1Near;

    public static VisibilityCullReason GetCullReason(int entityId) =>
        _manager != null ? _manager.GetCullReason(entityId) : VisibilityCullReason.None;

    public static bool ShouldShowNameplate(int entityId) =>
        _manager == null || _manager.ShouldShowNameplate(entityId);

    public static bool ShouldPlayWorldAudio(int entityId, Vector3 position) =>
        _manager == null || _manager.ShouldPlayWorldAudio(entityId, position);

    public static bool ShouldPlayNpcVoice(int entityId, NpcVoicePriority priority) =>
        _manager == null || _manager.ShouldPlayNpcVoice(entityId, priority);

    public static void NotifyNpcVoiceEnded(int entityId) => _manager?.NotifyNpcVoiceEnded(entityId);

    public static float NameplateViewDistanceMeters =>
        _manager != null ? _manager.NameplateViewDistanceMeters : InterludeVisibilityOptions.NameplateViewDistanceMeters;
}