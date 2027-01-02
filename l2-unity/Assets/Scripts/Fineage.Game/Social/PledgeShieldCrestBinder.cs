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

        MeshRenderer renderer = weaponRoot.GetComponentInChildren<MeshRenderer>();
        if (renderer == null)
        {
            Debug.LogError(LogPrefix + " pledge_shield mesh has no MeshRenderer itemId=" + paperdollItemId);
            return;
        }

        Texture2D crest = clanCrestId > 0
            ? L2InterludeCrestRegistry.GetTexture(L2InterludeCrestKind.Pledge, clanCrestId)
            : null;
        if (clanCrestId > 0 && crest == null)
        {
            L2InterludeCrestRegistry.EnsureRequested(clanCrestId, 0);
            return;
        }

        int subMeshCount = renderer.sharedMaterials != null ? renderer.sharedMaterials.Length : 0;
        if (subMeshCount < 2)
        {
            subMeshCount = renderer.sharedMesh != null ? renderer.sharedMesh.subMeshCount : 0;
        }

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

        if (applied[0] != null && applied[0].name.EndsWith(" (Instance)", System.StringComparison.Ordinal) == false)
            applied[0] = new Material(applied[0]);
        Material crestMat = crestShared != null ? new Material(crestShared) : new Material(applied[0]);
        if (crest != null)
        {
            if (crestMat.HasProperty("_BaseMap"))
                crestMat.SetTexture("_BaseMap", crest);
            if (crestMat.HasProperty("_MainTex"))
                crestMat.SetTexture("_MainTex", crest);
        }

        applied[1] = crestMat;
        renderer.materials = applied;
    }
}