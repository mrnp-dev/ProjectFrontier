using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectFrontier.Guild;

namespace ProjectFrontier.Guild.Tests
{
    /// <summary>
    /// #111: targeted DungeonClear bounties. The dungeon reports a concrete target
    /// ("floor_N" on descent, "boss_mossback" on the warden kill) and bounties that
    /// name a target only advance for that target, while empty-target bounties keep
    /// counting every DungeonClear event.
    /// </summary>
    public class GuildDungeonBountyTests
    {
        private static GuildState CreateGoldGuild(int day = 1)
        {
            var guild = new GuildState(initialDay: day);
            // GuildXp has a private setter; loading a save is the supported way to seed rank.
            guild.LoadFrom(new GuildSaveData { guildXp = GuildCatalog.GoldXpThreshold, boardDay = day }, day);
            Assert.AreEqual(GuildRank.Gold, guild.Rank, "test setup must reach Gold rank");
            return guild;
        }

        private static void Accept(GuildState guild, string bountyId, int day = 1)
        {
            Assert.IsTrue(guild.TryAccept(bountyId, day, out string reason),
                $"expected to accept {bountyId}: {reason}");
        }

        private static int ProgressOf(GuildState guild, string bountyId)
        {
            ActiveBountyRecord rec = guild.FindActive(bountyId);
            Assert.IsNotNull(rec, $"{bountyId} should be active");
            return rec.progress;
        }

        [Test]
        public void TargetedFloorBounty_IgnoresWrongFloor()
        {
            GuildState guild = CreateGoldGuild();
            Accept(guild, GuildCatalog.BountyRuinsDescent);

            Assert.AreEqual(0, guild.RecordProgress(BountyObjectiveKind.DungeonClear, "floor_2", 1),
                "a floor_3 bounty must not advance on floor_2");
            Assert.AreEqual(0, ProgressOf(guild, GuildCatalog.BountyRuinsDescent),
                "progress must stay at 0 after a non-matching floor");
            Assert.IsFalse(guild.IsReadyToTurnIn(GuildCatalog.BountyRuinsDescent, null),
                "the bounty must not be ready after a non-matching floor");
        }

        [Test]
        public void TargetedFloorBounty_CompletesOnMatchingFloor()
        {
            GuildState guild = CreateGoldGuild();
            Accept(guild, GuildCatalog.BountyRuinsDescent);
            BountyDef def = GuildCatalog.GetBounty(GuildCatalog.BountyRuinsDescent);

            Assert.AreEqual(1, guild.RecordProgress(BountyObjectiveKind.DungeonClear, "floor_3", 1),
                "a floor_3 bounty must advance on floor_3");
            Assert.AreEqual(def.RequiredCount, ProgressOf(guild, GuildCatalog.BountyRuinsDescent),
                "progress must reach RequiredCount");
            Assert.IsTrue(guild.IsReadyToTurnIn(GuildCatalog.BountyRuinsDescent, null),
                "the bounty must be ready once the target floor is reached");
        }

        [Test]
        public void TargetedFloorBounty_TargetMatchIsCaseInsensitive()
        {
            GuildState guild = CreateGoldGuild();
            Accept(guild, GuildCatalog.BountyRuinsDescent);

            Assert.AreEqual(1, guild.RecordProgress(BountyObjectiveKind.DungeonClear, "FLOOR_3", 1),
                "target matching must be case-insensitive");
            Assert.IsTrue(guild.IsReadyToTurnIn(GuildCatalog.BountyRuinsDescent, null),
                "upper-case target must complete the bounty");
        }

        [Test]
        public void TargetedFloorBounty_IgnoresNullTarget()
        {
            GuildState guild = CreateGoldGuild();
            Accept(guild, GuildCatalog.BountyRuinsDescent);

            Assert.AreEqual(0, guild.RecordProgress(BountyObjectiveKind.DungeonClear, null, 1),
                "a targeted bounty must not advance on a null target");
            Assert.AreEqual(0, ProgressOf(guild, GuildCatalog.BountyRuinsDescent),
                "progress must stay at 0 after a null target");
        }

        [Test]
        public void MossbackBounty_RequiresBossTarget_AndCountsOnlyOnce()
        {
            GuildState guild = CreateGoldGuild();
            Accept(guild, GuildCatalog.BountyMossbackWarden);

            Assert.AreEqual(0, guild.RecordProgress(BountyObjectiveKind.DungeonClear, "floor_3", 1),
                "the boss bounty must not advance on a floor event");
            Assert.AreEqual(0, ProgressOf(guild, GuildCatalog.BountyMossbackWarden),
                "progress must stay at 0 after a floor event");

            Assert.AreEqual(1, guild.RecordProgress(BountyObjectiveKind.DungeonClear, "boss_mossback", 1),
                "the boss bounty must advance on boss_mossback");
            Assert.AreEqual(1, ProgressOf(guild, GuildCatalog.BountyMossbackWarden),
                "boss progress must be 1 after the kill");

            Assert.AreEqual(0, guild.RecordProgress(BountyObjectiveKind.DungeonClear, "boss_mossback", 1),
                "a second boss kill must not advance an already-complete bounty");
            Assert.AreEqual(1, ProgressOf(guild, GuildCatalog.BountyMossbackWarden),
                "progress must stay clamped at RequiredCount");
        }

