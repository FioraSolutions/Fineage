using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Maps weapon-export shield meshes from Weapon_L_Bone frame into Shield_L_Bone frame per body bind
/// (Q_meshOnShield = Q_bind(Weapon_L) * Q_bind(Shield_L)^-1). Catalog: shield-socket-bind.json.
/// </summary>
public static class ShieldSocketMeshFrame
{
    public const string BindCatalogRelativePath = "Data/Meta/Anim/shield-socket-bind.json";

    /// <summary>Bodies with step-2 bind outliers repaired from body mesh onto anim rig (#2844 Part B).</summary>
    public static readonly string[] SuspiciousRepairBodies =
        { "FFighter", "MDwarf", "FDwarf", "FDarkElf", "FOrc" };

    static Dictionary<string, Quaternion> _meshOnShieldByBody;
    static bool _loadAttempted;

    public static bool TryGetMeshLocalRotation(
        CharacterRaceAnimation? playerBody,
        Transform shieldSocket,
        out Quaternion localRotation)
    {
        localRotation = Quaternion.identity;
        string body = BodyKey(playerBody, shieldSocket);
        if (string.IsNullOrEmpty(body))
            return false;

        EnsureLoaded();
        if (_meshOnShieldByBody == null || !_meshOnShieldByBody.TryGetValue(body, out localRotation))
        {
            Debug.LogError(
                "[ShieldSocketMeshFrame] missing mesh-on-shield bind for body=\"" + body
                + "\" in " + BindCatalogRelativePath + "; shield attach uses identity (wrong grip).");
            return false;
        }

        return true;
    }

    public static bool TryGetMeshLocalRotationForBody(string body, out Quaternion localRotation)
    {
        localRotation = Quaternion.identity;
        if (string.IsNullOrEmpty(body))
            return false;
        EnsureLoaded();
        return _meshOnShieldByBody != null && _meshOnShieldByBody.TryGetValue(body, out localRotation);
    }

    public static void ResetCacheForTests() => _loadAttempted = false;

    static string BodyKey(CharacterRaceAnimation? playerBody, Transform shieldSocket)
    {
        if (playerBody.HasValue)
            return playerBody.Value.ToString();

        if (shieldSocket == null)
            return null;

        for (Transform t = shieldSocket; t != null; t = t.parent)
        {
            string n = t.name;
            if (n.EndsWith("_anim_player", StringComparison.OrdinalIgnoreCase)
                || n.EndsWith("_anim_user", StringComparison.OrdinalIgnoreCase)
                || n.EndsWith("_anim", StringComparison.OrdinalIgnoreCase))
            {
                int i = n.IndexOf('_');
                if (i > 0)
                    return n.Substring(0, i);
            }
        }

        return null;
    }

    static void EnsureLoaded()
    {
        if (_loadAttempted)
            return;
        _loadAttempted = true;
        _meshOnShieldByBody = new Dictionary<string, Quaternion>(StringComparer.Ordinal);

        string path = Path.Combine(Application.streamingAssetsPath, BindCatalogRelativePath);
        if (!File.Exists(path))
        {
            Debug.LogError("[ShieldSocketMeshFrame] catalog file missing: " + path);
            return;
        }

        try
        {
            var root = JObject.Parse(File.ReadAllText(path));
            foreach (var prop in root.Properties())
            {
                var q = prop.Value["meshOnShield"];
                if (q == null)
                    continue;
                _meshOnShieldByBody[prop.Name] = new Quaternion(
                    q.Value<float>("x"),
                    q.Value<float>("y"),
                    q.Value<float>("z"),
                    q.Value<float>("w"));
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("[ShieldSocketMeshFrame] failed to parse " + path + ": " + ex.Message);
            _meshOnShieldByBody = null;
        }
    }
}