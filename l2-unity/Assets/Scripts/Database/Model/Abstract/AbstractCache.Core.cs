using System.Collections.Generic;
using UnityEngine;

public abstract partial class AbstractCache : AbstractGetCache
{
    protected GameObject[] LoadAllArmorModels(List<string> allModels)
    {
        return LoadAllArmorResources(allModels, LoadArmorModel);
    }
}
