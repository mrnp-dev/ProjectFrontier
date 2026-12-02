using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Tests
{
    public class LocalPlayRulesTests
    {
        [Test] public void LocalSlot_IsOutsideTheSignedInSlots()
        {
            Assert.AreEqual(SaveSlots.Count + 1, SaveSlots.LocalSlot);
            for (int i = 1; i <= SaveSlots.Count; i++) Assert.IsFalse(SaveSlots.IsLocalOnly(i));
            Assert.IsTrue(SaveSlots.IsLocalOnly(SaveSlots.LocalSlot));
            Assert.AreEqual(SaveSlots.LocalSlot, SaveSlots.Clamp(SaveSlots.LocalSlot));
            Assert.AreEqual("frontier_farm_slot4.json", SaveSlots.LocalFile("frontier_farm.json", SaveSlots.LocalSlot));
        }

        [Test] public void SignedOut_AlwaysUsesTheLocalSlot_SignedInReturnsToRemembered()
        {
            Assert.AreEqual(SaveSlots.LocalSlot, LocalPlayRules.SlotFor(true, 2));
            Assert.AreEqual(2, LocalPlayRules.SlotFor(false, 2));
            Assert.AreEqual(1, LocalPlayRules.SlotFor(false, SaveSlots.LocalSlot), "never return to the local slot as a signed-in slot");
        }

        [Test] public void RememberSignedSlot_IgnoresTheLocalSlot()
        {
            Assert.AreEqual(3, LocalPlayRules.RememberSignedSlot(3, 1));
            Assert.AreEqual(2, LocalPlayRules.RememberSignedSlot(SaveSlots.LocalSlot, 2));
        }

        [Test] public void CloudWrites_NeverForLocalSlot_NeverWhileSignedOut()
        {
            Assert.IsTrue(LocalPlayRules.CloudWritesAllowed(1, true, false, false));
            Assert.IsFalse(LocalPlayRules.CloudWritesAllowed(SaveSlots.LocalSlot, true, false, false));
            Assert.IsFalse(LocalPlayRules.CloudWritesAllowed(1, true, true, false));
            Assert.IsFalse(LocalPlayRules.CloudWritesAllowed(1, false, false, false));
            Assert.IsFalse(LocalPlayRules.CloudWritesAllowed(1, true, false, true));
        }

        [Test] public void VillagerNetwork_OffWhileSignedOut()
        {
            Assert.IsTrue(LocalPlayRules.NetworkAllowed(true, false));
            Assert.IsFalse(LocalPlayRules.NetworkAllowed(true, true));
            Assert.IsFalse(LocalPlayRules.NetworkAllowed(false, false));
        }

        [Test] public void Status_SignedOutShowsPlayingOffline()
        {
            Assert.AreEqual("Playing offline", HomeScreenRules.Status(ConnectionState.Online, StartupBlockReason.None, true));
            Assert.AreEqual(HomeScreenRules.StatusOnline, HomeScreenRules.Status(ConnectionState.Online, StartupBlockReason.None, false));
        }
    }
}
