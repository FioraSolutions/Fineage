using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>FIN-476: skill hit rows use spell vs weapon presentation from skillgrp, not delivery shape.</summary>
public sealed class SkillHitPresentationKindEditModeTests
{
    const int CasterId = 950001;
    const int TargetId = 950002;
    const int MissingSkillId = 9_999_999;

    const int Hurricane = 1239;
    const int WindStrike = 1177;
    const int IceBolt = 1184;
    const int PowerStrike = 3;
    const int PowerShot = 56;
    const int NpcSonicBlaster = 4573;
    const int NpcStrike = 4032;
    const int StriderSiegeAssault = 325;
    const int SwordSymphony = 98;
    const int ItemHurricane = 3168;

    const byte FlagSoulshot = 0x10;

    static readonly string RepoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
    static readonly string TreesPath = Path.Combine(RepoRoot, "l2-unity/docs/interlude-ref/skills/player-skill-trees.json");

    HitPresentationFixture _fx;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void SetUp() => _fx = new HitPresentationFixture(CasterId, TargetId);

    [TearDown]
    public void TearDown()
    {
        _fx?.Dispose();
        _fx = null;
    }

    [Test]
    public void T1_Hurricane_projectile_gated_spell_rows_no_weapon_impact()
    {
        MagicSkillUseDto use = _fx.PlayerUse(Hurricane, "MMagic");
        SkillDeliveryPlan delivery = _fx.TimelineOf(use, creature: false).Delivery;
        Assert.AreEqual(SkillDeliveryShape.Projectile, delivery.Shape);
        Assert.AreEqual(SkillHitPresentation.Spell, _fx.Resolve(use));

        _fx.ResetRecorder();
        _fx.Hits.DeliverSkillCastRows(_fx.Caster, Hurricane, 1, _fx.DamageRows(), delivery);
        _fx.AssertSpellRowsOnly(rowCount: 1);
    }

    [Test]
    public void T1b_Hurricane_soulshot_charged_spell_rows_do_not_consume_or_weapon_impact()
    {
        MagicSkillUseDto use = _fx.PlayerUse(Hurricane, "MMagic");
        SkillDeliveryPlan delivery = _fx.TimelineOf(use, creature: false).Delivery;
        _fx.Caster.IsSoulshotCharged = true;
        Hit[] rows = { new Hit(TargetId, 51, FlagSoulshot) };

        _fx.ResetRecorder();
        _fx.Hits.DeliverSkillCastRows(_fx.Caster, Hurricane, 1, rows, delivery);

        Assert.IsTrue(_fx.Caster.IsSoulshotCharged, "spell rows must not consume soulshot on the mob impact path");
        _fx.AssertSpellRowsOnly(rowCount: 1);
    }

    [Test]
    public void T2_Wind_Strike_projectile_spell_rows()
    {
        MagicSkillUseDto use = _fx.PlayerUse(WindStrike, "MMagic");
        SkillDeliveryPlan delivery = _fx.TimelineOf(use, creature: false).Delivery;
        Assert.AreEqual(SkillDeliveryShape.Projectile, delivery.Shape);

        _fx.ResetRecorder();
        _fx.Hits.DeliverSkillCastRows(_fx.Caster, WindStrike, 1, _fx.DamageRows(), delivery);
        _fx.AssertSpellRowsOnly(1);
    }

    [Test]
    public void T3_Ice_Bolt_server_impact_spell_rows_unchanged()
    {
        MagicSkillUseDto use = _fx.PlayerUse(IceBolt, "MMagic");
        SkillDeliveryPlan delivery = _fx.TimelineOf(use, creature: false).Delivery;
        Assert.AreEqual(SkillDeliveryShape.ServerImpact, delivery.Shape);

        _fx.ResetRecorder();
        _fx.Hits.DeliverSkillCastRows(_fx.Caster, IceBolt, 1, _fx.DamageRows(), delivery);
        _fx.AssertSpellRowsOnly(1);
    }

    [Test]
    public void T4_Power_Strike_animation_contact_weapon_rows()
    {
        MagicSkillUseDto use = _fx.PlayerUse(PowerStrike, "MFighter");
        SkillDeliveryPlan delivery = _fx.TimelineOf(use, creature: false).Delivery;
        Assert.AreEqual(SkillDeliveryShape.AnimationContact, delivery.Shape);
        Assert.AreEqual(SkillHitPresentation.WeaponStrike, _fx.Resolve(use));

        _fx.ResetRecorder();
        _fx.Hits.DeliverSkillCastRows(_fx.Caster, PowerStrike, 1, _fx.DamageRows(), delivery);
        _fx.AssertWeaponRows(1);
    }

