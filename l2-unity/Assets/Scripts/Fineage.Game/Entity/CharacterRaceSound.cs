
public enum CharacterRaceSound : byte
{
    Default,
    FElf,
    MElf,
    MDElf,
    FDElf,
    FDwarf,
    MDwarf,
    MOMagician,
    FOMagician,
    MOFighter,
    FOFighter,
    FHMagician,
    MHMagician,
    FHFighter,
    MHFighter,
    Monster
}

public static class CharacterRaceSoundParser {
    /// <summary>
    /// [agent 1] ChrSound voice bank of a player body (the anim mesh set: FFighter_anim -> FHFighter,
    /// MShaman_anim -> MOMagician, ...). Pawns carry no per-prefab bank, so the local player's Atk/Dmg/Death voices
    /// had none ("ChrSound bank unresolved for Atk_1H") and played nothing.
    /// </summary>
    public static bool TryFromAnimation(CharacterRaceAnimation anim, out CharacterRaceSound race) {
        switch (anim) {
            case CharacterRaceAnimation.FElf: race = CharacterRaceSound.FElf; return true;
            case CharacterRaceAnimation.MElf: race = CharacterRaceSound.MElf; return true;
            case CharacterRaceAnimation.MDarkElf: race = CharacterRaceSound.MDElf; return true;
            case CharacterRaceAnimation.FDarkElf: race = CharacterRaceSound.FDElf; return true;
            case CharacterRaceAnimation.FDwarf: race = CharacterRaceSound.FDwarf; return true;
            case CharacterRaceAnimation.MDwarf: race = CharacterRaceSound.MDwarf; return true;
            case CharacterRaceAnimation.MShaman: race = CharacterRaceSound.MOMagician; return true;
            case CharacterRaceAnimation.FShaman: race = CharacterRaceSound.FOMagician; return true;
            case CharacterRaceAnimation.MOrc: race = CharacterRaceSound.MOFighter; return true;
            case CharacterRaceAnimation.FOrc: race = CharacterRaceSound.FOFighter; return true;
            case CharacterRaceAnimation.FMagic: race = CharacterRaceSound.FHMagician; return true;
            case CharacterRaceAnimation.MMagic: race = CharacterRaceSound.MHMagician; return true;
            case CharacterRaceAnimation.FFighter: race = CharacterRaceSound.FHFighter; return true;
            case CharacterRaceAnimation.MFighter: race = CharacterRaceSound.MHFighter; return true;
            default: race = CharacterRaceSound.Default; return false;
        }
    }

    public static CharacterRaceSound ParseRace(string type) {
        switch (type.ToLower()) {
            case "fhuman":
                return CharacterRaceSound.FHFighter;
            case "mhuman":
                return CharacterRaceSound.MHFighter;
            case "forc":
                return CharacterRaceSound.FOFighter;
            case "morc":
                return CharacterRaceSound.MOFighter;
            case "felf":
                return CharacterRaceSound.FElf;
            case "melf":
                return CharacterRaceSound.MElf;
            case "mdelf":
                return CharacterRaceSound.MDElf;
            case "fdelf":
                return CharacterRaceSound.FDElf;
            case "fdwarf":
                return CharacterRaceSound.FDwarf;
            case "mdwarf":
                return CharacterRaceSound.MDwarf;
            case "momagician":
                return CharacterRaceSound.MOMagician;
            case "fomagician":
                return CharacterRaceSound.FOMagician;
            case "fofighter":
                return CharacterRaceSound.FOFighter;
            case "mofighter":
                return CharacterRaceSound.MOFighter;
            case "fhmagician":
                return CharacterRaceSound.FHMagician;
            case "mhmagician":
                return CharacterRaceSound.MHMagician;
            case "fhfighter":
                return CharacterRaceSound.FHFighter;
            case "mhfighter":
                return CharacterRaceSound.MHFighter;
            default:
                return CharacterRaceSound.Monster;
        }
    }
}
