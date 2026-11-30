using NUnit.Framework;
using ProjectFrontier.Dungeon;
using ProjectFrontier.Farm;
using ProjectFrontier.Social;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ProjectFrontier.Combat.Tests
{
    /// <summary>
    /// Zero-allocation guard shared by the Combat no-alloc tests. Tolerates stray editor allocations: Unity's
    /// constraint counts every managed allocation on the main thread during the call, including editor/test-runner
    /// work unrelated to <paramref name="run"/> (#66, #76). Measured code that allocates does so every attempt, so it
    /// still fails; only a one-off stray allocation passes on a retry. Warm-up runs first (JIT and one-time init).
    /// </summary>
    internal static class AllocGuard
    {
        public static void AssertNoAlloc(System.Action run)
        {
            const int Attempts = 5;
            run(); run();
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    Assert.That(() => run(), Is.Not.AllocatingGCMemory());
                    return;
                }
                catch (AssertionException) when (attempt < Attempts)
                {
                    // Stray allocation: measure again.
                }
            }
        }
    }

    public class AllocGuardTests
    {
        [Test]
        public void AssertNoAlloc_StillFailsOnARealAllocation()
        {
            object sink = null;
            System.Action allocating = () => { for (int i = 0; i < 50; i++) sink = new int[16]; };
            Assert.Throws<AssertionException>(() => AllocGuard.AssertNoAlloc(allocating));
            Assert.IsNotNull(sink);
        }
    }

    public class PlayerCombatTests
    {
        [Test]
        public void Attack_ChainsThreeSwings_ThenStartsOver()
        {
            var p = new PlayerCombatState(100);
            Assert.AreEqual(0, p.TryAttack());
            Assert.AreEqual(-1, p.TryAttack(), "cooldown between swings");
            p.Tick(PlayerCombatState.AttackCooldown);
            Assert.AreEqual(1, p.TryAttack());
            p.Tick(PlayerCombatState.AttackCooldown);
            Assert.AreEqual(2, p.TryAttack(), "third swing is the finisher");
            p.Tick(PlayerCombatState.AttackCooldown * 1.6f);
            Assert.AreEqual(0, p.TryAttack(), "chain restarts after the finisher");
        }

        [Test]
        public void Attack_ChainResets_WhenThePlayerPauses()
        {
            var p = new PlayerCombatState(100);
            p.TryAttack();
            p.Tick(PlayerCombatState.ComboWindow + 0.01f);
            Assert.AreEqual(0, p.TryAttack());
        }

        [Test]
        public void Dodge_GivesInvulnerability_ThenCoolsDown()
        {
            var p = new PlayerCombatState(100);
            Assert.IsTrue(p.TryDodge());
            Assert.IsTrue(p.IsInvulnerable);
            Assert.AreEqual(0, p.TakeHit(30), "rolling through a hit takes no damage");
            Assert.AreEqual(100, p.Hp);
            Assert.IsFalse(p.CanAttack, "can't swing mid-roll");
            p.Tick(PlayerCombatState.DodgeDuration);
            Assert.IsFalse(p.IsDodging);
            Assert.IsFalse(p.TryDodge(), "cooldown");
            p.Tick(PlayerCombatState.DodgeCooldown);
            Assert.IsTrue(p.TryDodge());
        }

        [Test]
        public void TakeHit_GrantsMercyFrames()
        {
            var p = new PlayerCombatState(100);
            Assert.AreEqual(10, p.TakeHit(10));
            Assert.AreEqual(0, p.TakeHit(10), "no damage stacking right after a hit");
            p.Tick(PlayerCombatState.HurtInvulnerability);
            Assert.AreEqual(10, p.TakeHit(10));
            Assert.AreEqual(80, p.Hp);
        }

        [Test]
        public void Downed_AtZero_AndCantBeHealedBack()
        {
            var p = new PlayerCombatState(20);
            p.TakeHit(50);
            Assert.IsTrue(p.IsDowned);
            Assert.AreEqual(0, p.Hp);
            Assert.AreEqual(0, p.Heal(40));
            p.ResetFull(120);
            Assert.IsFalse(p.IsDowned);
            Assert.AreEqual(120, p.Hp);
        }

        [Test]
        public void Heal_CapsAtMax()
        {
            var p = new PlayerCombatState(100);
            p.TakeHit(15);
            Assert.AreEqual(15, p.Heal(40));
            Assert.AreEqual(100, p.Hp);
        }

        [Test]
        public void SetMaxHp_KeepsMissingHp()
        {
            var p = new PlayerCombatState(100);
            p.TakeHit(30);
            p.SetMaxHp(120);
            Assert.AreEqual(90, p.Hp);
            p.SetMaxHp(20);
            Assert.AreEqual(1, p.Hp, "never drops to zero from a gear change");
        }

        [Test]
        public void Hitstop_FreezesCombatTime_Briefly()
        {
            var h = new HitstopClock();
            Assert.AreEqual(0.016f, h.Scale(0.016f, 0.016f), 1e-6f);
            h.Trigger(1f);
            Assert.AreEqual(HitstopClock.MaxHitstop, h.Remaining, 1e-6f, "capped");
            Assert.AreEqual(0f, h.Scale(0.05f, 0.05f));
            h.Scale(0.1f, 0.1f);
            Assert.IsFalse(h.Active);
            Assert.AreEqual(0.02f, h.Scale(0.02f, 0.02f), 1e-6f);
        }
    }

    public class CombatMathTests
    {
        [Test]
        public void InSwing_HitsInFrontWithinRange_MissesBehind()
        {
            Assert.IsTrue(CombatMath.InSwing(0, 0, 1, 0, 1.2f, 0.2f, 0.4f));
            Assert.IsFalse(CombatMath.InSwing(0, 0, 1, 0, -1.2f, 0f, 0.4f), "behind");
            Assert.IsFalse(CombatMath.InSwing(0, 0, 1, 0, 3f, 0f, 0.4f), "out of reach");
            Assert.IsTrue(CombatMath.InSwing(0, 0, 1, 0, -0.2f, 0f, 0.4f), "overlapping the player always hits");
        }

        [Test]
        public void InSwing_ArcWidensForBigTargets()
        {
            // 70 degrees off the facing: outside a 60-degree half arc for a point, inside for the boss.
            float x = Mathf.Cos(70f * Mathf.Deg2Rad) * 1.4f, y = Mathf.Sin(70f * Mathf.Deg2Rad) * 1.4f;
            Assert.IsFalse(CombatMath.InSwing(0, 0, 1, 0, x, y, 0.01f));
            Assert.IsTrue(CombatMath.InSwing(0, 0, 1, 0, x, y, 1.0f));
        }

        [Test]
        public void Damage_ScalesWithWeaponMightAndFinisher()
        {
            int basic = CombatMath.PlayerDamage(0, 1f, 0);
            Assert.AreEqual(ForgeCatalog.Weapons[0].Power, basic);
            Assert.Greater(CombatMath.PlayerDamage(1, 1f, 0), basic);
            Assert.AreEqual(Mathf.RoundToInt(basic * 1.25f), CombatMath.PlayerDamage(0, 1.25f, 0));
            Assert.AreEqual(Mathf.RoundToInt(basic * CombatMath.ComboFinisherMultiplier), CombatMath.PlayerDamage(0, 1f, 2));
        }

        [Test]
        public void Armor_ReducesDamage_ButNeverToZero_AndAddsHp()
        {
            Assert.AreEqual(10, CombatMath.DamageTaken(10, 0));
            Assert.AreEqual(10 - ForgeCatalog.Armors[2].Power, CombatMath.DamageTaken(10, 2));
            Assert.AreEqual(1, CombatMath.DamageTaken(1, 2));
            Assert.AreEqual(0, CombatMath.DamageTaken(0, 2));
            Assert.AreEqual(CombatMath.BaseMaxHp + ForgeCatalog.Armors[1].BonusHp, CombatMath.PlayerMaxHp(1));
        }

        [Test]
        public void Roster_EveryEnemyTelegraphs_AndHasLoot()
        {
            foreach (EnemyDef d in EnemyRoster.All)
            {
                Assert.GreaterOrEqual(d.WindupSeconds, 0.4f, d.Id + " wind-up must be readable");
                Assert.Less(d.Damage, CombatMath.BaseMaxHp / 5, d.Id + " hits gently");
                Assert.IsNotNull(LootTables.Get(d.LootTableId), d.Id + " loot table");
            }
        }

        [Test]
        public void PickForFloor_IsDeterministic_AndFloor1HasNoSpitters()
        {
            var a = new DungeonRng(42);
            var b = new DungeonRng(42);
            for (int i = 0; i < 50; i++)
            {
                EnemyDef x = EnemyRoster.PickForFloor(1, a);
                Assert.AreSame(x, EnemyRoster.PickForFloor(1, b));
                Assert.AreNotEqual(EnemyKind.Sporecap, x.Kind);
                Assert.AreNotEqual(EnemyKind.MossbackWarden, x.Kind);
            }
        }
    }

    public class EnemyAiTests
    {
        private static EnemySenses See(float dist, float home = 0f) => new EnemySenses(true, dist, home);

        [Test]
        public void Brain_ChasesInAggro_WandersOutside()
        {
            var b = new EnemyBrain();
            b.Reset(EnemyRoster.Mossling);
            b.Think(See(4f));
            Assert.AreEqual(EnemyAction.Chase, b.Action);
            b.Think(new EnemySenses(false, 0f, 0f));
            Assert.AreEqual(EnemyAction.Wander, b.Action);
        }

        [Test]
        public void Brain_AttackRunsWindupStrikeRecover_AndCantBeInterruptedByThinking()
        {
            var b = new EnemyBrain();
            EnemyDef d = EnemyRoster.Mossling;
            b.Reset(d);
            b.Tick(1f);   // initial attack delay
            b.Think(See(0.5f));
            Assert.AreEqual(EnemyAction.Windup, b.Action);
            b.Think(See(10f));
            Assert.AreEqual(EnemyAction.Windup, b.Action, "committed");
            Assert.AreEqual(EnemyEvent.StrikeBegan, b.Tick(d.WindupSeconds));
            Assert.AreEqual(EnemyAction.Strike, b.Action);
            Assert.AreEqual(EnemyEvent.StrikeEnded, b.Tick(d.ActiveSeconds));
            Assert.AreEqual(EnemyAction.Recover, b.Action);
            b.Tick(d.RecoverSeconds);
            Assert.AreEqual(EnemyAction.Idle, b.Action);
            Assert.IsFalse(b.AttackReady, "cooldown after an attack");
        }

        [Test]
        public void Brain_HitStaggersLightEnemies_AndCancelsWindup()
        {
            var b = new EnemyBrain();
            b.Reset(EnemyRoster.Mossling);
            b.Tick(1f);
            b.Think(See(0.5f));
            Assert.AreEqual(EnemyAction.Windup, b.Action);
            b.TakeHit(5);
            Assert.AreEqual(EnemyAction.Stagger, b.Action);
            b.Tick(EnemyBrain.StaggerSeconds);
            Assert.AreEqual(EnemyAction.Idle, b.Action);
        }

        [Test]
        public void Brain_HeavyEnemiesDontFlinch_AndDeathIsReported()
        {
            var b = new EnemyBrain();
            b.Reset(EnemyRoster.MossbackWarden);
            b.Think(See(10f));
            EnemyAction before = b.Action;
            Assert.AreEqual(EnemyEvent.None, b.TakeHit(10));
            Assert.AreEqual(before, b.Action);
            Assert.AreEqual(EnemyEvent.Died, b.TakeHit(10000));
            Assert.IsTrue(b.IsDead);
            Assert.AreEqual(EnemyEvent.None, b.TakeHit(5), "dead stays dead");
        }

        [Test]
        public void Brain_LeashesHome_AndFinishesTheWalk()
        {
            var b = new EnemyBrain();
            EnemyDef d = EnemyRoster.Mossling;
            b.Reset(d);
            b.Think(See(2f, UtilityScorer.LeashRange(d) + 1f));
            Assert.AreEqual(EnemyAction.Return, b.Action);
            b.Think(See(2f, 3f));
            Assert.AreEqual(EnemyAction.Return, b.Action, "keeps walking home");
            b.Think(See(2f, 0.5f));
            Assert.AreEqual(EnemyAction.Chase, b.Action);
        }

        [Test]
        public void Brain_RangedKitesWhenCrowded()
        {
            var b = new EnemyBrain();
            EnemyDef d = EnemyRoster.Sporecap;
            b.Reset(d);
            b.Think(See(d.PreferredRange * 0.4f));
            Assert.AreEqual(EnemyAction.Kite, b.Action, "cooldown not ready yet: back off");
        }

        [Test]
        public void Brain_Think_DoesNotAllocate()
        {
            var b = new EnemyBrain();
            b.Reset(EnemyRoster.RubbleBeetle);
            System.Action action = () =>
            {
                for (int i = 0; i < 300; i++)
                {
                    b.Think(new EnemySenses(i % 3 != 0, i % 9, i % 4));
                    b.Tick(0.05f);
                }
            };
            AllocGuard.AssertNoAlloc(action);
        }

        [Test]
        public void Stagger_SpreadsThinkingAcrossFrames()
        {
            int[] perFrame = new int[4];
            for (int agent = 0; agent < 12; agent++)
            for (int frame = 0; frame < 4; frame++)
                if (StaggeredScheduler.ShouldThink(agent, frame)) perFrame[frame]++;
            CollectionAssert.AreEqual(new[] { 3, 3, 3, 3 }, perFrame);
            Assert.IsTrue(StaggeredScheduler.ShouldThink(5, 7, 1));
        }

        [Test]
        public void Steering_GoesAroundWalls_AndAwayFromCrowds()
        {
            // Open room with a wall column directly east of the agent.
            var l = new DungeonFloorLayout(12, 12, 1, 0, false);
            for (int x = 1; x < 11; x++)
            for (int y = 1; y < 11; y++)
                l.Set(x, y, DungeonCell.Floor);
            for (int y = 3; y < 8; y++) l.Set(7, y, DungeonCell.Wall);

            var s = new ContextSteering();
            s.Clear();
            s.AddInterest(Vector2.right, 1f);
            s.AddWallDanger(l, new Vector2(6.4f, 5.5f), 1f, 0.3f);
            Vector2 dir = s.Resolve();
            Assert.Greater(Mathf.Abs(dir.y), 0.4f, "slides around the wall");
            Assert.Greater(dir.x, -0.1f, "doesn't turn back");

            s.Clear();
            s.AddInterest(Vector2.right, 1f);
            s.AddDanger(Vector2.right, 0.9f);
            Vector2 crowd = s.Resolve();
            Assert.Less(Vector2.Dot(crowd, Vector2.right), 0.95f, "steps aside from a neighbour ahead");
        }

        [Test]
        public void Steering_ZeroWithNoInterest()
        {
            var s = new ContextSteering();
            s.Clear();
            Assert.AreEqual(Vector2.zero, s.Resolve());
        }
    }

    public class WardenTests
    {
        [Test]
        public void Warden_SlamsWhenClose_AfterATelegraph()
        {
            var w = new WardenPattern();
            w.Reset();
            w.Tick(0.05f, 2f, 1f);
            Assert.AreEqual(WardenMove.SlamWindup, w.Move);
            Assert.AreEqual(WardenEvent.None, w.Tick(WardenPattern.SlamWindupSeconds * 0.5f, 2f, 1f));
            Assert.Greater(w.WindupProgress, 0.3f);
            Assert.AreEqual(WardenEvent.SlamLanded, w.Tick(WardenPattern.SlamWindupSeconds, 2f, 1f));
            w.Tick(WardenPattern.StrikeSeconds, 2f, 1f);
            Assert.AreEqual(WardenMove.Recover, w.Move, "a window to hit back");
        }

        [Test]
        public void Warden_VolleysWhenThePlayerKeepsAway()
        {
            var w = new WardenPattern();
            w.Reset();
            WardenEvent ev = WardenEvent.None;
            for (int i = 0; i < 200 && ev == WardenEvent.None; i++) ev = w.Tick(0.05f, 8f, 1f);
            Assert.AreEqual(WardenEvent.VolleyFired, ev);
            Assert.AreEqual(WardenPattern.VolleyCount, w.CurrentVolleyCount);
            Assert.AreEqual(-WardenPattern.VolleySpreadDegrees * 0.5f, w.VolleyAngle(0), 1e-4f);
            Assert.AreEqual(WardenPattern.VolleySpreadDegrees * 0.5f, w.VolleyAngle(w.CurrentVolleyCount - 1), 1e-4f);
        }

        [Test]
        public void Warden_EnragesBelow40Percent()
        {
            var w = new WardenPattern();
            w.Reset();
            w.Tick(0.01f, 10f, 0.5f);
            Assert.IsFalse(w.Enraged);
            w.Tick(0.01f, 10f, 0.39f);
            Assert.IsTrue(w.Enraged);
            Assert.AreEqual(WardenPattern.EnragedVolleyCount, w.CurrentVolleyCount);
        }

        [Test]
        public void Warden_MixesInAVolley_AfterTwoSlams()
        {
            var w = new WardenPattern();
            w.Reset();
            int slams = 0;
            bool volley = false;
            for (int i = 0; i < 400 && !volley; i++)
            {
                WardenEvent e = w.Tick(0.05f, 2f, 1f);
                if (e == WardenEvent.SlamLanded) slams++;
                if (e == WardenEvent.VolleyFired) volley = true;
            }
            Assert.IsTrue(volley, "even when the player hugs it");
            Assert.AreEqual(2, slams);
        }

        [Test]
        public void Warden_ResetClearsEverything()
        {
            var w = new WardenPattern();
            w.Tick(0.01f, 2f, 0.1f);
            w.Reset();
            Assert.IsFalse(w.Enraged);
            Assert.AreEqual(WardenMove.Walk, w.Move);
            Assert.AreEqual(0, w.SlamsSinceVolley);
        }
    }

    public class LootTests
    {
        [Test]
        public void Loot_IsDeterministicPerSeed_AndUsesRealItems()
        {
            var bufA = new LootDrop[8];
            var bufB = new LootDrop[8];
            foreach (LootTable t in LootTables.All)
            {
                for (int seed = 0; seed < 30; seed++)
                {
                    int na = t.Roll(new DungeonRng(seed), bufA);
                    int nb = t.Roll(new DungeonRng(seed), bufB);
                    Assert.AreEqual(na, nb);
                    for (int i = 0; i < na; i++)
                    {
                        Assert.AreEqual(bufA[i].ItemId, bufB[i].ItemId);
                        Assert.AreEqual(bufA[i].Count, bufB[i].Count);
                        Assert.GreaterOrEqual(bufA[i].Count, 1);
                        Assert.IsTrue(bufA[i].IsGold || ItemCatalog.GetItem(bufA[i].ItemId) != null, bufA[i].ItemId);
                    }
                }
            }
        }

        [Test]
        public void Warden_AlwaysDropsItsHeartstone()
        {
            var buf = new LootDrop[8];
            for (int seed = 0; seed < 25; seed++)
            {
                int n = LootTables.MossbackWarden.Roll(new DungeonRng(seed), buf);
                bool heart = false;
                for (int i = 0; i < n; i++) heart |= buf[i].ItemId == ItemCatalog.RelicWardenHeartstone;
                Assert.IsTrue(heart);
            }
        }

        [Test]
        public void Roll_RespectsTheBuffer_AndDoesNotAllocate()
        {
            var tiny = new LootDrop[1];
            Assert.LessOrEqual(LootTables.MossbackWarden.Roll(new DungeonRng(3), tiny), 1);
            var buf = new LootDrop[8];
            var rng = new DungeonRng(9);
            System.Action action = () =>
            {
                for (int i = 0; i < 100; i++) LootTables.Chest.Roll(rng, buf);
            };
            AllocGuard.AssertNoAlloc(action);
        }

        [Test]
        public void EveryForgeMaterial_CanDrop()
        {
            foreach (GearSlot slot in new[] { GearSlot.Weapon, GearSlot.Armor })
            foreach (GearTierDef tier in ForgeCatalog.Tiers(slot))
            foreach (RecipeIngredient m in tier.Materials)
            {
                bool found = false;
                foreach (LootTable t in LootTables.All)
                foreach (LootEntry e in t.Entries)
                    found |= e.ItemId == m.ItemId;
                Assert.IsTrue(found, m.ItemId + " must drop somewhere");
            }
        }
    }

    public class ForgeTests
    {
        private static InventoryState RichWith(params (string id, int n)[] items)
        {
            var inv = new InventoryState(seedStarterKit: false);
            inv.AddGold(1000);
            foreach (var (id, n) in items) inv.AddItem(id, n);
            return inv;
        }

        [Test]
        public void Forge_TakesGoldAndMaterials_AndRaisesTier()
        {
            var inv = RichWith((ItemCatalog.OreRuinIron, 4));
            Assert.IsTrue(inv.TryForge(GearSlot.Weapon, RelationshipState.Neutral, out GearTierDef forged, out int cost));
            Assert.AreEqual(1, inv.WeaponTier);
            Assert.AreSame(ForgeCatalog.Weapons[1], forged);
            Assert.AreEqual(1, inv.GetCount(ItemCatalog.OreRuinIron));
            Assert.AreEqual(1000 - cost, inv.Gold);
        }

        [Test]
        public void Forge_IsAllOrNothing()
        {
            var inv = RichWith((ItemCatalog.OreRuinIron, 2));
            Assert.IsFalse(inv.CanForge(GearSlot.Weapon, RelationshipState.Neutral, out _, out string missing));
            Assert.AreEqual("NEED LOOT", missing);
            Assert.IsFalse(inv.TryForge(GearSlot.Weapon, RelationshipState.Neutral, out _, out _));
            Assert.AreEqual(0, inv.WeaponTier);
            Assert.AreEqual(2, inv.GetCount(ItemCatalog.OreRuinIron));
            Assert.AreEqual(1000, inv.Gold);

            var poor = new InventoryState(seedStarterKit: false);
            poor.AddItem(ItemCatalog.OreRuinIron, 3);
            Assert.IsFalse(poor.CanForge(GearSlot.Weapon, RelationshipState.Neutral, out _, out missing));
            Assert.AreEqual("NEED GOLD", missing);
        }

        [Test]
        public void Forge_StopsAtMasterwork()
        {
            var inv = RichWith((ItemCatalog.OreRuinIron, 20), (ItemCatalog.PartMossHide, 5), (ItemCatalog.PartSporeSac, 5),
                (ItemCatalog.RelicRuinIdol, 2), (ItemCatalog.RelicWardenHeartstone, 2));
            for (int i = 0; i < ForgeCatalog.MaxTier(GearSlot.Weapon); i++)
                Assert.IsTrue(inv.TryForge(GearSlot.Weapon, RelationshipState.Neutral, out _, out _), "tier " + (i + 1));
            Assert.IsFalse(inv.CanForge(GearSlot.Weapon, RelationshipState.Neutral, out _, out string missing));
            Assert.AreEqual("MAXED", missing);
        }

        [Test]
        public void BramsFriendship_LowersThePrice()
        {
            int neutral = ForgeCatalog.GetBramPrice(100, RelationshipState.Neutral);
            int friend = ForgeCatalog.GetBramPrice(100, RelationshipState.Friend);
            Assert.Less(friend, neutral);
        }

        [Test]
        public void GearTiers_SurviveSave_AndOldSavesStartAtTierZero()
        {
            var inv = RichWith((ItemCatalog.OreRuinIron, 5), (ItemCatalog.PartBeetleShell, 3));
            Assert.IsTrue(inv.TryForge(GearSlot.Weapon, RelationshipState.Neutral, out _, out _));
            Assert.IsTrue(inv.TryForge(GearSlot.Armor, RelationshipState.Neutral, out _, out _));
            InventorySaveData data = inv.ToSaveData();
            string json = JsonUtility.ToJson(data);

            var loaded = new InventoryState(seedStarterKit: false);
            loaded.LoadFrom(JsonUtility.FromJson<InventorySaveData>(json));
            Assert.AreEqual(1, loaded.WeaponTier);
            Assert.AreEqual(1, loaded.ArmorTier);

            var v1 = JsonUtility.FromJson<InventorySaveData>("{\"version\":1,\"gold\":50}");
            var old = new InventoryState(seedStarterKit: false);
            old.LoadFrom(v1);
            Assert.AreEqual(0, old.WeaponTier);
            Assert.AreEqual(0, old.ArmorTier);
            Assert.AreEqual(50, old.Gold);

            var tampered = JsonUtility.FromJson<InventorySaveData>("{\"version\":2,\"weaponTier\":99,\"armorTier\":-4}");
            old.LoadFrom(tampered);
            Assert.AreEqual(ForgeCatalog.MaxTier(GearSlot.Weapon), old.WeaponTier);
            Assert.AreEqual(0, old.ArmorTier);
        }

        [Test]
        public void BramBuysOnlyRuinsLoot()
        {
            Assert.Greater(ForgeCatalog.GetBramBuyPrice(ItemCatalog.OreRuinIron), 0);
            Assert.Greater(ForgeCatalog.GetBramBuyPrice(ItemCatalog.RelicWardenHeartstone), 0);
            Assert.AreEqual(0, ForgeCatalog.GetBramBuyPrice(ItemCatalog.PotionMoonmintSalve));
        }
    }

    public class AllyTests
    {
        [Test]
        public void Lyra_JoinsOnlyAsFriendOrLover()
        {
            Assert.IsFalse(AllyEligibility.CanJoin(RelationshipState.Neutral));
            Assert.IsFalse(AllyEligibility.CanJoin(RelationshipState.Enemy));
            Assert.IsTrue(AllyEligibility.CanJoin(RelationshipState.Friend));
            Assert.IsTrue(AllyEligibility.CanJoin(RelationshipState.Lover));
        }

        [Test]
        public void Ally_FightsNearbyEnemies_AndAttacksInReach()
        {
            Assert.AreEqual(AllyAction.Engage, AllyBrain.Choose(AllyStance.Fight, new AllySenses(1f, true, 4f, 4f, true)));
            Assert.AreEqual(AllyAction.Attack, AllyBrain.Choose(AllyStance.Fight, new AllySenses(1f, true, 1f, 2f, true)));
            Assert.AreEqual(AllyAction.Engage, AllyBrain.Choose(AllyStance.Fight, new AllySenses(1f, true, 1f, 2f, false)), "waits for her cooldown");
        }

        [Test]
        public void Ally_NeverGetsLost()
        {
            Assert.AreEqual(AllyAction.Follow, AllyBrain.Choose(AllyStance.Fight, new AllySenses(9f, true, 1f, 9f, true)));
            Assert.AreEqual(AllyAction.Follow, AllyBrain.Choose(AllyStance.Fight, new AllySenses(3f, false, 0f, 0f, true)));
            Assert.AreEqual(AllyAction.Idle, AllyBrain.Choose(AllyStance.Fight, new AllySenses(1f, false, 0f, 0f, true)));
        }

        [Test]
        public void Stances_ChangeBehaviour_ForTheRaid()
        {
            var farEnemy = new AllySenses(1f, true, 4f, 4f, true);
            Assert.AreEqual(AllyAction.Idle, AllyBrain.Choose(AllyStance.Hold, farEnemy), "Hold guards the player only");
            Assert.AreEqual(AllyAction.Engage, AllyBrain.Choose(AllyStance.Hold, new AllySenses(1f, true, 2f, 2f, true)));
            Assert.AreEqual(AllyAction.Idle, AllyBrain.Choose(AllyStance.Panic, new AllySenses(1f, true, 1f, 1f, true)), "panic: no attacks");
            Assert.AreEqual(AllyAction.Retreat, AllyBrain.Choose(AllyStance.Flee, new AllySenses(1f, true, 2f, 2f, true)));
            Assert.AreEqual(AllyAction.Engage, AllyBrain.Choose(AllyStance.Overextend, new AllySenses(9f, true, 8f, 12f, true)), "show-off charges far away");
        }

        [Test]
        public void DefaultStance_HangsBackWhenHurt()
        {
            var s = new DefaultAllyStance();
            Assert.AreEqual(AllyStance.Fight, s.GetStance("lyra", 0.8f));
            Assert.AreEqual(AllyStance.Hold, s.GetStance("lyra", 0.2f));
        }
    }

    public class CozyRuleTests
    {
        [Test]
        public void BeingKnockedOut_KeepsEverything()
        {
            DungeonAftermath a = DungeonRules.Aftermath(DungeonExitReason.Downed);
            Assert.IsTrue(a.KeepsAllProgress);
            Assert.AreEqual(DungeonReturnSpot.Homestead, a.ReturnSpot);

            // Loot already picked up lives in the inventory; nothing in combat state can remove it.
            var inv = new InventoryState(seedStarterKit: false);
            inv.AddItem(ItemCatalog.OreRuinIron, 3);
            inv.AddGold(40);
            var p = new PlayerCombatState(100);
            p.TakeHit(500);
            Assert.IsTrue(p.IsDowned);
            Assert.AreEqual(3, inv.GetCount(ItemCatalog.OreRuinIron));
            Assert.AreEqual(40, inv.Gold);
        }
    }
}
