using System;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Rendering;

public partial class NameplatesManager : MonoBehaviour, INameplateRoster
{
    private Camera ResolveCamera()
    {
        return _camera != null ? _camera : Camera.main;
    }

    private void Update()
    {
        using (FineagePerfProfiling.NameplatesUpdate.Auto())
        {
            UpdateNameplatesCore();
        }
    }

    void UpdateNameplatesCore()
    {
        if (_playerTransform == null)
        {
            if (DomainPacketServices.LocalPlayer != null && DomainPacketServices.LocalPlayer.transform != null)
            {
                _playerTransform = DomainPacketServices.LocalPlayer.transform;
            }
            else
            {
                return;
            }
        }

        if (_entryStore == null || _pixelSnap == null)
            return;

        Vector3 playerPos = _playerTransform.position;
        float viewDistance = VisibilityPacketServices.NameplateViewDistanceMeters;
        _overlapRangeSq = viewDistance * viewDistance;

        int hitCount = Physics.OverlapSphereNonAlloc(
            playerPos,
            viewDistance,
            OverlapBuffer,
            _entityMask);

        if (hitCount >= OverlapBufferSize && !_overlapBufferOverflowLogged)
        {
            _overlapBufferOverflowLogged = true;
            FineageLog.Error(
                FineageLogCategory.World,
                $"NameplatesManager OverlapSphereNonAlloc hit cap {OverlapBufferSize}; "
                + "raise OverlapBufferSize or reduce view distance.");
        }

        _entitiesInRange = OverlapBuffer;
        _entryStore.Discover(OverlapBuffer, hitCount, _defaultNameColor);

        // Remote users (CharInfo/UserEntity) move via L2PawnWalk with their
        // CharacterController disabled, so OverlapSphere cannot find them. Upsert
        // users in view range only (distance cull still runs in RefreshVisibility).
        World world = WorldApplyPacketServices.GameWorld;
        if (world != null)
        {
            world.ForEachUser(_upsertUserInRange);
            // NPCs/monsters whose click_area is outside OverlapSphere (or missing) still need plates (#930).
            world.ForEachNpc(_upsertNpcInRange);
        }

        _entryStore.EnsureHoverAndTarget(_entityMask, _defaultNameColor);

        if (DomainPacketServices.LocalPlayer != null)
        {
            _entryStore.UpsertEntry(DomainPacketServices.LocalPlayer, _defaultNameColor);
        }

        _entryStore.RefreshVisibility(_playerTransform, viewDistance, _pixelSnap, ResolveCamera());
    }

    void UpsertUserInRange(Entity user)
    {
        if (user == null || user.transform == null || user.Identity == null)
            return;
        float sqrDist = (_playerTransform.position - user.transform.position).sqrMagnitude;
        if (sqrDist > _overlapRangeSq)
            return;
        int id = user.Identity.Id;
        if (!L2NameplateRosterScanPolicy.ShouldRefreshRosterEntity(
                id,
                Time.frameCount,
                sqrDist,
                _entryStore.HasEntry(id)))
            return;
        _entryStore.UpsertEntry(user, _defaultNameColor);
    }

    void UpsertNpcInRange(Entity npc)
    {
        if (npc == null || npc.transform == null || npc.Identity == null)
            return;
        float sqrDist = (_playerTransform.position - npc.transform.position).sqrMagnitude;
        if (sqrDist > _overlapRangeSq)
            return;
        int id = npc.Identity.Id;
        if (!L2NameplateRosterScanPolicy.ShouldRefreshRosterEntity(
                id,
                Time.frameCount,
                sqrDist,
                _entryStore.HasEntry(id)))
            return;
        _entryStore.UpsertEntry(npc, _defaultNameColor);
    }

    private void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
    {
        Camera targetCam = ResolveCamera();
        if (cam == null || targetCam == null || cam != targetCam)
        {
            return;
        }

        EnsureResources();
        if (!_textDrawer.IsReady)
        {
            return;
        }

        _entryStore.BuildPaintList(_paintList, _drawTitles);
        if (_paintList.Count > 0)
        {
            _crestDrawer?.Draw(cam, _paintList, cam.pixelHeight);
            _textDrawer.Draw(cam, _paintList, _pixelSnap);
            _castBarDrawer?.Draw(cam, _paintList);
            _questMarkDrawer?.Draw(cam, _paintList);
            _bubbleDrawer.Draw(cam, _paintList);
        }

        _groundDropLabelDrawer?.Draw(
            cam,
            _playerTransform,
            VisibilityPacketServices.NameplateViewDistanceMeters);
    }
}
