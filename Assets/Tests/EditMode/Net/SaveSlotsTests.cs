using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Net.Tests
{
    public class SaveSlotsTests
    {
        [Test] public void Slot1_KeepsTheLegacyFileNameAndCloudKey()
        {
            Assert.AreEqual("frontier_farm.json", SaveSlots.LocalFile("frontier_farm.json", 1));
            Assert.AreEqual("farm", SaveSlots.CloudKey("farm", 1));
        }

        [Test] public void OtherSlots_GetASuffix()
        {
            Assert.AreEqual("frontier_farm_slot2.json", SaveSlots.LocalFile("frontier_farm.json", 2));
            Assert.AreEqual("frontier_social_slot3.json", SaveSlots.LocalFile("frontier_social.json", 3));
            Assert.AreEqual("guild_slot3", SaveSlots.CloudKey("guild", 3));
        }

        [Test] public void NamesAreUniquePerSlotAndKind()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var b in new[] { "frontier_farm.json", "frontier_guild.json", "frontier_social.json" })
                for (int s = 1; s <= SaveSlots.Count; s++) Assert.IsTrue(seen.Add(SaveSlots.LocalFile(b, s)));
            foreach (var k in new[] { "farm", "guild", "social" })
                for (int s = 1; s <= SaveSlots.Count; s++) Assert.IsTrue(seen.Add(SaveSlots.CloudKey(k, s)));
        }

        [TestCase(0, 1), TestCase(-3, 1), TestCase(2, 2), TestCase(4, 4), TestCase(9, 4)]
        public void Clamp_KeepsSlotsInRange(int input, int expected) => Assert.AreEqual(expected, SaveSlots.Clamp(input));

        [Test] public void OutOfRangeSlot_ClampsToLocalSlotNames()
        {
            Assert.AreEqual(SaveSlots.LocalSlot, SaveSlots.Clamp(99));
            Assert.AreEqual("farm_slot4", SaveSlots.CloudKey("farm", 99));
            Assert.AreEqual("frontier_farm_slot4.json", SaveSlots.LocalFile("frontier_farm.json", 99));
        }

        [Test] public void Describe_EmptyOrDay()
        {
            Assert.AreEqual("Empty", SaveSlots.Describe(false, 7));
            Assert.AreEqual("Day 7", SaveSlots.Describe(true, 7));
            Assert.AreEqual("Day 1", SaveSlots.Describe(true, 0));   // old/odd save: never "Day 0"
        }

        [Test] public void ActionLabel_NewGameForEmptyLoadForUsed()
        {
            Assert.AreEqual("NEW GAME", SaveSlots.ActionLabel(false));
            Assert.AreEqual("LOAD", SaveSlots.ActionLabel(true));
        }

        [Test] public void AnyProgress()
        {
            Assert.IsFalse(SaveSlots.AnyProgress(new[] { false, false, false }));
            Assert.IsTrue(SaveSlots.AnyProgress(new[] { false, true, false }));
            Assert.IsFalse(SaveSlots.AnyProgress(null));
        }

        [Test] public void NeedsReload_OnlyForADifferentSlot()
        {
            Assert.IsFalse(SaveSlots.NeedsReload(1, 1));
            Assert.IsTrue(SaveSlots.NeedsReload(1, 2));
        }
    }
}
