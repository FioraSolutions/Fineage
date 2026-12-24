using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public sealed partial class MobSkillAnimgrpTable
{
    public IEnumerator InitializeAsync()
    {
        string dataPath = Path.Combine(
            Application.streamingAssetsPath,
            "Data/Meta/MobSkillAnimgrp_Interlude.txt");
        yield return BackgroundTableParseHost.RunSingleFile(
            dataPath,
            ParseText,
            ApplyParsedSequences);
    }

    void ApplyParsedSequences(Dictionary<long, string> parsed)
    {
        _sequences.Clear();
        if (parsed == null)
            return;
        foreach (KeyValuePair<long, string> pair in parsed)
            _sequences[pair.Key] = pair.Value;
    }

    static Dictionary<long, string> ParseText(string text)
    {
        var sequences = new Dictionary<long, string>();
        if (string.IsNullOrEmpty(text))
            return sequences;

        using (StringReader reader = new StringReader(text))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                int npcId = 0;
                int skillId = 0;
                string sequence = null;
                string[] fields = line.Split('\t');

                for (int i = 0; i < fields.Length; i++)
                {
                    int separator = fields[i].IndexOf('=');
                    if (separator <= 0)
                        continue;

                    string key = fields[i].Substring(0, separator);
                    string value = fields[i].Substring(separator + 1);
                    switch (key)
                    {
                        case "npc_id":
                            int.TryParse(
                                value,
                                NumberStyles.Integer,
                                CultureInfo.InvariantCulture,
                                out npcId);
                            break;
                        case "skill_id":
                            int.TryParse(
                                value,
                                NumberStyles.Integer,
                                CultureInfo.InvariantCulture,
                                out skillId);
                            break;
                        case "seq_name":
                            sequence = DatUtils.CleanupString(value);
                            break;
                    }
                }

                if (npcId > 0 && skillId > 0 && !string.IsNullOrEmpty(sequence))
                    sequences[((long)(uint)npcId << 32) | (uint)skillId] = sequence;
            }
        }

        return sequences;
    }
}