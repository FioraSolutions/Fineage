using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// Single client visibility authority: known-list pawns, Interlude clip distances, LOD tiers, char cap.
/// </summary>
public sealed class VisibilityManager : MonoBehaviour, IVisibilityRoster
{
    readonly struct Entry
    {
        public readonly int Id;
        public readonly Transform Root;

        public Entry(int id, Transform root)
        {
            Id = id;
            Root = root;
        }
    }

    readonly List<Entry> _entries = new List<Entry>(256);
    readonly Dictionary<int, int> _indexById = new Dictionary<int, int>(256);
    readonly Dictionary<int, CrowdDetailTier> _tierById = new Dictionary<int, CrowdDetailTier>(256);
    readonly Dictionary<int, VisibilityCullReason> _cullReasonById = new Dictionary<int, VisibilityCullReason>(256);
    readonly int[] _histogram = new int[5];

    public int TrackedPawnCount => _entries.Count;

    CrowdLodProfile _profile;
    string _histogramLine;
    float _terrainAppliedMeters;
    bool _loggedMissingCamera;
    readonly Plane[] _frustumScratch = new Plane[VisibilitySphereFrustumCull.FrustumPlaneCount];
    int[] _entityIdsScratch;
    float[] _distSqScratch;
    CrowdDetailTier[] _tierScratch;
    CrowdDetailTier[] _beforeCapScratch;
    CrowdDetailTier[] _beforeFrustumScratch;
    CrowdDetailTier[] _previousTierScratch;
    VisibilityCullReason[] _previousReasonScratch;
    VisibilityCullReason[] _reasonScratch;

    void Awake()
    {
        _profile = CrowdLodProfileCatalog.LoadActive();
        PawnCrowdVisualCacheInvalidation.Bind(PawnCrowdTierVisualCache.NotifyHierarchyChanged);
        VisibilityPacketServices.Bind(this);
        VisibilityTierRegistry.Bind(GetTier, ShouldShowNameplate, () => _histogramLine);
        WorldHearRangeGate.Bind(AudioWorldGate.IsWithinHearRange);
        PublishTrackedPawnCount();
        InterludeWorldViewDistanceRuntime.PublishDerived(InterludeWorldViewDistance.Current);
    }

    void OnDestroy()
    {
        if (VisibilityPacketServices.Manager == this)
        {
            VisibilityPacketServices.Bind(null);
            VisibilityTierRegistry.Clear();
            WorldHearRangeGate.Clear();
            VisibilityTerrainRegistry.Clear();
            PawnCrowdVisualCacheInvalidation.Clear();
        }
    }

    public void Register(int entityId, Transform root, bool isLocalPlayer = false)
    {
        if (entityId == 0 || root == null)
            return;

        if (isLocalPlayer)
        {
            _tierById[entityId] = CrowdDetailTier.T0Hero;
            return;
        }

        if (_indexById.ContainsKey(entityId))
            return;

        int index = _entries.Count;
        _entries.Add(new Entry(entityId, root));
        _indexById[entityId] = index;
        _tierById[entityId] = CrowdDetailTier.T1Near;
        // Do not wait for LateUpdate / a valid audio listener: pooled pawns can still carry
        // forceRenderingOff from a previous culled life (#2518).
        ApplyTierDrawState(root, CrowdDetailTier.T1Near);
        PublishTrackedPawnCount();
    }

    public void Unregister(int entityId)
    {
        if (entityId == 0)
            return;

        _tierById.Remove(entityId);
        _cullReasonById.Remove(entityId);
        NpcVoicePlaybackGate.End(entityId);

        if (!_indexById.TryGetValue(entityId, out int removeIndex))
            return;

        ReleaseCrowdDrawForRoot(_entries[removeIndex].Root);

        int lastIndex = _entries.Count - 1;
        if (removeIndex != lastIndex)
        {
            Entry moved = _entries[lastIndex];
            _entries[removeIndex] = moved;
            _indexById[moved.Id] = removeIndex;
            CopyStepScratchSlot(lastIndex, removeIndex);
        }

        _entries.RemoveAt(lastIndex);
        _indexById.Remove(entityId);
        PublishTrackedPawnCount();
    }

    public CrowdDetailTier GetTier(int entityId)
    {
        if (_tierById.TryGetValue(entityId, out CrowdDetailTier tier))
            return tier;
        return CrowdDetailTier.T1Near;
    }

