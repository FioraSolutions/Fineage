using UnityEngine;

/// <summary>
/// Where the SpAtk clip catalog loads clip assets from. One production implementation
/// (<see cref="ResourcesAnimationClipLoader"/>); the catalog is (re)initialized with it by the table
/// loader through <see cref="SkillAnimationDatabase.InitializeSpAtkCatalog"/>.
/// </summary>
public interface IAnimationClipLoader
{
    /// <summary>The clip at a Resources path without extension, or null when there is none.</summary>
    AnimationClip Load(string resourcesPathWithoutExtension);
}

/// <summary>The production loader: Unity Resources.</summary>
public sealed class ResourcesAnimationClipLoader : IAnimationClipLoader
{
    public AnimationClip Load(string resourcesPathWithoutExtension) =>
        InterludeAnimationClipResolver.LoadExact(resourcesPathWithoutExtension);
}
