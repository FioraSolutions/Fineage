using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public partial class LogongrpTable
{
    /// <summary>Relative to <see cref="Application.streamingAssetsPath"/>; Linux player builds are case-sensitive.</summary>
    public const string RelativePath = "Data/Meta/logongrp.txt";

    public void Initialize() {
        Readgrps();
    }

    private void Readgrps() {
        LogonGrps = new List<Logongrp>();
        string dataPath = Path.Combine(Application.streamingAssetsPath, RelativePath);
        if (!File.Exists(dataPath)) {
            Debug.LogError("[LogongrpTable] missing lobby pawn table at StreamingAssets/"
                + RelativePath + " (full path: " + dataPath + ")");
            return;
        }

        using (StreamReader reader = new StreamReader(dataPath)) {
            string line;
            while ((line = reader.ReadLine()) != null) {
                Logongrp logongrp = new Logongrp();
                
                string[] keyvals = line.Split('\t');

                for (int i = 0; i < keyvals.Length; i++) {
                    if (!keyvals[i].Contains("=")) {
                        continue;
                    }

                    string[] keyval = keyvals[i].Split("=");
                    string key = keyval[0];
                    string value = keyval[1];

                    switch (key) {
                        case "raceId":
                            logongrp.RaceId = value.Length > 0 ? 
                                (CharacterRaceAnimation) Enum.Parse(typeof(CharacterRaceAnimation), value) : 
                                CharacterRaceAnimation.FFighter;
                            break;
                        case "x":
                            logongrp.X = int.Parse(value);
                            break;
                        case "y":
                            logongrp.Y = int.Parse(value);
                            break;
                        case "z":
                            logongrp.Z = int.Parse(value);
                            break;
                        case "yaw":
                            logongrp.Yaw = int.Parse(value);
                            break;
                    }

                }

                logongrp.X = NumberUtils.FromIntToFLoat((int) logongrp.X);
                logongrp.Y = NumberUtils.FromIntToFLoat((int) logongrp.Y);
                logongrp.Z = NumberUtils.FromIntToFLoat((int) logongrp.Z);
                logongrp.Yaw = NumberUtils.FromIntToFLoat((int) logongrp.Yaw);

                LogonGrps.Add(logongrp);
            }

            // Debug.Log($"Successfully imported {LogonGrps.Count} logongrp(s)");
        }
    }
}