    public VisibilityCullReason GetCullReason(int entityId)
    {
        if (entityId == 0 || GetTier(entityId) != CrowdDetailTier.TCulled)
            return VisibilityCullReason.None;
        return _cullReasonById.TryGetValue(entityId, out VisibilityCullReason reason)
            ? reason
            : VisibilityCullReason.None;
    }

    public bool ShouldShowNameplate(int entityId) =>
        _profile != null && _profile.ShouldShowNameplate(GetTier(entityId));

    public bool ShouldPlayWorldAudio(int entityId, Vector3 worldPosition)
    {
        if (!AudioWorldGate.TryGetListenerPosition(out _))
            return entityId == 0;

        return AudioWorldGate.IsWithinHearRange(worldPosition);
    }

    public bool ShouldPlayNpcVoice(int entityId, NpcVoicePriority priority)
    {
        if (entityId == 0)
            return true;
        return NpcVoicePlaybackGate.TryBegin(entityId, priority);
    }

    public void NotifyNpcVoiceEnded(int entityId) => NpcVoicePlaybackGate.End(entityId);

    public float NameplateViewDistanceMeters => InterludeVisibilityOptions.NameplateViewDistanceMeters;

    public string HistogramLine => _histogramLine;

    void LateUpdate()
    {
        using (FineagePerfProfiling.CrowdTier.Auto())
        {
            // #2459: publish the player pawn as the draw-distance origin for pawns, deco and props every frame.
            bool hasPlayer = AudioWorldGate.TryGetListenerPosition(out Vector3 playerPos);
            VisibilityDistanceOrigin.PublishPlayer(hasPlayer, playerPos);
            StepTiers();
            ApplyTerrainDrawDistance();
        }
    }

