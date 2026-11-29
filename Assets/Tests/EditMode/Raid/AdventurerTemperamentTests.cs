using System.Linq;
using NUnit.Framework;
using ProjectFrontier.Social;

namespace ProjectFrontier.Raid.Tests
{
    /// <summary>#36: the adventurer personality profiles and the raid morale rules #24 consumes.</summary>
    public class AdventurerTemperamentTests
    {
        private static readonly AdventurerTemperament Tobin = AdventurerRoster.TobinCoward;
        private static readonly AdventurerTemperament Cassian = AdventurerRoster.CassianShowOff;
        private static readonly AdventurerTemperament Greta = AdventurerRoster.GretaVeteran;

        private static int Run(AdventurerTemperament t, int morale, params RaidMoraleEvent[] events)
        {
            foreach (var e in events) morale = RaidMoraleRules.Apply(t, morale, e);
            return morale;
        }

        // ------------------------------------------------------------------ roster data

        [Test]
        public void Roster_HasThreeNewAdventurersPlusAldricAndLyra_WithUniqueIds()
        {
            CollectionAssert.AreEquivalent(new[] { "tobin", "cassian", "greta" }, AdventurerRoster.NewAdventurerIds);
            var ids = AdventurerRoster.All.Select(t => t.NpcId).ToArray();
            CollectionAssert.AllItemsAreUnique(ids);
            CollectionAssert.IsSubsetOf(AdventurerRoster.NewAdventurerIds, ids);
            CollectionAssert.Contains(ids, "aldric");
            CollectionAssert.Contains(ids, "lyra");
        }

        [Test]
        public void Roster_FindIsCaseInsensitive_AndNonFightersHaveNoRow()
        {
            Assert.AreSame(Tobin, AdventurerRoster.Find("TOBIN"));
            Assert.IsNull(AdventurerRoster.Find("bram"));
            Assert.IsNull(AdventurerRoster.Find("pip"));
            Assert.IsNull(AdventurerRoster.Find(null));
        }

        [Test]
        public void Roster_AllRowsAreInRange()
        {
            foreach (var t in AdventurerRoster.All)
            {
                Assert.That(t.StartingMorale, Is.InRange(0, 100), t.NpcId);
                Assert.That(t.PanicBelow, Is.LessThan(t.StartingMorale), t.NpcId + " must not start panicking");
                Assert.That(t.StartingMorale, Is.LessThanOrEqualTo(t.RecklessAbove), t.NpcId + " must not start reckless");
                Assert.That(t.DamagePercent, Is.InRange(50, 150), t.NpcId);
                Assert.IsNotEmpty(t.Archetype, t.NpcId);
            }
        }

        [Test]
        public void Constructor_ClampsBadData()
        {
            var t = new AdventurerTemperament("x", "x", 250, -1, -1, 0, 0, 0, -5, -5, false, -2);
            Assert.AreEqual(100, t.StartingMorale);
            Assert.AreEqual(0, t.FearPercent);
            Assert.AreEqual(0, t.PridePercent);
            Assert.AreEqual(0, t.PanicBelow);
            Assert.AreEqual(0, t.RecklessAbove);
            Assert.AreEqual(0, t.DamagePercent);
            Assert.Throws<System.ArgumentException>(() => new AdventurerTemperament(" ", "x", 50, 1, 1, 0, 0, 0, 10, 90, false, 1));
        }

        // ------------------------------------------------------------------ the Coward

        [Test]
        public void Coward_ScaresEasily_AndPanicsAfterOneAllyDown()
        {
            int start = RaidMoraleRules.StartingMorale(Tobin, null);
            Assert.AreEqual(RaidStance.Steady, RaidMoraleRules.Stance(Tobin, start));
            Assert.Less(RaidMoraleRules.Delta(Tobin, RaidMoraleEvent.AllyDown), RaidMoraleRules.AllyDownBase, "fear hits harder");

            int after = Run(Tobin, start, RaidMoraleEvent.AllyDown);
            Assert.AreEqual(RaidStance.Panicking, RaidMoraleRules.Stance(Tobin, after));
            Assert.IsFalse(RaidMoraleRules.FollowsOrders(Tobin, after, flatteredRecently: true), "panicking ignores orders");
        }

