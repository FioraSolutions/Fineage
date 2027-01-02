using Fineage.Net.Contract;
using NUnit.Framework;

/// <summary>#2758 CL-4a: wire registry hooks and session teardown (EditMode).</summary>
public sealed class ZoneWireEntityRegistry2758EditModeTests
{
    [TearDown]
    public void TearDown()
    {
        ZoneWireEntityRegistry.Clear();
    }

    [Test]
    public void ActiveWorldTeardown_clears_registry_so_lower_generation_is_accepted()
    {
        const int objectId = unchecked((int)0x0001_0000_00AA);
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 50);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        ActiveWorldClientTeardown.Run("editmode-test");
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 3);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        Assert.IsTrue(ZoneWireEntityRegistry.TryGetCurrentHandle(objectId, out WireEntityHandle handle));
        Assert.AreEqual(3u, handle.WireGeneration);
        Assert.AreEqual(1, handle.LocalInstance);
        Assert.IsTrue(ZoneWireEntityRegistry.IsCurrentWireGeneration(objectId, 3));
    }

    [Test]
    public void EntitySpawn_decoder_round_trip_presence_without_bind_leaves_local_instance_zero()
    {
        var spawn = new EntitySpawnMsg
        {
            EntityValue = 42,
            EntityGeneration = 7,
            Kind = EntityKindNet.Npc,
            TemplateId = 1,
            MaxHp = 50,
        };
        byte[] wire = NetCodec.EncodeEntitySpawn(spawn);
        EntitySpawnMsg decoded = NetCodec.DecodeEntitySpawn(wire);

        ZoneWireEntityRegistry.NoteWirePresence((int)decoded.EntityValue, decoded.EntityGeneration);
        Assert.IsTrue(ZoneWireEntityRegistry.TryGetCurrentHandle(42, out WireEntityHandle beforeBind));
        Assert.AreEqual(0, beforeBind.LocalInstance);

        ZoneWireEntityRegistry.NoteLocalInstanceBound(42);
        Assert.IsTrue(ZoneWireEntityRegistry.TryGetCurrentHandle(42, out WireEntityHandle afterBind));
        Assert.AreEqual(1, afterBind.LocalInstance);
    }
}