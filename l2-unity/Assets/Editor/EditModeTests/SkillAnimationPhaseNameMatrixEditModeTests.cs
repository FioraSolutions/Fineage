using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Regression for #2150: the play side and the await side must name a combat phase through the
/// same resolution, so the finish name the runner waits for is by construction the state that
/// played.
///
/// Before the fix the two call sites disagreed: the play entry point
/// (<see cref="SkillAnimationResolver.ResolveCombatPhase"/>) rewrote SpAtk06_* to
/// SpAtk06_hand, while the await side kept the raw tag — LineageWarriorAnimAlias makes the raw tag
/// look playable, so the old early return fired. The literal compare in AwaitFinish then dropped
/// the SMB finish event and AnimChannel.Cast stayed held. Measured over the Interlude matrix:
/// 63 skills / 672 skill-levels / 47 040 runs broken.
///
/// This test drives BOTH production entry points over every skillgrp row with an AnimationCombo
/// tag, all six weapon tokens and all fourteen player bodies:
///   play  = <see cref="SkillAnimationResolver.ResolveCombatPhase"/>
///   await = <see cref="SkillAnimationResolver.ResolveCombatPhaseForTrigger"/> (what
///           SkillBodyProfile.ResolveSwing uses when the plan is built, #2168)
/// and asserts they name one and the same state, that the state is playable, and that a phase the
/// original client never authored is an explicit, non-substituted failure.
/// </summary>
public sealed class SkillAnimationPhaseNameMatrixEditModeTests
{

    const string PlayerBasicControllerPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Player_Basic.controller";

    static readonly PlayerAnimWeapon[] Weapons =
    {
        PlayerAnimWeapon.Hand,
        PlayerAnimWeapon.OneHS,
        PlayerAnimWeapon.TwoHS,
        PlayerAnimWeapon.Pole,
        PlayerAnimWeapon.Dual,
        PlayerAnimWeapon.Bow,
    };

    /// <summary>One matrix row: a skill phase played by one body with one weapon.</summary>
    sealed class MatrixCase
    {
        public int SkillId;
        public int Level;
        public string Phase;
        public string WeaponToken;
        public string Race;

        /// <summary>State name after GetFinalNameAnim (the phase stem plus the weapon suffix).</summary>
        public string FinalName;
    }

    static SkillgrpTable _skills;
    static AnimatorController _template;
    static HashSet<string> _templateStates;
    static List<MatrixCase> _matrix;
    static string[] _rowKeys;
    static HashSet<string> _matrixExpected;

    static readonly Dictionary<string, bool> _templateHasStateCache =
        new Dictionary<string, bool>(StringComparer.Ordinal);

    [OneTimeSetUp]
    public void LoadTables()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        LineageWarriorAnimAlias.EnsureLoaded();

        _skills = new SkillgrpTable();
        _skills.Initialize();
        SkillgrpTable.Bind(_skills);

