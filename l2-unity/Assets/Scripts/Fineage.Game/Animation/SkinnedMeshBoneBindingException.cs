using System;

/// <summary>
/// Gear SMR bone could not be resolved onto the animated body skeleton.
/// </summary>
public sealed class SkinnedMeshBoneBindingException : Exception
{
    public string RaceContext { get; }
    public string MeshName { get; }
    public string SmrName { get; }
    public string BoneName { get; }
    public string ParentBoneName { get; }
    public string SourcePath { get; }

    public SkinnedMeshBoneBindingException(
        string raceContext,
        string meshName,
        string smrName,
        string boneName,
        string parentBoneName,
        string sourcePath,
        string message)
        : base(message)
    {
        RaceContext = raceContext;
        MeshName = meshName;
        SmrName = smrName;
        BoneName = boneName;
        ParentBoneName = parentBoneName;
        SourcePath = sourcePath;
    }
}