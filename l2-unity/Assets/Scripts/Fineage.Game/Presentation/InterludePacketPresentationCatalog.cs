using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Loads <c>interlude_packet_presentations.json</c> and resolves Mobius packet ids to shared presentation pipelines.
/// Fails loud: a missing file, unparsable JSON, a null row, a non-positive or repeated id, or an unknown presentation
/// throws naming the path and the id; the catalog counts as loaded only after the whole file validated.
/// MagicSkillUse ids are read only by <see cref="MagicSkillPresentation.Classify"/>, which stores the result in the DTO.
/// </summary>
public static class InterludePacketPresentationCatalog
{
    public const string RelativePath = "Data/Meta/interlude_packet_presentations.json";

    static bool _loaded;
    static readonly Dictionary<int, InterludePresentationKind> MagicBySkillId = new();
    static readonly Dictionary<int, InterludePresentationKind> SocialByActionId = new();

    public static void EnsureLoaded()
    {
        if (_loaded)
            return;

        string path = Path.Combine(Application.streamingAssetsPath, RelativePath);
        if (!File.Exists(path))
            throw new InvalidOperationException("[PacketPresentation] missing catalog " + path);

        RootDto root;
        try
        {
            root = JsonUtility.FromJson<RootDto>(File.ReadAllText(path));
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("[PacketPresentation] cannot parse " + path + ": " + ex.Message, ex);
        }

        if (root == null || root.magicSkillUse == null || root.socialAction == null)
            throw new InvalidOperationException("[PacketPresentation] " + path + " has no magicSkillUse or socialAction array");

        var magic = new Dictionary<int, InterludePresentationKind>();
        for (int i = 0; i < root.magicSkillUse.Length; i++)
        {
            MagicRowDto row = root.magicSkillUse[i];
            if (row == null)
                throw new InvalidOperationException("[PacketPresentation] " + path + ": magicSkillUse row #" + i + " is null");
            Add(magic, path, "MagicSkillUse skillId", row.skillId, row.presentation);
        }

        var social = new Dictionary<int, InterludePresentationKind>();
        for (int i = 0; i < root.socialAction.Length; i++)
        {
            SocialRowDto row = root.socialAction[i];
            if (row == null)
                throw new InvalidOperationException("[PacketPresentation] " + path + ": socialAction row #" + i + " is null");
            Add(social, path, "SocialAction actionId", row.actionId, row.presentation);
        }

        MagicBySkillId.Clear();
        SocialByActionId.Clear();
        foreach (var pair in magic)
            MagicBySkillId.Add(pair.Key, pair.Value);
        foreach (var pair in social)
            SocialByActionId.Add(pair.Key, pair.Value);
        _loaded = true;
    }

    static void Add(Dictionary<int, InterludePresentationKind> into, string path, string label, int id, string presentation)
    {
        if (id <= 0)
            throw new InvalidOperationException("[PacketPresentation] " + path + ": " + label + "=" + id + " (ids are positive)");
        if (!TryParseKind(presentation, out InterludePresentationKind kind))
            throw new InvalidOperationException(
                "[PacketPresentation] " + path + ": " + label + "=" + id + " has unknown presentation=\"" + presentation + "\"");
        if (into.ContainsKey(id))
            throw new InvalidOperationException("[PacketPresentation] " + path + ": " + label + "=" + id + " is listed twice");
        into.Add(id, kind);
    }

    public static bool TryResolveMagicSkillUse(int skillId, out InterludePresentationKind kind)
    {
        EnsureLoaded();
        if (MagicBySkillId.TryGetValue(skillId, out kind))
            return true;
        kind = InterludePresentationKind.None;
        return false;
    }

    public static bool TryResolveSocialAction(int actionId, out InterludePresentationKind kind)
    {
        EnsureLoaded();
        if (SocialByActionId.TryGetValue(actionId, out kind))
            return true;
        kind = InterludePresentationKind.None;
        return false;
    }

    static bool TryParseKind(string raw, out InterludePresentationKind kind)
    {
        kind = InterludePresentationKind.None;
        if (string.IsNullOrEmpty(raw))
            return false;
        if (!Enum.TryParse(raw, ignoreCase: true, out kind) || !Enum.IsDefined(typeof(InterludePresentationKind), kind))
        {
            kind = InterludePresentationKind.None;
            return false;
        }
        return kind != InterludePresentationKind.None;
    }

    [Serializable]
    sealed class RootDto
    {
        public MagicRowDto[] magicSkillUse;
        public SocialRowDto[] socialAction;
    }

    [Serializable]
    sealed class MagicRowDto
    {
        public int skillId;
        public string presentation;
        public string mobiusSource;
    }

    [Serializable]
    sealed class SocialRowDto
    {
        public int actionId;
        public string presentation;
        public string mobiusSource;
    }
}
