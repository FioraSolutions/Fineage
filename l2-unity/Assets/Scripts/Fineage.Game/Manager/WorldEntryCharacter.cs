/// <summary>Char-select Start payload for deferred network world entry.</summary>
public readonly struct WorldEntryCharacter
{
    public WorldEntryCharacter(int id, string name, int slot)
    {
        Id = id;
        Name = name ?? string.Empty;
        Slot = slot;
    }

    public int Id { get; }
    public string Name { get; }
    public int Slot { get; }
}