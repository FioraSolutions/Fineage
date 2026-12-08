using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Placement of a user pawn on real colliders, the no-gravity rule for users, and the sole-at-root contract of
/// every shipped User/Player rig (the data PawnFeetProfile relies on).
/// </summary>
public sealed class UserGroundingEditModeTests
{
    GameObject _floor;
    GameObject _pawn;

    [TearDown]
    public void TearDown()
    {
        if (_floor != null) Object.DestroyImmediate(_floor);
        if (_pawn != null) Object.DestroyImmediate(_pawn);
        PawnFeetProfile.ResetForTests();
    }

    [Test]
    public void PlaceUserPawn_puts_the_root_on_the_collider_and_not_at_gear_dependent_heights()
    {
        _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        _floor.name = "walk_floor";
        _floor.transform.position = new Vector3(0f, 9.5f, 0f);
        _floor.transform.localScale = new Vector3(20f, 1f, 20f); // top face at y = 10
        Physics.SyncTransforms();

        _pawn = new GameObject("remote");
        var identity = new EntityIdentity { Id = 880001, Name = "Remote" };

        bool grounded = EntitySpawnShared.PlaceUserPawnAtServer(
            _pawn, identity, CharacterRaceAnimation.MDarkElf, new Vector3(2f, 10.7f, 3f), Quaternion.identity);

        Assert.IsTrue(grounded);
        Assert.AreEqual(10.0f, _pawn.transform.position.y, 1e-3f);
        Assert.AreEqual(2f, _pawn.transform.position.x, 1e-4f);
        Assert.AreEqual(3f, _pawn.transform.position.z, 1e-4f);
        Assert.AreEqual(10.0f, identity.Position.y, 1e-3f, "replicated root matches the placed root");
        Assert.AreEqual(10.7f, identity.ServerPosition.y, 1e-4f, "server height is remembered separately");
    }

    [Test]
    public void PlaceUserPawn_without_ground_stays_pending_and_reports_tile_and_coordinates_after_the_tile_load()
    {
        _pawn = new GameObject("remote");
        var identity = new EntityIdentity { Id = 880002, Name = "Nowhere" };
        Vector3 unity = new Vector3(5000f, 5000f, 5000f);

        Assert.IsFalse(EntitySpawnShared.PlaceUserPawnAtServer(
            _pawn, identity, CharacterRaceAnimation.MDarkElf, unity, Quaternion.identity));
        Assert.AreEqual(5000f, _pawn.transform.position.y, 1e-3f, "server height is kept, not invented");

        var user = _pawn.AddComponent<UserEntity>();
        user.Identity = identity;
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("no walkable ground .* id=880002 name='Nowhere' tile="));
        EntitySpawnShared.ReapplyUserGround(user, true);
        // Reported once per object.
        EntitySpawnShared.ReapplyUserGround(user, true);
        EntitySpawnShared.ForgetUserGround(identity.Id);
    }

    [Test]
    public void Users_are_never_simulated_by_gravity()
    {
        _pawn = new GameObject("remote");
        _pawn.AddComponent<CharacterController>();
        var user = _pawn.AddComponent<UserEntity>();
        Assert.IsNull(new GravityData(user).GetControllerToTypeEntity());
    }

    [Test]
    public void Every_user_and_player_rig_has_its_lowest_foot_bone_within_a_sole_of_the_root()
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Resources/Data/Animations" });
        int checkedRigs = 0;
        var bad = new List<string>();
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            string file = System.IO.Path.GetFileNameWithoutExtension(path);
            if (!file.StartsWith("User_") && !file.StartsWith("Player_"))
                continue;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject inst = Object.Instantiate(prefab);
            try
            {
                checkedRigs++;
                if (!PawnPlacement.TryMeasureFootClearance(inst.transform, out float c))
                    bad.Add(file + ": no foot bone");
                else
                {
                    Debug.Log("[feet-clearance] " + file + " " + c.ToString("F3"));
                    if (c < PawnFeetProfile.MinFootBoneClearanceMeters || c > PawnFeetProfile.MaxFootBoneClearanceMeters)
                        bad.Add(file + ": " + c.ToString("F3"));
                }
            }
            finally
            {
                Object.DestroyImmediate(inst);
            }
        }

        Assert.Greater(checkedRigs, 0, "no User_/Player_ rig prefabs found");
        Assert.IsEmpty(bad, "rigs whose pivot is not the sole (add a PawnFeetProfile row): " + string.Join("; ", bad));
    }
}
