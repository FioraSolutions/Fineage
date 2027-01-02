using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Binds a live door entity to a static mesh and toggles collision on open/close.</summary>
public sealed class DoorNetVisual : MonoBehaviour
{
    [SerializeField] int _doorId;
    [SerializeField] int _objectId;
    [SerializeField] bool _open;

    readonly List<Collider> _colliders = new List<Collider>();
    Transform _meshRoot;
    bool _pendingMeshBind;

    /// <summary>EditMode: counts <c>SetTrigger</c> calls on open/close transitions (not HP-only updates).</summary>
    internal int VisualTriggerCount { get; private set; }

    public int DoorId => _doorId;
    public int ObjectId => _objectId;
    public bool IsOpen => _open;

    public void Init(int objectId)
    {
        _objectId = objectId;
    }

    public void BindByDoorId(int doorId)
    {
        if (TryBindByDoorId(doorId))
            _pendingMeshBind = true;
    }

    bool TryBindByDoorId(int doorId)
    {
        if (doorId <= 0)
        {
            FineageLog.Error(FineageLogCategory.Net, $"DoorNetVisual: objectId={_objectId} has invalid doorId");
            return false;
        }

        _doorId = doorId;
        if (!DoorCatalog.TryGetName(doorId, out string doorName))
        {
            FineageLog.Error(FineageLogCategory.Net, $"DoorNetVisual: missing doors.json row for doorId={doorId}");
            return false;
        }

        Transform found = FindStaticDoorRoot(doorName);
        if (found == null)
        {
            FineageLog.Error(
                FineageLogCategory.Net,
                $"DoorNetVisual: scene mesh not found for door '{doorName}' (id={doorId})");
            return false;
        }

        _meshRoot = found;
        _colliders.Clear();
        found.GetComponentsInChildren(true, _colliders);
        return true;
    }

    public void ApplyStatus(bool open, int curHp, int maxHp, bool attackable)
    {
        if (_doorId > 0 && _meshRoot == null)
        {
            if (TryBindByDoorId(_doorId))
                _pendingMeshBind = true;
        }

        bool meshJustBound = _pendingMeshBind;
        _pendingMeshBind = false;

        bool stateChange = open != _open;
        _open = open;

        ApplyColliders(open);

        if (_meshRoot != null && (meshJustBound || stateChange))
            ApplyVisual(open, animate: stateChange && !meshJustBound);

        var entity = GetComponent<MonsterEntity>();
        if (entity != null && entity.Status != null && maxHp > 0)
        {
            entity.Stats.MaxHp = maxHp;
            entity.Status.SetHp(Mathf.Clamp(curHp, 0, maxHp));
        }

        NetNpcSession.RememberNpc(_objectId, "", attackable);
    }

    void ApplyColliders(bool open)
    {
        for (int i = 0; i < _colliders.Count; i++)
        {
            Collider col = _colliders[i];
            if (col != null)
                col.enabled = !open;
        }
    }

    void ApplyVisual(bool open, bool animate)
    {
        if (_meshRoot == null)
            return;

        Animator anim = _meshRoot.GetComponentInChildren<Animator>(true);
        if (anim == null)
            return;

        anim.SetBool("open", open);
        if (animate)
        {
            VisualTriggerCount++;
            anim.SetTrigger(open ? "Open" : "Close");
        }
    }

    static Transform FindStaticDoorRoot(string doorName)
    {
        if (string.IsNullOrEmpty(doorName))
            return null;

        Transform[] all = UnityEngine.Object.FindObjectsByType<Transform>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null)
                continue;
            string n = t.name;
            if (string.Equals(n, doorName, StringComparison.OrdinalIgnoreCase))
                return t;
            if (n.IndexOf(doorName, StringComparison.OrdinalIgnoreCase) >= 0)
                return t;
        }

        return null;
    }
}