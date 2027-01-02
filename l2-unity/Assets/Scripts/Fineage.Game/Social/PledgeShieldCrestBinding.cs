using System.Collections.Generic;
using UnityEngine;

/// <summary>Tracks pledge-shield instances so crest textures can be rebound when <see cref="L2InterludeCrestRegistry.CrestStored"/> arrives.</summary>
public sealed class PledgeShieldCrestBinding : MonoBehaviour
{
    static readonly List<PledgeShieldCrestBinding> Active = new List<PledgeShieldCrestBinding>(8);

    public int PaperdollItemId { get; private set; }
    public int ClanCrestId { get; private set; }

    Material _ownedCrestMaterial;

    public static void RefreshAll()
    {
        for (int i = 0; i < Active.Count; i++)
        {
            if (Active[i] != null)
                Active[i].Rebind();
        }
    }

    public static PledgeShieldCrestBinding GetOrCreate(GameObject weaponRoot)
    {
        var existing = weaponRoot.GetComponent<PledgeShieldCrestBinding>();
        if (existing != null)
            return existing;
        return weaponRoot.AddComponent<PledgeShieldCrestBinding>();
    }

    public void Configure(int paperdollItemId, int clanCrestId)
    {
        PaperdollItemId = paperdollItemId;
        ClanCrestId = clanCrestId;
        Rebind();
    }

    public void Rebind()
    {
        if (PaperdollItemId != PledgeShieldCrestBinder.ClanHallPledgeShieldItemId)
            return;
        PledgeShieldCrestBinder.ApplyCrestMaterial(this, gameObject, PaperdollItemId, ClanCrestId);
    }

    public void TakeOwnedCrestMaterial(Material material)
    {
        if (_ownedCrestMaterial != null && _ownedCrestMaterial != material)
            DestroyMaterial(_ownedCrestMaterial);
        _ownedCrestMaterial = material;
    }

    void OnEnable()
    {
        if (!Active.Contains(this))
            Active.Add(this);
    }

    void OnDisable()
    {
        Active.Remove(this);
    }

    void OnDestroy()
    {
        Active.Remove(this);
        DestroyMaterial(_ownedCrestMaterial);
        _ownedCrestMaterial = null;
    }

    static void DestroyMaterial(Material material)
    {
        if (material == null)
            return;
#if UNITY_EDITOR
        if (!Application.isPlaying)
            Object.DestroyImmediate(material);
        else
#endif
            Object.Destroy(material);
    }
}