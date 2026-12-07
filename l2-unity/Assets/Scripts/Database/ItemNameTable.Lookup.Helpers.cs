using NUnit.Framework.Interfaces;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public partial class ItemNameTable
{
    private static ItemSets CreateItems(int[] sets1, string description)
    {
        if(sets1 != null && sets1.Length > 0)
        {
            return new ItemSets(sets1, description);
        }
        return null;
    }

    private static int[] GetSetsIds(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {

            string[] stringArray = text.Split(',');

            return stringArray
                .Select(s => int.TryParse(s.Trim(), out int number) ? number : 0)
                .Where(id => id > 0)
                .ToArray();
        }
        else
        {
            return null;
        }

    }
}
