using NUnit.Framework;
using UnityEngine;

public sealed class QuestSoundPathEditModeTests
{
    // Mirrors Fineage.Game.Quests.QuestSounds in Fineage-Backend (the names the zone actually sends).
    static readonly string[] ServerQuestSounds =
    {
        "ItemSound.quest_accept",
        "ItemSound.quest_middle",
        "ItemSound.quest_finish",
        "ItemSound.quest_itemget",
        "ItemSound.quest_giveup",
    };

    [TestCaseSource(nameof(ServerQuestSounds))]
    public void Server_quest_sound_resolves_to_an_existing_clip(string wire)
    {
        Assert.IsTrue(QuestSoundPath.TryResolve(wire, 0, out string path, out bool voice, out string error), error);
        Assert.IsFalse(voice);
        Assert.IsNotNull(Resources.Load<AudioClip>(path), $"no clip at Resources/{path} for {wire}");
    }

    [Test]
    public void Quest_finish_maps_to_ItemSound_folder_without_the_bank_prefix()
    {
        Assert.IsTrue(QuestSoundPath.TryResolve("ItemSound.quest_finish", 0, out string path, out _, out _));
        Assert.AreEqual("Data/Sounds/ItemSound/quest_finish", path);
    }

    [Test]
    public void Tutorial_voice_gets_language_suffix_and_voice_flag()
    {
        Assert.IsTrue(QuestSoundPath.TryResolve("tutorial_voice_001a", 0, out string path, out bool voice, out _));
        Assert.IsTrue(voice);
        Assert.AreEqual("Data/Sounds/Voice/tutorial_voice_001a-e", path);
        Assert.IsNotNull(Resources.Load<AudioClip>(path));
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("quest_finish")]
    [TestCase("Bogus.quest_finish")]
    public void Unresolvable_wire_name_reports_error_instead_of_defaulting(string wire)
    {
        Assert.IsFalse(QuestSoundPath.TryResolve(wire, 0, out string path, out _, out string error));
        Assert.IsNull(path);
        Assert.IsNotEmpty(error);
    }
}