    void StepTiers()
    {
        if (_profile == null)
            _profile = CrowdLodProfileCatalog.LoadActive();

        for (int i = 0; i < _histogram.Length; i++)
            _histogram[i] = 0;

        if (_entries.Count == 0)
        {
            _histogramLine = FormatHistogram(0);
            return;
        }

        if (!TryGetObserver(out float3 observer))
            return;

        float scale = InterludeVisibilityOptions.TierDistanceScaleForModelDetail();
        float tier1Sq = _profile.Tier1MaxSq * scale * scale;
        float tier2Sq = _profile.Tier2MaxSq * scale * scale;
        float tier3Sq = _profile.Tier3MaxSq * scale * scale;
        float pawnDrawSq = InterludeVisibilityOptions.PawnDrawDistanceSq;

        int count = _entries.Count;
        EnsureStepScratch(count);
        NativeArray<float3> positions = default;
        NativeArray<byte> tiers = default;
        try
        {
            positions = new NativeArray<float3>(count, Allocator.TempJob);
            tiers = new NativeArray<byte>(count, Allocator.TempJob);
            int[] entityIds = _entityIdsScratch;
            float[] distSq = _distSqScratch;
            CrowdDetailTier[] tierScratch = _tierScratch;

            for (int i = 0; i < count; i++)
            {
                Entry entry = _entries[i];
                entityIds[i] = entry.Id;
                Transform root = entry.Root;
                float3 pos = root != null ? (float3)root.position : observer;
                positions[i] = pos;
                float3 d = pos - observer;
                d.y = 0f;
                distSq[i] = math.lengthsq(d);
            }

            var job = new AssignCrowdTierJob
            {
                Positions = positions,
                Observer = observer,
                Tier1MaxSq = tier1Sq,
                Tier2MaxSq = tier2Sq,
                Tier3MaxSq = tier3Sq,
                PawnDrawMaxSq = pawnDrawSq,
                Tiers = tiers,
            };

            JobHandle handle = job.Schedule(count, 64);
            handle.Complete();

            CrowdDetailTier[] previousTierScratch = _previousTierScratch;
            VisibilityCullReason[] previousReasonScratch = _previousReasonScratch;
            for (int i = 0; i < count; i++)
            {
                int id = entityIds[i];
                previousTierScratch[i] = _tierById.TryGetValue(id, out CrowdDetailTier prevTier)
                    ? prevTier
                    : CrowdDetailTier.T1Near;
                previousReasonScratch[i] = _cullReasonById.TryGetValue(id, out VisibilityCullReason prevReason)
                    ? prevReason
                    : VisibilityCullReason.None;
            }

            VisibilityCullReason[] reasonScratch = _reasonScratch;
            for (int i = 0; i < count; i++)
            {
                tierScratch[i] = (CrowdDetailTier)tiers[i];
                reasonScratch[i] = VisibilityCullReason.None;
                if (tierScratch[i] == CrowdDetailTier.TCulled)
                    reasonScratch[i] = VisibilityCullReason.Distance;
            }

            VisibilityDecisionPolicy.ApplyPawnDrawDistanceHysteresis(
                distSq,
                tierScratch,
                previousTierScratch,
                previousReasonScratch,
                count,
                tier1Sq,
                tier2Sq,
                tier3Sq,
                pawnDrawSq);

            for (int i = 0; i < count; i++)
            {
                reasonScratch[i] = VisibilityCullReason.None;
                if (tierScratch[i] == CrowdDetailTier.TCulled)
                    reasonScratch[i] = VisibilityCullReason.Distance;
            }

            int culledByRange = CountCulled(tierScratch, count);

            CrowdDetailTier[] beforeCap = _beforeCapScratch;
            System.Array.Copy(tierScratch, 0, beforeCap, 0, count);
            VisibilityDecisionPolicy.ApplyRenderCharacterCap(
                entityIds,
                distSq,
                tierScratch,
                previousTierScratch,
                count,
                InterludeVisibilityOptions.RenderCharacterCount,
                localPlayerIndex: -1);

            for (int i = 0; i < count; i++)
            {
                if (tierScratch[i] == CrowdDetailTier.TCulled && beforeCap[i] != CrowdDetailTier.TCulled)
                    reasonScratch[i] = VisibilityCullReason.CharacterCap;
            }

            int culledByCap = CountCulled(tierScratch, count) - culledByRange;
            CrowdDetailTier[] beforeFrustum = _beforeFrustumScratch;
            System.Array.Copy(tierScratch, 0, beforeFrustum, 0, count);
            ApplyPawnFrustumCull(positions, tierScratch, count, pawnDrawSq);
            for (int i = 0; i < count; i++)
            {
                if (tierScratch[i] == CrowdDetailTier.TCulled && beforeFrustum[i] != CrowdDetailTier.TCulled)
                    reasonScratch[i] = VisibilityCullReason.Camera;
            }

            int culledNow = 0;
            for (int i = 0; i < count; i++)
            {
                Entry entry = _entries[i];
                int id = entry.Id;
                var tier = tierScratch[i];
                if (tier == CrowdDetailTier.TCulled)
                {
                    culledNow++;
                    _cullReasonById[id] = reasonScratch[i];
                }
                else
                    _cullReasonById.Remove(id);

                _tierById[id] = tier;
                Transform root = entry.Root;
                if (root != null)
                    ApplyTierDrawState(root, tier);
            }

            foreach (KeyValuePair<int, CrowdDetailTier> kvp in _tierById)
            {
                int b = (int)kvp.Value;
                if (b >= 0 && b < _histogram.Length)
                    _histogram[b]++;
            }

            _histogramLine = FormatHistogram(count);
            ReportMassCull(count, culledNow, observer, culledByRange, culledByCap);
            TraceCullJump(count, culledNow, culledByRange, culledByCap, observer);
        }
        finally
        {
            if (positions.IsCreated)
                positions.Dispose();
            if (tiers.IsCreated)
                tiers.Dispose();
        }

    }

    int _prevCulled;

    // combat-trace.txt: a jump of 3+ newly culled pawns in one frame, split into range / cap / frustum,
    // so a "mobs vanished" report can be told apart from a server DeleteObject (rx.despawn / obj.remove).
    void TraceCullJump(int tracked, int culled, int byRange, int byCap, float3 observer)
    {
        int prev = _prevCulled;
        _prevCulled = culled;
        if (!CombatTrace.Enabled || culled - prev < 3)
            return;
        CombatTrace.Write("vis.cull", "tracked=" + tracked + " culled=" + culled + " prev=" + prev
            + " range=" + byRange + " cap=" + byCap + " frustum=" + (culled - byRange - byCap)
            + " observer=" + (int)observer.x + "," + (int)observer.y + "," + (int)observer.z);
    }