        [Test]
        public void Coward_RecoversWithEncouragement_ButTauntingBreaksHim()
        {
            int panicked = Run(Tobin, Tobin.StartingMorale, RaidMoraleEvent.AllyDown);
            int encouraged = Run(Tobin, panicked, RaidMoraleEvent.Encouraged);
            Assert.AreEqual(RaidStance.Steady, RaidMoraleRules.Stance(Tobin, encouraged), "one encouragement brings him back");
            Assert.IsTrue(RaidMoraleRules.FollowsOrders(Tobin, encouraged, flatteredRecently: false));

            int taunted = Run(Tobin, Tobin.StartingMorale, RaidMoraleEvent.Taunted);
            Assert.AreEqual(RaidStance.Panicking, RaidMoraleRules.Stance(Tobin, taunted));
        }

        [Test]
        public void Coward_NeverTurnsReckless_AndHitsWeakWhilePanicking()
        {
            Assert.IsFalse(Tobin.CanTurnReckless);
            Assert.AreEqual(RaidStance.Steady, RaidMoraleRules.Stance(Tobin, 100));
            Assert.AreEqual(Tobin.DamagePercent * RaidMoraleRules.PanickingDamagePercent / 10000f,
                RaidMoraleRules.DamageDealtMultiplier(Tobin, 0), 1e-4f);
        }

        // ------------------------------------------------------------------ the Show-off

        [Test]
        public void ShowOff_IgnoresOrdersUnlessFlattered()
        {
            int m = Cassian.StartingMorale;
            Assert.IsFalse(RaidMoraleRules.FollowsOrders(Cassian, m, flatteredRecently: false));
            Assert.IsTrue(RaidMoraleRules.FollowsOrders(Cassian, m, flatteredRecently: true));
        }

        [Test]
        public void ShowOff_GoesRecklessOnGlory_TakingMoreDamageForMoreDamage()
        {
            int m = Run(Cassian, Cassian.StartingMorale, RaidMoraleEvent.EnemySlain);
            Assert.AreEqual(RaidStance.Reckless, RaidMoraleRules.Stance(Cassian, m), "one kill pushes him over the edge");
            Assert.Greater(RaidMoraleRules.DamageDealtMultiplier(Cassian, m), Cassian.DamagePercent / 100f);
            Assert.AreEqual(RaidMoraleRules.RecklessDamageTakenPercent / 100f, RaidMoraleRules.DamageTakenMultiplier(Cassian, m), 1e-4f);
        }

        [Test]
        public void ShowOff_TauntsGoadHim_AndFearBarelyMovesHim()
        {
            Assert.Greater(RaidMoraleRules.Delta(Cassian, RaidMoraleEvent.Taunted), 0);
            Assert.Greater(RaidMoraleRules.Delta(Cassian, RaidMoraleEvent.AllyDown), RaidMoraleRules.Delta(Tobin, RaidMoraleEvent.AllyDown));
            Assert.Greater(RaidMoraleRules.Delta(Cassian, RaidMoraleEvent.Flattered), RaidMoraleRules.Delta(Cassian, RaidMoraleEvent.Encouraged));
        }

        // ------------------------------------------------------------------ the Steady Veteran

        [Test]
        public void Veteran_StaysSteadyThroughABadWave_ButHitsSoft()
        {
            int m = Run(Greta, Greta.StartingMorale,
                RaidMoraleEvent.BigEnemyAppears, RaidMoraleEvent.AllyDown, RaidMoraleEvent.HeavyHit,
                RaidMoraleEvent.AllyDown, RaidMoraleEvent.HeavyHit);
            Assert.AreEqual(RaidStance.Steady, RaidMoraleRules.Stance(Greta, m));
            Assert.IsTrue(RaidMoraleRules.FollowsOrders(Greta, m, false));
            Assert.Less(Greta.DamagePercent, Tobin.DamagePercent);
            Assert.Less(Greta.DamagePercent, Cassian.DamagePercent);
        }

        [Test]
        public void Veteran_WordsBarelyMoveHer_AndSheNeverGoesReckless()
        {
            Assert.AreEqual(0, RaidMoraleRules.Delta(Greta, RaidMoraleEvent.Taunted));
            Assert.AreEqual(0, RaidMoraleRules.Delta(Greta, RaidMoraleEvent.Flattered));
            Assert.AreEqual(RaidStance.Steady, RaidMoraleRules.Stance(Greta, 100));
        }

        // ------------------------------------------------------------------ shared rules