    [Test]
    public void T5_Power_Shot_physical_bow_weapon_rows()
    {
        MagicSkillUseDto use = _fx.PlayerUse(PowerShot, "MFighter");
        SkillDeliveryPlan delivery = _fx.TimelineOf(use, creature: false).Delivery;
        Assert.AreEqual(SkillDeliveryShape.AnimationContact, delivery.Shape);
        Assert.AreEqual(SkillHitPresentation.WeaponStrike, _fx.Resolve(use));

        _fx.ResetRecorder();
        _fx.Hits.DeliverSkillCastRows(_fx.Caster, PowerShot, 1, _fx.DamageRows(), delivery);
        _fx.AssertWeaponRows(1);
    }

    [Test]
    public void T6_Creature_projectile_npc_skill_spell_on_gated_and_fallback()
    {
        MonsterEntity monster = _fx.SpawnMonster(CasterId + 10);
        MagicSkillUseDto use = _fx.CreatureUse(monster, NpcSonicBlaster);
        SkillDeliveryPlan delivery = _fx.TimelineOf(use, creature: true).Delivery;
        Assert.AreEqual(SkillDeliveryShape.Projectile, delivery.Shape);
        Assert.AreEqual(SkillHitPresentation.Spell, _fx.Resolve(monster, NpcSonicBlaster, 1));

        _fx.ResetRecorder();
        _fx.Hits.DeliverSkillCastRows(monster, NpcSonicBlaster, 1, _fx.DamageRows(), delivery);
        _fx.AssertSpellRowsOnly(1);

        _fx.ResetRecorder();
        _fx.Hits.ApplySkillHitRows(monster, NpcSonicBlaster, 1, _fx.DamageRows());
        _fx.AssertSpellRowsOnly(1);
    }

    [Test]
    public void T7_Creature_server_impact_npc_skill_spell_on_both_paths()
    {
        MonsterEntity monster = _fx.SpawnMonster(CasterId + 11);
        MagicSkillUseDto use = _fx.CreatureUse(monster, NpcStrike);
        SkillDeliveryPlan delivery = _fx.TimelineOf(use, creature: true).Delivery;
        Assert.AreEqual(SkillDeliveryShape.ServerImpact, delivery.Shape);
        Assert.AreEqual(SkillHitPresentation.Spell, _fx.Resolve(monster, NpcStrike, 1));

        _fx.ResetRecorder();
        _fx.Hits.DeliverSkillCastRows(monster, NpcStrike, 1, _fx.DamageRows(), delivery);
        _fx.AssertSpellRowsOnly(1);

        _fx.ResetRecorder();
        _fx.Hits.ApplySkillHitRows(monster, NpcStrike, 1, _fx.DamageRows());
        _fx.AssertSpellRowsOnly(1);
    }

    [Test]
    public void T8_Strider_Siege_Assault_physical_server_impact_weapon_strike()
    {
        MagicSkillUseDto use = _fx.PlayerUse(StriderSiegeAssault, "MFighter");
        SkillDeliveryPlan delivery = _fx.TimelineOf(use, creature: false).Delivery;
        Assert.AreEqual(SkillDeliveryShape.ServerImpact, delivery.Shape);
        Assert.AreEqual(SkillHitPresentation.WeaponStrike, _fx.Resolve(use));

        _fx.ResetRecorder();
        _fx.Hits.DeliverSkillCastRows(_fx.Caster, StriderSiegeAssault, 1, _fx.DamageRows(), delivery);
        _fx.AssertWeaponRows(1);
    }

    [Test]
    public void T9_Cast_style_is_magic_zero_player_skills_stay_spell_rows()
    {
        foreach (int skillId in new[] { SwordSymphony, ItemHurricane })
        {
            MagicSkillUseDto use = _fx.PlayerUse(skillId, "MFighter");
            Assert.AreEqual(SkillHitPresentation.Spell, _fx.Resolve(use));
            _fx.ResetRecorder();
            _fx.Hits.PresentSkillHitRows(_fx.Caster, skillId, 1, _fx.DamageRows(), "test");
            _fx.AssertSpellRowsOnly(1);
        }
    }

