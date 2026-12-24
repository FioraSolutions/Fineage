using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public partial class NpcNameTable
{
    public IEnumerator InitializeAsync()
    {
        string dataPath = Path.Combine(Application.streamingAssetsPath, "Data/Meta/NpcName_Classic-eu.txt");
        yield return BackgroundTableParseHost.RunSingleFile(
            dataPath,
            ParseText,
            parsed => _npcNames = parsed ?? new Dictionary<int, NpcName>());
    }

    static Dictionary<int, NpcName> ParseText(string text)
    {
        var names = new Dictionary<int, NpcName>();
        if (string.IsNullOrEmpty(text))
            return names;

        using (StringReader reader = new StringReader(text))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                var npcName = new NpcName();
                string[] keyvals = line.Split('\t');

                for (int i = 0; i < keyvals.Length; i++)
                {
                    if (!keyvals[i].Contains("="))
                        continue;

                    string[] keyval = keyvals[i].Split("=");
                    string key = keyval[0];
                    string value = keyval[1];

                    switch (key)
                    {
                        case "id":
                            npcName.Id = int.Parse(value, CultureInfo.InvariantCulture);
                            break;
                        case "name":
                            npcName.Name = DatUtils.CleanupString(value);
                            break;
                        case "nick":
                            npcName.Title = DatUtils.CleanupString(value);
                            break;
                        case "nickcolor":
                            npcName.TitleColor = DatUtils.CleanupString(value);
                            break;
                    }
                }

                names.TryAdd(npcName.Id, npcName);
            }
        }

        return names;
    }
}