        [Test]
        public void Apply_ClampsTo0And100()
        {
            Assert.AreEqual(0, Run(Tobin, 3, RaidMoraleEvent.AllyDown));
            Assert.AreEqual(100, Run(Cassian, 98, RaidMoraleEvent.Flattered));
        }

        [Test]
        public void Delta_FearAndPrideScaleWithMultipliers()
        {
            // -12 * 180% = -21.6 -> -22; 6 * 160% = 9.6 -> 10; -8 * 50% = -4
            Assert.AreEqual(-22, RaidMoraleRules.Delta(Tobin, RaidMoraleEvent.AllyDown));
            Assert.AreEqual(10, RaidMoraleRules.Delta(Cassian, RaidMoraleEvent.EnemySlain));
            Assert.AreEqual(-4, RaidMoraleRules.Delta(Greta, RaidMoraleEvent.HeavyHit));
        }

        [Test]
        public void Scale_IntegerPercent_RoundsHalfAwayFromZero()
        {
            var t = new AdventurerTemperament("t", "t", 50, fearPercent: 25, pridePercent: 75, 0, 0, 0, 10, 90, false, 100);
            Assert.AreEqual(-3, RaidMoraleRules.Delta(t, RaidMoraleEvent.AllyDown), "-12 * 25% = -3 exact");
            Assert.AreEqual(-2, RaidMoraleRules.Delta(t, RaidMoraleEvent.HeavyHit), "-8 * 25% = -2 exact");
            Assert.AreEqual(-3, RaidMoraleRules.Delta(t, RaidMoraleEvent.BigEnemyAppears), "-10 * 25% = -2.5 tie -> -3 away from zero (banker's would give -2)");
            Assert.AreEqual(5, RaidMoraleRules.Delta(t, RaidMoraleEvent.EnemySlain), "6 * 75% = 4.5 tie -> 5 (banker's would give 4)");
            Assert.AreEqual(6, RaidMoraleRules.Delta(t, RaidMoraleEvent.WaveCleared), "8 * 75% = 6 exact");
            var big = new AdventurerTemperament("t2", "t2", 50, fearPercent: 150, pridePercent: 50, 0, 0, 0, 10, 90, false, 100);
            Assert.AreEqual(-18, RaidMoraleRules.Delta(big, RaidMoraleEvent.AllyDown), "-12 * 150% = -18");
            Assert.AreEqual(0.375f, RaidMoraleRules.DamageDealtMultiplier(Greta, 0), 1e-4f, "75% * 50% panicking");
        }

        [Test]
        public void RelationshipBonus_IsSmallAndCapped()
        {
            var social = new SocialState();
            Assert.AreEqual(0, RaidMoraleRules.RelationshipBonus(null));
            Assert.AreEqual(0, RaidMoraleRules.RelationshipBonus(social.Get("tobin")), "a stranger gets nothing");

            for (int i = 0; i < 8; i++) social.ApplyDelta("tobin", new AxisDeltas(25, 25, 25), DeltaSource.Scripted);
            Relationship maxed = social.Get("tobin");
            Assert.AreEqual(RaidMoraleRules.MaxRelationshipBonus, RaidMoraleRules.RelationshipBonus(maxed));
            Assert.AreEqual(Tobin.StartingMorale + RaidMoraleRules.MaxRelationshipBonus, RaidMoraleRules.StartingMorale(Tobin, maxed));

            for (int i = 0; i < 8; i++) social.ApplyDelta("greta", new AxisDeltas(-25, -25, -25), DeltaSource.Scripted);
            Assert.AreEqual(-RaidMoraleRules.MaxRelationshipBonus, RaidMoraleRules.RelationshipBonus(social.Get("greta")));
        }

        [Test]
        public void RelationshipBonus_FriendOfTheCowardStartsFurtherFromPanic()
        {
            var social = new SocialState();
            social.ApplyDelta("tobin", new AxisDeltas(25, 25, 10), DeltaSource.Scripted);
            social.ApplyDelta("tobin", new AxisDeltas(20, 5, 0), DeltaSource.Scripted);
            Relationship friend = social.Get("tobin");
            Assert.AreEqual(RelationshipState.Friend, friend.State);
            Assert.Greater(RaidMoraleRules.StartingMorale(Tobin, friend), Tobin.StartingMorale);
        }
    }
}