    [Test]
    public void T10_Missing_skillgrp_row_on_player_logs_error_and_spell_rows()
    {
        LogAssert.Expect(LogType.Error, new Regex("\\[Skill\\].*skillId=" + MissingSkillId + ".*level=3"));
        _fx.ResetRecorder();
        _fx.Hits.PresentSkillHitRows(_fx.Caster, MissingSkillId, 3, _fx.DamageRows(), "test");
        _fx.AssertSpellRowsOnly(1);
    }

    [Test]
    public void T12b_Monster_missing_skillgrp_row_spell_without_error_log()
    {
        MonsterEntity monster = _fx.SpawnMonster(CasterId + 12);
        Assert.AreEqual(SkillHitPresentation.Spell,
            SkillHitPresentationResolver.Resolve(monster, MissingSkillId, 1, out _));
        _fx.ResetRecorder();
        _fx.Hits.PresentSkillHitRows(monster, MissingSkillId, 1, _fx.DamageRows(), "test");
        _fx.AssertSpellRowsOnly(1);
    }

    [Test]
    public void T11_Each_path_presents_every_row_once_and_hp_drop_is_fully_booked()
    {
        Hit[] rows = { new Hit(TargetId, 30, 0), new Hit(TargetId + 1, 40, 0) };
        Entity extra = _fx.RegisterTarget(TargetId + 1);

        DeliverOnce("gated-magic", () =>
        {
            MagicSkillUseDto use = _fx.PlayerUse(Hurricane, "MMagic");
            SkillDeliveryPlan delivery = _fx.TimelineOf(use, creature: false).Delivery;
            _fx.Hits.DeliverSkillCastRows(_fx.Caster, Hurricane, 1, rows, delivery);
        }, rows, extra);

        DeliverOnce("fallback-magic", () => _fx.Hits.ApplySkillHitRows(_fx.Caster, Hurricane, 1, rows), rows, extra);

        DeliverOnce("gated-physical", () =>
        {
            MagicSkillUseDto use = _fx.PlayerUse(PowerStrike, "MFighter");
            SkillDeliveryPlan delivery = _fx.TimelineOf(use, creature: false).Delivery;
            _fx.Hits.DeliverSkillCastRows(_fx.Caster, PowerStrike, 1, rows, delivery);
        }, rows, extra);

        DeliverOnce("fallback-physical", () => _fx.Hits.ApplySkillHitRows(_fx.Caster, PowerStrike, 1, rows), rows, extra);
    }

    void DeliverOnce(string path, Action deliver, Hit[] rows, Entity extraTarget)
    {
        _fx.ResetRecorder();
        deliver();
        Assert.AreEqual(rows.Length, _fx.Rec.Reactions.Count, path);
        Assert.AreEqual(0, _fx.RemoteBookedSwingCount(_fx.Caster.Identity.Id), path);
        Assert.AreEqual(0f, CombatPipelineRuntime.Pipeline.OnHpDrop(_fx.Target, TargetId, 30f), path + " tgt1");
        Assert.AreEqual(0f, CombatPipelineRuntime.Pipeline.OnHpDrop(extraTarget, TargetId + 1, 40f), path + " tgt2");
    }

    [Test]
    public void T12_delivery_shape_does_not_change_hit_presentation()
    {
        var userGo = new GameObject("remote-user");
        _fx.TrackSpawned(userGo);
        var user = userGo.AddComponent<UserEntity>();
        user.Identity = new EntityIdentity { Id = CasterId + 99 };

        var npcGo = new GameObject("npc");
        _fx.TrackSpawned(npcGo);
        var npc = npcGo.AddComponent<NpcEntity>();
        npc.Identity = new EntityIdentity { Id = CasterId + 98 };

        MonsterEntity monster = _fx.SpawnMonster(CasterId + 97);

        var casters = new (string Name, Entity Caster, bool PlayerPawn)[]
        {
            ("User", user, true),
            ("Player", _fx.Caster, true),
            ("Npc", npc, false),
            ("Creature", monster, false),
        };
        var kinds = new (string Name, int SkillId)[]
        {
            ("Magic", Hurricane),
            ("Physical", PowerStrike),
            ("MissingRow", MissingSkillId),
        };

        int deliveries = 0;
        foreach (var caster in casters)
        {
            foreach (var kind in kinds)
            {
                foreach (SkillDeliveryShape shape in Enum.GetValues(typeof(SkillDeliveryShape)))
                {
                    string label = caster.Name + "/" + kind.Name + "/" + shape;
                    if (kind.Name == "MissingRow" && caster.PlayerPawn)
                        LogAssert.Expect(LogType.Error, new Regex("\\[Skill\\].*skillId=" + MissingSkillId + ".*level=1"));

                    var delivery = new SkillDeliveryPlan(
                        shape,
                        true,
                        shape == SkillDeliveryShape.AnimationContact,
                        shape == SkillDeliveryShape.Projectile);
                    _fx.ResetRecorder();
                    _fx.Hits.DeliverSkillCastRows(caster.Caster, kind.SkillId, 1, _fx.DamageRows(), delivery);
                    deliveries++;

                    bool weapon = caster.PlayerPawn && kind.Name == "Physical";
                    if (weapon)
                        _fx.AssertWeaponRows(1);
                    else
                        _fx.AssertSpellRowsOnly(1);
                    Assert.AreEqual(1, _fx.Rec.Reactions.Count, label);
                }
            }
        }

        Assert.AreEqual(casters.Length * kinds.Length * Enum.GetValues(typeof(SkillDeliveryShape)).Length, deliveries);
    }

