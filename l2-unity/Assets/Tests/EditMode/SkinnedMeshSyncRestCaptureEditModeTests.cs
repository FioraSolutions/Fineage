using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2351 — Orc anim prefabs with <see cref="SkinnedMeshSync"/> must capture rest via Interlude spawn before <see cref="SkinnedMeshSync.SyncMesh"/>.
/// </summary>
public sealed class SkinnedMeshSyncRestCaptureEditModeTests
{
    [TestCase(CharacterRaceAnimation.MOrc, EntityType.User, "MOrc_anim_user")]
    [TestCase(CharacterRaceAnimation.MOrc, EntityType.Player, "MOrc_anim_player")]
    [TestCase(CharacterRaceAnimation.FOrc, EntityType.User, "FOrc_anim_user")]
    [TestCase(CharacterRaceAnimation.FOrc, EntityType.Player, "FOrc_anim_player")]
    [TestCase(CharacterRaceAnimation.MShaman, EntityType.User, "MShaman_anim_user")]
    [TestCase(CharacterRaceAnimation.MShaman, EntityType.Player, "MShaman_anim_player")]
    [TestCase(CharacterRaceAnimation.FShaman, EntityType.User, "FShaman_anim_user")]
    [TestCase(CharacterRaceAnimation.FShaman, EntityType.Player, "FShaman_anim_player")]
    public void Interlude_container_captures_rest_before_sync_mesh(
        CharacterRaceAnimation race,
        EntityType entityType,
        string nestedAnimPrefabName)
    {
        GameObject entity = BuildCharacterBaseInterludeLikeProduction(race, entityType);
        Assert.IsNotNull(entity, "spawn failed race=" + race + " type=" + entityType);

        SkinnedMeshSync sync = entity.GetComponentInChildren<SkinnedMeshSync>(true);
        Assert.IsNotNull(
            sync,
            "nested anim prefab " + nestedAnimPrefabName + " must include SkinnedMeshSync");
        Assert.AreEqual(nestedAnimPrefabName, sync.gameObject.name);
        Assert.IsTrue(sync.IsAnimRestPoseCaptured, "factory must capture before any SyncMesh");

        Assert.That(() => sync.CaptureAnimRestPose(), Throws.InstanceOf<System.Exception>());
        Assert.DoesNotThrow(() => sync.SyncMesh());

        Object.DestroyImmediate(entity);
    }

    /// <summary>Same steps as <c>CharacterBuilder.BuildCharacterBaseInterlude</c> (Helpers.cs).</summary>
    static GameObject BuildCharacterBaseInterludeLikeProduction(
        CharacterRaceAnimation raceId,
        EntityType entityType)
    {
        string containerPath = ContainerResourcesPath(raceId, entityType);
        GameObject prototype = Resources.Load<GameObject>(containerPath);
        if (prototype == null)
            return null;

        GameObject entity = Object.Instantiate(prototype);
        SkinnedMeshSync.EnsureAnimRestPoseCaptured(entity);
        return entity;
    }

    static string ContainerResourcesPath(CharacterRaceAnimation race, EntityType entityType)
    {
        CharacterRace family = CharacterRaceParser.ParseRace(race);
        string prefix = entityType == EntityType.User ? "User_" : "Player_";
        return "Data/Animations/" + family + "/" + race + "/" + prefix + race;
    }
}