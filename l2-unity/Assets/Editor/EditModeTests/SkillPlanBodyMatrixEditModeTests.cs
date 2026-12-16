using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2289: the skill plan resolve (SkillExecutionPlanResolver.Build with the production timing SkillPlanTimingResolver.Build
/// on an AnimationManager that has the shipped body controller registered) over every player body and every skill its
/// classes can learn, not only MFighter / 1177 (#2172).
/// <para>
/// Data, no id lists: the bodies are the shipped <c>Resources/Data/Animations/Animator/Player/*.overrideController</c>;
/// the classes and their skills are <c>docs/interlude-ref/skills/player-skill-trees.json</c> (Mobius CT0 class trees);
/// a class belongs to a body through the production body choice
/// (<see cref="CharacterRaceAnimationResolve.ResolveRaceAnimation"/>: race, sex, mage tree). A class's skills include the
/// skills of its parent classes, which its characters learned before.
/// </para>
/// <para>
/// Every (body, skill, level) of the trees is planned the way the player's cast plans it: only a
/// <see cref="MagicSkillUseKind.Cast"/> reaches a plan (charges, potions, packet presentations and toggles play none);
/// the combo is <see cref="SkillExecutionPlanResolver.CastComboOf"/>, the kind
/// <see cref="SkillExecutionPlanResolver.PlayerCastKindOf"/>. Every phase must resolve to a clip of non-zero length, and
/// every combat phase to a playable combat phase of the body. All failures are collected and printed as one list, so the
/// run gives the whole gap map; gaps are separate cards, never stubs or an allowlist.
/// </para>
/// </summary>
public sealed class SkillPlanBodyMatrixEditModeTests
{
    const string TreesRelativePath = "docs/interlude-ref/skills/player-skill-trees.json";
    const int FirstObjectId = 900289;

    [Serializable] class TreesFile { public ClassRow[] classes; public TreeRow[] trees; }
    [Serializable] class ClassRow { public int classId; public string name; public int parentClassId; public int race; }
    [Serializable] class TreeRow { public int classId; public SkillRow[] skills; }
    [Serializable] class SkillRow { public int skillId; public int level; }

    readonly struct BodySkill
    {
        public readonly string Body;
        public readonly int SkillId;
        public readonly int Level;
        public readonly string Classes;
        public BodySkill(string body, int skillId, int level, string classes)
        {
            Body = body; SkillId = skillId; Level = level; Classes = classes;
        }
    }

    /// <summary>
    /// The weapon anim tokens a player body can carry: the bare hand plus every token WeaponTypeParser.GetWeaponAnim
    /// gives a weapon type (CombatStyleProfileResolver → Gear._weaponAnim → GetEquippedWeaponName). Distinct, from the enum.
    /// </summary>
    static List<string> WeaponTokens()
    {
        // "dualfist" is the LineageWarrior.int weapon index 7 (handness 7), distinct from the bare hand (index 0).
        var tokens = new SortedSet<string>(StringComparer.Ordinal) { CombatStyleProfile.BareHand.AnimSuffix, "dualfist" };
        foreach (WeaponType t in Enum.GetValues(typeof(WeaponType)))
        {
            string token = WeaponTypeParser.GetWeaponAnim(t);
            if (string.IsNullOrEmpty(token))
                throw new InvalidOperationException("#2289 matrix: weapon type " + t + " has no anim token (WeaponTypeParser.GetWeaponAnim)");
            tokens.Add(token);
        }
        return tokens.ToList();
    }

    const string WeaponConditionsRelativePath = "docs/interlude-ref/skills/skill-weapon-conditions.tsv";

    /// <summary>
    /// Weapon requirements of player skills, from docs/interlude-ref/skills/skill-weapon-conditions.tsv (generated from
    /// Mobius CT0 skill XML &lt;conditions&gt;&lt;using kind/slot&gt; and the Mobius weapon_type/bodypart -&gt; retail handness -&gt;
    /// anim token map). Returns skill id -&gt; the anim tokens the skill can be cast with; a skill without a weapon
    /// requirement maps to every token of <paramref name="allTokens"/>.
    /// </summary>
    static Dictionary<int, SortedSet<string>> LoadWeaponRequirements(List<string> allTokens)
    {
        string path = Path.GetFullPath(Path.Combine(
            Application.dataPath, "..", WeaponConditionsRelativePath.Replace('/', Path.DirectorySeparatorChar)));
        if (!File.Exists(path))
            throw new FileNotFoundException("#2289 matrix: no skill weapon conditions at " + path, path);

        var skillKinds = new Dictionary<int, string[]>();
        var skillSlots = new Dictionary<int, string[]>();
        var map = new Dictionary<string, Dictionary<string, SortedSet<string>>>(StringComparer.Ordinal);
        SortedSet<string> shieldTokens = null;
        foreach (string raw in File.ReadAllLines(path))
        {
            if (raw.Length == 0 || raw.StartsWith("#", StringComparison.Ordinal) || raw.StartsWith("kind\t", StringComparison.Ordinal))
                continue;
            string[] c = raw.Split('\t');
            if (c.Length < 6)
                throw new InvalidOperationException("#2289 matrix: short row '" + raw + "' in " + path);
            if (c[0] == "skill")
            {
                int id = int.Parse(c[1]);
                skillKinds[id] = c[3] == "none" ? new string[0] : c[3].Split(',');
                skillSlots[id] = c[4] == "-" ? new string[0] : c[4].Split(',');
            }
            else if (c[0] == "map")
            {
                if (!map.TryGetValue(c[2], out Dictionary<string, SortedSet<string>> bySlot))
                    map[c[2]] = bySlot = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
                bySlot[c[3]] = Tokens(c[4]);
            }
            else if (c[0] == "shield")
            {
                shieldTokens = Tokens(c[4]);
            }
            else
                throw new InvalidOperationException("#2289 matrix: unknown row kind '" + c[0] + "' in " + path);
        }
        if (shieldTokens == null)
            throw new InvalidOperationException("#2289 matrix: no shield row in " + path);

        var result = new Dictionary<int, SortedSet<string>>();
        foreach (var kv in skillKinds)
        {
            int id = kv.Key;
            if (kv.Value.Length == 0 && skillSlots[id].Length == 0)
            {
                result[id] = new SortedSet<string>(allTokens, StringComparer.Ordinal);
                continue;
            }
            SortedSet<string> allowed = null;
            foreach (string kind in kv.Value)
            {
                var tokens = new SortedSet<string>(StringComparer.Ordinal);
                if (kind == "SHIELD")
                    tokens.UnionWith(shieldTokens);
                else if (map.TryGetValue(kind, out Dictionary<string, SortedSet<string>> bySlot))
                    foreach (var slot in bySlot) tokens.UnionWith(slot.Value);
                else
                    throw new InvalidOperationException(
                        "#2289 matrix: skill " + id + " requires weapon kind " + kind + ", which has no map row in " + path);
                if (allowed == null) allowed = tokens;
                else allowed.UnionWith(tokens);
            }
            foreach (string slot in skillSlots[id])
            {
                var tokens = new SortedSet<string>(StringComparer.Ordinal);
                bool any = false;
                foreach (string kind in kv.Value)
                {
                    if (!map.TryGetValue(kind, out Dictionary<string, SortedSet<string>> bySlot))
                        continue;
                    if (bySlot.TryGetValue(slot, out SortedSet<string> t))
                    {
                        tokens.UnionWith(t);
                        any = true;
                    }
                }
                if (!any)
                    throw new InvalidOperationException(
                        "#2289 matrix: skill " + id + " requires slot " + slot + ", which has no map row in " + path);
                if (allowed == null) allowed = tokens;
                else allowed.IntersectWith(tokens);
            }
            allowed.IntersectWith(allTokens);
            if (allowed.Count == 0)
                throw new InvalidOperationException(
                    "#2289 matrix: skill " + id + " weapon requirement maps to no anim token (" + path + ")");
            result[id] = allowed;
        }
        return result;
    }

    static SortedSet<string> Tokens(string csv)
    {
        var set = new SortedSet<string>(StringComparer.Ordinal);
        if (csv != "-")
            foreach (string t in csv.Split(','))
                if (t.Length > 0) set.Add(t);
        return set;
    }

    [OneTimeSetUp]
    public void BindProductionSkillgrp() => EditModeSkillgrp.Bind();

    static string TreesPath() =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", TreesRelativePath.Replace('/', Path.DirectorySeparatorChar)));

    static TreesFile LoadTrees()
    {
        string path = TreesPath();
        if (!File.Exists(path))
            throw new FileNotFoundException("#2289 matrix: no class skill trees at " + path, path);
        TreesFile file = JsonUtility.FromJson<TreesFile>(File.ReadAllText(path));
        if (file == null || file.classes == null || file.classes.Length == 0 || file.trees == null || file.trees.Length == 0)
            throw new InvalidOperationException("#2289 matrix: class skill trees at " + path + " have no classes or no trees");
        return file;
    }

    /// <summary>The shipped player body controllers, by asset name.</summary>
    static SortedSet<string> ShippedBodies()
    {
        string dir = Path.GetFullPath(SkillPlanRealTiming.RaceControllers);
        if (!Directory.Exists(dir))
            throw new DirectoryNotFoundException("#2289 matrix: no player body controllers at " + dir);
        var bodies = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string f in Directory.GetFiles(dir, "*.overrideController"))
            bodies.Add(Path.GetFileNameWithoutExtension(f));
        if (bodies.Count == 0)
            throw new InvalidOperationException("#2289 matrix: no *.overrideController under " + dir);
        return bodies;
    }

    /// <summary>The production body of a class for one sex.</summary>
    static string BodyOf(ClassRow cls, int sex)
    {
        if (!Enum.IsDefined(typeof(CharacterRace), (byte)cls.race) || (CharacterRace)cls.race == CharacterRace.Monster)
            throw new InvalidOperationException(
                "#2289 matrix: class " + cls.classId + " '" + cls.name + "' has race " + cls.race +
                " (no player race) in " + TreesPath());
        var appearance = new PlayerAppearance { Race = cls.race, Sex = sex };
        return CharacterRaceAnimationResolve.ResolveRaceAnimation((CharacterRace)cls.race, appearance, cls.classId).ToString();
    }

    static List<BodySkill> Matrix(TreesFile file, SortedSet<string> bodies, Dictionary<string, SortedSet<int>> classesOfBody)
    {
        var byId = file.classes.ToDictionary(c => c.classId);
        var treeOf = new Dictionary<int, TreeRow>();
        foreach (TreeRow t in file.trees)
        {
            if (!byId.ContainsKey(t.classId))
                throw new InvalidOperationException(
                    "#2289 matrix: tree of class " + t.classId + " has no class row in " + TreesPath());
            treeOf[t.classId] = t;
        }

        // (body, skill, level) -> classes that learn it
        var cells = new Dictionary<(string, int, int), SortedSet<int>>();
        foreach (ClassRow cls in file.classes)
        {
            var line = new List<ClassRow>();
            ClassRow c = cls;
            var seen = new HashSet<int>();
            while (c != null)
            {
                if (!seen.Add(c.classId))
                    throw new InvalidOperationException("#2289 matrix: class parent cycle at " + c.classId + " in " + TreesPath());
                line.Add(c);
                if (c.parentClassId < 0)
                    break;
                if (!byId.TryGetValue(c.parentClassId, out c))
                    throw new InvalidOperationException(
                        "#2289 matrix: class " + line[line.Count - 1].classId + " names parent " +
                        line[line.Count - 1].parentClassId + ", which has no class row in " + TreesPath());
            }

            for (int sex = 0; sex <= 1; sex++)
            {
                string body = BodyOf(cls, sex);
                if (!bodies.Contains(body))
                    throw new InvalidOperationException(
                        "#2289 matrix: class " + cls.classId + " '" + cls.name + "' sex=" + sex + " resolves to body " + body +
                        ", which has no controller at " + SkillPlanRealTiming.RaceControllers + body + ".overrideController");
                if (!classesOfBody.TryGetValue(body, out SortedSet<int> set))
                    classesOfBody[body] = set = new SortedSet<int>();
                set.Add(cls.classId);

                foreach (ClassRow ancestor in line)
                {
                    if (!treeOf.TryGetValue(ancestor.classId, out TreeRow tree))
                        throw new InvalidOperationException(
                            "#2289 matrix: class " + ancestor.classId + " has no skill tree in " + TreesPath());
                    if (tree.skills == null)
                        throw new InvalidOperationException(
                            "#2289 matrix: skill tree of class " + ancestor.classId + " has no skills list in " + TreesPath());
                    foreach (SkillRow s in tree.skills)
                    {
                        var key = (body, s.skillId, s.level);
                        if (!cells.TryGetValue(key, out SortedSet<int> cs))
                            cells[key] = cs = new SortedSet<int>();
                        cs.Add(cls.classId);
                    }
                }
            }
        }

        return cells
            .OrderBy(kv => kv.Key.Item1, StringComparer.Ordinal).ThenBy(kv => kv.Key.Item2).ThenBy(kv => kv.Key.Item3)
            .Select(kv => new BodySkill(kv.Key.Item1, kv.Key.Item2, kv.Key.Item3, string.Join("/", kv.Value)))
            .ToList();
    }

    [Test]
    public void Every_player_body_resolves_every_phase_of_its_classes_skills_to_a_real_clip()
    {
        TreesFile file = LoadTrees();
        SortedSet<string> bodies = ShippedBodies();
        var classesOfBody = new Dictionary<string, SortedSet<int>>();
        List<BodySkill> matrix = Matrix(file, bodies, classesOfBody);

        var uncovered = bodies.Where(b => !classesOfBody.ContainsKey(b)).ToList();
        Assert.IsEmpty(uncovered, "#2289 matrix: shipped bodies no class resolves to: " + string.Join(",", uncovered));

        var failures = new List<string>();
        var skippedKinds = new Dictionary<MagicSkillUseKind, int>();
        int planned = 0, phasesChecked = 0, emptyPlans = 0;
        var perBody = new Dictionary<string, int>();

        int index = 0;
        List<string> weapons = WeaponTokens();
        Dictionary<int, SortedSet<string>> allowedWeapons = LoadWeaponRequirements(weapons);
        int unreachable = 0;
        var perBodyWeapon = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (string body in bodies)
        {
            List<BodySkill> cells = matrix.Where(m => m.Body == body).ToList();
            if (cells.Count == 0)
                continue;
            foreach (string weapon in weapons)
            {
            using (var real = new SkillPlanRealTiming(FirstObjectId + index, body, weapon))
            {
                string profileWeapon = real.Manager.BodyProfileOf(real.ObjectId).Weapon;
                if (!string.Equals(profileWeapon, weapon, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "#2289 matrix: body " + body + " registered with weapon " + weapon +
                        " but BodyProfileOf reads weapon " + profileWeapon);
                foreach (BodySkill cell in cells)
                {
                    if (!allowedWeapons.TryGetValue(cell.SkillId, out SortedSet<string> allowed))
                        throw new InvalidOperationException(
                            "#2289 matrix: skill " + cell.SkillId + " has no row in " + WeaponConditionsRelativePath);
                    if (!allowed.Contains(weapon))
                    {
                        unreachable++;
                        continue;
                    }
                    string where = "body=" + body + " weapon=" + weapon + " skill=" + cell.SkillId + " lv=" + cell.Level + " classes=" + cell.Classes;
                    MagicSkillUseDto use;
                    try
                    {
                        use = real.Use(cell.SkillId, 4000, 4000, real.ObjectId, cell.Level);
                    }
                    catch (Exception e)
                    {
                        failures.Add(where + " phase=- expected=- : MagicSkillUse " + e.GetType().Name + ": " + e.Message);
                        continue;
                    }

                    if (use.Kind != MagicSkillUseKind.Cast)
                    {
                        skippedKinds[use.Kind] = skippedKinds.TryGetValue(use.Kind, out int n) ? n + 1 : 1;
                        continue;
                    }

                    planned++;
                    perBody[body] = perBody.TryGetValue(body, out int pb) ? pb + 1 : 1;
                    SkillExecutionPlan plan;
                    try
                    {
                        AnimationCombo combo = SkillExecutionPlanResolver.CastComboOf(use);
                        SkillPlanKind kind = SkillExecutionPlanResolver.PlayerCastKindOf(use);
                        plan = real.Build(use, kind, combo.GetAnimCycle(), () => real.Manager.BodyProfileOf(real.ObjectId));
                    }
                    catch (Exception e)
                    {
                        failures.Add(where + " : plan build " + e.GetType().Name + ": " + OneLine(e.Message) +
                            ExpectedPaths(real, use, body));
                        continue;
                    }

                    if (plan.Phases.Count == 0)
                    {
                        emptyPlans++;
                        if (!SkillExecutionPlanResolver.IsNoBodyAnimation(use.SkillGrp.Animation))
                        {
                            failures.Add(where + " : cast has skillgrp animation [" + use.SkillGrp.Animation +
                                "] but the plan has zero phases");
                        }
                    }
                    if (plan.Timing.ClipDurations.Count != plan.Phases.Count)
                        failures.Add(where + " : plan has " + plan.Phases.Count + " phases but " +
                            plan.Timing.ClipDurations.Count + " clip lengths");

                    bool cellFailed = false;
                    for (int i = 0; i < plan.Phases.Count; i++)
                    {
                        SkillPlanPhase phase = plan.Phases[i];
                        phasesChecked++;
                        float length = i < plan.Timing.ClipDurations.Count ? plan.Timing.ClipDurations[i] : 0f;
                        bool retailEmpty = SkillPlanTimingResolver.IsRetailEmptyPhase(phase);
                        if (!(length > 0f) && !retailEmpty)
                        {
                            cellFailed = true;
                            failures.Add(where + " phase=" + i + " '" + phase.Clip + "' kind=" + plan.Kind +
                                " : clip length " + length + " expected " + ExpectedPath(phase, plan, body));
                        }

                        if (phase.Playback != SkillPlanPlayback.CombatTrigger)
                            continue;
                        if (!phase.Combat.HasValue)
                        {
                            cellFailed = true;
                            failures.Add(where + " phase=" + i + " '" + phase.Clip + "' : combat phase not resolved in the plan");
                            continue;
                        }
                        CombatPhaseResolution combat = phase.Combat.Value;
                        bool clipMissing = combat.Status == CombatPhaseStatus.Clip && (combat.Clip == null || !(combat.Clip.length > 0f));
                        if ((!combat.IsPlayable && combat.Status != CombatPhaseStatus.RetailEmptySlot) || clipMissing)
                        {
                            cellFailed = true;
                            failures.Add(where + " phase=" + i + " '" + phase.Clip + "' combat=" + combat.StateName +
                                " status=" + combat.Status + " : no playable combat clip, expected " + combat.ExpectedClipPath);
                        }
                    }
                    if (cellFailed)
                    {
                        string bw = body + "/" + weapon;
                        perBodyWeapon[bw] = perBodyWeapon.TryGetValue(bw, out int cf) ? cf + 1 : 1;
                    }
                }
            }
            index++;
            }
        }

        string summary = "#2289 matrix: bodies=" + bodies.Count + " cells=" + matrix.Count + " planned=" + planned +
            " phases=" + phasesChecked + " emptyPlans(authored none)=" + emptyPlans + " skipped=" +
            string.Join(",", skippedKinds.Select(kv => kv.Key + ":" + kv.Value)) + " weapons=[" + string.Join(",", weapons) + "] unreachableWeaponPairsSkipped=" + unreachable + " failures=" + failures.Count +
            "\nper body planned: " + string.Join(", ", bodies.Select(b => b + "=" + (perBody.TryGetValue(b, out int n) ? n : 0) +
                " classes=" + (classesOfBody.TryGetValue(b, out SortedSet<int> cs) ? cs.Count : 0))) +
            "\nfailed cells per body/weapon: " + string.Join(", ", perBodyWeapon.Select(kv => kv.Key + "=" + kv.Value));
        TestContext.WriteLine(summary);
        Debug.Log(summary);
        if (failures.Count > 0)
        {
            string list = summary + "\n#2289 gap list (" + failures.Count + "):\n" + string.Join("\n", failures);
            Debug.Log(list);
            Assert.Fail(list);
        }
        Assert.Greater(planned, 0, "#2289 matrix planned no cast");
    }

    static string OneLine(string s) => s == null ? "" : s.Replace("\r", " ").Replace("\n", " ");

    /// <summary>Where the body keeps the clip a phase plays.</summary>
    static string ExpectedPath(SkillPlanPhase phase, SkillExecutionPlan plan, string body)
    {
        if (phase.Playback == SkillPlanPlayback.CombatTrigger && phase.Combat.HasValue)
            return phase.Combat.Value.ExpectedClipPath;
        return SkillAnimationDatabase.TryGetOverrideResourcePath(phase.Clip, body, out string p)
            ? "Resources/" + p
            : "no race clip catalog path for '" + phase.Clip + "' on " + body;
    }

    /// <summary>On a failed build, the catalog paths of the skill's combo entries on this body.</summary>
    static string ExpectedPaths(SkillPlanRealTiming real, MagicSkillUseDto use, string body)
    {
        try
        {
            AnimationCombo combo = SkillExecutionPlanResolver.CastComboOf(use);
            var parts = new List<string>();
            foreach (string entry in combo.GetAnimCycle())
            {
                if (string.IsNullOrWhiteSpace(entry) || entry.Trim().Equals("none", StringComparison.OrdinalIgnoreCase))
                    continue;
                string e = entry.Trim();
                if (e.IndexOf("SpAtk", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    SkillBodyProfile profile = real.Manager.BodyProfileOf(real.ObjectId);
                    parts.Add(e + "_" + profile.Weapon + "_" + body);
                }
                else
                    parts.Add(SkillAnimationDatabase.TryGetOverrideResourcePath(e, body, out string p) ? "Resources/" + p : e);
            }
            return parts.Count == 0 ? "" : " expected=[" + string.Join(", ", parts) + "]";
        }
        catch (Exception e)
        {
            return " expected=- (" + e.GetType().Name + ": " + OneLine(e.Message) + ")";
        }
    }
}