        [Test]
        public void EmptyTargetDungeonClearBounty_CountsAnyTarget()
        {
            string[] targets = { "floor_2", "boss_mossback", null };
            foreach (string target in targets)
            {
                GuildState guild = CreateGoldGuild();
                Accept(guild, GuildCatalog.BountyRuinsRecon);

                Assert.AreEqual(1, guild.RecordProgress(BountyObjectiveKind.DungeonClear, target, 1),
                    $"empty-target bounty should count target '{target ?? "null"}'");
                Assert.IsTrue(guild.IsReadyToTurnIn(GuildCatalog.BountyRuinsRecon, null),
                    $"empty-target bounty should be ready after target '{target ?? "null"}'");
            }
        }

        [Test]
        public void BothTargetedAndEmptyBounties_AdvanceOnSingleFloorEvent()
        {
            GuildState guild = CreateGoldGuild();
            Accept(guild, GuildCatalog.BountyRuinsDescent);
            Accept(guild, GuildCatalog.BountyRuinsRecon);
            Assert.AreEqual(2, guild.ActiveBounties.Count, "both Gold bounties should be active");

            Assert.AreEqual(2, guild.RecordProgress(BountyObjectiveKind.DungeonClear, "floor_3", 1),
                "one floor_3 event must advance both the targeted and the empty-target bounty");
            Assert.IsTrue(guild.IsReadyToTurnIn(GuildCatalog.BountyRuinsDescent, null),
                "the targeted floor bounty should be ready");
            Assert.IsTrue(guild.IsReadyToTurnIn(GuildCatalog.BountyRuinsRecon, null),
                "the empty-target recon bounty should be ready");
        }

        [Test]
        public void AllBountyIds_AreUnique()
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < GuildCatalog.AllBounties.Count; i++)
                ids.Add(GuildCatalog.AllBounties[i].Id);

            Assert.AreEqual(GuildCatalog.AllBounties.Count, ids.Count,
                "every bounty id must be unique across GuildCatalog.AllBounties");
        }

        [Test]
        public void AllDungeonClearBounties_AreWellFormed()
        {
            for (int i = 0; i < GuildCatalog.AllBounties.Count; i++)
            {
                BountyDef def = GuildCatalog.AllBounties[i];
                if (def.ObjectiveKind != BountyObjectiveKind.DungeonClear) continue;

                Assert.LessOrEqual((int)def.MinRank, (int)GuildRank.Gold,
                    $"{def.Id} should require Gold rank or lower");
                Assert.GreaterOrEqual(def.RequiredCount, 1, $"{def.Id} needs RequiredCount >= 1");
                Assert.Greater(def.GoldReward, 0, $"{def.Id} needs a positive gold reward");
                Assert.Greater(def.GuildXpReward, 0, $"{def.Id} needs a positive guild XP reward");
            }
        }

        [Test]
        public void NewDungeonBountyIds_ResolveAsGold()
        {
            string[] newIds = { GuildCatalog.BountyRuinsDescent, GuildCatalog.BountyMossbackWarden };
            foreach (string id in newIds)
            {
                BountyDef def = GuildCatalog.GetBounty(id);
                Assert.IsNotNull(def, $"{id} must resolve via GuildCatalog.GetBounty");
                Assert.AreEqual(GuildRank.Gold, def.MinRank, $"{id} must be a Gold bounty");
                Assert.AreEqual(BountyObjectiveKind.DungeonClear, def.ObjectiveKind,
                    $"{id} must be a DungeonClear bounty");
            }
        }

        [Test]
        public void ExistingBountyIds_StillResolve()
        {
            string[] existing =
            {
                GuildCatalog.BountyRuinsRecon,
                GuildCatalog.BountyEmberReserve,
                GuildCatalog.BountyMoonmintSupplies,
                GuildCatalog.BountyHomesteadHarvest,
                GuildCatalog.BountyTavernCheck,
                GuildCatalog.BountyApothecaryBrew,
                GuildCatalog.BountySunpetalCourier,
                GuildCatalog.BountyHearthShards
            };

            for (int i = 0; i < existing.Length; i++)
                Assert.IsNotNull(GuildCatalog.GetBounty(existing[i]), $"{existing[i]} must still exist");
        }

        [Test]
        public void RankThresholds_AreUnchanged()
        {
            Assert.AreEqual(100, GuildCatalog.SilverXpThreshold, "Silver threshold must stay 100");
            Assert.AreEqual(250, GuildCatalog.GoldXpThreshold, "Gold threshold must stay 250");
            Assert.AreEqual(450, GuildCatalog.VanguardXpThreshold, "Vanguard threshold must stay 450");
        }

        [Test]
        public void SaveRoundTrip_PreservesTargetedProgress()
        {
            GuildState guild = CreateGoldGuild(day: 2);
            Accept(guild, GuildCatalog.BountyRuinsDescent, day: 2);
            Assert.AreEqual(0, guild.RecordProgress(BountyObjectiveKind.DungeonClear, "floor_2", 1),
                "floor_2 must not advance the floor_3 bounty");

            GuildSaveData saved = guild.ToSaveData(123456789L);
            var restored = new GuildState(initialDay: 2);
            restored.LoadFrom(saved, 2);

            Assert.IsTrue(restored.IsActive(GuildCatalog.BountyRuinsDescent),
                "the accepted bounty must survive the save round trip");
            Assert.AreEqual(0, ProgressOf(restored, GuildCatalog.BountyRuinsDescent),
                "no progress should be recorded from floor_2");

            Assert.AreEqual(1, restored.RecordProgress(BountyObjectiveKind.DungeonClear, "floor_3", 1),
                "floor_3 must still complete the bounty after loading");
            Assert.IsTrue(restored.IsReadyToTurnIn(GuildCatalog.BountyRuinsDescent, null),
                "the bounty must be ready after reaching floor_3 post-load");
        }
    }
}