        _template = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerBasicControllerPath);
        Assert.NotNull(_template, PlayerBasicControllerPath);
        _templateStates = new HashSet<string>(
            _template.layers[0].stateMachine.states
                .Where(child => child.state != null)
                .Select(child => child.state.name),
            StringComparer.Ordinal);
        Assert.Greater(_templateStates.Count, 0, "Player_Basic has no states");

        _templateHasStateCache.Clear();
        _matrix = BuildMatrix();
        Assert.Greater(_matrix.Count, 0, "matrix is empty — skillgrp / AnimationCombo not loaded");

        // The expected miss report of every row, computed once from the catalog (not from the code
        // under test), then shared by the matrix tests.
        BuildClipInventory();

        _rowKeys = new string[_matrix.Count];
        _matrixExpected = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < _matrix.Count; i++)
        {
            MatrixCase row = _matrix[i];
            string key = ExpectedMissKey(row.FinalName, row.Race, row.SkillId);
            _rowKeys[i] = key;
            if (key != null)
                _matrixExpected.Add(key);
        }

    }

    [OneTimeTearDown]
    public void UnbindTables()
    {
        SkillgrpTable.Unbind();
        _templateHasStateCache.Clear();
        _matrix = null;
    }

    /// <summary>
    /// A miss is the expected, asserted outcome for combos the original client never authored, and
    /// the resolver reports each one (once per miss-log owner) to the owner's sink. Each test gets a
    /// fresh owner with a recording sink and, at its end, asserts that the recorded reports are
    /// exactly the expected set of (skillId, body, expectedClip, path) — no more, no fewer. Nothing
    /// is silenced and no console log is raised for a miss, so any other LogError still fails the
    /// test (#2154).
    /// </summary>
    SkillAnimationMissLog _misses;

    RecordingMissSink _sink;

    sealed class RecordingMissSink : ISkillAnimationMissSink
    {
        public readonly List<string> Messages = new List<string>();

        public void Error(string message) => Messages.Add(message);
    }

    [SetUp]
    public void FreshMissLog()
    {
        _sink = new RecordingMissSink();
        _misses = new SkillAnimationMissLog(_sink);
    }

    /// <summary>Mirrors <c>SkillAnimationResolver.CanonicalWeaponForClip</c> (private).</summary>
    static string CanonicalWeaponForClip(string weaponSuffix)
    {
        if (string.IsNullOrEmpty(weaponSuffix))
            return weaponSuffix;
        switch (weaponSuffix.ToLowerInvariant())
        {
            case "dual": return "Dual";
            case "hand": return "Hand";
            case "pole": return "pole";
            case "bow": return "Bow";
            default: return weaponSuffix;
        }
    }

    /// <summary>
    /// True when <see cref="SkillAnimationResolver.ResolveCombatPhase"/> reports this state as an
    /// explicit missing take, i.e. logs it: the template has no such state, the slot is not the
    /// shared hand gesture, and the state is a SpAtk take with no imported clip.
    /// </summary>
    static bool IsReportedMissingTake(string stateName, string race)
    {
        if (string.IsNullOrEmpty(stateName) || TemplateHasState(stateName))
            return false;

        int split = stateName.LastIndexOf('_');
        if (split <= 0)
            return false;

        if (!stateName.EndsWith("_hand", StringComparison.Ordinal))
        {
            string handState = stateName.Substring(0, split + 1) + "hand";
            if (OracleCollapsesToHand(stateName, handState, race)
                && (OracleClipExists(handState, race)
                    || TemplateHasState(handState)))
                return false;
        }

        if (stateName.IndexOf("SpAtk", StringComparison.Ordinal) != 0)
            return false;

        // A LineageWarrior.int slot that is not set, or names a sequence the body's MeshAnimation lacks, is
        // RetailEmptySlot: retail plays nothing and nothing is reported. Only a sequence the mesh has whose clip
        // is not imported is a reported miss.
        OracleTakeName(stateName, race, out bool oracleHasSequence);
        if (!oracleHasSequence)
            return false;

        return !OracleClipExists(stateName, race);
    }

    /// <summary>
    /// The identity of the miss report the resolver must raise for this call, or null when the call
    /// is not a reported miss: "skillId|body|expectedClip|path".
    /// </summary>
    static string ExpectedMissKey(string finalName, string race, int skillId)
    {
        string stateName;
        if (!PlayerBasicAttackAnim.TryResolve(finalName, out stateName) &&
            !PlayerSpAtkAnim.TryResolve(finalName, out stateName))
            return null;
        if (!IsReportedMissingTake(stateName, race))
            return null;

        string weapon = stateName.Substring(stateName.LastIndexOf('_') + 1);
        string clipStem = stateName.Substring(0, stateName.LastIndexOf('_')) + "_" + CanonicalWeaponForClip(weapon);
        string path = "(unresolved)";
        if (SkillAnimationDatabase.TryGetSpAtkCombatResourcePath(stateName, race, out string resourcesPath)
            && !string.IsNullOrEmpty(resourcesPath))
            path = "Resources/" + resourcesPath;

        return skillId + "|" + race + "|" + clipStem + "|" + path;
    }

    /// <summary>The set of miss reports the given resolutions must raise (deduplicated per owner).</summary>
    static HashSet<string> ExpectedMisses(IEnumerable<(string FinalName, string Race, int SkillId)> calls)
    {
        var expected = new HashSet<string>(StringComparer.Ordinal);
        foreach ((string finalName, string race, int skillId) in calls)
        {
            string key = ExpectedMissKey(finalName, race, skillId);
            if (key != null)
                expected.Add(key);
        }

        return expected;
    }

    static readonly System.Text.RegularExpressions.Regex MissMessage = new System.Text.RegularExpressions.Regex(
        "^\\[SkillAnimation\\] clip missing skillId=(\\d+) race=\\S+ sex=\\S+ body=(\\S+) weapon=\\S+ "
        + "expectedClip=(\\S+) path=(\\S+) animatorState=\\S+ ");

    /// <summary>
    /// The reports the resolver raised must be exactly <paramref name="expected"/>: every message names
    /// skillId, body, expectedClip and path, none is unrecognised, none is duplicated, none is missing.
    /// </summary>
    HashSet<string> AssertReportedMissesAre(HashSet<string> expected)
    {
        var actual = new HashSet<string>(StringComparer.Ordinal);
        var unexpected = new List<string>();
        foreach (string message in _sink.Messages)
        {
            System.Text.RegularExpressions.Match m = MissMessage.Match(message);
            if (!m.Success)
            {
                unexpected.Add("unrecognised report: " + message);
                continue;
            }

            string key = m.Groups[1].Value + "|" + m.Groups[2].Value + "|" + m.Groups[3].Value + "|" + m.Groups[4].Value;
            if (!actual.Add(key))
                unexpected.Add("duplicate report: " + key);
        }

        foreach (string key in actual)
        {
            if (!expected.Contains(key))
                unexpected.Add("unexpected miss reported: " + key);
        }

        foreach (string key in expected)
        {
            if (!actual.Contains(key))
                unexpected.Add("expected miss NOT reported: " + key);
        }

        Assert.AreEqual(
            0,
            unexpected.Count,
            "miss reports differ from the expected set (" + expected.Count + " expected, "
            + _sink.Messages.Count + " reported); first 20:" + Environment.NewLine
            + string.Join(Environment.NewLine, unexpected.Take(20)));
        return actual;
    }

    /// <summary>
    /// The core invariant over the full matrix: the name the play side plays must be the name the
    /// await side waits for. RED before the fix (SpAtk06_dual played as SpAtk06_hand but awaited as
    /// SpAtk06_dual), GREEN after.
    /// </summary>
    [Test]
    public void Play_state_and_await_finish_name_never_diverge_across_the_full_matrix()
    {
        HashSet<string> expectedMisses = _matrixExpected;
        var diverged = new List<string>();
        int playableRows = 0;

        foreach (MatrixCase row in _matrix)
        {
            // Production play entry point (AnimationManager.TryPlayCombatCrossFade calls this).
            string playState = SkillAnimationResolver.ResolveCombatPhase(row.FinalName, row.Race, row.SkillId, TemplateHasState, _misses).StateName;

            // Production entry point (SkillExecutionPlanResolver → SkillBodyProfile.ResolveSwing → this).
            CombatPhaseResolution? phase = SkillAnimationResolver.ResolveCombatPhaseForTrigger(
                row.FinalName, row.Race, row.SkillId, TemplateHasState, _misses);
            string awaitFinishName = phase.HasValue ? phase.Value.StateName : row.FinalName;

            if (!string.Equals(playState, awaitFinishName, StringComparison.Ordinal))
                diverged.Add(Describe(row, playState, awaitFinishName));

            if (phase.HasValue && phase.Value.IsPlayable)
                playableRows++;
        }

        Assert.AreEqual(
            0,
            diverged.Count,
            "play state and await finish name diverged on " + diverged.Count + " of "
            + _matrix.Count + " matrix runs; first 20:" + Environment.NewLine
            + string.Join(Environment.NewLine, diverged.Take(20)));

        Assert.Greater(playableRows, 0, "no playable phase in the whole matrix");

        AssertReportedMissesAre(expectedMisses);
    }

    /// <summary>
    /// A name the runner is told to wait for must actually be playable for that body: the animator
    /// template owns the state or the original clip is on disk. Naming a state nobody can play
    /// hands the runner a finish event it will never receive — the hang this issue is about.
    /// </summary>
    [Test]
    public void Played_state_is_always_playable_or_explicitly_missing()
    {
        HashSet<string> expectedMisses = _matrixExpected;
        var broken = new List<string>();
        foreach (MatrixCase row in _matrix)
        {
            CombatPhaseResolution? phase = SkillAnimationResolver.ResolveCombatPhaseForTrigger(
                row.FinalName, row.Race, row.SkillId, TemplateHasState, _misses);
            if (!phase.HasValue)
                continue;

            CombatPhaseResolution value = phase.Value;
            if (value.Status == CombatPhaseStatus.Unresolved)
                continue;

            if (!value.IsPlayable && !value.IsUnplayable)
                broken.Add(Describe(row, value.StateName, value.ToString()) + " status=" + value.Status);
        }

        Assert.AreEqual(
            0,
            broken.Count,
            "phases that are neither playable nor an explicit miss: " + broken.Count + "; first 20:"
            + Environment.NewLine + string.Join(Environment.NewLine, broken.Take(20)));

        AssertReportedMissesAre(expectedMisses);
    }

    /// <summary>
    /// Interlude slot 6 is one weapon-agnostic gesture: LineageWarriorAnimAlias maps every weapon
    /// token and the bare hand onto SpAtk06_Hand_&lt;Race&gt;. Both entry points must name the hand
    /// state for every body, never the raw tag.
    /// </summary>
    [Test]
    public void Shared_gesture_slot_plays_and_awaits_the_hand_state_on_every_body()
    {
        const string handState = "SpAtk06_hand";
        var sharedCalls = new List<(string, string, int)>();
        foreach (string race in SkillAnimationDatabase.AllSpAtkRaceTokens())
        {
            sharedCalls.Add((handState, race, 0));
            if (!TemplateHasState(handState) && !OracleClipExists(handState, race))
                continue; // the test stops here for a body whose hand take is missing
            sharedCalls.Add((handState, race, 0));
            foreach (PlayerAnimWeapon weapon in Weapons)
            {
                if (weapon == PlayerAnimWeapon.Hand)
                    continue;
                string raw = "SpAtk06_" + PlayerAnimStateMapBase.ToWeaponSuffix(weapon);
                sharedCalls.Add((raw, race, 0));
                sharedCalls.Add((raw, race, 0));
            }
        }
        HashSet<string> expectedMisses = ExpectedMisses(sharedCalls);

        foreach (string race in SkillAnimationDatabase.AllSpAtkRaceTokens())
        {
            CombatPhaseResolution? hand = SkillAnimationResolver.ResolveCombatPhaseForTrigger(
                handState, race, 0, TemplateHasState, _misses);
            Assert.IsTrue(hand.HasValue, "hand gesture body=" + race);

            if (!hand.Value.IsPlayable)
            {
                // No imported take for this body: a real miss, reported as one.
                // LineageWarrior.int SpAtk06AnimName[0] is not set on this body: retail plays nothing (RetailEmptySlot).
                Assert.AreEqual(CombatPhaseStatus.RetailEmptySlot, hand.Value.Status, "hand gesture body=" + race);
                continue;
            }

            Assert.AreEqual(
                handState,
                SkillAnimationResolver.ResolveCombatPhase(handState, race, 0, TemplateHasState, _misses).StateName,
                "play side hand gesture body=" + race);

            foreach (PlayerAnimWeapon weapon in Weapons)
            {
                if (weapon == PlayerAnimWeapon.Hand)
                    continue;

                string raw = "SpAtk06_" + PlayerAnimStateMapBase.ToWeaponSuffix(weapon);
                CombatPhaseResolution? phase = SkillAnimationResolver.ResolveCombatPhaseForTrigger(
                    raw, race, 0, TemplateHasState, _misses);
                Assert.IsTrue(phase.HasValue, "shared gesture body=" + race + " raw=" + raw);
                Assert.AreEqual(
                    handState, phase.Value.StateName,
                    "shared gesture must resolve to the hand state body=" + race + " raw=" + raw);
                Assert.AreEqual(
                    hand.Value.Clip, phase.Value.Clip,
                    "shared gesture clip body=" + race + " raw=" + raw);
            }
        }

        AssertReportedMissesAre(expectedMisses);
    }

    /// <summary>
    /// An authored-but-unavailable take is an explicit <see cref="CombatPhaseStatus.MissingClip"/>:
    /// its name is not rewritten to another state and no clip is borrowed, so the await side can
    /// skip instead of waiting forever. This is the Mix04/Mix05-without-Dual shape.
    /// </summary>
    [Test]
    public void Missing_take_is_explicit_and_never_substituted()
    {
        HashSet<string> expectedMisses = _matrixExpected;
        var missingRowKeys = new HashSet<string>(StringComparer.Ordinal);
        bool sawMissing = false;
        for (int rowIndex = 0; rowIndex < _matrix.Count; rowIndex++)
        {
            MatrixCase row = _matrix[rowIndex];
            CombatPhaseResolution? phase = SkillAnimationResolver.ResolveCombatPhaseForTrigger(
                row.FinalName, row.Race, row.SkillId, TemplateHasState, _misses);
            if (!phase.HasValue ||
                (phase.Value.Status != CombatPhaseStatus.MissingClip && phase.Value.Status != CombatPhaseStatus.RetailEmptySlot))
                continue;
            bool retailEmpty = phase.Value.Status == CombatPhaseStatus.RetailEmptySlot;

            sawMissing = true;
            CombatPhaseResolution value = phase.Value;
            string context = Describe(row, value.StateName, value.ToString());
            Assert.AreEqual(row.FinalName, value.StateName, "a missing take keeps its own name: " + context);
            Assert.AreEqual(
                row.FinalName,
                SkillAnimationResolver.ResolveCombatPhase(row.FinalName, row.Race, row.SkillId, TemplateHasState, _misses).StateName,
                "play side must not rename a missing take: " + context);
            Assert.IsNull(value.Clip, "a missing take must not borrow a clip: " + context);
            Assert.IsFalse(value.IsPlayable, "a missing take must not be playable: " + context);
            Assert.IsTrue(value.IsUnplayable, "a missing take must be flagged unplayable: " + context);
            if (retailEmpty)
            {
                // Retail slot not set: nothing played, nothing borrowed, nothing reported.
                Assert.IsNull(value.ExpectedClipPath, "a retail-empty slot names no expected clip: " + context);
                continue;
            }
            Assert.IsFalse(
                string.IsNullOrEmpty(value.ExpectedClipPath),
                "a missing take must name the expected clip path: " + context);

            // The explicit failure is also reported: the miss log names skillId, body, clip and the
            // very path the resolution carries.
            string reportKey = _rowKeys[rowIndex];
            Assert.IsNotNull(reportKey, "a MissingClip row must be a reported miss: " + context);
            StringAssert.EndsWith("|" + value.ExpectedClipPath, reportKey, "report names the expected path: " + context);
            missingRowKeys.Add(reportKey);
        }

        Assert.IsTrue(sawMissing, "expected at least one MissingClip in the Interlude matrix");

        HashSet<string> reported = AssertReportedMissesAre(expectedMisses);
        foreach (string key in missingRowKeys)
            Assert.IsTrue(reported.Contains(key), "MissingClip row was not reported with id+path: " + key);
    }

    /// <summary>
    /// The reported bug: Sonic Focus (skill 8, SpAtk06) with a sword must play and finish as the
    /// shared hand gesture.
    /// </summary>
    [Test]
    public void Sonic_focus_with_a_sword_plays_and_awaits_the_shared_gesture()
    {
        HashSet<string> expectedMisses = ExpectedMisses(new[] { ("SpAtk06_1HS", "MFighter", 8), ("SpAtk06_1HS", "MFighter", 8) });
        CombatPhaseResolution? phase = SkillAnimationResolver.ResolveCombatPhaseForTrigger(
            "SpAtk06_1HS", "MFighter", 8, TemplateHasState, _misses);
        Assert.IsTrue(phase.HasValue, "Sonic Focus sword phase must resolve");
        Assert.AreEqual("SpAtk06_hand", phase.Value.StateName, "Sonic Focus sword phase name");
        Assert.IsTrue(phase.Value.IsPlayable, "Sonic Focus sword phase must play: " + phase.Value);
        Assert.AreEqual(
            phase.Value.StateName,
            SkillAnimationResolver.ResolveCombatPhase("SpAtk06_1HS", "MFighter", 8, TemplateHasState, _misses).StateName,
            "play side must agree with the await side");

        AssertReportedMissesAre(expectedMisses);
    }

    /// <summary>
    /// Touch of Death (skill 342) is the targeted X-path case from the report: it must resolve to
    /// the same shared gesture on the play and the await side.
    /// </summary>
    [Test]
    public void Touch_of_death_target_phase_agrees_on_both_sides()
    {
        string[] stems = SkillAnimationResolver.GetSpAtkPhaseStems(342, 1);
        Assert.IsNotNull(stems, "skill 342 has no SpAtk phase");
        Assert.Greater(stems.Length, 0, "skill 342 has no SpAtk phase");

        var touchCalls = new List<(string, string, int)>();
        foreach (string stem in stems)
        {
            foreach (PlayerAnimWeapon weapon in new[] { PlayerAnimWeapon.OneHS, PlayerAnimWeapon.TwoHS })
            {
                string name = SkillAnimationResolver.ToTriggerPrefix(stem) + PlayerAnimStateMapBase.ToWeaponSuffix(weapon);
                touchCalls.Add((name, "MFighter", 342));
                touchCalls.Add((name, "MFighter", 342));
            }
        }
        HashSet<string> expectedMisses = ExpectedMisses(touchCalls);

        foreach (string stem in stems)
        {
            foreach (PlayerAnimWeapon weapon in new[] { PlayerAnimWeapon.OneHS, PlayerAnimWeapon.TwoHS })
            {
                string weaponToken = PlayerAnimStateMapBase.ToWeaponSuffix(weapon);
                string finalName = SkillAnimationResolver.ToTriggerPrefix(stem) + weaponToken;
                string play = SkillAnimationResolver.ResolveCombatPhase(finalName, "MFighter", 342, TemplateHasState, _misses).StateName;
                CombatPhaseResolution? phase = SkillAnimationResolver.ResolveCombatPhaseForTrigger(
                    finalName, "MFighter", 342, TemplateHasState, _misses);

                if (!phase.HasValue)
                {
                    // Not a combat state at all: both sides keep the raw trigger name.
                    Assert.AreEqual(finalName, play, "raw trigger skill=342 " + finalName);
                    continue;
                }

                Assert.AreEqual(phase.Value.StateName, play, "skill=342 " + finalName);
            }
        }

        AssertReportedMissesAre(expectedMisses);
    }

    static List<MatrixCase> BuildMatrix()
    {
        var rows = new List<MatrixCase>();
        Assert.NotNull(_skills.Skills, "skillgrp table not loaded");

        foreach (KeyValuePair<int, Dictionary<int, Skillgrp>> skill in _skills.Skills)
        {
            foreach (KeyValuePair<int, Skillgrp> byLevel in skill.Value)
            {
                AnimationCombo combo = _skills.GetAnimComboBySkillId(skill.Key, byLevel.Key);
                if (combo == null)
                    continue;

                foreach (string phaseToken in SkillAnimationDatabase.GetOrderedSpAtkPhases(combo))
                {
                    if (!TryReadSpAtkStem(phaseToken, out string stem))
                        continue;

                    foreach (string race in SkillAnimationDatabase.AllSpAtkRaceTokens())
                    {
                        foreach (PlayerAnimWeapon weapon in Weapons)
                        {
                            string weaponToken = PlayerAnimStateMapBase.ToWeaponSuffix(weapon);
                            rows.Add(new MatrixCase
                            {
                                SkillId = skill.Key,
                                Level = byLevel.Key,
                                Phase = stem,
                                WeaponToken = weaponToken,
                                Race = race,
                                FinalName = stem + "_" + weaponToken,
                            });
                        }
                    }
                }
            }
        }

        return rows;
    }

    static bool TemplateHasState(string stateName)
    {
        if (string.IsNullOrEmpty(stateName))
            return false;
        if (_templateHasStateCache.TryGetValue(stateName, out bool cached))
            return cached;

        // Player_Basic is the shared template every race override replaces clips inside, so its
        // state set is the state set a player animator has.
        bool has = _templateStates.Contains(stateName);
        _templateHasStateCache[stateName] = has;
        return has;
    }

    static bool TryReadSpAtkStem(string phaseToken, out string stem)
    {
        stem = null;
        if (string.IsNullOrEmpty(phaseToken))
            return false;

        string probe = phaseToken.Trim();
        if (probe.IndexOf("AnimName", StringComparison.OrdinalIgnoreCase) >= 0)
            probe = probe.Replace("AnimName", string.Empty, StringComparison.OrdinalIgnoreCase);
        if (probe.IndexOf("SpAtk", StringComparison.OrdinalIgnoreCase) < 0)
            return false;
        if (!PlayerSpAtkAnim.TryParse(probe + "_hand", out _, out _, out string stateName))
            return false;

        int split = stateName.LastIndexOf('_');
        if (split <= 0)
            return false;

        stem = stateName.Substring(0, split);
        return true;
    }

    static string Describe(MatrixCase row, string playState, string awaitName)
    {
        return "skill=" + row.SkillId + " lv=" + row.Level
            + " phase=" + row.Phase + " weapon=" + row.WeaponToken + " body=" + row.Race
            + " play=" + (playState ?? "<null>") + " await=" + (awaitName ?? "<null>");
    }

    // ---- #2156 review P2.8: independent oracle (AnimTween + take mapping + Resources inventory) ----

    /// <summary>Race folder token (a path segment, e.g. MFighter) → Resources take names present.</summary>
    static Dictionary<string, HashSet<string>> _clipInventory;

    static void BuildClipInventory()
    {
        _clipInventory = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (string guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/Resources/Data/Animations" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string file = System.IO.Path.GetFileNameWithoutExtension(path);
            int ao = file.IndexOf(".ao_", StringComparison.Ordinal);
            if (ao < 0)
                continue;
            string take = file.Substring(ao + 4);
            foreach (string segment in path.Split('/'))
            {
                if (!_clipInventory.TryGetValue(segment, out HashSet<string> takes))
                {
                    takes = new HashSet<string>(StringComparer.Ordinal);
                    _clipInventory[segment] = takes;
                }

                takes.Add(take);
            }
        }
    }

    /// <summary>
    /// Whether the original catalog has an imported SpAtk take for this state and body, from the data
    /// alone: AnimTween sequence (with the LineageWarrior alias), the take mapping table, and the clip
    /// files under Resources. Does not call SkillAnimationDatabase.
    /// </summary>
    static bool OracleClipExists(string stateName, string race)
    {
        string take = OracleTakeName(stateName, race, out bool hasSequence);
        return hasSequence && _clipInventory.TryGetValue(race, out HashSet<string> takes) && takes.Contains(take);
    }

    /// <summary>The Resources take name the original data routes this SpAtk state to (no inventory check).</summary>
    static string OracleTakeName(string stateName, string race, out bool hasSequence)
    {
        hasSequence = false;
        if (!PlayerSpAtkAnim.TryResolve(stateName, out string normalized) ||
            !PlayerSpAtkAnim.TryParse(normalized, out int number, out PlayerAnimWeapon weapon, out _))
            return null;

        string weaponToken = PlayerAnimStateMapBase.ToWeaponSuffix(weapon);
        string weaponLower = string.IsNullOrEmpty(weaponToken) ? "hand" : weaponToken.TrimStart('_').ToLowerInvariant();
        string meshAnim = race + "_anim";
        if (!LineageWarriorAnimAlias.TryWeaponIndex(weaponToken, out int slotWeapon))
            throw new InvalidOperationException(
                "Oracle: state " + stateName + " body " + race + ": weapon token '" + weaponToken +
                "' is not a retail weapon index (LineageWarriorAnimAlias.tsv)");
        if (!LineageWarriorAnimAlias.TryGetSpAtk(race, number, slotWeapon, out string query))
            return null;

        AnimTweenTable table = TablePacketServices.AnimTweens;
        if (table == null || table.Count == 0)
            throw new InvalidOperationException(
                "Oracle: state " + stateName + " body " + race + " meshAnim " + meshAnim +
                ": AnimTween table is not loaded (StreamingAssets/Data/Meta/AnimTween.txt)");
        if (!table.TryResolveExactSequence(meshAnim, query, out string sequence))
            return null;

        hasSequence = true;
        return InterludeAnimResourceTakeTable.ResourcesTakeName(meshAnim, sequence);
    }

    /// <summary>
    /// Interlude routes this weapon token and the bare hand onto the same original take (slot 6 of the
    /// LineageWarrior alias): the two states resolve to the same Resources take name.
    /// </summary>
    static bool OracleCollapsesToHand(string stateName, string handState, string race)
    {
        if (!PlayerSpAtkAnim.TryResolve(stateName, out string normalized) ||
            !PlayerSpAtkAnim.TryParse(normalized, out _, out PlayerAnimWeapon weapon, out _))
            return false;
        if (string.IsNullOrEmpty(PlayerAnimStateMapBase.ToWeaponSuffix(weapon)))
            return false;
        string weaponTake = OracleTakeName(stateName, race, out bool weaponHas);
        string handTake = OracleTakeName(handState, race, out bool handHas);
        return weaponHas && handHas && string.Equals(weaponTake, handTake, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A loader that answers from a function and records what it was asked (test double of the interface).</summary>
    sealed class RecordingClipLoader : IAnimationClipLoader
    {
        readonly Func<string, AnimationClip> _answer;
        public readonly List<string> Requested = new List<string>();

        public RecordingClipLoader(Func<string, AnimationClip> answer)
        {
            _answer = answer;
        }

        public AnimationClip Load(string resourcesPathWithoutExtension)
        {
            Requested.Add(resourcesPathWithoutExtension);
            return _answer(resourcesPathWithoutExtension);
        }
    }

    /// <summary>
    /// #2156 review P2.7: a clip the catalog proved missing is remembered only until the catalog is
    /// reinitialized through the table loader's path (InitializeSpAtkCatalog, called by TableInitializer);
    /// after that the same state loads. A cached clip that was destroyed is not served: it is resolved
    /// again through the loader.
    /// </summary>
    [Test]
    public void Catalog_reload_after_a_miss_loads_and_a_destroyed_cached_clip_is_reloaded()
    {
        var probe = new RecordingClipLoader(_ => null);
        string state = null;
        string race = null;
        try
        {
            SkillAnimationDatabase.InitializeSpAtkCatalog(probe);
            foreach (MatrixCase row in _matrix)
            {
                if (!PlayerSpAtkAnim.TryResolve(row.FinalName, out string candidate))
                    continue;
                int before = probe.Requested.Count;
                SkillAnimationDatabase.GetSpAtkCombatClip(candidate, row.Race);
                if (probe.Requested.Count > before)
                {
                    state = candidate;
                    race = row.Race;
                    break;
                }
            }

            Assert.IsNotNull(state, "no SpAtk state of the matrix reaches the clip loader");
            Assert.IsNull(SkillAnimationDatabase.GetSpAtkCombatClip(state, race), "a miss");
            int asked = probe.Requested.Count;
            Assert.IsNull(SkillAnimationDatabase.GetSpAtkCombatClip(state, race));
            Assert.AreEqual(asked, probe.Requested.Count, "the proven miss is remembered (no second load)");

            var made = new List<AnimationClip>();
            var present = new RecordingClipLoader(_ =>
            {
                var clip = new AnimationClip { name = "reloaded" };
                made.Add(clip);
                return clip;
            });
            SkillAnimationDatabase.InitializeSpAtkCatalog(present);
            AnimationClip loaded = SkillAnimationDatabase.GetSpAtkCombatClip(state, race);
            Assert.IsNotNull(loaded, "after the reload the same state loads");

            UnityEngine.Object.DestroyImmediate(loaded);
            AnimationClip again = SkillAnimationDatabase.GetSpAtkCombatClip(state, race);
            Assert.IsTrue(again != null, "a destroyed cached clip is resolved again, not served");
            Assert.AreEqual(2, made.Count, "the loader was asked again for the destroyed clip");
            foreach (AnimationClip clip in made)
            {
                if (clip != null)
                    UnityEngine.Object.DestroyImmediate(clip);
            }
        }
        finally
        {
            SkillAnimationDatabase.InitializeSpAtkCatalog(new ResourcesAnimationClipLoader());
        }
    }
}
