using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#3118 — NPC/summon grounding authority, multi-deck, delayed terrain, flying exemption.</summary>
public sealed class SummonMoveToPawnGrounding3118EditModeTests
{
    readonly System.Collections.Generic.List<GameObject> _created =
        new System.Collections.Generic.List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        PawnFeetProfile.ResetForTests();
        for (int i = _created.Count - 1; i >= 0; i--)
        {
            if (_created[i] != null)
                Object.DestroyImmediate(_created[i]);
        }

        _created.Clear();
        PawnGroundingAuthority.ForgetMismatchLog(880_311_800);
        PawnGroundingAuthority.ForgetMismatchLog(880_311_801);
        PawnGroundingAuthority.ForgetMismatchLog(880_311_802);
        PawnGroundingAuthority.ForgetMismatchLog(880_311_803);
        PawnGroundingAuthority.ForgetMismatchLog(880_311_804);
    }

    GameObject Track(GameObject go)
    {
        if (go != null)
            _created.Add(go);
        return go;
    }

    GameObject WalkSlab(string name, Vector3 center, Vector3 scale)
    {
        int layer = LayerMask.NameToLayer("Terrain");
        if (layer < 0)
            layer = 0;
        GameObject slab = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
        slab.name = name;
        slab.layer = layer;
        slab.transform.position = center;
        slab.transform.localScale = scale;
        return slab;
    }

    MonsterEntity NewSummon(float rootY)
    {
        GameObject go = Track(new GameObject("summon"));
        var identity = new EntityIdentity
        {
            Id = 880_311_800 + _created.Count,
            NpcId = 12077,
            Name = "TestPet"
        };
        identity.EntityType = EntityType.Monster;
        identity.SetServerPosition(new Vector3(0f, rootY, 0f));
        identity.NoteLastValidGroundY(rootY);
        var entity = go.AddComponent<MonsterEntity>();
        entity.Identity = identity;
        go.transform.position = new Vector3(0f, rootY, 0f);
        go.AddComponent<CharacterController>();
        return entity;
    }

    [Test]
    public void MoveToPawn_snap_replicates_grounded_Y_into_server_authority()
    {
        WalkSlab("deck", new Vector3(0f, 9.5f, 0f), new Vector3(20f, 1f, 20f));
        Physics.SyncTransforms();
        float deckTop = 10f;
        MonsterEntity summon = NewSummon(deckTop);
        Vector3 badWire = new Vector3(0f, 7.5f, 0f);

        L2PawnRange.TrySnapUserToPacket(summon, badWire, "MoveToPawn origin");

        Assert.AreEqual(deckTop, summon.transform.position.y, 1e-3f);
        Assert.AreEqual(deckTop, summon.Identity.ServerPosition.y, 1e-3f,
            "server authority must carry grounded Y, not wire Y");
    }

    [Test]
    public void NpcSpawnGrounding_server_authority_matches_grounded_root_after_resnap()
    {
        WalkSlab("deck", new Vector3(0f, 9.5f, 0f), new Vector3(20f, 1f, 20f));
        Physics.SyncTransforms();
        MonsterEntity summon = NewSummon(4f);
        summon.Identity.SetServerPosition(new Vector3(0f, 4f, 0f));
        summon.transform.position = new Vector3(0f, 4f, 0f);

        summon.Identity.EntityType = EntityType.Monster;
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            @"\[PawnGrounding\] wire Y diverged from walk mesh \(>4\.2 m\) objectId=880311802"));
        EntitySpawnShared.ReapplyGroundAfterActivate(summon.gameObject, summon.Identity);
        bool ok = Mathf.Abs(summon.transform.position.y - 10f) < 0.05f;
        Assert.IsTrue(ok);
        Assert.AreEqual(10f, summon.transform.position.y, 1e-3f);
        Assert.AreEqual(10f, summon.Identity.ServerPosition.y, 1e-3f);
    }

    [UnityTest]
    public IEnumerator Deferred_ground_keeps_last_valid_height_then_snaps_when_mesh_arrives()
    {
        MonsterEntity summon = NewSummon(10f);
        summon.transform.position = new Vector3(0f, 10f, 0f);
        Vector3 badWire = new Vector3(0f, 1f, 0f);

        PawnGroundingAuthority.GroundResolveResult before =
            PawnGroundingAuthority.ResolveWalkRoot(
                summon.Identity, badWire, summon.transform.position.y, summon);
        Assert.AreEqual(10f, before.Root.y, 1e-3f, "keep last valid height without mesh");

        WalkSlab("late_deck", new Vector3(0f, 12.5f, 0f), new Vector3(20f, 1f, 20f));
        Physics.SyncTransforms();
        yield return null;

        summon.Identity.EntityType = EntityType.Monster;
        EntitySpawnShared.ReapplyGroundAfterActivate(summon.gameObject, summon.Identity);
        Assert.AreEqual(13f, summon.transform.position.y, 1e-3f);
        Assert.AreEqual(13f, summon.Identity.ServerPosition.y, 1e-3f);
    }

    [Test]
    public void Two_floors_pawn_stays_on_its_own_floor_when_wire_targets_other_deck()
    {
        WalkSlab("lower", new Vector3(0f, 4.5f, 0f), new Vector3(20f, 1f, 20f));
        WalkSlab("upper", new Vector3(0f, 14.5f, 0f), new Vector3(12f, 1f, 12f));
        Physics.SyncTransforms();

        MonsterEntity summon = NewSummon(15f);
        summon.transform.position = new Vector3(0f, 15f, 0f);

        Vector3 wireOnLower = new Vector3(0f, 5f, 0f);
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            @"\[PawnGrounding\] wire Y diverged from walk mesh \(>4\.2 m\) objectId=8803118\d+"));
        PawnGroundingAuthority.TryApplyPacketGrounding(summon, wireOnLower, out Vector3 grounded);
        PawnGroundingAuthority.TryApplyPacketGrounding(summon, wireOnLower, out _);
        Assert.AreEqual(15f, grounded.y, 1e-3f);
        Assert.AreEqual(15f, summon.Identity.ServerPosition.y, 1e-3f);
    }

    [Test]
    public void Flying_creature_is_not_pulled_to_walk_mesh()
    {
        WalkSlab("deck", new Vector3(0f, 9.5f, 0f), new Vector3(20f, 1f, 20f));
        Physics.SyncTransforms();

        MonsterEntity summon = NewSummon(25f);
        summon.BodyType = EntityBodyType.Flying;
        summon.Identity.ServerReportsFlying = true;

        Vector3 wire = new Vector3(0f, 25f, 0f);
        PawnGroundingAuthority.TryApplyPacketGrounding(summon, wire, out _);
        Vector3 afterStep = PawnGroundingAuthority.KeepOnWalkGround(summon, wire);
        Assert.AreEqual(25f, afterStep.y, 1e-3f);
        Assert.AreEqual(25f, summon.Identity.ServerPosition.y, 1e-3f);
    }

    [Test]
    public void GravityNpc_surfaces_underground_summon_while_cc_disabled_for_charinfo_move()
    {
        WalkSlab("deck", new Vector3(0f, 9.5f, 0f), new Vector3(20f, 1f, 20f));
        Physics.SyncTransforms();
        float deckTop = 10f;
        MonsterEntity summon = NewSummon(deckTop);
        CharacterController cc = summon.GetComponent<CharacterController>();
        Assert.IsNotNull(cc);
        cc.enabled = false;

        summon.transform.position = new Vector3(0.5f, deckTop - 3f, 0.5f);
        summon.Identity.SetServerPosition(new Vector3(0.5f, deckTop - 3f, 0.5f));

        GameObject gravityGo = Track(new GameObject("GravityNpc"));
        GravityNpc gravity = gravityGo.AddComponent<GravityNpc>();
        gravity.AddGravity(summon.Identity.Id, new GravityData(summon));

        gravity.StepGravity();
        Assert.AreEqual(deckTop, summon.transform.position.y, 0.06f,
            "idle floor settle must run without an enabled CharacterController");
    }

    [Test]
    public void Attack_order_snap_keeps_summon_on_deck_not_wire_Z()
    {
        WalkSlab("deck", new Vector3(0f, 9.5f, 0f), new Vector3(20f, 1f, 20f));
        Physics.SyncTransforms();
        float deckTop = 10f;
        MonsterEntity summon = NewSummon(deckTop);
        Vector3 badAttackOrigin = new Vector3(0.2f, 2f, 0.3f);

        L2PawnRange.TrySnapUserToPacket(summon, badAttackOrigin, "Attack pos");
        Assert.AreEqual(deckTop, summon.transform.position.y, 0.05f);
        Assert.AreEqual(deckTop, summon.Identity.ServerPosition.y, 0.05f);

        CharacterController cc = summon.GetComponent<CharacterController>();
        cc.enabled = false;
        summon.transform.position = new Vector3(0.2f, deckTop - 2.5f, 0.3f);

        GameObject gravityGo = Track(new GameObject("GravityNpc"));
        GravityNpc gravity = gravityGo.AddComponent<GravityNpc>();
        gravity.AddGravity(summon.Identity.Id, new GravityData(summon) { ArmFrames = 0 });
        gravity.StepGravity();
        Assert.AreEqual(deckTop, summon.transform.position.y, 0.06f);
    }

    [Test]
    public void Repeated_MoveToPawn_snaps_do_not_sink_summon()
    {
        WalkSlab("deck", new Vector3(0f, 9.5f, 0f), new Vector3(20f, 1f, 20f));
        Physics.SyncTransforms();
        MonsterEntity summon = NewSummon(10f);

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            @"\[PawnGrounding\] wire Y diverged from walk mesh \(>4\.2 m\)"));
        for (int i = 0; i < 6; i++)
        {
            Vector3 badWire = new Vector3(i * 0.3f, 3f, i * 0.2f);
            L2PawnRange.TrySnapUserToPacket(summon, badWire, "MoveToPawn origin");
            Vector3 stepped = summon.transform.position;
            stepped.x += 0.2f;
            stepped = PawnGroundingAuthority.KeepOnWalkGround(summon, stepped);
            summon.transform.position = stepped;
        }

        Assert.AreEqual(10f, summon.transform.position.y, 0.05f);
        Assert.AreEqual(10f, summon.Identity.ServerPosition.y, 0.05f);
    }
}