    [Test]
    public void PlayerCastKindOf_matches_hit_presentation_for_learned_player_skills()
    {
        if (!File.Exists(TreesPath))
        {
            Assert.Fail("player-skill-trees.json missing at " + TreesPath);
            return;
        }

        string json = File.ReadAllText(TreesPath);
        TreesFile trees = JsonUtility.FromJson<TreesFile>(json);
        var seen = new HashSet<int>();
        int compared = 0;
        int songsCompared = 0;
        foreach (TreeRow tree in trees.trees)
        {
            if (tree?.skills == null)
                continue;
            foreach (SkillRow row in tree.skills)
            {
                if (row == null || !seen.Add(row.skillId))
                    continue;
                MagicSkillUseDto use = _fx.PlayerUse(row.skillId, "MFighter", row.level > 0 ? row.level : 1);
                if (use.SkillGrp == null)
                    continue;
                SkillHitPresentation fromKind = SkillHitPresentationResolver.ResolveForPlayerCastKind(use);
                SkillHitPresentation fromResolver = SkillHitPresentationResolver.Resolve(_fx.Caster, row.skillId, use.SkillLvl, out _);
                // is_magic 3 (songs/dances): plan kind is Physical, hit presentation is Spell by design.
                bool song = use.SkillGrp.IsMagic == 3;
                SkillHitPresentation expected = song ? SkillHitPresentation.Spell : fromKind;
                Assert.AreEqual(expected, fromResolver,
                    "skillId=" + row.skillId + " level=" + use.SkillLvl + " is_magic=" + use.SkillGrp.IsMagic);
                if (song)
                    songsCompared++;
                compared++;
            }
        }

        Assert.Greater(compared, 100, "expected at least ~107 player tree skills with skillgrp rows");
        Assert.Greater(songsCompared, 0, "expected at least one is_magic == 3 song/dance skill to be compared");
    }

    [Serializable]
    class TreesFile
    {
        public TreeRow[] trees;
    }

    [Serializable]
    class TreeRow
    {
        public int classId;
        public SkillRow[] skills;
    }

    [Serializable]
    class SkillRow
    {
        public int skillId;
        public int level;
    }

    sealed class HitPresentationFixture : IDisposable
    {
        public readonly PlayerEntity Caster;
        public readonly Entity Target;
        public Entity SecondTarget;
        public readonly HitManager Hits;
        internal readonly CombatPipelineRecorder Rec = new CombatPipelineRecorder();

        readonly GameObject _worldGo;
        readonly World _world;
        readonly WorldEntityRegistry<Entity> _entities = new WorldEntityRegistry<Entity>();
        readonly List<GameObject> _spawned = new List<GameObject>();

        public HitPresentationFixture(int casterId, int targetId)
        {
            CombatPipelineRuntime.BindPipelineForEditModeTests(
                new CombatEventPipeline(Rec, Rec, () => Rec.Now));

            InstallEditModeHitLabelCanvas();
            _worldGo = new GameObject("skill-hit-world");
            _world = _worldGo.AddComponent<World>();
            SetWorldField("_entities", _entities);

            var casterGo = new GameObject("caster");
            Caster = casterGo.AddComponent<PlayerEntity>();
            Caster.Identity = new EntityIdentity { Id = casterId };
            _entities.RegisterPlayer(casterId, Caster);

            Target = SpawnTarget(targetId);
            SecondTarget = Target;

            var hitsGo = new GameObject("hits");
            Hits = hitsGo.AddComponent<HitManager>();
            SetHitsField("_world", _world);
            HitPacketServices.Bind(hits: Hits);

            SkillCastPipeline.TestDeliverSink = null;
        }

