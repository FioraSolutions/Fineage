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

        var magic = new Dictionary<int, InterludePresentationKind>();
        var social = new Dictionary<int, InterludePresentationKind>();
        Parse(File.ReadAllText(path), path, magic, social);

        MagicBySkillId.Clear();
        SocialByActionId.Clear();
        foreach (var pair in magic)
            MagicBySkillId.Add(pair.Key, pair.Value);
        foreach (var pair in social)
            SocialByActionId.Add(pair.Key, pair.Value);
        _loaded = true;
    }

    /// <summary>
    /// Parses and validates a whole presentation catalog document into <paramref name="magic"/> and <paramref name="social"/>;
    /// the one parser the loader uses. Throws <see cref="InvalidOperationException"/> naming <paramref name="sourcePath"/>
    /// and the row/id for unparsable JSON, missing arrays, null rows, non-positive or repeated ids, and a presentation that
    /// is not the exact enum name (numeric strings included).
    /// </summary>
    public static void Parse(
        string json,
        string sourcePath,
        Dictionary<int, InterludePresentationKind> magic,
        Dictionary<int, InterludePresentationKind> social)
    {
        RootDto root;
        try
        {
            root = JsonUtility.FromJson<RootDto>(json);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("[PacketPresentation] cannot parse " + sourcePath + ": " + ex.Message, ex);
        }

        if (root == null || root.magicSkillUse == null || root.socialAction == null)
            throw new InvalidOperationException("[PacketPresentation] " + sourcePath + " has no magicSkillUse or socialAction array");

        magic.Clear();
        social.Clear();
        for (int i = 0; i < root.magicSkillUse.Length; i++)
        {
            MagicRowDto row = root.magicSkillUse[i];
            if (row == null)
                throw new InvalidOperationException("[PacketPresentation] " + sourcePath + ": magicSkillUse row #" + i + " is null");
            Add(magic, sourcePath, "MagicSkillUse skillId", row.skillId, row.presentation);
        }

        for (int i = 0; i < root.socialAction.Length; i++)
        {
            SocialRowDto row = root.socialAction[i];
            if (row == null)
                throw new InvalidOperationException("[PacketPresentation] " + sourcePath + ": socialAction row #" + i + " is null");
            Add(social, sourcePath, "SocialAction actionId", row.actionId, row.presentation);
        }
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
        if (!ExactEnumName.TryParse(raw, out kind))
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
