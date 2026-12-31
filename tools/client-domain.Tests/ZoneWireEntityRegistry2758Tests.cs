using Fineage.Net.Contract;
using Xunit;

namespace Fineage.Client.Domain.Tests;

/// <summary>#2758 CL-4a: wire generation registry (distinct from animation <see cref="EntityHandle"/>).</summary>
[Collection(nameof(ZoneWireRegistry2758Collection))]
public sealed class ZoneWireEntityRegistry2758Tests
{
    public ZoneWireEntityRegistry2758Tests()
    {
        ZoneWireEntityRegistry.Clear();
    }

    [Fact]
    public void DecodeEntitySpawn_then_presence_and_bind_same_wire_gen_new_local_instance()
    {
        const int objectId = unchecked((int)0x0001_0000_002A);
        const uint wireGen = 12u;

        var spawn = new EntitySpawnMsg
        {
            EntityValue = (ulong)objectId,
            EntityGeneration = wireGen,
            Kind = EntityKindNet.Npc,
            TemplateId = 20001,
            Name = "Gremlin",
            MaxHp = 100,
            CurHpPresent = true,
            CurHp = 100,
        };

        byte[] wire = NetCodec.EncodeEntitySpawn(spawn);
        EntitySpawnMsg decoded = NetCodec.DecodeEntitySpawn(wire);
        Assert.Equal(wireGen, decoded.EntityGeneration);

        ZoneWireEntityRegistry.NoteWirePresence((int)decoded.EntityValue, decoded.EntityGeneration);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        Assert.True(ZoneWireEntityRegistry.TryGetCurrentHandle(objectId, out WireEntityHandle first));
        Assert.Equal(wireGen, first.WireGeneration);
        Assert.Equal((ushort)1, first.LocalInstance);

        // Leave view: despawn ends occupancy; wire generation row stays for Classify(Despawned).
        ZoneWireEntityRegistry.NoteWireDespawn(objectId, wireGen);

        // Re-enter view with the same server generation; new local bind.
        ZoneWireEntityRegistry.NoteWirePresence(objectId, wireGen);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        Assert.True(ZoneWireEntityRegistry.TryGetCurrentHandle(objectId, out WireEntityHandle second));
        Assert.Equal(wireGen, second.WireGeneration);
        Assert.Equal((ushort)2, second.LocalInstance);
        Assert.True(ZoneWireEntityRegistry.IsCurrent(second));
        Assert.False(ZoneWireEntityRegistry.IsCurrent(first));
    }

    [Fact]
    public void Clear_after_session_reset_accepts_lower_wire_generation()
    {
        const int objectId = 77;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 9);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        ZoneWireEntityRegistry.Clear();

        ZoneWireEntityRegistry.NoteWirePresence(objectId, 2);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        Assert.True(ZoneWireEntityRegistry.TryGetCurrentHandle(objectId, out WireEntityHandle handle));
        Assert.Equal(2u, handle.WireGeneration);
        Assert.True(ZoneWireEntityRegistry.IsCurrentWireGeneration(objectId, 2));
        Assert.False(ZoneWireEntityRegistry.IsCurrentWireGeneration(objectId, 9));
    }

    [Fact]
    public void NoteWirePresence_does_not_increment_wire_generation_locally()
    {
        const int objectId = 5;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 4);
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 4);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        Assert.True(ZoneWireEntityRegistry.TryGetCurrentHandle(objectId, out WireEntityHandle handle));
        Assert.Equal(4u, handle.WireGeneration);
        Assert.Equal((ushort)2, handle.LocalInstance);
    }

    [Fact]
    public void Server_bumps_wire_generation_resets_local_instance()
    {
        const int objectId = 11;
        ZoneWireEntityRegistry.NoteWirePresence(objectId, 3);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);
        Assert.True(ZoneWireEntityRegistry.TryGetCurrentHandle(objectId, out WireEntityHandle old));
        Assert.Equal((ushort)1, old.LocalInstance);

        ZoneWireEntityRegistry.NoteWirePresence(objectId, 4);
        ZoneWireEntityRegistry.NoteLocalInstanceBound(objectId);

        Assert.True(ZoneWireEntityRegistry.TryGetCurrentHandle(objectId, out WireEntityHandle neu));
        Assert.Equal(4u, neu.WireGeneration);
        Assert.Equal((ushort)1, neu.LocalInstance);
        Assert.False(ZoneWireEntityRegistry.IsCurrent(old));
        Assert.True(ZoneWireEntityRegistry.IsCurrent(neu));
    }
}