        public MagicSkillUseDto PlayerUse(int skillId, string race, int level = 1)
        {
            var use = new MagicSkillUseDto();
            use.InitFromNet(Caster.Identity.Id, Target.Identity.Id, skillId, level, 1200, 2200, 0, 0, 0, 0, 0, 0, 0);
            return use;
        }

        public MagicSkillUseDto CreatureUse(Entity caster, int skillId, int level = 1)
        {
            var use = new MagicSkillUseDto();
            use.InitFromNet(caster.Identity.Id, Target.Identity.Id, skillId, level, 1200, 2200, 0, 0, 0, 0, 0, 0, 0);
            return use;
        }

        public MonsterEntity SpawnMonster(int objectId)
        {
            var go = new GameObject("monster-" + objectId);
            var monster = go.AddComponent<MonsterEntity>();
            monster.Identity = new EntityIdentity { Id = objectId };
            _entities.RegisterNpc(objectId, monster);
            _spawned.Add(go);
            return monster;
        }

        public void TrackSpawned(GameObject go) => _spawned.Add(go);

        public Entity SpawnTarget(int objectId)
        {
            var go = new GameObject("target-" + objectId);
            var entity = go.AddComponent<UserEntity>();
            entity.Identity = new EntityIdentity { Id = objectId };
            entity.Appearance = new Appearance { CollisionHeight = 24f };
            entity.Status = new Status();
            _entities.TryRegisterUser(objectId, entity);
            return entity;
        }

        public Entity RegisterTarget(int objectId)
        {
            SecondTarget = SpawnTarget(objectId);
            return SecondTarget;
        }

        public SkillHitPresentation Resolve(MagicSkillUseDto use) =>
            SkillHitPresentationResolver.Resolve(Caster, use.SkillId, use.SkillLvl, out _);

        public SkillHitPresentation Resolve(Entity caster, int skillId, int level) =>
            SkillHitPresentationResolver.Resolve(caster, skillId, level, out _);

        public SkillTimelinePlan TimelineOf(MagicSkillUseDto use, bool creature)
        {
            string race = RaceOf(use);
            using var timing = new SkillPlanRealTiming(use.AttackerObjId, race);
            SkillPlanKind kind;
            AnimationCombo combo;
            if (creature)
            {
                // Production creature cast (EntityActionSkill.ExecuteCreatureSkill): Magic plan with the explicit no-body combo.
                SkillExecutionPlanResolver.CastComboOf(use); // the skillgrp row is required, as for every cast
                kind = SkillPlanKind.Magic;
                combo = SkillExecutionPlanResolver.NoBodyAnimationCombo(use.SkillGrp.Animation);
            }
            else
            {
                kind = SkillExecutionPlanResolver.PlayerCastKindOf(use);
                combo = SkillExecutionPlanResolver.CastComboOf(use);
            }
            SkillExecutionPlan plan = timing.Build(use, kind, combo.GetAnimCycle(), () => DualBody(timing));
            SkillCastSnapshot snap = SkillCastSnapshot.Capture(
                new SkillCastId(use.AttackerObjId, 1),
                use,
                new SkillActorProfile(new EntityHandle(use.AttackerObjId, 1), race, timing.WeaponToken, creature),
                () => SkillCastTargetCapture.FromMagic(use, use.AttackerObjId));
            return SkillTimelinePlanResolver.Build(snap, plan);
        }

        static SkillBodyProfile DualBody(SkillPlanRealTiming fixture) =>
            new SkillBodyProfile(
                new EntityHandle(fixture.ObjectId, 1), fixture.Race, fixture.WeaponToken, _ => true, _ => null,
                new SkillAnimationMissLog(new UnityConsoleMissSink()));

        static string RaceOf(MagicSkillUseDto use)
        {
            if (use.SkillId == WindStrike || use.SkillId == Hurricane || use.SkillId == IceBolt)
                return "MMagic";
            return "MFighter";
        }

        public Hit[] DamageRows() => new[] { new Hit(Target.Identity.Id, 42, 0) };

        public void ResetRecorder()
        {
            Rec.Cues.Clear();
            Rec.Reactions.Clear();
            Rec.Now = 0f;
            CombatPipelineRuntime.Pipeline.Clear();
        }