    void EnsureStepScratch(int count)
    {
        if (_entityIdsScratch == null || _entityIdsScratch.Length < count)
        {
            _entityIdsScratch = new int[count];
            _distSqScratch = new float[count];
            _tierScratch = new CrowdDetailTier[count];
            _beforeCapScratch = new CrowdDetailTier[count];
            _beforeFrustumScratch = new CrowdDetailTier[count];
            _previousTierScratch = new CrowdDetailTier[count];
            _previousReasonScratch = new VisibilityCullReason[count];
            _reasonScratch = new VisibilityCullReason[count];
        }
    }

    /// <summary>
    /// Keep roster-indexed scratch ids aligned with swap-remove in <see cref="Unregister"/> for assertions before refill.
    /// Tier/reason scratch is not copied — it is recomputed from live transforms on the next <see cref="StepTiers"/>.
    /// Indices at or above <see cref="TrackedPawnCount"/> may remain stale until that refill.
    /// </summary>
    void CopyStepScratchSlot(int fromIndex, int toIndex)
    {
        if (_entityIdsScratch == null)
            return;
        if (fromIndex < 0 || toIndex < 0)
            return;
        if (fromIndex >= _entityIdsScratch.Length || toIndex >= _entityIdsScratch.Length)
            return;

        _entityIdsScratch[toIndex] = _entityIdsScratch[fromIndex];
        _distSqScratch[toIndex] = _distSqScratch[fromIndex];
    }

    void PublishTrackedPawnCount()
    {
        if (VisibilityPacketServices.Manager != this)
            VisibilityPacketServices.Bind(this);
        FineageVisibilityPawnCountRegistry.Bind(() => _entries.Count);
    }

    static int CountCulled(CrowdDetailTier[] tiers, int count)
    {
        int n = 0;
        for (int i = 0; i < count; i++)
            if (tiers[i] == CrowdDetailTier.TCulled)
                n++;
        return n;
    }

    bool _massCullActive;
    float _massCullNextReportAt;

    // Every tracked pawn culled at once is what a player sees as "all mobs and NPCs vanished";
    // report each entry into that state (at most once per 10 s) with the numbers that tell
    // range, frustum and character cap apart.
    void ReportMassCull(int tracked, int culled, float3 observer, int culledByRange, int culledByCap)
    {
        const int MinTracked = 8;
        bool all = tracked >= MinTracked && culled == tracked;
        bool entered = all && !_massCullActive;
        _massCullActive = all;
        if (!entered || Time.unscaledTime < _massCullNextReportAt)
            return;
        _massCullNextReportAt = Time.unscaledTime + 10f;
        int culledByFrustum = culled - culledByRange - culledByCap;
        Debug.LogWarning("[Visibility] all " + tracked + " tracked pawns culled; observer=" + observer +
                         " pawnDrawMeters=" + math.sqrt(InterludeVisibilityOptions.PawnDrawDistanceSq) +
                         " cap=" + InterludeVisibilityOptions.RenderCharacterCount +
                         " range=" + culledByRange + " charCap=" + culledByCap + " frustum=" + culledByFrustum);
    }

    void ApplyTierDrawState(Transform root, CrowdDetailTier tier)
    {
        if (root == null)
            return;
        if (_profile == null)
            _profile = CrowdLodProfileCatalog.LoadActive();
        PawnCrowdTierVisualCache cache = PawnCrowdTierVisualCache.GetOrCreate(root);
        if (cache == null)
        {
            CrowdTierVisualPolicy.Apply(root, tier, _profile, IsDyingWithoutHeldPose(root));
            ApplyCulledDraw(root, tier);
            return;
        }

        cache.ApplyIfDirty(tier, _profile, IsDyingWithoutHeldPose(root));
    }

    static void ReleaseCrowdDrawForRoot(Transform root)
    {
        if (root == null)
            return;
        if (root.TryGetComponent(out PawnCrowdTierVisualCache cache))
        {
            cache.ReleaseForRosterRemoval();
            return;
        }

        PawnCrowdDrawVisibility.ReleaseCrowdDrawOverrides(root);
    }

    // A dead pawn plays its death clip to the held last frame (MonsterStateDeath sets DeathPoseHeld); until then its
    // Animator must keep evaluating, or the death CrossFade stays pending and the corpse stands.
    static bool IsDyingWithoutHeldPose(Transform root)
    {
        if (!root.TryGetComponent(out Entity entity) || !entity.GetDead())
            return false;
        return entity.ActionSlot == null || !entity.ActionSlot.DeathPoseHeld;
    }

