/// <summary>EditMode: bind NPC meta tables without touching <see cref="NpcgrpTable.Instance"/> (bootstrap error log).</summary>
public static class EditModeNpcMetaTablesBootstrap
{
    public readonly struct SavedBindings
    {
        public readonly NpcgrpTable NpcGrps;
        public readonly NpcDecoEffectsTable NpcDecoEffects;
        public readonly NpcNameTable NpcNames;

        public SavedBindings(NpcgrpTable npcGrps, NpcDecoEffectsTable npcDecoEffects, NpcNameTable npcNames)
        {
            NpcGrps = npcGrps;
            NpcDecoEffects = npcDecoEffects;
            NpcNames = npcNames;
        }
    }

    public static SavedBindings CaptureBindings() =>
        new SavedBindings(
            TablePacketServices.EditorNpcGrpsBinding,
            TablePacketServices.EditorNpcDecoEffectsBinding,
            TablePacketServices.EditorNpcNamesBinding);

    public static void RestoreBindings(SavedBindings saved) =>
        TablePacketServices.RestoreNpcMetaBindings(saved.NpcGrps, saved.NpcDecoEffects, saved.NpcNames);

    public static void BindFreshAndInitialize()
    {
        var deco = new NpcDecoEffectsTable();
        var npcGrps = new NpcgrpTable();
        var npcNames = new NpcNameTable();
        TablePacketServices.Bind(npcDecoEffects: deco, npcGrps: npcGrps, npcNames: npcNames);
        deco.Initialize();
        npcGrps.Initialize(deco);
        npcNames.Initialize();
    }
}