        public void AssertSpellRowsOnly(int rowCount)
        {
            Assert.AreEqual(0, Rec.WeaponImpactCount());
            Assert.AreEqual(rowCount, Rec.Reactions.Count);
        }

        public void AssertWeaponRows(int rowCount)
        {
            Assert.GreaterOrEqual(Rec.WeaponImpactCount(), rowCount);
            Assert.AreEqual(rowCount, Rec.Reactions.Count);
        }

        public int RemoteBookedSwingCount(int attackerId)
        {
            FieldInfo remote = typeof(HitManager).GetField("_remoteHits", BindingFlags.Instance | BindingFlags.NonPublic);
            var dict = (System.Collections.IDictionary)remote.GetValue(Hits);
            return dict.Contains(attackerId) ? 1 : 0;
        }

        GameObject _labelCanvasGo;
        FieldInfo _labelCanvasField;
        FieldInfo _labelFontField;
        Font _labelFontBefore;

        /// <summary>
        /// AttackHitLabel.EnsureCanvas calls DontDestroyOnLoad, which throws in EditMode. Pre-install the canvas and font
        /// so the production label path runs without creating its persistent canvas.
        /// </summary>
        void InstallEditModeHitLabelCanvas()
        {
            const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
            _labelCanvasField = typeof(AttackHitLabel).GetField("_canvas", Static);
            _labelFontField = typeof(AttackHitLabel).GetField("_font", Static);
            _labelFontBefore = (Font)_labelFontField.GetValue(null);
            if (_labelCanvasField.GetValue(null) as Canvas != null)
                return;
            _labelCanvasGo = new GameObject("editmode-hit-label-canvas");
            _labelCanvasField.SetValue(null, _labelCanvasGo.AddComponent<Canvas>());
            if (_labelFontBefore == null)
                _labelFontField.SetValue(null, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        }

        void RestoreEditModeHitLabelCanvas()
        {
            if (_labelCanvasGo == null)
                return;
            _labelCanvasField.SetValue(null, null);
            _labelFontField.SetValue(null, _labelFontBefore);
            UnityEngine.Object.DestroyImmediate(_labelCanvasGo);
            _labelCanvasGo = null;
        }

        void SetWorldField(string name, object value)
        {
            FieldInfo field = typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            field.SetValue(_world, value);
        }

        void SetHitsField(string name, object value)
        {
            FieldInfo field = typeof(HitManager).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            field.SetValue(Hits, value);
        }

        public void Dispose()
        {
            SkillCastPipeline.TestDeliverSink = null;
            HitPacketServices.Bind(hits: null);
            CombatPipelineRuntime.ClearPipelineForEditModeTests();
            if (Caster != null)
                UnityEngine.Object.DestroyImmediate(Caster.gameObject);
            if (Target != null)
                UnityEngine.Object.DestroyImmediate(Target.gameObject);
            if (SecondTarget != null && SecondTarget != Target)
                UnityEngine.Object.DestroyImmediate(SecondTarget.gameObject);
            if (Hits != null)
                UnityEngine.Object.DestroyImmediate(Hits.gameObject);
            if (_worldGo != null)
                UnityEngine.Object.DestroyImmediate(_worldGo);
            foreach (GameObject go in _spawned)
            {
                if (go != null)
                    UnityEngine.Object.DestroyImmediate(go);
            }

            _spawned.Clear();
            RestoreEditModeHitLabelCanvas();
        }

        internal sealed class CombatPipelineRecorder : ICombatSoundSink, ICombatReactionSink
        {
            public readonly List<CombatSoundCue> Cues = new List<CombatSoundCue>();
            public readonly List<string> Reactions = new List<string>();
            public float Now;

            public bool Play(CombatSoundCue cue)
            {
                Cues.Add(cue);
                return true;
            }

            public void ShowHitReaction(object target, int targetId, bool crit, bool shielded) =>
                Reactions.Add(targetId + (crit ? ":crit" : "") + (shielded ? ":shield" : ""));

            public int WeaponImpactCount()
            {
                int n = 0;
                foreach (CombatSoundCue cue in Cues)
                {
                    if (cue.Kind == CombatCueKind.Impact || cue.Kind == CombatCueKind.ImpactCrit || cue.Kind == CombatCueKind.ShieldBlock)
                        n++;
                }

                return n;
            }
        }
    }
}