    // Culling uses forceRenderingOff, never Renderer.enabled: un-culling with enabled = true also switched on
    // renderers the pawn keeps off by design — the click_area cube (its material is not shipped, so it drew as a
    // magenta box around the Gremlin), alpha overlays and skeleton placeholder meshes.
    static void ApplyCulledDraw(Transform root, CrowdDetailTier tier)
    {
        PawnCrowdDrawVisibility.ApplyCulledDraw(root, tier == CrowdDetailTier.TCulled);
    }

    string FormatHistogram(int tracked)
    {
        return "visibility T0=" + _histogram[0] + " T1=" + _histogram[1] + " T2=" + _histogram[2]
            + " T3=" + _histogram[3] + " culled=" + _histogram[4] + " n=" + tracked
            + " cap=" + InterludeVisibilityOptions.RenderCharacterCount;
    }

    void ApplyPawnFrustumCull(NativeArray<float3> positions, CrowdDetailTier[] tierScratch, int count, float pawnDrawMaxSq)
    {
        Camera cam = GameplayCamera();
        // #2459: draw distance from the player pawn; frustum planes stay from the camera. Published for deco/props too.
        bool hasPlayerForDistance = AudioWorldGate.TryGetListenerPosition(out Vector3 playerPosForDistance);
        VisibilityDistanceOrigin.PublishPlayer(hasPlayerForDistance, playerPosForDistance);
        if (cam == null || count == 0)
            return;

        float pawnDrawMeters = math.sqrt(pawnDrawMaxSq);
        const float pawnBoundsRadius = 1.5f;
        float3 camPos = cam.transform.position;
        float3 distanceOrigin = hasPlayerForDistance ? (float3)playerPosForDistance : camPos;

        NativeArray<float4> frustumPlanes = default;
        try
        {
            frustumPlanes =
                new NativeArray<float4>(VisibilitySphereFrustumCull.FrustumPlaneCount, Allocator.TempJob);
            VisibilitySphereFrustumCull.FillFrustumPlanes(cam, _frustumScratch, frustumPlanes);

            for (int i = 0; i < count; i++)
            {
                if (tierScratch[i] == CrowdDetailTier.T0Hero)
                    continue;

                // Always test frustum for non-hero pawns (including TCulled from distance/cap).
                // IsVisible enforces draw distance from the player; this path never promotes TCulled
                // back to a visible tier — it only assigns TCulled when outside the camera frustum.
                if (!VisibilitySphereFrustumCull.IsVisible(
                        positions[i],
                        pawnBoundsRadius,
                        camPos,
                        distanceOrigin,
                        pawnDrawMeters,
                        frustumPlanes))
                {
                    tierScratch[i] = CrowdDetailTier.TCulled;
                }
            }
        }
        finally
        {
            if (frustumPlanes.IsCreated)
                frustumPlanes.Dispose();
        }
    }

    void ApplyTerrainDrawDistance()
    {
        InterludeWorldViewDistance.Derived derived = InterludeWorldViewDistance.Current;
        InterludeWorldViewDistanceRuntime.PublishDerived(derived);

        if (Mathf.Abs(derived.TerrainDrawMeters - _terrainAppliedMeters) < 0.5f)
            return;
        _terrainAppliedMeters = derived.TerrainDrawMeters;

        Camera cam = GameplayCamera();
        if (cam != null)
        {
            float targetFar = derived.CameraFarClipMeters;
            if (Mathf.Abs(cam.farClipPlane - targetFar) > 0.5f)
                cam.farClipPlane = targetFar;
        }
    }

    Camera GameplayCamera()
    {
        CameraController controller = CameraPacketServices.Controller;
        Camera cam = null;
        if (controller != null)
        {
            cam = controller.GetComponent<Camera>();
            if (cam == null)
                cam = controller.GetComponentInChildren<Camera>();
        }

        if (cam != null)
            return cam;
        if (_loggedMissingCamera)
            return null;
        _loggedMissingCamera = true;
        Debug.LogError("[Visibility] gameplay camera missing; pawn frustum cull skipped");
        return null;
    }

    bool TryGetObserver(out float3 observer)
    {
        if (AudioWorldGate.TryGetListenerPosition(out Vector3 listener))
        {
            observer = listener;
            return true;
        }

        Camera cam = GameplayCamera();
        if (cam == null)
        {
            observer = float3.zero;
            return false;
        }

        observer = cam.transform.position;
        return true;
    }
}