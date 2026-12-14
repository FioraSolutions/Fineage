using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class SkillAnimationDatabase
{
    static bool ContainsRaceToken(string raceName, string token) =>
        raceName.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
}
