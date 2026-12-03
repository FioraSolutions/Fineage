using System.Collections.Generic;

/// <summary>
/// Interlude <c>PartyWnd.uc GetClassIconName(ClassID)</c> — the archetype icon drawn in a party row's
/// <c>ClassIcon</c> control. The client resolves it from the Interlude class tree, exactly like the game
/// server resolves <c>ClassType2</c> and <c>ClassLevel</c> (Mobius <c>PlayerClass</c> / <c>ClassId</c>):
///
/// <list type="bullet">
/// <item>a starting class with no profession yet draws <c>party_styleicon1_1</c> (fighter) or
/// <c>party_styleicon1_2</c> (mystic) — the only two base faces the UTX ships;</item>
/// <item>a third profession (level 3) draws <c>party_styleiconN_3</c>;</item>
/// <item>everything else draws the family icon <c>party_styleiconN</c>.</item>
/// </list>
///
/// The families are the eight Interlude class archetypes: warrior, rogue, knight, enchanter, wizard,
/// healer, summoner (and the unclassified base). Class ids 88+ exist only at third profession, so they are
/// listed explicitly instead of being derived from the 0–57 <see cref="CharacterClass"/> enum.
/// </summary>
public static class InterludePartyClassIcon
{
    /// <summary>The two base-class variants (PartyWnd.uc: fighter / mage without a ClassType2).</summary>
    const string FighterNoProfession = "Data/UI/Party/Interlude/Party_Interlude_StyleIcon1_1";
    const string MageNoProfession = "Data/UI/Party/Interlude/Party_Interlude_StyleIcon1_2";

    /// <summary>
    /// The nine Interlude starting classes — the only ids with no profession yet (ClassLevel 0). The UTX
    /// ships exactly two of these faces: <c>n1_1</c> for a fighter and <c>n1_2</c> for a mystic, so the
    /// split is by starting class, not by race.
    /// </summary>
    static readonly HashSet<int> FighterStartingClasses = new HashSet<int> { 0, 18, 31, 44, 53 };
    static readonly HashSet<int> MysticStartingClasses = new HashSet<int> { 10, 25, 38, 49 };

    enum Family
    {
        None = 0,
        Warrior = 1,
        Rogue = 2,
        Knight = 3,
        Enchanter = 4,
        Wizard = 5,
        Healer = 6,
        Summoner = 7
    }

    /// <summary>Class id → archetype. First/second/third profession of the Interlude tree.</summary>
    static readonly Dictionary<int, Family> Families = new Dictionary<int, Family>
    {
        // Human fighter
        { 1, Family.Warrior }, { 2, Family.Warrior }, { 3, Family.Warrior }, { 88, Family.Warrior }, { 89, Family.Warrior },
        { 4, Family.Knight }, { 5, Family.Knight }, { 6, Family.Knight }, { 90, Family.Knight }, { 91, Family.Knight },
        { 7, Family.Rogue }, { 8, Family.Rogue }, { 9, Family.Rogue }, { 92, Family.Rogue }, { 93, Family.Rogue },
        // Human mage
        { 11, Family.Wizard }, { 12, Family.Wizard }, { 13, Family.Wizard }, { 94, Family.Wizard }, { 95, Family.Wizard },
        { 14, Family.Summoner }, { 96, Family.Summoner },
        { 15, Family.Healer }, { 16, Family.Healer }, { 17, Family.Healer }, { 97, Family.Healer }, { 98, Family.Healer },
        // Elven fighter
        { 19, Family.Knight }, { 20, Family.Knight }, { 99, Family.Knight },
        { 21, Family.Enchanter }, { 100, Family.Enchanter },
        { 22, Family.Rogue }, { 23, Family.Rogue }, { 24, Family.Rogue }, { 101, Family.Rogue }, { 102, Family.Rogue },
        // Elven mage
        { 26, Family.Wizard }, { 27, Family.Wizard }, { 103, Family.Wizard },
        { 28, Family.Summoner }, { 104, Family.Summoner },
        { 29, Family.Healer }, { 30, Family.Healer }, { 105, Family.Healer },
        // Dark elven fighter
        { 32, Family.Knight }, { 33, Family.Knight }, { 106, Family.Knight },
        { 34, Family.Enchanter }, { 107, Family.Enchanter },
        { 35, Family.Rogue }, { 36, Family.Rogue }, { 37, Family.Rogue }, { 108, Family.Rogue }, { 109, Family.Rogue },
        // Dark elven mage
        { 39, Family.Wizard }, { 40, Family.Wizard }, { 110, Family.Wizard },
        { 41, Family.Summoner }, { 111, Family.Summoner },
        { 42, Family.Healer }, { 43, Family.Healer }, { 112, Family.Healer },
        // Orc fighter
        { 45, Family.Warrior }, { 46, Family.Warrior }, { 113, Family.Warrior },
        { 47, Family.Warrior }, { 48, Family.Warrior }, { 114, Family.Warrior },
        // Orc mage
        { 50, Family.Enchanter }, { 51, Family.Enchanter }, { 52, Family.Enchanter }, { 115, Family.Enchanter }, { 116, Family.Enchanter },
        // Dwarven fighter
        { 54, Family.Warrior }, { 55, Family.Warrior }, { 117, Family.Warrior },
        { 56, Family.Warrior }, { 57, Family.Warrior }, { 118, Family.Warrior }
    };

    /// <summary>
    /// Class ids beyond the base classes. The Interlude tree numbers third professions from 88 and the
    /// 0–57 <see cref="CharacterClass"/> enum stops at <c>Warsmith</c>, so the profession level comes from
    /// the id ranges: 0–9 human fighter, 10–17 human mage, 18–30 elven, 31–43 dark elven, 44–52 orc,
    /// 53–57 dwarven, 88+ third profession.
    /// </summary>
    static bool IsThirdProfession(int classId) => classId >= 88;

    /// <summary>
    /// The <c>GetClassIconName</c> texture path for a class id, or null when the class is outside the
    /// Interlude tree (the caller logs the concrete id it could not resolve).
    /// </summary>
    public static string Resolve(int classId)
    {
        if (classId < 0)
            return null;

        // A character with no profession yet draws one of the two authored base faces. The UTX has no
        // per-race starting face (there is no n1_3 for a starting fighter), so a Human/Elf/Dark-Elf/Orc/
        // Dwarf fighter all read as n1_1 and every mystic starting class as n1_2.
        if (FighterStartingClasses.Contains(classId))
            return FighterNoProfession;
        if (MysticStartingClasses.Contains(classId))
            return MageNoProfession;

        Family family;
        if (!Families.TryGetValue(classId, out family) || family == Family.None)
            return null;

        // Second professions draw the family face; third professions the _3 variant. The UTX ships no
        // _1 variant for families 2..7, so a first profession must not ask for one.
        string suffix = IsThirdProfession(classId) ? "_3" : "";
        return "Data/UI/Party/Interlude/Party_Interlude_StyleIcon" + (int)family + suffix;
    }
}
