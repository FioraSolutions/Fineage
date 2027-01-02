using UnityEngine;

/// <summary>Clan hall pledge shield (item 6902): instance crest on the rear material slot without touching shared prefab materials.</summary>
public static class PledgeShieldCrestBinder
{
    public const int ClanHallPledgeShieldItemId = 6902;
    const string LogPrefix = "[PledgeShieldCrest]";
    const string CrestMaterialStem = "pledge_shield_t02_sh";

    public static void Bind(GameObject weaponRoot, int paperdollItemId, int clanCrestId)
    {
        if (weaponRoot == null || paperdollItemId != ClanHallPledgeShieldItemId)
            return;

        PledgeShieldCrestBinding binding = PledgeShieldCrestBinding.GetOrCreate(weaponRoot);
        binding.Configure(paperdollItemId, clanCrestId);

        if (clanCrestId > 0 && L2InterludeCrestRegistry.GetCachedTexture(L2InterludeCrestKind.Pledge, clanCrestId) == null)
            L2InterludeCrestRegistry.RequestIfAbsent(L2InterludeCrestKind.Pledge, clanCrestId);
    }

    internal static void ApplyCrestMaterial(
        PledgeShieldCrestBinding owner,
        GameObject weaponRoot,
        int paperdollItemId,
        int clanCrestId)
    {
        MeshRenderer renderer = weaponRoot.GetComponentInChildren<MeshRenderer>();
        if (renderer == null)
        {
            Debug.LogError(LogPrefix + " pledge_shield mesh has no MeshRenderer itemId=" + paperdollItemId);
            return;
        }

        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        Texture2D crest = clanCrestId > 0
            ? L2InterludeCrestRegistry.GetCachedTexture(L2InterludeCrestKind.Pledge, clanCrestId)
            : null;
        if (clanCrestId > 0 && crest == null)
            return;

        int subMeshCount = renderer.sharedMaterials != null ? renderer.sharedMaterials.Length : 0;
        if (subMeshCount < 2)
            subMeshCount = filter != null && filter.sharedMesh != null ? filter.sharedMesh.subMeshCount : 0;

        Material crestShared = Resources.Load<Material>("Data/SysTextures/LineageWeaponsTex/Materials/" + CrestMaterialStem);
        Material[] applied = renderer.materials;
        if (applied == null || applied.Length == 0)
        {
            Debug.LogError(LogPrefix + " pledge_shield has no materials itemId=" + paperdollItemId);
            return;
        }

        if (applied.Length < 2 && subMeshCount >= 2)
        {
            var expanded = new Material[2];
            expanded[0] = new Material(applied[0]);
            expanded[1] = crestShared != null ? new Material(crestShared) : new Material(applied[0]);
            applied = expanded;
        }

        if (applied.Length < 2)
        {
            Debug.LogError(LogPrefix + " pledge_shield mesh needs two material slots for crest (t02); itemId="
                + paperdollItemId + " subMeshes=" + subMeshCount);
            return;
        }

        if (applied[0] != null && !applied[0].name.EndsWith(" (Instance)", System.StringComparison.Ordinal))
            applied[0] = new Material(applied[0]);

        Material crestMat = crestShared != null ? new Material(crestShared) : new Material(applied[0]);
        if (crest != null)
        {
            if (crestMat.HasProperty("_BaseMap"))
                crestMat.SetTexture("_BaseMap", crest);
            if (crestMat.HasProperty("_MainTex"))
                crestMat.SetTexture("_MainTex", crest);
        }

        Material previous = applied.Length > 1 ? applied[1] : null;
        applied[1] = crestMat;
        renderer.materials = applied;
        owner?.TakeOwnedCrestMaterial(crestMat);

        if (previous != null && previous != crestMat && previous.name.EndsWith(" (Instance)", System.StringComparison.Ordinal))
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
                Object.DestroyImmediate(previous);
            else
#endif
                Object.Destroy(previous);
        }
    }
}